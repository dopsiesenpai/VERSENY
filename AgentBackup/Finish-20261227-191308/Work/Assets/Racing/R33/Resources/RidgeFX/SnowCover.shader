Shader "Ridge/Snow Cover"
{
    Properties
    {
        _Wetness ("Rain clearcoat", Range(0,1)) = 0
        _SnowAmount ("Snow cover", Range(0,1)) = 1
        _SnowMode ("Surface type", Float) = 0
        _RoadSnowHeights ("Road snow heights", Vector) = (152,198,0,0)
        _SnowDetail ("Snow slopes RG, roughness B, grains A", 2D) = "gray" {}
        _TreeMask ("Tree silhouette", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent-499" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off
            Offset -1, -1
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "SurfaceHistory.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_SnowDetail);
            SAMPLER(sampler_SnowDetail);
            TEXTURE2D(_TreeMask);
            SAMPLER(sampler_TreeMask);
            CBUFFER_START(UnityPerMaterial)
                float _SnowAmount;
                float _Wetness;
                float _SnowMode;
                float4 _RoadSnowHeights;
            CBUFFER_END

            struct Input
            {
                float3 position : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Output
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float4 localFog : TEXCOORD2;
                float2 uv : TEXCOORD3;
            };

            Output Vert(Input input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Output o;
                o.world = TransformObjectToWorld(input.position);
                o.normal = TransformObjectToWorldNormal(input.normal);
                float3 surface = o.world;
                if (_SnowMode > 3.5)
                    {
                    float4 contact=RidgeContact(surface.xz);
                    float depth=smoothstep(_RoadSnowHeights.x,_RoadSnowHeights.y,surface.y);
                    if(_SnowMode>4.5) surface.y-=.14*contact.g;
                    surface.y+=_RoadSnowHeights.z*saturate(depth*_RidgeClimate.x)*contact.a*(1-.4*contact.g);
                }
                o.clip = TransformWorldToHClip(surface);
                o.localFog = float4(input.position,ComputeFogFactor(o.clip.z));
                o.uv = input.uv;
                return o;
            }

            float Hash(float3 p)
            {
                p = frac(p*.1031);
                p += dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }

            float Noise(float3 p)
            {
                float3 cell = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                float4 a = float4(Hash(cell),Hash(cell+float3(1,0,0)),
                                  Hash(cell+float3(0,1,0)),Hash(cell+float3(1,1,0)));
                cell.z++;
                float4 b = float4(Hash(cell),Hash(cell+float3(1,0,0)),
                                  Hash(cell+float3(0,1,0)),Hash(cell+float3(1,1,0)));
                float4 h = lerp(a,b,f.z);
                return lerp(lerp(h.x,h.y,f.x),lerp(h.z,h.w,f.x),f.y);
            }

            float3 RoadLighting(float3 world, float3 normal, float3 albedo, Light sun, float depth)
            {
                // Two world-space scales keep wind ripples and fine grains stable in motion.
                float2 uv = world.xz * .31;
                float4 drift = SAMPLE_TEXTURE2D(_SnowDetail, sampler_SnowDetail, uv);
                float4 ice = SAMPLE_TEXTURE2D(_SnowDetail, sampler_SnowDetail, uv.yx * 4.37);
                float2 slopes = (drift.rg - .5) * 1.55 + (ice.gr - .5) * .82;
                float3 n = normalize(normal + float3(slopes.x, 0, slopes.y));
                float3 view = GetWorldSpaceNormalizeViewDir(world);
                float3 h = SafeNormalize(sun.direction + view);
                float roughness = clamp(drift.b * .72 + ice.b * .28, .32, .93);
                float gloss = 1 - roughness;
                float spec = pow(saturate(dot(n,h)), 12 + 180 * gloss) * gloss;
                float sparkle = smoothstep(.72,.91,ice.a) * pow(saturate(dot(n,h)), 48);
                float facing = dot(n,sun.direction);
                float diffuse = saturate(facing);
                // Approximate shallow scattering with wrapped light and a forward lobe.
                float wrap = saturate((facing + .48) / 1.48);
                float transmission = pow(saturate(dot(-view, sun.direction)), 4);
                float3 scatter = float3(.47,.79,1) * depth *
                    ((wrap - diffuse) * .36 + transmission * wrap * .22);
                float3 incident = sun.color * sun.shadowAttenuation;
                albedo *= .89 + drift.a * .16 + ice.a * .06;
                return albedo * (.46 + incident * diffuse * .36)
                     + incident * (scatter + spec * .38 + sparkle * .6);
            }

            half4 Frag(Output i) : SV_Target
            {
                float3 normal = normalize(i.normal);
                float coverage, packed=0, icePatch=0, slush=0;
                bool car = _SnowMode > .5 && _SnowMode < 1.5;
                // Reject bare lowland roads before noise, material and history sampling.
                if (_SnowMode>3.5) clip(i.world.y-_RoadSnowHeights.x);
                if (_SnowMode<.5 && _RidgeClimate.z<=0) clip(i.world.y-114);
                float grain = Noise(car ? i.localFog.xyz * 24 : i.world * .16);
                if (_SnowMode > 3.5)
                {
                    float depth = smoothstep(_RoadSnowHeights.x, _RoadSnowHeights.y, i.world.y);
                    float4 trail=RidgeContact(i.world.xz);
                    packed=trail.g;
                    // Cut through the raised bank where the wheels have displaced it.
                    if(_SnowMode>4.5) clip(.24-packed);
                    [branch] if(packed>.001)
                    {
                    float2 slope=float2(RidgeContact(i.world.xz+float2(.18,0)).g-RidgeContact(i.world.xz-float2(.18,0)).g,
                                        RidgeContact(i.world.xz+float2(0,.18)).g-RidgeContact(i.world.xz-float2(0,.18)).g);
                    normal=normalize(normal+float3(slope.x,0,slope.y)*.13);
                    }
                    depth=saturate(depth*_RidgeClimate.x)*trail.a*(1-.4*packed);
                    float band=4*depth*(1-depth);
                    slush=band*saturate(_RidgeClimate.y+.18);
                    icePatch=saturate(packed*.36+band*(1-_RidgeClimate.y)*.55)*saturate(depth*4);
                    clip(depth - .001);
                    float crystals = Noise(i.world * 5.2);
                    float patches = grain * .72 + crystals * .28;
                    // Break up the thaw line, keeping both endpoints exact.
                    coverage = smoothstep(0, 1, depth + (patches - .5) * 3.2 * depth * (1-depth));
                    grain = .22 + patches * .78;
                }
                else if (car)
                {
                    float arch=(1-smoothstep(.34,.75,i.localFog.y))*smoothstep(.54,.87,abs(i.localFog.x));
                    float exposure = max(smoothstep(.44,.91,normal.y),arch*.66);
                    coverage = exposure * smoothstep(.08,.27,_SnowAmount * (1.1 + grain*.5) - (1-exposure)*.4);
                    // Preserve painted flanks and the silhouette against white roads.
                    coverage *= lerp(.46,.84,grain)*lerp(.67,1,smoothstep(.58,.96,normal.y));
                    coverage *= 1-smoothstep(.08,.94,_Wetness) * (.58+.42*grain);
                }
                else
                {
                    float height = i.world.y + (grain-.5)*19;
                    float snowline = saturate(smoothstep(124,175,height)*_RidgeClimate.x);
                    if (_SnowMode > 2.5)
                    {
                        float4 needles = SAMPLE_TEXTURE2D(_TreeMask,sampler_TreeMask,i.uv);
                        clip(needles.a - .5);
                        coverage = snowline * smoothstep(.13,.65,i.uv.y) * (.5 + .4*grain);
                        normal = normalize(float3(normal.x,.7,normal.z));
                    }
                    else
                    {
                        float slope = _SnowMode > 1.5 ? smoothstep(-.06,.47,normal.y)
                                                     : smoothstep(.29,.73,normal.y);
                        coverage = snowline * slope * lerp(.58,1,smoothstep(.19,.72,grain));
                    }
                }
                float film=car ? _Wetness*(1-coverage) : (_SnowMode<.5 ?
                    _RidgeClimate.z*(1-smoothstep(114,122,i.world.y))*(.27+.43*saturate(normal.y))*RidgeContact(i.world.xz).a : 0);
                clip(coverage + film - .007);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                float direct = saturate(dot(normal,sun.direction))*sun.shadowAttenuation;
                float powder = Noise(car ? i.localFog.xyz * 82 : i.world * 1.9);
                float3 base = lerp(float3(.55,.65,.79),float3(.94,.97,1),grain*.68+powder*.32);
                float3 color = base * (.46 + sun.color * direct * .36);
                if (_SnowMode<.5 && coverage>.01)
                    color *= 1-.32*RidgeContact(i.world.xz).g;
                if (_SnowMode > 3.5)
                    {
                    color = RoadLighting(i.world,normal,base,sun,coverage);
                    float3 eye=GetWorldSpaceNormalizeViewDir(i.world);
                    float rim=pow(1-saturate(dot(normal,eye)),3);
                    float3 shade=lerp(float3(.65,.76,.91),float3(.9,.94,.99),grain);
                    color*=shade*(1-.29*packed-.32*slush);
                    float tracks=1-smoothstep(.14,.48,abs(abs(abs(i.uv.x*10)-2.3)-.81));
                    if(_SnowMode<4.5) color*=1-tracks*(.045+.07*grain+.09*slush);
                    color=lerp(color,color*float3(.88,.81,.73),packed*slush);
                    float3 delta=i.world-_RidgeLampOrigin.xyz;
                    float along=dot(delta,_RidgeLampAxis.xyz);
                    float across=length(delta-along*_RidgeLampAxis.xyz);
                    float contact=(1-smoothstep(.45,1.65,across))*(1-smoothstep(1.65,3.1,abs(along+1.6)));
                    color*=1-.5*contact;
                    float3 sheen=float3(.31,.45,.59)*(.52+rim)+sun.color*.4*pow(saturate(dot(normal,SafeNormalize(sun.direction+eye))),96);
                    color=lerp(color,sheen,icePatch*.78);
                    color+=RidgeBeam(i.world)*float3(.094,.084,.068);
                }
                if (film > 0)
                {
                    // Thin water clearcoat over the existing garage finish, below any remaining snow.
                    float3 eye = GetWorldSpaceNormalizeViewDir(i.world);
                    float fresnel = pow(1-saturate(dot(normal,eye)), 4);
                    float gloss=car?lerp(.62,.97,_Wetness):.79;
                    if(car)
                    {
                        float3 beadPos=i.localFog.xyz*98;
                        beadPos.y+=_Time.y*1.7;
                        float beads=smoothstep(.73,.93,Noise(beadPos));
                        normal=normalize(normal+beads*float3(.17,.28,-.12));
                        fresnel=saturate(fresnel+beads*.66);
                    }
                    float3 env = GlossyEnvironmentReflection(reflect(-eye,normal),1-gloss,1,true);
                    float highlight = pow(saturate(dot(normal,SafeNormalize(sun.direction+eye))),lerp(42,280,_Wetness));
                    float3 coat = env + sun.color*sun.shadowAttenuation*highlight*2;
                    float opacity=film*(car?(.095+.58*fresnel):(.25+.42*fresnel));
                    if(!car) coat*=.46;
                    color = (color*coverage+coat*opacity)/max(.0001,coverage+opacity);
                    coverage += opacity;
                }
                return half4(MixFog(color,i.localFog.w),coverage);
            }
            ENDHLSL
        }
    }
}
