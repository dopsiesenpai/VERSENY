Shader "Ridge/Nitro Shell"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+4" }
        Pass
        {
            Blend One One
            ColorMask RGB
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Nitro;
            float _Flash;
            struct Varyings { float4 clipPos:SV_POSITION; float3 local:TEXCOORD0; float3 normal:TEXCOORD1; float3 world:TEXCOORD2; };
            Varyings Vert(float3 p:POSITION, float3 n:NORMAL)
            {
                Varyings o;
                o.local = p;
                o.normal = TransformObjectToWorldNormal(n);
                o.world = TransformObjectToWorld(p) + o.normal * (.003 + .016*_Nitro.x) * smoothstep(.13,.36,p.z);
                o.clipPos = TransformWorldToHClip(o.world);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float facing = saturate(dot(normalize(i.normal),GetWorldSpaceNormalizeViewDir(i.world)));
                float edge = pow(1-facing,2.6)*smoothstep(0,.085,facing);
                float3 p = i.local;
                float phase = p.y*5.1 - _Nitro.w*10;
                float wave = sin(phase + 3*p.z + sin(phase*.48 + abs(p.x)*6));
                float filament = pow(saturate(.5+.5*wave),10);
                float mask = smoothstep(.16,.41,p.z) * _Nitro.x;
                float energy = edge*(.38+1.12*filament) + .035*filament;
                half3 tint = lerp(half3(.025,.52,1.55),half3(.83,.065,1.8),_Nitro.y);
                return half4(mask * (energy * tint + _Flash * (edge*2.1 + .13)),0);
            }
            ENDHLSL
        }
    }
}
