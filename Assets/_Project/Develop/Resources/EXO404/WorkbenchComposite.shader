Shader "REMNANT/WorkbenchComposite"
{
    Properties { [PerRendererData] _MainTex("Texture",2D)="white"{} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct a { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            sampler2D _MainTex;
            v vert(a i) { v o; o.pos=UnityObjectToClipPos(i.vertex);o.uv=i.uv;o.color=i.color;return o; }
            fixed4 frag(v i):SV_Target
            {
                float3 rgb=tex2D(_MainTex,i.uv).rgb;
                // The preview camera's unique magenta clear color is only an offscreen transparency key.
                // No world rendering or gameplay material is modified.
                float key=smoothstep(.07,.46,min(rgb.r,rgb.b)-rgb.g);
                float alpha=1-key;
                if(key>.995) discard; if(key>.08) rgb=saturate((rgb-key*float3(.976,.322,.929))/max(.04,alpha));
                return fixed4(rgb,alpha)*i.color;
            }
            ENDCG
        }
    }
}
