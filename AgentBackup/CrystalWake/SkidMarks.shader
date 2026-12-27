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
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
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
                float4 tread : TEXCOORD0;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.tread = input.tread;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float side = abs(input.tread.x * 2 - 1);
                float snow = input.tread.z;
                float ridge = smoothstep(.54, .74, side) * (1 - smoothstep(.74, 1, side));
                float phase = input.tread.y * 7 + side * .55;
                float tread = smoothstep(.28, .4, abs(frac(phase) - .5));
                tread *= 1 - saturate(fwidth(phase) * 2);
                float3 packed = lerp(float3(.21,.29,.39) + tread * .085, float3(.72,.83,.96), ridge);
                float rubber = input.tread.w;
                float powder = snow * (.63 + ridge * .3) * (1 - smoothstep(.76, 1, side));
                float opacity = rubber + powder;
                float3 tint = (_Color.rgb * rubber + packed * powder) / max(opacity, .001);
                return half4(tint, opacity * _Color.a);
            }
            ENDHLSL
        }
    }
}
