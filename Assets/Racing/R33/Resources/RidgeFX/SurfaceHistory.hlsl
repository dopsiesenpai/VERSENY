#ifndef RIDGE_HISTORY
#define RIDGE_HISTORY
TEXTURE2D(_RidgeHistory);
SAMPLER(sampler_RidgeHistory);
float4 _RidgeWindow, _RidgeClimate, _RidgeWind;
float4 RidgeContact(float2 world)
{
    float2 uv=(world-_RidgeWindow.xy)*_RidgeWindow.z;
    float border=max(abs(uv.x-.5),abs(uv.y-.5));
    float weight=_RidgeWindow.w*(1-smoothstep(.39,.5,border));
    float4 data=SAMPLE_TEXTURE2D_LOD(_RidgeHistory,sampler_RidgeHistory,saturate(uv),0);
    return lerp(float4(0,0,.85,1),data,weight);
}
float4 _RidgeLampOrigin, _RidgeLampAxis;
float RidgeBeam(float3 world)
{
    float3 v=world-_RidgeLampOrigin.xyz;
    float depth=dot(v,_RidgeLampAxis.xyz);
    float3 crossSection=v-depth*_RidgeLampAxis.xyz;
    return smoothstep(1,5,depth)*(1-smoothstep(12,48,depth))*
        (1-smoothstep(.1,.48,length(crossSection*float3(1,1.7,1))/max(1,depth)));
}
#endif
