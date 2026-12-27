Shader "REMNANT/School/Edge wear"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Grime, chipped paint, oxide", 2D) = "black" {}
        _Strength ("Coverage", Range(0, 1)) = .77
    }
    SubShader
    {
        Tags { "Queue"="Transparent-60" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            // Use the surface's baked colour. Never light decals independently in dark rooms.
            Blend DstColor Zero
            ZWrite Off
            ColorMask RGB
            Cull Off
            Offset -1,-1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half _Strength;
            CBUFFER_END
            struct V { float4 p : POSITION; float2 uv : TEXCOORD0; half4 col : COLOR; };
            struct O { float4 p : SV_POSITION; float2 uv : TEXCOORD0; half opacity : TEXCOORD1; };
            O Vert(V v)
            {
                O o;
                float3 w = TransformObjectToWorld(v.p.xyz);
                o.p = TransformWorldToHClip(w);
                o.opacity = v.col.r * _Strength * saturate((33 - distance(w,GetCameraPositionWS())) * .073);
                o.uv = v.uv;
                return o;
            }
            half4 Frag(O i) : SV_Target
            {
                half3 mask = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                half3 shift = mask.g*half3(.81,.75,.66)-mask.r*half3(.70,.71,.67)-mask.b*half3(.08,.28,.52);
                return half4(max(.17,1 + i.opacity*shift),1);
            }
            ENDHLSL
        }
    }
}
