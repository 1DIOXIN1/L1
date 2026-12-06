Shader "Hidden/REMNANT/Industrial Graphic"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Industrial Graphic and Living Shadows"
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Fragment
            #pragma multi_compile_local_fragment _ REMNANT_LIVING_SHADOWS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            float4 _Style;
            float4 _Edges;
            int _ZoneCount;
            float _ShadowTime;
            float4x4 _ZoneWorldToLocal[4];
            float4 _ZoneHalfSize[4];
            float4 _ZoneMotion[4];

            float Luma(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)); }
            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }
            float Noise(float2 p)
            {
                float2 cell = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(cell), Hash21(cell + float2(1,0)), f.x),
                            lerp(Hash21(cell + float2(0,1)), Hash21(cell + 1), f.x), f.y);
            }
            float EyeDepth(float2 uv)
            {
                return LinearEyeDepth(SampleSceneDepth(saturate(uv)), _ZBufferParams);
            }
            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 source = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                float rawDepth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    bool sky = rawDepth < 0.00001;
                #else
                    bool sky = rawDepth > 0.99999;
                #endif
                if (sky) return source;

                float depth = LinearEyeDepth(rawDepth, _ZBufferParams);
                float3 color = max(source.rgb, 0.0);
                float luminance = Luma(color);
                // Soft logarithmic bands retain texture and HDR highlights instead of clipping them.
                float bandPosition = log2(1.0 + luminance * 4.0) * max(_Style.z, 3.0);
                float stepped = floor(bandPosition) + smoothstep(0.18, 0.82, frac(bandPosition));
                float bandLuma = (exp2(stepped / max(_Style.z, 3.0)) - 1.0) * 0.25;
                float highlights = 1.0 - smoothstep(0.8, 2.0, luminance);
                color *= lerp(1.0, bandLuma / max(luminance, 0.001), _Style.x * _Style.y * highlights);
                float shadows = 1.0 - smoothstep(0.025, 0.35, luminance);
                float3 coolShadow = color * float3(0.88, 0.95, 1.065) + float3(0.0015, 0.0025, 0.0040);
                color = lerp(color, coolShadow, shadows * _Style.x * 0.75);
                color = lerp(color, color * float3(1.025, 1.0, 0.97), (1.0 - shadows) * _Style.x * 0.45);

                // Geometry edges only: no color-gradient outlines on every tile or texture stain.
                float2 pixel = _Edges.x / _ScaledScreenParams.xy;
                float3 normal = SampleSceneNormals(uv);
                float depthEdge = 0.0, normalEdge = 0.0;
                float2 offsets[4] = { float2(1,0), float2(-1,0), float2(0,1), float2(0,-1) };
                [unroll] for (int i = 0; i < 4; i++)
                {
                    float2 at = saturate(uv + offsets[i] * pixel);
                    float neighborDepth = EyeDepth(at);
                    depthEdge = max(depthEdge, abs(neighborDepth - depth) / max(depth, 1.0));
                    normalEdge = max(normalEdge, 1.0 - saturate(dot(normal, SampleSceneNormals(at))));
                }
                float silhouette = smoothstep(_Edges.z, _Edges.z * 2.5, depthEdge);
                float crease = smoothstep(_Edges.y, _Edges.y + 0.25, normalEdge) * 0.45 * step(0.25, dot(normal,normal));
                float edge = saturate(max(silhouette, crease));
                float fade = 1.0 - smoothstep(_Edges.w * 0.35, _Edges.w, depth);
                // Keep near-camera first-person arms readable without heavy outlines.
                fade *= smoothstep(0.22, 0.8, depth);
                float edgeMask = edge * fade * _Style.w * _Style.x;
                float3 ink = lerp(float3(0.008,0.011,0.017), float3(0.19,0.23,0.29), shadows * 0.85);
                color = lerp(color, ink, edgeMask);

                #if defined(REMNANT_LIVING_SHADOWS)
                    float deviceDepth = rawDepth;
                    #if !UNITY_REVERSED_Z
                        deviceDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, rawDepth);
                    #endif
                    float3 world = ComputeWorldSpacePosition(uv, deviceDepth, UNITY_MATRIX_I_VP);
                    float zoneMask = 0.0;
                    float3 local = 0.0;
                    float2 motion = 0.0;
                    [unroll] for (int z = 0; z < 4; z++)
                    {
                        if (z >= _ZoneCount) break;
                        float3 p = mul(_ZoneWorldToLocal[z], float4(world,1)).xyz;
                        float3 relative = abs(p) / max(_ZoneHalfSize[z].xyz, 0.05);
                        float border = max(relative.x, max(relative.y, relative.z));
                        float mask = (1.0 - smoothstep(1.0 - _ZoneHalfSize[z].w, 1.0, border)) * _ZoneMotion[z].x;
                        if (mask > zoneMask) { zoneMask = mask; local = p; motion = _ZoneMotion[z].yz; }
                    }
                    // The zone is a placement mask, not a light detector: only its dark pixels animate.
                    float darkMask = (1.0 - smoothstep(0.07, 0.34, luminance)) * zoneMask;
                    darkMask *= smoothstep(0.5, 1.1, depth);
                    if (darkMask > 0.001)
                    {
                        float time = _ShadowTime * motion.x;
                        float2 plane = world.xz + world.yy * float2(0.23,0.31);
                        float n = Noise(plane * 1.35 + float2(time * 0.21, -time * 0.15));
                        float n2 = Noise(plane * 2.8 + float2(-time * 0.17, time * 0.12));
                        float wave = sin(plane.x * 4.1 + plane.y * 3.0 + n * 4.0 - time * 1.4);
                        float contour = pow(saturate(1.0 - abs(wave)), 13.0) * smoothstep(0.35,0.75,n2);
                        float2 warp = float2(n-0.5,n2-0.5) * motion.y / _ScaledScreenParams.xy * darkMask;
                        float2 warpedUV = saturate(uv + warp);
                        float guard = 1.0 - step(max(0.12,depth * 0.03),abs(EyeDepth(warpedUV)-depth));
                        float3 warped = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, warpedUV).rgb;
                        color = lerp(color, warped * float3(0.69,0.77,0.96), darkMask * guard * 0.16);
                        color *= lerp(1.0, 0.64 + n * 0.08, darkMask);
                        float floorMask = smoothstep(0.25, 0.8, normal.y);
                        float3 sheen = float3(0.006,0.013,0.027) * 0.25 + float3(0.026,0.052,0.092) * contour * lerp(0.35,0.8,floorMask);
                        float interference = pow(saturate(sin(world.y * 24.0 + world.z * 1.1 - time * 0.5)),22.0);
                        color += (sheen + float3(0.001,0.002,0.004) * interference) * darkMask;
                    }
                #endif
                return half4(color, source.a);
            }
            ENDHLSL
        }
    }
}
