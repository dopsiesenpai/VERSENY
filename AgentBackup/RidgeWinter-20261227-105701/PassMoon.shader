Shader "Ridge/Pine moon"
{
 Properties
 {
   _EveningClouds ("Evening clouds", Float) = 0
   _RidgeMoonDirection ("Sun direction", Vector) = (-1, .105, .04, 0)
 }
 SubShader
 {
  Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
  Cull Off ZWrite Off
  Pass
  {
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float _EveningClouds;
   float4 _RidgeMoonDirection;
   struct Sky { float4 pos : SV_POSITION; float3 ray : TEXCOORD0; };
   Sky Vert(float4 vertex : POSITION)
   {
       Sky o;
       o.pos = TransformObjectToHClip(vertex.xyz);
       o.ray = vertex.xyz;
       return o;
   }
   float Hash(float3 p)
   {
       p = frac(p * float3(.1031,.1030,.0973));
       p += dot(p,p.yzx+33.33);
       return frac((p.x+p.y)*p.z);
   }
   float Stars(float3 ray, float scale)
   {
       float3 cell = floor(ray*scale);
       float seed = Hash(cell);
       float3 delta = frac(ray*scale)-.2-.6*float3(Hash(cell+17),Hash(cell+81),Hash(cell+39));
       float size = max(.042,scale*.00092);
       return step(.952,seed)*exp(-dot(delta,delta)/(size*size))*lerp(.32,1.6,Hash(cell+12));
   }
   // Trilinear value noise over a 3D lattice.
   float CloudNoise(float3 p)
   {
       float3 f = frac(p);
       f = f*f*(3-2*f);
       float n = dot(floor(p), float3(1,157,113));
       uint4 cell = asuint(n + float4(0,1,157,158));
       uint4 next = asuint(n + float4(113,114,270,271));
       cell = (cell ^ (cell >> 16)) * 0x7feb352du;
       next = (next ^ (next >> 16)) * 0x7feb352du;
       cell = (cell ^ (cell >> 15)) * 0x846ca68bu;
       next = (next ^ (next >> 15)) * 0x846ca68bu;
       float4 h = lerp(float4(cell), float4(next), f.z) * (1.0/4294967296.0);
       float2 row = lerp(h.xz,h.yw,f.x);
       return lerp(row.x,row.y,f.y);
   }

   float3 EveningClouds(float3 d, float3 sky, float2 pixel)
   {
       if (_EveningClouds <= 0 || d.y <= .025) return sky;
       float3 sun = normalize(_RidgeMoonDirection.xyz);
       float glow = pow(saturate(dot(d,sun)), 6);
       float3 baseColor = lerp(float3(.052,.064,.155),float3(.38,.125,.082),glow);
       float3 rim = lerp(float3(.5,.28,.32),float3(1.9,.61,.18),glow);
       float3 origin = float3(_WorldSpaceCameraPos.x*.0007,0,_WorldSpaceCameraPos.z*.0007);
       origin.xz += _Time.y * float2(.008,.003);
       float slope = max(.12,d.y);
       const int steps = 12;
       float stride = .32 / (slope * steps);
       float jitter = InterleavedGradientNoise(pixel, 0);
       float3 p = origin + d * (1/slope + jitter*stride);
       float transmission = 1;
       float3 light = 0;
       [loop] for (int j=0; j<steps; ++j)
       {
           float h = (j+jitter)/steps;
           float3 q = p * float3(1.35,3.8,1.35);
           float shape = .7*CloudNoise(q) + .3*CloudNoise(q*2.73+11);
           float density = saturate((shape-.47- .75*(h-.5)*(h-.5))*4);
           float opacity = 1-exp(-density*stride*5);
           float lit = saturate(.38 + h*.65 - density*.72);
           light += transmission*opacity*lerp(baseColor,rim,lit);
           transmission *= 1-opacity;
           if (transmission < .025) break;
           p += d*stride;
       }
       return lerp(sky,sky*transmission+light,smoothstep(.025,.135,d.y));
   }
   float3 SunSky(float3 d)
   {
       float height = saturate(d.y);
       float angle = length(d - normalize(_RidgeMoonDirection.xyz));
       float discEdge = max(.0007, fwidth(angle));
       float3 dusk = lerp(float3(.15,.26,.56), float3(.008,.025,.115), smoothstep(.06,.68,height));
       float3 sky = lerp(float3(.92,.34,.16), dusk, smoothstep(0,.19,height));
       sky += float3(1,.32,.035) * (1.15*exp(-angle*10) + 1.6*exp(-angle*31));
       float stars = Stars(d,94) + .7*Stars(d,161);
       sky += float3(.74,.86,1)*stars*smoothstep(.08,.26,height)*smoothstep(.08,.26,angle);
       sky += float3(3,.64,.025)*(1-smoothstep(.037-discEdge,.037+discEdge,angle));
       return lerp(unity_FogColor.rgb,sky,smoothstep(-.02,.035,d.y));
   }
   half4 Frag(Sky i):SV_Target
   {
       float3 d=normalize(i.ray);
       return half4(EveningClouds(d, SunSky(d), i.pos.xy),1);
   }
   ENDHLSL
  }
 }
}


