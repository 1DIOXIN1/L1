Shader "REMNANT/School/Distant District"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Window pattern (alpha = room lights)",2D)="white"{}
        _Windows ("Window intensity",Range(0,3)) = 1.15
        _Haze ("Haze",Range(0,2)) = 1
        _Exposure ("Facade brightness",Range(.1,2)) = .88
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+15" }
        Pass
        {
            Name "Skyline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half _Windows;
                half _Haze;
                half _Exposure;
            CBUFFER_END
            struct Vertex
            {
                float4 position : POSITION;
                half3 normal : NORMAL;
                half3 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            struct Interpolators
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 wall : TEXCOORD1;
                half4 fog : TEXCOORD2;
                half2 light : TEXCOORD3;
            };
            // Ordinary UVs tile the curtain wall. The other UV bands pack trim, light strips
            // and obstruction lights so the entire silhouette uses a single SRP pass.
            Interpolators Vert(Vertex i)
            {
                Interpolators o;
                float3 w = TransformObjectToWorld(i.position.xyz);
                o.clip = TransformWorldToHClip(w);
                float3 n = TransformObjectToWorldNormal(i.normal);
                half sun = saturate(dot(n, float3(.82,.24,-.41)));
                half sky = saturate(w.y * .022 + .32);
                half3 tint = half3(.44,.49,.59) + sun * half3(.45,.2,.13);
                o.uv = i.uv;
                float3 v = w - GetCameraPositionWS();
                float d = length(v);
                half sunset = saturate(dot(v/max(d,.01),float3(.88,.16,-.45)));
                half3 fog = lerp(half3(.183,.232,.311),half3(.385,.336,.382),pow(sunset,6)*sky);
                half mist = 1 - exp2(-max(d-9,0.) * .012 * _Haze * (1.33 - sky*.54));
                o.fog = half4(fog,mist);
                half beacon = step(250,i.uv.x);
                half light = step(150,i.uv.x);
                half flash = saturate(10 * (sin(_Time.y*2.88 + floor(w.x*.03))-.65));
                o.light = half2(light,lerp(1.0, .13+flash*1.52, beacon));
                o.wall = half4(i.color * lerp(tint * (.64+sky*.42) * _Exposure,1,light),1-step(50,i.uv.x));
                return o;
            }
            half4 Frag(Interpolators i) : SV_Target
            {
                half4 pane = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
                half3 c = i.wall.rgb * lerp(1,.34+pane.rgb*1.4,i.wall.a);
                half alpha = i.wall.a * pane.a;
                c += (alpha * pane.rgb + i.wall.rgb*i.light.x*(i.light.y-.4)) * _Windows;
                half mist = i.fog.a * (1 - .38*max(i.light.x,alpha));
                return half4(lerp(c,i.fog.rgb,mist),1);
            }
            ENDHLSL
        }
    }
}
