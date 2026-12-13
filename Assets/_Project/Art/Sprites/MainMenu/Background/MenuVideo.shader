Shader "REMNANT/MenuVideo"
{
    Properties { [PerRendererData] _MainTex ("Video", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct V { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(appdata_base input)
            {
                V o;
                o.vertex = UnityObjectToClipPos(input.vertex);
                o.uv = input.texcoord;
                return o;
            }
            fixed4 frag(V i) : SV_Target
            {
                float2 uv = i.uv;
                float2 dist = abs(uv - .5) - .5;
                float edge = max(dist.x,dist.y);
                fixed3 video = tex2D(_MainTex,saturate(uv)).rgb;
                UNITY_BRANCH if (edge < -.035) return fixed4(video,1);
                // Diffuse the nearest edge colours into the unused screen area.
                float2 p = clamp(uv,.045,.955);
                float2 d = float2(.012,.021);
                half3 glow = 0;
                [unroll] for (int j=-2;j<=2;j++)
                {
                    glow += tex2D(_MainTex,p+d*float2(j,0)).rgb;
                    glow += tex2D(_MainTex,p+d*float2(0,j)).rgb;
                }
                glow *= .067 * exp2(-9*max(edge,0));
                return fixed4(lerp(video,glow,smoothstep(-.035,0,edge)),1);
            }
            ENDCG
        }
    }
}
