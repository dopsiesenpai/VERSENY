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

   float4 _RidgeStorm;
   float3 EveningClouds(float3 d, float3 sky, float2 pixel, float3 eye)
   {
       if (_EveningClouds <= 0 || d.y <= .025) return sky;
       float3 sun = normalize(_RidgeMoonDirection.xyz);
       float glow = pow(saturate(dot(d,sun)), 6);
       float3 baseColor = lerp(float3(.052,.064,.155),float3(.38,.125,.082),glow);
       float3 rim = lerp(float3(.5,.28,.32),float3(1.9,.61,.18),glow);
       baseColor = lerp(baseColor,float3(.021,.033,.068),_RidgeStorm.x);
       rim = lerp(rim,float3(.14,.19,.29)+glow*float3(.36,.075,.095),_RidgeStorm.x);
       float3 lightning = _RidgeStorm.y*float3(.49,.62,.9);
       baseColor += lightning*.65;
       rim += lightning*4.2;
       sky += lightning*1.5;
       sky *= 1-.34*_RidgeStorm.x;
       float3 origin = float3(eye.x*.0007,0,eye.z*.0007);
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
           float density = saturate((shape-.47+.145*_RidgeStorm.x- .75*(h-.5)*(h-.5))*4);
           float opacity = 1-exp(-density*stride*5);
           float lit = saturate(.38 + h*.65 - density*.72);
           light += transmission*opacity*lerp(baseColor,rim,lit);
           transmission *= 1-opacity;
           if (transmission < .025) break;
           p += d*stride;
       }
       return lerp(sky,sky*transmission+light,smoothstep(.025,.135,d.y));
   }
   float3 RidgeMistColor(float3 d, float3 sky, out float opacity)
   {
       opacity = 0;
       // Project the distant ridge onto a vertical cylinder at the terrain fade distance.
       float3 p = _WorldSpaceCameraPos + d * (690 / max(.1,length(d.xz)));
       float height = p.y - 120;
       if (height < -115 || height > 165) return sky;

       float3 wind = float3(1,0,.34) * _Time.y;
       float bank = CloudNoise((p - wind*1.35)*float3(.004,.012,.004)) - .5;
       float drift = CloudNoise((p - wind*3.1)*float3(.016,.065,.016)) - .5;
       float h = height - 42*bank - 12*drift;
       float profile = smoothstep(-88,0,h)*(1-smoothstep(0,138,h));
       opacity = profile * smoothstep(.04,1.15,.69+.72*bank+.32*drift+.1*_RidgeStorm.x);

       float facing = saturate(dot(d,normalize(_RidgeMoonDirection.xyz)));
       float rim = facing*facing*smoothstep(-50,85,h+45*drift);
       float3 tint = unity_FogColor.rgb * lerp(float3(.38,.51,.72),float3(.94,1,1.08),rim);
       return min(sky,lerp(tint,sky,.28));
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
       float twilight = smoothstep(-.045, .10, _RidgeMoonDirection.y);
       sky *= lerp(.48, 1, twilight);
       sky = lerp(unity_FogColor.rgb,sky,smoothstep(-.16,.105,d.y));
       float opacity;
       float3 mist = RidgeMistColor(d,sky,opacity);
       return lerp(sky,mist,opacity);
   }
