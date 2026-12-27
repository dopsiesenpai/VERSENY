Shader "Racing/Route Detail"
{
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Geometry+490" "RenderType"="Transparent"}
  Pass{
   ZWrite Off Cull Off Offset -1,-1
   Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "SurfaceHistory.hlsl"
   float _LayerKind;
   struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; };
   V Vert(float3 p:POSITION,float2 uv:TEXCOORD0){
       V o;o.world=TransformObjectToWorld(p);o.pos=TransformWorldToHClip(o.world);o.uv=uv;return o;
   }
   float hash(float2 p){
       float3 q=frac(float3(p.xyx)*.1031);q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);
   }
   float stripeMask(float x,float width,float aa){ return 1-smoothstep(width,width+aa,abs(x)); }
   half4 Frag(V i):SV_Target{
       float dist=distance(i.world,_WorldSpaceCameraPos);
       clip(105-dist);
       float fade=1-smoothstep(45,105,dist);
       float beam=RidgeBeam(i.world);
       float2 p=i.uv*10;
       float aa=max(.002,fwidth(p.x));
       float2 aggregate=floor(i.world.xz*36);
       float grit=hash(aggregate);
       float2 grainSlope=float2(hash(aggregate+float2(1,0)),hash(aggregate+float2(0,1)))-grit;
       float nearDetail=1-smoothstep(.018,.1,aa);
       float3 dark=float3(.011,.012,.016);
       if(_LayerKind>1.5){
           float u=i.uv.x,v=i.uv.y;
           float joint=frac((u+3)/12)*12-6;
           float seam=stripeMask(joint,.024,.025);
           float bolt=stripeMask(abs(joint)-.08,.022,.012)*stripeMask(abs(v-.59)-.08,.022,.01);
           float plate=stripeMask(frac((u+2)/18)*18-9,.095,.025)*stripeMask(v-.68,.036,.01);
           float dirt=(1-smoothstep(.39,.72,v))*(.12+.08*grit);
           float wear=.04+.07*hash(floor(float2(u*.4,v*17)))+dirt;
           float3 amber=float3(1,.48,.08)*(.64+beam*2.2);
           return half4(lerp(dark+bolt*.26,amber,plate),fade*saturate(wear+.48*seam+.8*bolt+plate));
       }
       float snow=smoothstep(152,198,i.world.y)*_RidgeClimate.x;
       float patchValue=hash(floor(float2(p.x*.54,p.y*.16)));
       if(_LayerKind>.5) return half4(dark,fade*(.07+.13*patchValue+.14*grit*nearDetail));
       float x=abs(p.x);
       float lane=stripeMask(abs(x-2.3)-.81,.19,.28);
       float chip=step(.68,patchValue)*stripeMask(frac(p.y*.16)-.49,.38,.03);
       float crack=stripeMask(frac((p.x+.027*sin(p.y*11)+.07*sin(p.y*2))*.54)-.5,.004,aa)*chip;
       float edge=smoothstep(3.75,5.6,x+.09*sin(p.y*2));
       float gutter=stripeMask(x-5.38,.045,aa)*.24;
       float2 slope=grainSlope*.18*nearDetail;
       float3 micro=normalize(float3(slope.x,1,slope.y));
       float glint=pow(saturate(dot(micro,normalize(GetWorldSpaceViewDir(i.world)+float3(.20,1,-.31)))),36);
       float wet=saturate(_RidgeClimate.z*(1-smoothstep(112,122,i.world.y)));
       float patchEdge=stripeMask(frac(p.y*.16)-.49,.015,.018)*step(.68,patchValue);
       float roughness=saturate(.84-.20*lane-.14*chip-.36*wet);
       float fleck=step(.82,grit)*edge*nearDetail;
       float rubber=lane*(.055+.026*sin(p.y*.55));
       float3 detail=lerp(dark,float3(.21,.17,.12),fleck);
       detail+=(1-roughness)*glint*(.08+.12*beam)*nearDetail;
       float shade=.03+patchEdge*.115*nearDetail+nearDetail*grit*.066+rubber+.07*chip+crack*.37*nearDetail+edge*.07+fleck*.29+gutter;
       float3 delta=i.world-_RidgeLampOrigin.xyz;
       float depth=dot(delta,_RidgeLampAxis.xyz);
       float contact=(1-smoothstep(.5,1.2,length(delta-depth*_RidgeLampAxis.xyz)))*(1-smoothstep(1.5,2.6,abs(depth+1.55)));
       float across=abs(dot(delta,normalize(cross(float3(0,1,0),_RidgeLampAxis.xyz+float3(.0001,0,0)))));
       float tyre=(1-smoothstep(.04,.25,abs(across-.83)))*(1-smoothstep(.13,.46,abs(abs(depth+1.6)-1.36)));
       return half4(detail,fade*saturate(shade*(1-snow)+contact*.47+tyre*.32));
   }
   ENDHLSL
  }
 }
}