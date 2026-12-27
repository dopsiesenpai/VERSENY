Shader "Ridge/Valley Air"
{
    Properties
    {
        _Absorption ("Absorption per metre", Float) = 0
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
            struct Output
            {
                float4 pos : SV_POSITION;
                float2 corner : TEXCOORD0;
                float fade : TEXCOORD1;
                float eyeDepth : TEXCOORD2;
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
                if (_Absorption > 0)
                {
                    o.pos = float4(o.corner, UNITY_NEAR_CLIP_VALUE, 1);
                    return o;
                }

                // Wrap world-space trajectories outside the visible sphere.
                float3 seed = Seed(id);
                float t = _Time.y;
                float3 wind = float3(.46, -.09, .18) * t;
                wind.xy += .34 * sin(t * float2(.76,1.13) + seed.zx * TWO_PI);
                float3 offset = (frac(seed + (wind - _WorldSpaceCameraPos) / 36 + .5) - .5) * 36;
                float distanceToEye = length(offset);
                o.fade = smoothstep(1, 3, distanceToEye) * (1 - smoothstep(10, 17, distanceToEye));
                float3 center = mul((float3x3)UNITY_MATRIX_V, offset);
                center.xy += o.corner * lerp(.009, .033, seed.y);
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
                    return half4(_AirTint.rgb, depth < _ProjectionParams.z * .999 ? _AirTint.a * (1-transmission) : 0);
                }
                float soft = saturate((depth - i.eyeDepth) * 2);
                float profile = saturate(1 - dot(i.corner, i.corner));
                return half4(_AirTint.rgb, _AirTint.a * i.fade * soft * profile * profile);
            }
            ENDHLSL
        }
    }
}
