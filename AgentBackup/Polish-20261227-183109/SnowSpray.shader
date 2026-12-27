Shader "Ridge/Snow Spray"
{
    Properties
    {
        _SnowDetail ("Snow detail", 2D) = "gray" {}
        _Layer ("Clod, mist or streak", Float) = 0
        _WriteDepth ("Solid fragments", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+2" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite [_WriteDepth]
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_SnowDetail);
            SAMPLER(sampler_SnowDetail);
            float _Layer;

            struct Output
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                float eye : TEXCOORD1;
            };

            Output Vert(float3 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Output o;
                float3 world = TransformObjectToWorld(position);
                o.clip = TransformWorldToHClip(world);
                o.eye = -TransformWorldToView(world).z;
                o.uv = uv;
                Light sun = GetMainLight(TransformWorldToShadowCoord(world));
                float3 n = TransformObjectToWorldNormal(normal);
                float3 view = GetWorldSpaceNormalizeViewDir(world);
                float3 sky = lerp(float3(.105,.16,.24), float3(.51,.61,.72), saturate(n.y * .5 + .5));
                float diffuse = saturate(dot(n, sun.direction) * .78 + .22);
                float glint = pow(saturate(dot(n, SafeNormalize(sun.direction + view))), 30);
                float3 lighting = sky + sun.color * sun.shadowAttenuation * (.27 * diffuse + .25 * glint);
                if (_Layer > .5) lighting = float3(.44,.54,.65) + sun.color * .10;
                o.color = half4(MixFog(min(lighting,.92) * color.rgb, ComputeFogFactor(o.clip.z)), color.a);
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                float raw = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.clip));
                float gap = max(0, LinearEyeDepth(raw, _ZBufferParams) - i.eye);
                if (_Layer < .5)
                    return half4(i.color.rgb * lerp(.54,1,smoothstep(.04,.34,gap)),1);
                float2 p = i.uv * 2 - 1;
                float alpha = saturate(1 - dot(p,p));
                if (_Layer > 4.5)
                {
                    float sheet = saturate(1-dot(p*float2(1,1.85),p*float2(1,1.85)));
                    return half4(i.color.rgb,i.color.a * sheet * sheet * saturate(gap*7));
                }
                if (_Layer > 3.5)
                {
                    float r = length(p);
                    float rings = saturate(1-25*abs(r-.91)) + .54*saturate(1-21*abs(r-.67));
                    return half4(i.color.rgb,rings*i.color.a);
                }
                if (_Layer > 2.5) return half4(.046,.077,.127,alpha * alpha * i.color.a);
                if (_Layer < 1.5)
                {
                    float grain = SAMPLE_TEXTURE2D(_SnowDetail, sampler_SnowDetail, i.uv * .15).a;
                    alpha *= alpha * (.45 + grain) * saturate(gap * 15);
                }
                else alpha *= .56;
                return half4(i.color.rgb, i.color.a * alpha);
            }
            ENDHLSL
        }
    }
}
