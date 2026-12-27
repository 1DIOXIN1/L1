Shader "REMNANT/School/Weathered Interior"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        [NoScaleOffset] _BumpMap ("Surface / normal XY, gloss B", 2D) = "bump" {}
        _BumpScale ("Surface relief", Range(0,2)) = 1
        _Smoothness ("Gloss response", Range(0,1.5)) = 1
        _Metallic ("Metal", Range(0,1)) = 0
        [HDR] _EmissionColor ("Emissive tint", Color) = (0,0,0,0)
        [HideInInspector] _Cutoff ("Cutoff", Float) = .5
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _Surface ("Surface", Float) = 0
        [HideInInspector] _AlphaToMask ("MSAA", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "SchoolForward"
            Cull [_Cull]
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct App
            {
                float4 vertex : POSITION;
                half3 normal : NORMAL;
                half4 tangent : TANGENT;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 lm : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Data
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 ws : TEXCOORD1;
                half3 n : TEXCOORD2;
                half4 t : TEXCOORD3;
                half4 tint : COLOR;
                DECLARE_LIGHTMAP_OR_SH(lm, sh, 4);
                half4 fogAndVertexLight : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Data Vert(App v)
            {
                Data o = (Data)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs pi = GetVertexPositionInputs(v.vertex.xyz);
                VertexNormalInputs ni = GetVertexNormalInputs(v.normal,v.tangent);
                o.pos = pi.positionCS;
                o.ws = pi.positionWS;
                o.n = ni.normalWS;
                o.t = half4(ni.tangentWS, v.tangent.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.tint = v.color;
                OUTPUT_LIGHTMAP_UV(v.lm, unity_LightmapST, o.lm);
                OUTPUT_SH(o.n,o.sh);
                o.fogAndVertexLight = half4(ComputeFogFactor(o.pos.z),VertexLighting(o.ws,o.n));
                return o;
            }
            half4 Frag(Data i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
                #ifdef _ALPHATEST_ON
                    clip(baseSample.a - _Cutoff);
                #endif
                half3 albedo = baseSample.rgb * i.tint.rgb;
                half3 nrg = SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv).rgb;
                half2 xy = (nrg.rg * 2.h - 1.h) * _BumpScale;
                half3 normalTS = half3(xy, sqrt(saturate(1.h - dot(xy,xy))));
                half3 bitangent = cross(i.n,i.t.xyz) * i.t.w;
                InputData input = (InputData)0;
                input.positionWS = i.ws;
                input.positionCS = i.pos;
                input.normalWS = normalize(i.n*normalTS.z+i.t.xyz*xy.x+bitangent*xy.y);
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                input.shadowCoord = TransformWorldToShadowCoord(i.ws);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.pos);
                input.fogCoord = i.fogAndVertexLight.x;
                input.vertexLighting = i.fogAndVertexLight.yzw;
                input.bakedGI = SAMPLE_GI(i.lm,i.sh,input.normalWS);
                // Cool indirect skylight keeps occluded geometry readable between isolated pools of light.
                half horizon = saturate(input.normalWS.y * .38h + .69h);
                half3 skylight = half3(.179h, .208h, .259h) * (.66h + .54h*horizon);
                half3 indirect = max(input.bakedGI, 0);
                input.bakedGI = indirect + skylight / (1.0h + 3.0h * indirect);
                input.shadowMask = SAMPLE_SHADOWMASK(i.lm);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo * _BaseColor.rgb;
                surface.normalTS = normalTS;
                surface.metallic = _Metallic;
                surface.smoothness = saturate(nrg.b*_Smoothness);
                surface.occlusion = 1;
                surface.emission = albedo * _EmissionColor.rgb;
                surface.alpha = 1;
                half3 lit = UniversalFragmentPBR(input,surface).rgb;
                return half4(MixFog(lit,input.fogCoord),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        Pass
        {
            Name "Meta"
            Tags { "LightMode"="Meta" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex MetaVertex
            #pragma fragment MetaFragmentSchool
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
            struct MA { float4 pos:POSITION; float2 uv:TEXCOORD0; float2 uv1:TEXCOORD1; float2 uv2:TEXCOORD2; half4 tint:COLOR; };
            struct MV { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half3 tint:COLOR; };
            MV MetaVertex(MA v)
            {
                MV o;
                o.pos=UnityMetaVertexPosition(v.pos.xyz,v.uv1,v.uv2,unity_LightmapST,unity_DynamicLightmapST);
                o.uv=TRANSFORM_TEX(v.uv,_BaseMap);
                o.tint=v.tint.rgb;
                return o;
            }
            half4 MetaFragmentSchool(MV i):SV_Target
            {
                MetaInput m=(MetaInput)0;
                m.Albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb * _BaseColor.rgb * i.tint * (1.0 - _Metallic);
                return UnityMetaFragment(m);
            }
            ENDHLSL
        }
    }
}
