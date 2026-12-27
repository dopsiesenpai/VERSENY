Shader "Racing/Shoulder Surface" {
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Geometry+20"}
  Pass {
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_fog
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   #include "SurfaceHistory.hlsl"
   struct V {float4 pos:SV_POSITION;float3 world:TEXCOORD0;half3 normal:TEXCOORD1;half4 tint:COLOR;half fog:TEXCOORD2;};
   V Vert(float3 p:POSITION,float3 n:NORMAL,half4 tint:COLOR){
      V o;o.pos=TransformObjectToHClip(p);o.world=TransformObjectToWorld(p);
      o.normal=TransformObjectToWorldNormal(n);o.tint=tint;o.fog=ComputeFogFactor(o.pos.z);return o;
   }
   half4 Frag(V i):SV_Target{
      float d=distance(i.world,_WorldSpaceCameraPos);
      clip(1-smoothstep(73,108,d)-frac(52.982*frac(dot(floor(i.pos.xy),float2(.06711,.005837)))));
      Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
      half3 baseColor=i.tint.rgb*i.tint.rgb;
      half3 normalWS=normalize(i.normal);
      half direct=abs(dot(normalWS,sun.direction))*sun.shadowAttenuation;
      half beam=RidgeBeam(i.world);
      half3 c=baseColor*(.065+SampleSH(normalWS)*.72+sun.color*direct*.66+beam*.35);
      if(i.tint.a<.998)c+=baseColor*(.22+1.7*beam);
      return half4(MixFog(c,i.fog),1);
   }
   ENDHLSL
  }
 }
}