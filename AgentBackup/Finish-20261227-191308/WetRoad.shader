Shader "Ridge/Wet Road"
{
    Properties
    {
        _WaterTint ("Water", Color) = (.36,.55,.63,1)
        _EmissionGain ("Reflected light gain", Range(0,3)) = 1.25
        _Roughness ("Roughness", Float) = .16
    }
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
            #include "SurfaceHistory.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            TEXTURE2D(_Mirror); SAMPLER(sampler_Mirror);
            TEXTURE2D(_DepthMap); SAMPLER(sampler_DepthMap);
            float4x4 _MirrorVP;
            float _Falling, _Rain, _Roughness, _EmissionGain;
            float4 _Mirror_TexelSize;
            float4 _WaterTint;
            float4 _Impacts[12]; // world XZ, birth time, normalized impulse
            float3 disturbance(float2 p,float time,float footprint)
            {
                float3 result=0;
                [loop] for(int j=0;j<12;j++)
                {
                    float4 hit=_Impacts[j];
                    float age=time-hit.z;
                    float life=.36+.46*hit.w;
                    float2 v=p-hit.xy;
                    if(hit.w<=0 || age<0 || age>=life || dot(v,v)>1.6) continue;
                    float r=length(v);
                    float front=r-(.48+hit.w*1.05)*age;
                    float width=.024+.065*hit.w+.048*age;
                    float phase=front/width;
                    float envelope=exp(-phase*phase*.58)*sqrt(hit.w)*(1-age/life);
                    float wave=sin(phase*3.2)*envelope*(1-smoothstep(.35,1.4,footprint/width));
                    result.xy+=v*wave/max(.001,r);
                    result.z+=abs(wave);
                }
                return result;
            }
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
            half4 Frag(Varyings i):SV_Target
            {
                float3 eye=_WorldSpaceCameraPos-i.world;
                float dist=length(eye);
                float visibility=(1-smoothstep(86,165,dist))*(1-smoothstep(116,120,i.world.y));
                clip(visibility-.001);
                float2 p=i.world.xz;
                float depth=SAMPLE_TEXTURE2D(_DepthMap,sampler_DepthMap,p/48).r;
                float4 trail=RidgeContact(p);
                depth*=trail.b*(1-trail.r);
                visibility*=trail.a*(1-trail.r*.6);
                float nearFade=1-smoothstep(16,36,dist);
                float t=_Time.y;
                float footprint=max(length(ddx(p)),length(ddy(p)));
                float detail=nearFade*(1-smoothstep(.01,.07,footprint));
                float3 drops=0;
                if (depth>.025 && dist<36)
                {
                    drops=rings(p*1.36,t*1.62)*detail*.34*_Falling;
                    drops+=disturbance(p,t,footprint)*nearFade;
                }
                float grain=hash(floor(p*132))-.5;
                float2 wind=sin(p.xy*19+p.yx*8+t*3)+.6*sin(p.yx*31-t*5);
                float pool=smoothstep(.04,.8,depth)*smoothstep(0,.85,_Rain);
                float bed=depth*.025;
                float2 grad=float2(ddx(depth),ddy(depth))/max(.001,footprint);
                float shore=smoothstep(.03,.24,depth)*(1-smoothstep(.24,.49,depth));
                float foam=shore*saturate(length(grad)*.24)*detail*_Rain
                    *smoothstep(.52,.92,hash(floor(p*54))+.14*wind.x);
                float2 distortion=.0014*wind+.0045*grain*(1-pool)*nearFade
                    +pool*.013*drops.xy;
                float4 q=mul(_MirrorVP,float4(i.world,1));
                float2 refUV=q.xy/max(.01,q.w)*.5+.5+distortion;
                float roughness=lerp(3.7,4*_Roughness,pool)+.62*drops.z;
                float3 reflected=SAMPLE_TEXTURE2D_LOD(_Mirror,sampler_Mirror,saturate(refUV),roughness).rgb;
                float3 view=normalize(eye);
                float3 normal=normalize(i.normal+float3(distortion.x,0,distortion.y)*pool*3);
                float cosine=saturate(dot(view,normal));
                float fresnel=pow(1-cosine,4);
                float path=bed*pool/max(.21,cosine);
                float2 screen=GetNormalizedScreenSpaceUV(i.pos);
                float3 asphalt=SampleSceneColor(saturate(screen+distortion*path*1.8));
                float3 transmission=exp(-path*float3(10,5,3));
                float3 base=asphalt*float3(.46,.51,.59)*(1+grain*.18*detail);
                float3 scatter=_WaterTint.rgb*(.09+unity_FogColor.rgb*.36);
                base=base*transmission+scatter*(1-transmission);
                float spec=.08+.20*fresnel+pool*(.33+.24*fresnel);
                // Cool the shadow reflections while retaining the hue of emissive lights.
                float peak=max(reflected.r,max(reflected.g,reflected.b));
                float3 grade=lerp(float3(.81,.94,1.11),1,smoothstep(.16,.85,peak));
                float2 border=min(refUV,1-refUV);
                float mirrorWeight=pool*smoothstep(0,.035,min(border.x,border.y))*step(.01,q.w);
                spec+=mirrorWeight*(.09+.08*fresnel);
                float3 wet=lerp(base,reflected*grade,saturate(spec));

                // The mirror skips post-processing. Spread its brightest highlights across
                // the water and feed their HDR cores into the race camera's bloom.
                if (mirrorWeight>.01 && dist<78)
                {
                    float2 tap=float2(0,_Mirror_TexelSize.y*3.5);
                    float3 glow=0;
                    [unroll] for(int j=-2;j<=2;j++)
                    {
                        float3 sampleColor=SAMPLE_TEXTURE2D_LOD(_Mirror,sampler_Mirror,saturate(refUV+j*tap),1.1).rgb;
                        float brightness=max(sampleColor.r,max(sampleColor.g,sampleColor.b));
                        glow+=sampleColor*smoothstep(.48,1.55,brightness)*(3-abs(j))/9;
                    }
                    wet+=glow*mirrorWeight*_EmissionGain*(1-smoothstep(52,78,dist));
                }
                float3 skyTint=lerp(unity_FogColor.rgb,reflected,.4);
                wet+=unity_FogColor.rgb*(.028+.052*RidgeBeam(i.world))*(1-.65*pool);
                wet=lerp(wet,skyTint,saturate(.24*foam+.09*drops.z*pool));
                return half4(wet,visibility*_Rain);
            }
            ENDHLSL
        }
    }
}
