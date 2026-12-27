Shader "Ridge/Valley Air"
{
    Properties
    {
        _Absorption ("Absorption per metre", Float) = 0
        _RainField ("Rain field", Float) = 0
        _FieldBias ("Rain field offset", Vector) = (0,0,0,0)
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
            #include "SurfaceHistory.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float4 _AirTint;
            float _Absorption;
            float _Snow, _RainField;
            float4 _FieldBias;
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
                bool rain = _RainField > .5;
                bool nearby = rain ? (fmod(float(id),4.0)<.5) : float(id) >= _FieldCount;
                float threshold = Seed(float(id) + 7919.0).y;
                float snowflake = nearby ? 1 : 1 - step(_Snow, threshold);
                float span = nearby ? 16 : 36;
                float3 fallVelocity = float3(.6,-lerp(.95,1.8,seed.z),.29);
                float3 wind = lerp(float3(.46,-.09,.18),fallVelocity,snowflake) * t;
                wind.xy += .34 * sin(t * float2(.76,1.13) + seed.zx * TWO_PI);
                if (rain)
                {
                    span = nearby ? 22 : 54;
                    fallVelocity = float3(3.6,-lerp(17,24,seed.z),1.3);
                    wind = fallVelocity*t;
                }
                wind.xz+=_RidgeWind.xy*(rain?.52:1.0);
                wind.xz+=sin(t*1.65+seed.xy*6.28)*_RidgeWind.w*.62;
                fallVelocity.x+=_RidgeWind.z*1.4;
                float3 bias = rain ? _FieldBias.xyz*(nearby ? .52 : 1) : 0;
                float3 local = (frac(seed + (wind - _WorldSpaceCameraPos - bias) / span + .5) - .5) * span;
                float3 offset = local + bias;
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
                    radius = nearby ? lerp(.0022,.0044,seed.x) : lerp(.004,.007,seed.x);
                    // Keep the filtered footprint wide enough to avoid dotted subpixel lines.
                    float pixel = 2*abs(center.z)/(_ScaledScreenParams.y*UNITY_MATRIX_P._m11);
                    radius = max(radius,abs(pixel)*.88);
                    float lens = nearby ? smoothstep(1.8,4.8,distanceToEye) : smoothstep(5,10,distanceToEye);
                    float boundary = 1-smoothstep(span*.32,span*.49,length(local));
                    float birth = saturate((_FieldCount-id)/max(1,.045*_FieldCount));
                    o.fade = lens * boundary * birth * (nearby ? .225 : .12);
                }
                else o.fade *= 1-_RidgeStorm.x;
                if(rain || snowflake>0)
                {
                    float3 world=_WorldSpaceCameraPos+offset;
                    o.fade*=RidgeContact(world.xz).a*(1+RidgeBeam(world)*.58);
                }
                float2 shape = o.corner * radius;
                if ((rain || snowflake > 0) && center.z < -.5)
                {
                    // Project the motion seen by the driver. Forward travel creates outward trails
                    // around the vanishing point, while a parked car sees predominantly vertical fall.
                    float3 cameraMotion = _ObserverVelocity.xyz + (rain ? 0 : cross(_ObserverSpin.xyz, offset));
                    float3 relative = mul((float3x3)UNITY_MATRIX_V, fallVelocity - cameraMotion);
                    float2 flow = relative.xy - center.xy * (relative.z / center.z);
                    float magnitude = length(flow);
                    float2 axis = magnitude > .001 ? flow / magnitude : float2(0,-1);
                    float stretch = rain ? clamp(magnitude*(nearby ? .0055 : .0045),.035,nearby ? .205 : .16) : min(nearby ? .105 : .19, magnitude * .012);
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
                    float veil = _RidgeStorm.x*.115*smoothstep(18,135,depth)
                        +_RidgeWind.w*.34*smoothstep(18,115,depth);
                    // Scatter lightning into shadowed trees, the car and the foreground as well.
                    float flashScatter = _RidgeStorm.y * (.105+.17*smoothstep(3,90,depth));
                    float haze = 1-(1-_AirTint.a*(1-transmission))*(1-veil)*(1-flashScatter);
                    float distant = smoothstep(330, 690, depth);
                    // Soft skylight in the tree shadows without lifting the near asphalt.
                    haze+=smoothstep(9,58,depth)*(.025+.049*_RidgeStorm.x)*(1-haze);
                    if (depth <= 90) return half4(_AirTint.rgb,haze);

                    // Match the rendered sky before fogged terrain reaches the far plane.
                    #if !UNITY_REVERSED_Z
                        raw = lerp(UNITY_NEAR_CLIP_VALUE,1,raw);
                    #endif
                    float3 world = ComputeWorldSpacePosition(GetNormalizedScreenSpaceUV(i.pos),raw,UNITY_MATRIX_I_VP);
                    float3 ray = normalize(world - _WorldSpaceCameraPos);
                    float3 sky = SunSky(ray);
                    // At mid-range the sky only contributes through the faint mist term.
                    if(depth>300) sky=EveningClouds(ray,sky,i.pos.xy,_WorldSpaceCameraPos);
                    float opacity;
                    float3 mist = RidgeMistColor(ray,sky,opacity);
                    // Only the portion of the bank in front of opaque scenery contributes.
                    float coverage = opacity*smoothstep(90,540,length(world-_WorldSpaceCameraPos));
                    float weight = (1-haze)*coverage;
                    float3 scatter = _AirTint.rgb*haze + mist*weight;
                    haze += weight;
                    float alpha = distant + (1-distant)*haze;
                    return half4((sky*distant + scatter*(1-distant))/max(alpha,.00001),alpha);
                }
                float soft = saturate((depth - i.eyeDepth) * 2);
                if (i.snowflake > 1.5)
                {
                    float streak = saturate(1-abs(i.corner.x))*saturate(1-i.corner.y*i.corner.y);
                    return half4(float3(.58,.72,.92)+_RidgeStorm.y*.53,i.fade*soft*streak);
                }
                float profile = saturate(1 - dot(i.corner, i.corner));
                return half4(lerp(_AirTint.rgb,float3(.78,.89,1),i.snowflake), lerp(_AirTint.a,.8,i.snowflake) * i.fade * soft * profile * profile);
            }
            ENDHLSL
        }
    }
}
