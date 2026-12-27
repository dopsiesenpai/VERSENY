Shader "Ridge/Pine moon"
{
 Properties
 {
   _RidgeMoonDirection ("Sun direction", Vector) = (-1, .105, .04, 0)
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
       return half4(SunSky(d),1);
   }
   ENDHLSL
  }
 }
}


