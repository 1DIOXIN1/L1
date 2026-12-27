Shader "REMNANT/WorkbenchProjection"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; };
            Varyings vert(Attributes a) { Varyings o; o.world=TransformObjectToWorld(a.positionOS.xyz); o.positionCS=TransformWorldToHClip(o.world); o.normal=TransformObjectToWorldNormal(a.normalOS); return o; }
            half4 frag(Varyings i) : SV_Target
            {
                float3 view=normalize(GetCameraPositionWS()-i.world);
                float edge=pow(1-saturate(dot(normalize(i.normal),view)),2);
                float stripes=step(.73,frac(i.world.y*38.0-_Time.y*1.6));
                half3 col=half3(1,.70,.19)*(0.75+0.65*edge+0.3*stripes);
                return half4(col,saturate(.38+edge*.43+stripes*.22));
            }
            ENDHLSL
        }
    }
}
