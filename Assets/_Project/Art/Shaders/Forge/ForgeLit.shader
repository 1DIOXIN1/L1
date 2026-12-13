Shader "REMNANT/Forge Lit" {
    Properties
    {
        [NoScaleOffset] _ForgePack("Forge | Normal XY, metal, gloss", 2D) = "white" {}
        [NoScaleOffset] _ForgeHeight("Forge | Relief source", 2D) = "white" {}
        // Specular vs Metallic workflow
        _WorkflowMode("WorkflowMode", Float) = 1.0

        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)

        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.5

        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.5
        _SmoothnessTextureChannel("Smoothness texture channel", Float) = 0

        _Metallic("Metallic", Range(0.0, 1.0)) = 0.0
        _MetallicGlossMap("Metallic", 2D) = "white" {}

        _SpecColor("Specular", Color) = (0.2, 0.2, 0.2)
        _SpecGlossMap("Specular", 2D) = "white" {}

        [ToggleOff] _SpecularHighlights("Specular Highlights", Float) = 1.0
        [ToggleOff] _EnvironmentReflections("Environment Reflections", Float) = 1.0

        _BumpScale("Scale", Float) = 1.0
        _BumpMap("Normal Map", 2D) = "bump" {}

        _Parallax("Scale", Range(0.005, 0.08)) = 0.005
        _ParallaxMap("Height Map", 2D) = "black" {}

        _OcclusionStrength("Strength", Range(0.0, 1.0)) = 1.0
        _OcclusionMap("Occlusion", 2D) = "white" {}

        [HDR] _EmissionColor("Color", Color) = (0,0,0)
        _EmissionMap("Emission", 2D) = "white" {}

        _DetailMask("Detail Mask", 2D) = "white" {}
        _DetailAlbedoMapScale("Scale", Range(0.0, 2.0)) = 1.0
        _DetailAlbedoMap("Detail Albedo x2", 2D) = "linearGrey" {}
        _DetailNormalMapScale("Scale", Range(0.0, 2.0)) = 1.0
        [Normal] _DetailNormalMap("Normal Map", 2D) = "bump" {}

        // SRP batching compatibility for Clear Coat (Not used in Lit)
        [HideInInspector] _ClearCoatMask("_ClearCoatMask", Float) = 0.0
        [HideInInspector] _ClearCoatSmoothness("_ClearCoatSmoothness", Float) = 0.0

        // Blending state
        _Surface("__surface", Float) = 0.0
        _Blend("__blend", Float) = 0.0
        _Cull("__cull", Float) = 2.0
        [ToggleUI] _AlphaClip("__clip", Float) = 0.0
        [HideInInspector] _SrcBlend("__src", Float) = 1.0
        [HideInInspector] _DstBlend("__dst", Float) = 0.0
        [HideInInspector] _SrcBlendAlpha("__srcA", Float) = 1.0
        [HideInInspector] _DstBlendAlpha("__dstA", Float) = 0.0
        [HideInInspector] _ZWrite("__zw", Float) = 1.0
        [HideInInspector] _BlendModePreserveSpecular("_BlendModePreserveSpecular", Float) = 1.0
        [HideInInspector] _AlphaToMask("__alphaToMask", Float) = 0.0

        [ToggleUI] _ReceiveShadows("Receive Shadows", Float) = 1.0
        // Editmode props
        _QueueOffset("Queue offset", Float) = 0.0

        // ObsoleteProperties
        [HideInInspector] _MainTex("BaseMap", 2D) = "white" {}
        [HideInInspector] _Color("Base Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _GlossMapScale("Smoothness", Float) = 0.0
        [HideInInspector] _Glossiness("Smoothness", Float) = 0.0
        [HideInInspector] _GlossyReflections("EnvironmentReflections", Float) = 0.0

        [HideInInspector][NoScaleOffset]unity_Lightmaps("unity_Lightmaps", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset]unity_LightmapsInd("unity_LightmapsInd", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset]unity_ShadowMasks("unity_ShadowMasks", 2DArray) = "" {}
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "UniversalMaterialType"="Lit" "Queue"="Geometry" }
        LOD 300
        Pass
        {
            Name "ForgeForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend [_SrcBlend] [_DstBlend], [_SrcBlendAlpha] [_DstBlendAlpha]
            ZWrite [_ZWrite]
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma vertex StationVertex
            #pragma fragment LitPassFragment
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _RECEIVE_SHADOWS_OFF
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_local_fragment _ _SURFACE_TYPE_TRANSPARENT
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #pragma shader_feature_local_fragment _OCCLUSIONMAP
            #pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
            #pragma shader_feature_local_fragment _SPECULAR_SETUP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DYNAMICLIGHTMAP_ON
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"


            #include "ForgeWater.hlsl"
            float4 _ForgeSurface, _ForgeDetail;
            TEXTURE2D(_ForgeHeight);
            SAMPLER(sampler_ForgeHeight);

            float2 ReliefUV(float2 uv, float3 p, float3 n)
            {
                float3 view = _WorldSpaceCameraPos-p;
                float3 dx=ddx(p), dy=ddy(p);
                float2 du=ddx(uv), dv=ddy(uv);
                float3 face=cross(dx,dy);
                float distanceFade=1-smoothstep(4,12,length(view));
                if (_ForgeDetail.x*distanceFade<=0) return uv;
                float3 v=normalize(view);
                float3 shift=(n-v/max(.24,dot(n,v)))*(.012*_ForgeDetail.x*distanceFade);
                float2 stepUV=(du*dot(cross(shift,dy),face)+dv*dot(cross(dx,shift),face))/max(1e-16,dot(face,face));
                stepUV*=min(1,.009/max(.00001,length(stepUV)));
                float2 testUV=uv;
                [unroll] for(int j=0;j<3;j++)
                {
                    float3 tex=SAMPLE_TEXTURE2D_GRAD(_ForgeHeight,sampler_ForgeHeight,testUV,du,dv).rgb;
                    float recess=1-smoothstep(.04,.31,dot(tex,float3(.28,.58,.14)));
                    testUV=lerp(testUV,uv+stepUV*recess,.62);
                }
                return testUV;
            }
            #define InitializeStandardLitSurfaceData(coords,surf) coords=ReliefUV(coords,input.positionWS,normalize(input.normalWS)); InitializeStandardLitSurfaceData(coords,surf)

            // Interleaved world-space grain fades out as its footprint becomes subpixel.
            float Grain(float3 cell)
            {
                float3 p = frac(cell * float3(.1031, .1030, .0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.x + p.y) * p.z) - .5;
            }

            // Filtered value noise anchored to the object's local axes.
            float FinishNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(Grain(float3(i,0)), Grain(float3(i+float2(1,0),0)), f.x),
                            lerp(Grain(float3(i+float2(0,1),0)), Grain(float3(i+1,0)), f.x), f.y);
            }

            float _ForgeLampCount;
            float4 _ForgeLampPos[10], _ForgeLampTint[10], _ForgeLampAxis[10];

            float3 LampSpecular(float3 p, float3 n, float3 v, float finish, float brush, float3 grainDir)
            {
                float3 sum = 0;
                float3 r = reflect(-v,n);
                [loop] for (int i=0; i<(int)_ForgeLampCount; ++i)
                {
                    float3 delta = _ForgeLampPos[i].xyz - p;
                    float dist2 = max(.01,dot(delta,delta));
                    if (dist2*_ForgeLampPos[i].w>=1 || dot(n,delta)<=0) continue;
                    float3 l = delta * rsqrt(dist2);
                    float4 axis = _ForgeLampAxis[i];
                    float cone = smoothstep(axis.w-.12, min(1.,axis.w+.115), dot(axis.xyz,-l));
                    if(cone<=0) continue;
                    float falloff = saturate(1-dist2*_ForgeLampPos[i].w);
                    float align = saturate(dot(l,r));
                    float streak=dot(l-r,grainDir);
                    float lobe = pow(saturate(align-.65*brush*streak*streak),lerp(3,36,finish)*(1-.38*brush));
                    float4 tint = _ForgeLampTint[i];
                    sum += tint.rgb * tint.w * (cone * falloff * falloff * lobe * saturate(3*dot(n,l)));
                }
                return sum;
            }

            TEXTURE2D(_ForgePack);
            SAMPLER(sampler_ForgePack);
            half4 ForgeLighting(InputData data, SurfaceData surface, float2 uv)
            {
                float3 n = normalize(data.normalWS);
                float3 edgeX=ddx(n), edgeY=ddy(n);
                float3 v = normalize(data.viewDirectionWS);
                float incidence = saturate(dot(n,v));
                float3 pos = data.positionWS * 96;
                float coverage = 1 - smoothstep(.7, 2.7, length(fwidth(pos)));
                float grain = Grain(floor(pos)) * coverage * _ForgeSurface.x;
                half4 pack = SAMPLE_TEXTURE2D(_ForgePack,sampler_ForgePack,uv);
                float2 du = ddx(uv), dv = ddy(uv);
                float3 tx = cross(ddy(data.positionWS),n);
                float3 ty = cross(n,ddx(data.positionWS));
                float3 tangent = tx*du.x + ty*dv.x;
                float3 bitangent = tx*du.y + ty*dv.y;
                float invScale = rsqrt(max(1e-16,max(dot(tangent,tangent),dot(bitangent,bitangent))));
                float useMap = 1-step(3.96,dot(pack,float4(1,1,1,1)));
                float2 relief = (pack.rg*2-1)*useMap;
                n = normalize(n + (relief.x*tangent+relief.y*bitangent)*invScale);
                surface.metallic = lerp(surface.metallic,pack.b,useMap);
                surface.smoothness = lerp(surface.smoothness,pack.a,useMap);
                [branch] if (_ForgeDetail.w>.5)
                {
                    data.normalWS=n;
                    half4 result=UniversalFragmentPBR(data,surface);
                    half3 base=max(result.rgb,0);
                    half3 c=base*_ForgeSurface.y;
                    half l=dot(c,half3(.213,.715,.072));
                    #if defined(UNITY_COLORSPACE_GAMMA)
                        half w=smoothstep(.12,.62,l);
                    #else
                        half w=smoothstep(.015,.36,l);
                    #endif
                    c=lerp(l.xxx,c,.78h)*lerp(half3(.81,.85,.89),half3(1.11,1.09,1.05),w);
                    result.rgb=lerp(base,c,_ForgeSurface.x);
                    return result;
                }
                half metal = saturate(surface.metallic);
                half gloss = saturate(surface.smoothness);
                half hard = max(metal, smoothstep(.32,.85,gloss));
                // Surface gradient from the actual diffuse map. Ignore depth
                // discontinuities and fade small details before they shimmer.
                float3 dx = ddx(data.positionWS), dy = ddy(data.positionWS);
                float3 xAxis = cross(dy,n), yAxis = cross(n,dx);
                float det = dot(dx,xAxis);
                float height = dot(surface.albedo,float3(.28,.58,.14));
                float3 slope = (ddx(height)*xAxis + ddy(height)*yAxis) * sign(det) / max(abs(det),1e-8);
                float nearMask = 1-smoothstep(.03,.15,length(dx)+length(dy));
                n = normalize(n - clamp(slope*.018,-.22,.22)*nearMask*_ForgeSurface.x);
                data.normalWS = n;
                float3 local = TransformWorldToObject(data.positionWS);
                float3 coord = local * float3(length(TransformObjectToWorldDir(float3(1,0,0),false)),
                    length(TransformObjectToWorldDir(float3(0,1,0),false)), length(TransformObjectToWorldDir(float3(0,0,1),false)));
                float2 plane = coord.xz + coord.y*float2(.58,.93);
                float patina = FinishNoise(plane*2.7) + .55*FinishNoise(plane*9.3);
                float2 fine = plane*lerp(float2(45,45),float2(6,125),metal);
                float micro = FinishNoise(fine)*(1-smoothstep(.45,1.65,length(fwidth(fine))))*_ForgeSurface.w;
                float wear = patina*_ForgeSurface.z;
                float porous = 1-hard;
                surface.albedo *= 1 + wear*(.12+.14*porous) + micro*(.25+.15*metal);
                gloss = saturate(gloss + wear*.38 + micro*.32);
                float curvature = max(dot(edgeX,dx)/max(dot(dx,dx),1e-7),dot(edgeY,dy)/max(dot(dy,dy),1e-7));
                float bevel = smoothstep(1.7,14,curvature);
                float chips = smoothstep(.08,.38,length(slope)*.018+patina*.27+micro*.15);
                float polish = saturate((bevel*.8+chips*.48)*metal*1.6)*nearMask*_ForgeDetail.y;
                surface.albedo = lerp(surface.albedo,half3(.56,.54,.49),polish);
                gloss=lerp(gloss,.76,polish);
                surface.metallic=lerp(surface.metallic,.83,polish);
                float wet=WetPlatform(data.positionWS);
                float brush=surface.metallic*_ForgeV2.w;
                if(wet>0)
                {
                    float2 ripple=DropWave(data.positionWS.xz);
                    n=normalize(lerp(n,float3(ripple.x*.055,1,ripple.y*.055),wet));
                    data.normalWS=n;
                    surface.albedo*=1-.32*wet;
                    gloss=lerp(gloss,.95,wet);
                }
                surface.albedo*=1+brush*micro*.22;
                gloss=saturate(gloss+brush*(.085+micro*.16));
                float finish = saturate(gloss + grain*.24 + (height-.35)*.38);
                float fresnel = .065 + .32 * Pow4(1-incidence);
                float3 glint = LampSpecular(data.positionWS,n,v,finish,brush,tangent*invScale);
                float3 reflected = glint * (fresnel + .09*metal) * (.35+1.65*finish)*(1+wet*.55);
                #if defined(UNITY_COLORSPACE_GAMMA)
                    reflected *= 1.65;
                #endif
                surface.albedo *= 1 + grain * .18;
                surface.smoothness = clamp(gloss + grain * .16, .04, .94);
                // Broaden bright reflections on rough metals, keep dielectrics neutral.
                surface.smoothness = lerp(surface.smoothness, .64, .22 * metal);
                half4 lit = UniversalFragmentPBR(data, surface);
                half grazing = Pow4(1 - incidence);
                // Sky and vault fill for wet areas outside the screen-space ray.
                lit.rgb += half3(.15,.21,.27)*wet*(.21+grazing)*_ForgeSurface.y;
                half sky = saturate(.48 + .52 * n.y);
                half3 reflection = half3(.61,.78,1) * (.014 + .105 * hard) * sky;
                lit.rgb += (reflection * grazing + reflected) * surface.occlusion * _ForgeSurface.y;
                return lit;
            }
            #define UniversalFragmentPBR(d,s) ForgeLighting(d,s,input.uv)
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            #undef UniversalFragmentPBR
            float _MetroCloth, _MetroWind;
            Varyings StationVertex(Attributes v)
            {
                if(_MetroCloth>.5 && _MetroWind>0)
                {
                    float3 p=TransformObjectToWorld(v.positionOS.xyz);
                    float flex=saturate(sin(saturate((p.y-.04)/2.43)*3.14159));
                    float phase=p.x*3.1+p.z*1.67-_Time.y*3.7;
                    p.z+=flex*_MetroWind*(.046*sin(phase)+.014*sin(phase*2.1));
                    v.positionOS.xyz=TransformWorldToObject(p);
                }
                return LitPassVertex(v);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/Meta"
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}