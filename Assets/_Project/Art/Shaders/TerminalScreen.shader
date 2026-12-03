Shader "REMNANT/UI/Terminal Screen"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Overlay ("Overlay", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Overlay;
            struct v2f { float4 position:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            v2f vert(appdata_full v)
            {
                v2f o;
                o.position=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy;
                o.color=v.color;
                return o;
            }
            fixed4 frag(v2f i):SV_Target
            {
                float2 uv=i.uv;
                float edges=smoothstep(0,0.10,uv.x)*smoothstep(0,0.16,1-uv.x)
                    *smoothstep(0,0.08,uv.y)*smoothstep(0,0.08,1-uv.y);
                float lines=0.5+0.5*cos(uv.y*1068.14);
                float band=pow(saturate(1-abs(uv.y-frac(_Time.y*0.055))*18),2);
                float flicker=0.985+0.015*sin(_Time.y*7.1);
                if (_Overlay>0.5)
                    return fixed4(0.02,0.12,0.04,edges*(lines*0.13+band*0.05)*i.color.a);
                return fixed4(float3(0.006,0.022,0.011)+band*float3(0.014,0.025,0.016),
                    edges*(0.68+lines*0.045)*flicker*i.color.a);
            }
            ENDCG
        }
    }
}

