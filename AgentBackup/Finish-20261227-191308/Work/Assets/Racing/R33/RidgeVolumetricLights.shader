Shader "Hidden/Ridge/Volumetric Spotlights"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Volumetric Spotlight"
            Blend One One
            ColorMask RGB
            Cull Front
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float4 _BeamPositionRange;
            float4 _BeamDirectionOuter;
            float4 _BeamColorInner;
            float _BeamFogDensity;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 cameraToBox = input.positionWS - _WorldSpaceCameraPos;
                float3 ray = normalize(cameraToBox);
                float3 offset = _WorldSpaceCameraPos - _BeamPositionRange.xyz;
                float range = _BeamPositionRange.w;
                float center = -dot(offset, ray);
                float radiusSq = range * range;
                float chordSq = center * center + radiusSq - dot(offset, offset);
                if (chordSq <= 0)
                    return 0;

                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float depth = SampleSceneDepth(uv);
                float eyeDepth = LinearEyeDepth(depth, _ZBufferParams);
                float surfaceDistance = eyeDepth / max(0.001, -TransformWorldToViewDir(ray).z);
                float chord = sqrt(chordSq);
                float start = max(0, center - chord);
                float end = min(length(cameraToBox), min(surfaceDistance, center + chord));
                if (end <= start)
                    return 0;

                // Integrate only the visible interval. A slight per-pixel offset softens step bands.
                const int steps = 12;
                float stepSize = (end - start) / steps;
                float jitter = InterleavedGradientNoise(input.positionCS.xy, 0);
                float sampleDistance = start + stepSize * jitter;
                float3 sampleOffset = offset + ray * sampleDistance;
                float outer = _BeamDirectionOuter.w;
                float inner = max(outer + .001, _BeamColorInner.w);
                float energy = 0;
                UNITY_UNROLL
                for (int i = 0; i < steps; i++)
                {
                    float distanceSq = dot(sampleOffset, sampleOffset);
                    float cosine = dot(sampleOffset, _BeamDirectionOuter.xyz) * rsqrt(max(.001, distanceSq));
                    float cone = smoothstep(outer, inner, cosine);
                    float falloff = saturate(1 - distanceSq / radiusSq);
                    float transmission = exp(-_BeamFogDensity * (sampleDistance + sqrt(distanceSq)));
                    energy += cone * falloff * falloff * transmission / (1 + .08 * distanceSq);
                    sampleOffset += ray * stepSize;
                    sampleDistance += stepSize;
                }
                return half4(_BeamColorInner.rgb * (energy * stepSize), 0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Composite Shared Mist"
            Blend One One
            ColorMask RGB
            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Composite
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 Composite(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 lighting = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, input.texcoord).rgb;
                float peak = max(lighting.r, max(lighting.g, lighting.b));
                // Roll off the combined light so overlapping cones retain color and road contrast.
                return half4(lighting / (1 + 2.5 * peak), 0);
            }
            ENDHLSL
        }
    }
}
