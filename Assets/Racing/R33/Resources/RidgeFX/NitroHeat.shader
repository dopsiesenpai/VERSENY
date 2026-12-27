Shader "Ridge/Nitro Heat"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            Cull Back
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            float4 _Nitro;
            struct Varyings { float4 pos:SV_POSITION; float t:TEXCOORD0; float3 normal:TEXCOORD1; float3 world:TEXCOORD2; };
            Varyings Vert(float3 p:POSITION,float4 data:TEXCOORD0,float3 offset:TEXCOORD1)
            {
                Varyings o;
                o.t = data.x;
                o.normal = TransformObjectToWorldDir(offset);
                o.world = TransformObjectToWorld(p+offset*(.63+.55*o.t));
                o.pos = TransformWorldToHClip(o.world);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(i.pos);
                float f = saturate(dot(normalize(i.normal),GetWorldSpaceNormalizeViewDir(i.world)));
                float fade = f*smoothstep(0,.21,i.t)*(1-smoothstep(.31,1,i.t));
                float a = i.t*28 - _Nitro.w*19;
                float2 delta = float2(sin(a+uv.y*310),cos(a*.8+uv.x*290));
                return half4(SampleSceneColor(uv+delta*.002*_Nitro.x),fade*.35*_Nitro.x);
            }
            ENDHLSL
        }
    }
}
