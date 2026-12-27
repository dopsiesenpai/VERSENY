Shader "Ridge/Water Spray"
{
    Properties
    {
        _Layer ("Mist or beads", Float) = 1
        _Detail ("Breakup", 2D) = "white" {}
        _WaterTint ("Water", Color) = (.36,.55,.63,1)
        _Roughness ("Roughness", Float) = .16
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+3" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "SurfaceHistory.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_Detail); SAMPLER(sampler_Detail);
            float4 _WaterTint, _RidgeStorm;
            float _Layer, _Roughness;
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float eye : TEXCOORD1;
                half4 tint : COLOR;
            };
            Varyings Vert(float3 position:POSITION, float2 uv:TEXCOORD0, half4 color:COLOR)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(position);
                o.pos = TransformWorldToHClip(world);
                o.eye = -TransformWorldToView(world).z;
                o.uv = uv;
                Light light = GetMainLight();
                float3 v = GetWorldSpaceNormalizeViewDir(world);
                float through = pow(saturate(dot(-v,light.direction)),5);
                float3 sky = GlossyEnvironmentReflection(reflect(-v,float3(0,1,0)),_Roughness,1,true);
                float3 ambient = max(SampleSH(float3(0,1,0)),unity_FogColor.rgb);
                float3 scatter = lerp(_WaterTint.rgb,ambient,.65) + light.color*(.055+.24*through);
                float3 lit = scatter + sky*(_Layer>1.5 ? .72 : .16) + ambient*(_Layer>1.5 ? 1.35 : .5);
                o.tint = half4((lit+RidgeBeam(world)*.18)*color.rgb,color.a*_RidgeClimate.z*smoothstep(.35,1.7,o.eye));
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float raw = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos));
                float gap = LinearEyeDepth(raw,_ZBufferParams)-i.eye;
                float2 p = i.uv*2-1;
                bool bead = _Layer>1.5;
                if (!bead) p.y *= 1.45;
                float edge = saturate(1-dot(p,p));
                float opacity = i.tint.a*saturate(gap*(bead ? 60 : 6));
                if (!bead)
                {
                    float grain = SAMPLE_TEXTURE2D(_Detail,sampler_Detail,i.uv*.19).a;
                    return half4(i.tint.rgb,opacity*edge*edge*(.32+grain));
                }
                float3 n = mul((float3x3)UNITY_MATRIX_I_V, float3(p,sqrt(edge)));
                Light sun = GetMainLight();
                float3 halfway = SafeNormalize(sun.direction+UNITY_MATRIX_V[2].xyz);
                float spec = pow(saturate(dot(n,halfway)),lerp(96,18,_Roughness));
                return half4(i.tint.rgb+sun.color*spec,opacity*edge);
            }
            ENDHLSL
        }
    }
}
