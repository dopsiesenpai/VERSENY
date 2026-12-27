Shader "Ridge/Snow Spray"
{
    Properties
    {
        _SnowDetail ("Snow detail", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_SnowDetail);
            SAMPLER(sampler_SnowDetail);

            struct Output
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Output Vert(float3 position : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Output o;
                float3 world = TransformObjectToWorld(position);
                o.clip = TransformWorldToHClip(world);
                o.uv = uv;
                Light sun = GetMainLight();
                float3 view = GetWorldSpaceNormalizeViewDir(world);
                float forward = pow(saturate(dot(-view, sun.direction)), 5);
                float3 light = .55 + sun.color * (.24 + .46 * forward);
                o.color = half4(MixFog(color.rgb * light, ComputeFogFactor(o.clip.z)), color.a);
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                float2 p = i.uv * 2 - 1;
                float4 detail = SAMPLE_TEXTURE2D(_SnowDetail, sampler_SnowDetail, i.uv * .27);
                float density = saturate(1 - dot(p,p) + (detail.b - .67) * .65);
                float alpha = density * density * (.55 + detail.a);
                return half4(i.color.rgb, saturate(i.color.a * alpha));
            }
            ENDHLSL
        }
    }
}
