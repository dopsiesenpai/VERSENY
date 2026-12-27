Shader "Ridge/Snow Cover"
{
    Properties
    {
        _SnowAmount ("Snow cover", Range(0,1)) = 1
        _SnowMode ("Surface type", Float) = 0
        _RoadSnowHeights ("Road snow heights", Vector) = (152,198,0,0)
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_TreeMask);
            SAMPLER(sampler_TreeMask);
            CBUFFER_START(UnityPerMaterial)
                float _SnowAmount;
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
                o.clip = TransformWorldToHClip(o.world);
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

            half4 Frag(Output i) : SV_Target
            {
                float3 normal = normalize(i.normal);
                float coverage;
                bool car = _SnowMode > .5 && _SnowMode < 1.5;
                float grain = Noise(car ? i.localFog.xyz * 24 : i.world * .16);
                if (_SnowMode > 3.5)
                {
                    float depth = smoothstep(_RoadSnowHeights.x, _RoadSnowHeights.y, i.world.y);
                    clip(depth - .001);
                    float crystals = Noise(i.world * 5.2);
                    float patches = grain * .72 + crystals * .28;
                    // Break up the thaw line, keeping both endpoints exact.
                    coverage = smoothstep(0, 1, depth + (patches - .5) * 3.2 * depth * (1-depth));
                    grain = .22 + patches * .78;
                }
                else if (car)
                {
                    float exposure = smoothstep(.44,.91,normal.y);
                    coverage = exposure * smoothstep(.08,.27,_SnowAmount * (1.1 + grain*.5) - (1-exposure)*.4);
                }
                else
                {
                    float height = i.world.y + (grain-.5)*19;
                    float snowline = smoothstep(124,175,height);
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
                clip(coverage - .007);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                float direct = saturate(dot(normal,sun.direction))*sun.shadowAttenuation;
                float powder = Noise(car ? i.localFog.xyz * 82 : i.world * 1.9);
                float3 base = lerp(float3(.55,.65,.79),float3(.94,.97,1),grain*.68+powder*.32);
                float3 color = base * (.46 + sun.color * direct * .36);
                return half4(MixFog(color,i.localFog.w),coverage);
            }
            ENDHLSL
        }
    }
}
