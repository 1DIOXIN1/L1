Shader "Hidden/REMNANT/Painterly Composite"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Painterly Composite and Living Shadows"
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
            float4 _RemnantPainterlyGrade;
            float4 _Edges;
            int _ZoneCount;
            float _ShadowTime;
            float4 _PaintBeamPosition[3];
            float4 _PaintBeamDirection[3];
            float4 _PaintBeamColor[3];
            int _PaintBeamCount;
            float4 _RemnantWetBounds; // world x/z center and half extent
            float4 _RemnantWetSurface; // height and strength
            float4 _RemnantWetPools[2];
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
            float ReflectionEyeDepth(float2 uv)
            {
                float2 screenUV=UnityStereoTransformScreenSpaceTex(saturate(uv));
                uint2 pixels=(uint2)min(screenUV*_ScaledScreenParams.xy,_ScaledScreenParams.xy-1);
                return LinearEyeDepth(LoadSceneDepth(pixels),_ZBufferParams);
            }

            // The mask lives on the platform. Reflections can disappear at screen edges,
            // so blend them back into a dim colored sheen instead of leaving hard cutouts.
            float3 WetPlatform(float3 color, float3 p, float3 normal, float3 direction, float depth)
            {
                if (_RemnantWetSurface.y <= 0 || depth > 25 || normal.y < .8 ||
                    abs(p.y-_RemnantWetSurface.x) > .055 || unity_OrthoParams.w > .5) return color;
                float2 local=p.xz-_RemnantWetBounds.xy;
                float2 relative=abs(local)/max(_RemnantWetBounds.zw,.01);
                float bounds=1-smoothstep(.78,1,max(relative.x,relative.y));
                if (bounds <= 0) return color;

                float2 distorted=local+float2(Noise(local*.8),Noise(local*.71+13))*.55;
                float grain=Noise(distorted*float2(2.2,3.8));
                float shapes=Noise(distorted*float2(.42,.88))*.72+Noise(distorted*1.35)*.28;
                // Let low spots collect a continuous pool, with broken borders across the stone.
                float lowSpot=0;
                UNITY_UNROLL for (int pool=0;pool<2;pool++)
                {
                    float4 shape=_RemnantWetPools[pool];
                    float2 offset=(local-shape.xy)*shape.zw;
                    float definedPool=step(.0001,min(shape.z,shape.w));
                    lowSpot=max(lowSpot,definedPool*(1-smoothstep(.15,1.4,dot(offset,offset))));
                }
                shapes+=lowSpot*.19;
                float edge=lerp(.013,.029,saturate(depth/16));
                float wet=smoothstep(.605-edge,.645+edge,shapes+grain*.095)*bounds*_RemnantWetSurface.y;
                wet*=1-smoothstep(18,25,depth);
                if (wet <= .012) return color;

                float2 ripple=float2(Noise(p.xz*4.3),Noise(p.zx*5.2+4))-.5;
                float3 reflected=reflect(direction, normalize(float3(ripple.x*.012,1,ripple.y*.017)));
                float fresnel=lerp(.30,.86,pow(1-saturate(-direction.y),2.3));
                float3 reflectedColor=0;
                float confidence=0;
                float lastT=.085, lastGap=-.08;
                UNITY_LOOP for (int step=0; step<23; step++)
                {
                    float t=.15+step*(.13+step*.016);
                    float3 sampleWS=p+reflected*t;
                    float4 clip=TransformWorldToHClip(sampleWS);
                    if (clip.w <= .001) break;
                    float4 projected=ComputeScreenPos(clip);
                    float2 at=projected.xy/projected.w;
                    if (any(at<.006)||any(at>.994)) break;
                    float gap=-TransformWorldToView(sampleWS).z-ReflectionEyeDepth(at);
                    if (gap>=0 && lastGap<0)
                    {
                        float lo=lastT,hi=t;
                        UNITY_UNROLL for (int refine=0;refine<4;refine++)
                        {
                            float mid=(lo+hi)*.5;
                            float3 q=p+reflected*mid;
                            float4 s=ComputeScreenPos(TransformWorldToHClip(q));
                            at=s.xy/s.w;
                            gap=-TransformWorldToView(q).z-ReflectionEyeDepth(at);
                            if (gap<0) lo=mid; else hi=mid;
                        }
                        float border=min(min(at.x,1-at.x),min(at.y,1-at.y));
                        confidence=(1-smoothstep(.07,.34,abs(gap)))*smoothstep(.007,.085,border);
                        if(confidence > .03)
                        {
                            reflectedColor=min(SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,at,0).rgb,2.1);
                            break;
                        }
                    }
                    lastT=t;
                    lastGap=gap;
                }
                float3 sheen=lerp(float3(.024,.068,.084),float3(.092,.048,.032),smoothstep(-2,3,local.y));
                float3 mirror=lerp(sheen,reflectedColor*float3(.79,.90,.96),confidence);
                // Keep the sources recognizable when an overhead fixture is outside the viewport.
                float3 fixtureGlints=0;
                UNITY_LOOP for (int lightIndex=0;lightIndex<_PaintBeamCount;lightIndex++)
                {
                    float3 lamp=_PaintBeamPosition[lightIndex].xyz;
                    float t=(lamp.y-p.y)/max(reflected.y,.015);
                    if (t <= 0 || t > 35) continue;
                    float2 offset=(p+reflected*t-lamp).xz;
                    float profile=1-smoothstep(.18,1.0,dot(offset*float2(1.5,4.0),offset*float2(1.5,4.0)));
                    fixtureGlints+=_PaintBeamColor[lightIndex].rgb*profile*(.72+grain*.28);
                }
                mirror+=fixtureGlints*.9*(1.0-confidence*.65);
                return lerp(color,color*.62+mirror*fresnel,wet*.88);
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
                float3 ink = color * float3(0.57,0.63,0.72);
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
                float deviceZ=rawDepth;
                #if !UNITY_REVERSED_Z
                    deviceZ=lerp(UNITY_NEAR_CLIP_VALUE,1.0,rawDepth);
                #endif
                float3 endWS=ComputeWorldSpacePosition(uv,deviceZ,UNITY_MATRIX_I_VP);
                float3 cameraWS=GetCameraPositionWS();
                if (unity_OrthoParams.w > .5)
                {
                    #if UNITY_REVERSED_Z
                        float nearZ=1;
                    #else
                        float nearZ=UNITY_NEAR_CLIP_VALUE;
                    #endif
                    cameraWS=ComputeWorldSpacePosition(uv,nearZ,UNITY_MATRIX_I_VP);
                }
                float3 ray=endWS-cameraWS;
                float rayLength=min(length(ray),36.0);
                float3 direction=SafeNormalize(ray);
                color=WetPlatform(color,endWS,normal,direction,depth);
                float3 scattering=0;
                // Analytic cone profiles integrated only up to the nearest opaque surface.
                UNITY_LOOP for(int beam=0;beam<_PaintBeamCount;beam++)
                {
                    float3 origin=_PaintBeamPosition[beam].xyz;
                    float reach=_PaintBeamPosition[beam].w;
                    float3 axis=_PaintBeamDirection[beam].xyz;
                    float along=clamp(dot(origin+axis*reach*.46-cameraWS,direction),0.0,rayLength);
                    float radius=reach*.70;
                    float3 offset=cameraWS+direction*along-origin-axis*reach*.46;
                    if (dot(offset,offset)>radius*radius) continue;
                    float nearT=max(0.0,along-radius);
                    float farT=min(rayLength,along+radius);
                    float stepLength=(farT-nearT)/10.0;
                    float lightSum=0;
                    UNITY_UNROLL for(int sampleIndex=0;sampleIndex<10;sampleIndex++)
                    {
                        float3 rel=cameraWS+direction*(nearT+(sampleIndex+.5)*stepLength)-origin;
                        float forward=dot(rel,axis);
                        float spread=_PaintBeamDirection[beam].w;
                        float width=max(.045,forward*spread);
                        float radial=dot(rel-axis*forward,rel-axis*forward)/max(width*width,.002);
                        float cone=(1.0-smoothstep(.12,1.0,radial))*smoothstep(0.0,.38,forward);
                        cone*=1.0-smoothstep(reach*.42,reach,forward);
                        lightSum+=cone;
                    }
                    scattering+=_PaintBeamColor[beam].rgb*(lightSum*stepLength*_PaintBeamColor[beam].w);
                }
                color+=scattering;
                // Keep near objects crisp and separate the train and rear arches with colored air.
                float atmosphere=(1.0-exp2(-max(depth-5.0,0.0)*.092))*0.67;
                float lowAir=1.0-smoothstep(0.1,3.8,abs(endWS.y-cameraWS.y));
                float3 airTint=lerp(float3(.038,.063,.078),float3(.030,.132,.155),lowAir);
                color=lerp(color,airTint,atmosphere);
                // Lift shadow detail without flattening the pools of light or moving the white point.
                float gradeLuma=Luma(color);
                float midtoneWeight=1-smoothstep(.15,.80,gradeLuma);
                color*=1+_RemnantPainterlyGrade.x*midtoneWeight;
                float3 neutral=Luma(color)*float3(.987,.998,1.022);
                // Emissive cores and strong pools keep a muted hint of their source color.
                float keepAccent=smoothstep(.28,1.2,gradeLuma);
                color=lerp(color,neutral,saturate(_RemnantPainterlyGrade.y*lerp(1.0,.62,keepAccent)));
                return half4(color, source.a);
            }
            ENDHLSL
        }
    }
}
