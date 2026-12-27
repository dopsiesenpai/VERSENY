Shader "Ridge/Pine moon"
{
 Properties
 {
   _MainTex ("Night panorama", 2D) = "black" {}
   _MapTime ("Time of day", Float) = 0
   _RidgeMoonDirection ("Moon direction", Vector) = (-0.9377, 0.2756, 0.2165, 0)
 }
 SubShader
 {
  Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
  Cull Off ZWrite Off
  Pass
  {
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_MainTex);
   SAMPLER(sampler_MainTex);
   float4 _RidgeMoonDirection;
   float _MapTime;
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
   float Noise(float2 p)
   {
       float2 f=frac(p);
       f=f*f*(3-2*f);
       float3 a=float3(floor(p),4);
       return lerp(lerp(Hash(a),Hash(a+float3(1,0,0)),f.x),
                   lerp(Hash(a+float3(0,1,0)),Hash(a+float3(1,1,0)),f.x),f.y);
   }
   float3 SunSky(float3 d)
   {
       float height = saturate(d.y);
       float angle = length(d - normalize(_RidgeMoonDirection.xyz));
       float discEdge = max(.0007, fwidth(angle));
       float3 sky;
       if (_MapTime < 1.5)
       {
           float3 dusk = lerp(float3(.15,.26,.56), float3(.008,.025,.115), smoothstep(.06,.68,height));
           sky = lerp(float3(.92,.34,.16), dusk, smoothstep(0,.19,height));
           sky += float3(1,.32,.035) * (1.15*exp(-angle*10) + 1.6*exp(-angle*31));
           float stars = Stars(d,94) + .7*Stars(d,161);
           sky += float3(.74,.86,1)*stars*smoothstep(.08,.26,height)*smoothstep(.08,.26,angle);
           sky += float3(3,.64,.025)*(1-smoothstep(.037-discEdge,.037+discEdge,angle));
       }
       else
       {
           sky = lerp(float3(.69,.83,1),float3(.055,.29,.75),pow(height,.55));
           sky += float3(1,.94,.8)*(.65*exp(-angle*6) + 6*(1-smoothstep(.022-discEdge,.022+discEdge,angle)));
       }
       float3 horizon = _MapTime > 1.5 ? float3(.54,.69,.82) : unity_FogColor.rgb;
       return lerp(horizon,sky,smoothstep(-.02,.035,d.y));
   }
   half4 Frag(Sky i):SV_Target
   {
       float3 d=normalize(i.ray);
       if (_MapTime > .5) return half4(SunSky(d),1);
       float2 uv=float2(.5-atan2(d.z,d.x)/TWO_PI,.5+asin(clamp(d.y,-1,1))/PI);
       float3 sky=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv).rgb;
       float3 moon = normalize(_RidgeMoonDirection.xyz);
       float3 right = normalize(cross(float3(0,1,0),moon) + float3(.00001,0,0));
       float3 up = cross(moon,right);
       float2 q = float2(dot(d,right),dot(d,up))/.049;
       float radius=length(q);
       float angle=length(d-moon);
       float3 silver=float3(.8,.9,1);
       sky+=silver*(Stars(d,94)+Stars(d,161)*.64)*smoothstep(.025,.19,d.y);
       sky+=silver*(.085*exp(-angle*9)+.42*exp(-angle*36));
       float maria=.58*Noise(q*3.1)+.28*Noise(q*8)+.14*Noise(q*25);
       float light=.52+1.5*smoothstep(.29,.72,maria)+.34*sqrt(saturate(1-radius*radius));
       float edge=max(.012,fwidth(radius));
       return half4(lerp(sky,float3(1,.98,.89)*light,step(.9,dot(d,moon))*(1-smoothstep(1-edge,1+edge,radius))),1);
   }
   ENDHLSL
  }
 }
}


