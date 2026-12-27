Shader "Ridge/Wet Road"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-499" }
        Pass
        {
            Offset -1,-1
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            TEXTURE2D(_Mirror); SAMPLER(sampler_Mirror);
            TEXTURE2D(_DepthMap); SAMPLER(sampler_DepthMap);
            TEXTURE2D(_Wake); SAMPLER(sampler_Wake);
            float4x4 _MirrorVP;
            float _Rain, _Span;
            struct Varyings { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; };
            Varyings Vert(float3 p:POSITION,float3 n:NORMAL)
            {
                Varyings o;
                o.world=TransformObjectToWorld(p);
                o.normal=TransformObjectToWorldNormal(n);
                o.pos=TransformWorldToHClip(o.world);
                return o;
            }
            float hash(float2 p)
            {
                float3 q=frac(p.xyx*float3(.1031,.103,.0973));
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            // A short crown at impact followed by a pair of travelling capillary waves.
            float3 rings(float2 p,float time)
            {
                float2 id=floor(p);
                float age=frac(time+hash(id));
                float2 v=frac(p)-.5+.23*(float2(hash(id+4),hash(id-9))-.5);
                float r=length(v);
                float front=r-.34*age;
                float wave=sin(front*100)*exp(-175*front*front)*(1-age);
                float crown=saturate(1-abs(front)*24)*saturate(1-age*5);
                return float3(v*wave/max(r,.001),crown);
            }
            float channel(float2 uv) { return SAMPLE_TEXTURE2D(_Wake,sampler_Wake,uv).r; }
            half4 Frag(Varyings i):SV_Target
            {
                float3 eye=_WorldSpaceCameraPos-i.world;
                float dist=length(eye);
                float visibility=(1-smoothstep(86,165,dist))*(1-smoothstep(116,120,i.world.y));
                clip(visibility-.001);
                float2 p=i.world.xz;
                float depth=SAMPLE_TEXTURE2D(_DepthMap,sampler_DepthMap,p/48).r;
                float2 uv=p/_Span;
                float nearFade=1-smoothstep(16,36,dist);
                float cut=channel(uv)*nearFade;
                float2 dx=float2(.145,0)/_Span;
                float2 slope=float2(channel(uv+dx)-channel(uv-dx),channel(uv+dx.yx)-channel(uv-dx.yx))*nearFade;
                float edge=length(slope);
                float t=_Time.y;
                float3 drops=(rings(p*1.36,t*1.62)+rings(p.yx*2.1+11,t*2.1))*nearFade;
                float grain=hash(floor(p*132))-.5;
                float2 wind=sin(p.xy*19+p.yx*8+t*3)+.6*sin(p.yx*31-t*5);
                float pool=smoothstep(.04,.8,depth)*(1-.94*cut);
                float bed=depth*.025;
                float2 grad=float2(ddx(bed),ddy(bed));
                float2 distortion=.0014*wind+.0045*grain*(1-pool)*nearFade
                    +.018*slope+pool*.013*drops.xy;
                float4 q=mul(_MirrorVP,float4(i.world,1));
                float2 refUV=q.xy/max(.01,q.w)*.5+.5+distortion;
                float roughness=lerp(3.7,.65,pool)+cut*1.6;
                float3 reflected=SAMPLE_TEXTURE2D_LOD(_Mirror,sampler_Mirror,saturate(refUV),roughness).rgb;
                float3 view=normalize(eye);
                float fresnel=pow(1-saturate(dot(view,normalize(i.normal))),4);
                float3 asphalt=SampleSceneColor(GetNormalizedScreenSpaceUV(i.pos));
                float3 base=asphalt*float3(.32,.39,.48)*(1-depth*.42-cut*.48+grain*.24*nearFade);
                base*=1-saturate(length(grad)*60)*.55;
                float spec=(.1+.24*fresnel+pool*(.39+.21*fresnel))*(1-.88*cut);
                float3 wet=lerp(base,reflected,spec);
                wet+=float3(.51,.72,1)*(depth*(drops.z*.56+abs(drops.x)*.035)
                    +edge*(.032+.12*depth));
                return half4(wet,visibility*_Rain);
            }
            ENDHLSL
        }
    }
}
