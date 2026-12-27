Shader "Racing/Skid Marks"
{
    Properties
    {
        _Color ("Rubber color", Color) = (0.012, 0.012, 0.015, 0.85)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 tread : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD1;
                float fog : TEXCOORD2;
                float4 tread : TEXCOORD0;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.world = TransformObjectToWorld(input.positionOS.xyz);
                output.fog = ComputeFogFactor(output.positionCS.z);
                output.tread = input.tread;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                if (input.tread.w > .5) return _Color;
                float across = abs(input.tread.x);
                float distanceToEye = distance(_WorldSpaceCameraPos, input.world);
                float fade = 1 - smoothstep(24, 65, distanceToEye);
                float edge = 1 - smoothstep(.20, .278, across);
                float alpha = edge * fade * input.tread.z * _Color.a;
                clip(alpha - .003);

                float3 n = SafeNormalize(cross(ddy(input.world), ddx(input.world)));
                if (n.y < 0) n = -n;
                float bed = 1 - smoothstep(.124,.155,across);
                float lip = smoothstep(.148,.183,across) * (1 - smoothstep(.19,.248,across));
                float phase = input.tread.y * 6.4 + across * 3.6 + step(.077,across) * .32;
                float blocks = smoothstep(.285,.415,abs(frac(phase)-.5))
                             * (1 - saturate(fwidth(phase) * 1.6));
                float channel = 1 - smoothstep(.004,.013,abs(across-.073));
                float occlusion = 1 - .34 * (1 - smoothstep(0,.045,abs(across-.126)));
                occlusion *= 1 - bed * (.14 * blocks + .17 * channel);

                Light sun = GetMainLight(TransformWorldToShadowCoord(input.world));
                float3 view = GetWorldSpaceNormalizeViewDir(input.world);
                float3 ambient = lerp(float3(.24,.33,.45),float3(.44,.53,.65),saturate(n.y));
                float3 light = ambient + sun.color * sun.shadowAttenuation * .31 * saturate(dot(n,sun.direction));
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.world;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light lamp = GetAdditionalLight(lightIndex, input.world);
                        light += min(.32, lamp.color * lamp.distanceAttenuation * .22)
                               * saturate(dot(n,lamp.direction));
                    LIGHT_LOOP_END
                #endif
                float3 albedo = lerp(float3(.79,.87,.96),float3(.41,.51,.64),bed);
                float rim = pow(1 - saturate(dot(n,view)), 3) * lip;
                float3 color = albedo * light * occlusion + ambient * (.11 * rim + .08 * lip);
                return half4(MixFog(color,input.fog),alpha);
            }
            ENDHLSL
        }
    }
}
