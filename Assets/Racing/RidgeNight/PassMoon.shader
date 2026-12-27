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
   #include "EveningSky.hlsl"
   half4 Frag(Sky i):SV_Target
   {
       float3 d=normalize(i.ray);
       return half4(EveningClouds(d, SunSky(d), i.pos.xy, _WorldSpaceCameraPos),1);
   }
   ENDHLSL
  }
 }
}


