Shader "Ridge/Valley Air"
{
    Properties
    {
        _Absorption ("Absorption per metre", Float) = 0
        _Snow ("Snowfall", Float) = 0
        _ObserverSpin ("Camera angular velocity", Vector) = (0,0,0,0)
        _FieldCount ("Wide field particles", Float) = 6144
        _ObserverVelocity ("Observer velocity in metres per second", Vector) = (0,0,0,0)
        _RidgeMoonDirection ("Sun direction", Vector) = (-1,.105,.04,0)
        _AirTint ("Air tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float4 _AirTint;
            float _Absorption;
            float _Snow;
            float4 _ObserverVelocity;
            float4 _ObserverSpin;
            float _FieldCount;
            float4 _RidgeMoonDirection;
            static const float _EveningClouds = 1;
            #include "Assets/Racing/RidgeNight/EveningSky.hlsl"
            struct Output
            {
                float4 pos : SV_POSITION;
                float2 corner : TEXCOORD0;
                float fade : TEXCOORD1;
                float eyeDepth : TEXCOORD2;
                float snowflake : TEXCOORD3;
            };

            float3 Seed(float id)
            {
                float3 p = frac((id + 1) * float3(.1031,.11369,.13787));
                p += dot(p, p.yzx + 19.19);
                return frac((p.xxy + p.yzz) * p.zyx);
            }

            Output Vert(float3 vertex : POSITION, uint id : SV_InstanceID)
            {
                Output o;
                o.corner = vertex.xy * 2;
                o.fade = 1;
                o.eyeDepth = 0;
                o.snowflake = 0;
                if (_Absorption > 0)
                {
                    o.pos = float4(o.corner, UNITY_NEAR_CLIP_VALUE, 1);
                    return o;
                }

                // Wrap world-space trajectories outside the visible sphere.
                float3 seed = Seed(id);
                float t = _Time.y;
                // Choose flakes independently of position so thinning never empties a swath of road.
                bool nearby = id >= _FieldCount;
                float threshold = Seed(id + 7919).y;
                float snowflake = nearby ? 1 : 1 - step(_Snow, threshold);
                bool rain = _RidgeStorm.x > 0;
                float span = nearby ? 16 : 36;
                float3 fallVelocity = float3(.6,-lerp(.95,1.8,seed.z),.29);
                float3 wind = lerp(float3(.46,-.09,.18),fallVelocity,snowflake) * t;
                wind.xy += .34 * sin(t * float2(.76,1.13) + seed.zx * TWO_PI);
                if (rain)
                {
                    fallVelocity = float3(4.2,-lerp(16,25,seed.z),1.5);
                    wind = fallVelocity*t;
                }
                float3 offset = (frac(seed + (wind - _WorldSpaceCameraPos) / span + .5) - .5) * span;
                float distanceToEye = length(offset);
                o.fade = nearby
                    ? _Snow * smoothstep(.65, 2, distanceToEye) * (1 - smoothstep(4.5, 7.8, distanceToEye))
                    : smoothstep(1, 3, distanceToEye) * (1 - smoothstep(10, 17, distanceToEye));
                float3 center = mul((float3x3)UNITY_MATRIX_V, offset);
                o.snowflake = snowflake;
                float radius = lerp(.009,.033,seed.y) * lerp(1,1.35,snowflake);
                if (nearby) radius *= .58;
                if (rain)
                {
                    o.snowflake = 2;
                    radius = lerp(.005,.010,seed.x) + .004*(1-smoothstep(.6,2.7,distanceToEye));
                    o.fade = _RidgeStorm.x * smoothstep(.88,2.9,distanceToEye)
                        * (1-smoothstep(span*.3,span*.49,distanceToEye));
                }
                float2 shape = o.corner * radius;
                if ((rain || snowflake > 0) && center.z < -.5)
                {
                    // Project the motion seen by the driver. Forward travel creates outward trails
                    // around the vanishing point, while a parked car sees predominantly vertical fall.
                    float3 cameraMotion = _ObserverVelocity.xyz + cross(_ObserverSpin.xyz, offset);
                    float3 relative = mul((float3x3)UNITY_MATRIX_V, fallVelocity - cameraMotion);
                    float2 flow = relative.xy - center.xy * (relative.z / center.z);
                    float magnitude = length(flow);
                    float2 axis = magnitude > .001 ? flow / magnitude : float2(0,-1);
                    float stretch = rain ? clamp(magnitude*.007,.065,.31) : min(nearby ? .105 : .19, magnitude * .012);
                    float2 across = float2(axis.y,-axis.x);
                    shape = across * (o.corner.x * radius)
                          + axis * (o.corner.y * (radius + stretch) - .36*stretch);
                }
                center.xy += shape;
                o.eyeDepth = -center.z;
                o.pos = mul(UNITY_MATRIX_P, float4(center,1));
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                float raw = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos));
                float depth = LinearEyeDepth(raw, _ZBufferParams);
                if (_Absorption > 0)
                {
                    // Keep the sky and foreground clear. Limit extra haze over built-in fog.
                    float transmission = exp(-_Absorption * max(0, depth - 12));
                    if (depth >= _ProjectionParams.z * .999) return 0;
                    float haze = _AirTint.a * (1-transmission);
                    float distant = smoothstep(330, 690, depth);
                    if (distant <= 0) return half4(_AirTint.rgb,haze);

                    // Match the rendered sky before fogged terrain reaches the far plane.
                    #if !UNITY_REVERSED_Z
                        raw = lerp(UNITY_NEAR_CLIP_VALUE,1,raw);
                    #endif
                    float3 world = ComputeWorldSpacePosition(GetNormalizedScreenSpaceUV(i.pos),raw,UNITY_MATRIX_I_VP);
                    float3 ray = normalize(world - _WorldSpaceCameraPos);
                    float3 sky = EveningClouds(ray,SunSky(ray),i.pos.xy,_WorldSpaceCameraPos);
                    float alpha = distant + (1-distant)*haze;
                    return half4((sky*distant + _AirTint.rgb*(1-distant)*haze)/alpha,alpha);
                }
                float soft = saturate((depth - i.eyeDepth) * 2);
                if (i.snowflake > 1.5)
                {
                    float streak = saturate(1-abs(i.corner.x))*saturate(1-i.corner.y*i.corner.y);
                    return half4(float3(.64,.82,1.15)+_RidgeStorm.y,.58*i.fade*soft*streak);
                }
                float profile = saturate(1 - dot(i.corner, i.corner));
                return half4(lerp(_AirTint.rgb,float3(.78,.89,1),i.snowflake), lerp(_AirTint.a,.8,i.snowflake) * i.fade * soft * profile * profile);
            }
            ENDHLSL
        }
    }
}
