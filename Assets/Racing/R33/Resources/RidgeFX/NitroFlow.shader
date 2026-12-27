Shader "Ridge/Nitro Flow"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+7" }
        Pass
        {
            Blend One One
            ColorMask RGB
            Cull Back
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Nitro;
            struct Varyings { float4 pos:SV_POSITION; float3 data:TEXCOORD0; float3 radial:TEXCOORD1; float3 world:TEXCOORD2; };
            Varyings Vert(float3 p:POSITION, float4 data:TEXCOORD0, float3 offset:TEXCOORD1)
            {
                Varyings o;
                float t = data.x;
                float phase = 30*t - _Nitro.w*9 + data.z;
                if(data.y < .5)
                {
                    float sway = .027+.094*smoothstep(.57,1,t);
                    p.xy += sway*float2(.45*cos(phase*.72),sin(phase));
                    p.z += max(0,-2.25-p.z)*(.64-.64*_Nitro.x);
                    offset *= (.52+.48*_Nitro.x)*(1-.79*t*t);
                }
                else
                {
                    p.z = -2.13 + (p.z+2.13)*(.19+.81*_Nitro.z);
                    p.y += .009*t*sin(phase*.73);
                    offset *= (.59+.41*_Nitro.x)*(1-.98*t*t);
                }
                o.world = TransformObjectToWorld(p+offset);
                o.pos = TransformWorldToHClip(o.world);
                o.radial = TransformObjectToWorldDir(offset);
                o.data = float3(t,data.y,phase);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float t = i.data.x;
                float f = saturate(dot(normalize(i.radial),GetWorldSpaceNormalizeViewDir(i.world)));
                float stripe = i.data.y < .5 ? pow(.5+.5*cos(i.data.z*1.7),5) : .2*t;
                half3 blue = lerp(half3(.015,.61,1.95),half3(.42,.13,2),stripe);
                half3 violet = lerp(half3(.5,.055,1.95),half3(2,.11,.93),stripe);
                half3 color = lerp(blue,violet,_Nitro.y);
                float light;
                if(i.data.y < .5)
                {
                    light = smoothstep(0,.13,t)*(1-smoothstep(.65,1,t))*(.62+.94*stripe);
                    color += half3(.6,.86,1)*pow(f,5)*(.56+.8*_Nitro.y);
                }
                else
                {
                    light = pow(saturate(1-t),1.45)*(1.72+.17*sin(i.data.z*.62));
                    if(i.data.y>1.5) color = half3(2.2,2.7,3.6);
                }
                return half4(color*light*_Nitro.z*(.065+.935*f),0);
            }
            ENDHLSL
        }
    }
}
