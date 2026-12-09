Shader "REMNANT/Graphic Lit" {
    Properties
    {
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
            Name "GraphicForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend [_SrcBlend] [_DstBlend], [_SrcBlendAlpha] [_DstBlendAlpha]
            ZWrite [_ZWrite]
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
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

            // Globals are supplied by the renderer feature, so Lit's material buffer stays
            // identical across forward, depth, normals, shadow and lightmapping passes.
            float4 _RemnantGraphicSurface; // strength, texture detail, normal detail, band softness
            float4 _RemnantGraphicLighting; // shadow threshold, key threshold, middle value, shadow value

            void GraphicLight(Light light, half3 normal, half3 view, half smoothness,
                inout half3 diffuse, inout half3 specular)
            {
                half attenuation = light.distanceAttenuation * light.shadowAttenuation;
                half ndl = saturate(dot(normal, light.direction));
                diffuse += light.color * (ndl * attenuation);
                half3 halfVector = SafeNormalize(light.direction + view);
                half highlight = pow(saturate(dot(normal, halfVector)), lerp(14.0h, 80.0h, smoothness));
                specular += light.color * (smoothstep(0.42h,0.65h,highlight) * attenuation * ndl);
            }

            half4 RemnantGraphicFragment(InputData inputData, SurfaceData surfaceData)
            {


                half3 geometricNormal = SafeNormalize(cross(ddy(inputData.positionWS), ddx(inputData.positionWS)));
                geometricNormal *= dot(geometricNormal,inputData.normalWS) < 0.0 ? -1.0 : 1.0;
                inputData.normalWS = SafeNormalize(lerp(geometricNormal,inputData.normalWS,_RemnantGraphicSurface.z));
                half4 shadowMask = CalculateShadowMask(inputData);
                AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(inputData, surfaceData);
                Light main = GetMainLight(inputData, shadowMask, ao);
                MixRealtimeAndBakedGI(main,inputData.normalWS,inputData.bakedGI);
                half3 direct = 0.0h, specular = 0.0h;
                GraphicLight(main,inputData.normalWS,inputData.viewDirectionWS,surfaceData.smoothness,direct,specular);
                #if defined(_ADDITIONAL_LIGHTS)
                    uint pixelLightCount=GetAdditionalLightsCount();
                    #if USE_FORWARD_PLUS
                    for(uint lightIndex=0;lightIndex<min(URP_FP_DIRECTIONAL_LIGHTS_COUNT,MAX_VISIBLE_LIGHTS);lightIndex++)
                    {
                        FORWARD_PLUS_SUBTRACTIVE_LIGHT_CHECK
                        Light light=GetAdditionalLight(lightIndex,inputData,shadowMask,ao);
                        GraphicLight(light,inputData.normalWS,inputData.viewDirectionWS,surfaceData.smoothness,direct,specular);
                    }
                    #endif
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light light=GetAdditionalLight(lightIndex,inputData,shadowMask,ao);
                        GraphicLight(light,inputData.normalWS,inputData.viewDirectionWS,surfaceData.smoothness,direct,specular);
                    LIGHT_LOOP_END
                #endif
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    direct += inputData.vertexLighting;
                #endif

                // A top mip provides the actual material's broad color without new textures.
                half3 flatAlbedo=SAMPLE_TEXTURE2D_LOD(_BaseMap,sampler_BaseMap,float2(.5,.5),12).rgb*_BaseColor.rgb;
                half3 albedo=lerp(flatAlbedo,surfaceData.albedo,_RemnantGraphicSurface.y);
                albedo=pow(max(albedo,0.001h),0.88h);
                half verticalFactor=1.0h-abs(inputData.normalWS.y);
                half giScale=lerp(.65h,1.05h,verticalFactor);
                half3 irradiance=max(inputData.bakedGI,0.0h)*surfaceData.occlusion*giScale+direct;
                half luminance=dot(irradiance,half3(.2126h,.7152h,.0722h));
                half softness=max(_RemnantGraphicSurface.w,max(0.005,fwidth(luminance)*0.7));
                half middle=smoothstep(_RemnantGraphicLighting.x-softness,_RemnantGraphicLighting.x+softness,luminance);
                half key=smoothstep(_RemnantGraphicLighting.y-softness,_RemnantGraphicLighting.y+softness,luminance);
                half value=lerp(_RemnantGraphicLighting.w,_RemnantGraphicLighting.z,middle);
                value=lerp(value,1.9h,key);
                half3 illuminationColor=lerp(half3(1,1,1),irradiance/max(luminance,0.015h),0.35h);
                half desaturateShadow=lerp(.72h,.28h,middle)*(1.0h-key);
                albedo=lerp(albedo,dot(albedo,half3(.2126h,.7152h,.0722h)).xxx,desaturateShadow);
                illuminationColor=lerp(half3(1,1,1),illuminationColor,lerp(.12h,1.0h,key));
                half3 palette=lerp(half3(.42h,.55h,.73h),half3(.70h,.80h,.96h),middle);
                palette=lerp(palette,half3(1.05h,1.0h,.91h),key);
                half3 color=albedo*palette*illuminationColor*value;
                color += specular*lerp(0.025h,0.18h,surfaceData.metallic)*albedo;
                color += surfaceData.emission;
                if(_RemnantGraphicSurface.x<0.999)
                    color=lerp(albedo*palette*illuminationColor*min(luminance,2.0h)+surfaceData.emission,color,_RemnantGraphicSurface.x);
                return half4(color,surfaceData.alpha);
            }
            #define UniversalFragmentPBR RemnantGraphicFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            #undef UniversalFragmentPBR
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/Meta"
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}