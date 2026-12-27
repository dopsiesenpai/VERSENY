Shader "Racing/Contact Shade" {
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-90"}
  Pass {
   Cull Front ZTest Always ZWrite Off Blend DstColor Zero ColorMask RGB
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   struct A {float3 pos:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 pos:SV_POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID};
   V Vert(A i){
     V o;
     UNITY_SETUP_INSTANCE_ID(i);
     UNITY_TRANSFER_INSTANCE_ID(i,o);
     o.pos=TransformObjectToHClip(i.pos);
     return o;
   }
   half4 Frag(V i):SV_Target{
     UNITY_SETUP_INSTANCE_ID(i);
     float2 uv=i.pos.xy/_ScaledScreenParams.xy;
     float depth=SampleSceneDepth(uv);
     #if !UNITY_REVERSED_Z
       depth=lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
     #endif
     float3 world=ComputeWorldSpacePosition(uv,depth,UNITY_MATRIX_I_VP);
     float3 local=TransformWorldToObject(world);
     float shade=saturate(1-dot(local,local));
     shade*=shade*(1-smoothstep(48,75,distance(world,_WorldSpaceCameraPos)));
     shade*=lerp(.29,.16,smoothstep(135,200,world.y));
     return half4(1-shade,1-shade*.97,1-shade*.89,1);
   }
   ENDHLSL
  }
 }
}