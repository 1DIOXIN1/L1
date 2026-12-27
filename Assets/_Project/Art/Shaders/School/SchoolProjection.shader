Shader "REMNANT/School/Projection"
{
    Properties
    {
        [MainTexture] _BaseMap("Projection",2D)="white" {}
        [HDR][MainColor] _BaseColor("Tint",Color)=(1,1,1,1)
        _Scan("Scan strength",Range(0,1))=0
        _Fault("Failing ballast",Range(0,1))=0
        _Pulse("Pulse",Range(0,1))=0
        _Reflection("View dependent",Range(0,1))=0
        _Spin("Rotation",Float)=0
        _Flow("Flow",Float)=0
        [Enum(UnityEngine.Rendering.BlendMode)] _Target("Destination", Float)=10
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull",Float)=2
        [Toggle] _ZWrite ("Write Depth",Float)=0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Projection"
            ZWrite [_ZWrite]
            Blend SrcAlpha [_Target], One OneMinusSrcAlpha
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float _Scan,_Fault,_Pulse,_Reflection,_Spin,_Flow;
            CBUFFER_END
            struct V {float4 pos:POSITION;float2 uv:TEXCOORD0;half4 tint:COLOR;half3 n:NORMAL;};
            struct O {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 ws:TEXCOORD1;half4 tint:COLOR;half3 n:TEXCOORD2;half fog:TEXCOORD3;};
            O Vert(V v)
            {
                O o;
                o.ws=TransformObjectToWorld(v.pos.xyz);
                o.pos=TransformWorldToHClip(o.ws);
                o.fog=ComputeFogFactor(o.pos.z);
                o.n=TransformObjectToWorldNormal(v.n);
                o.uv=TRANSFORM_TEX(v.uv,_BaseMap);
                o.tint=v.tint*_BaseColor;
                return o;
            }
            half4 Frag(O i):SV_Target
            {
                float t=_Time.y;
                float2 uv=i.uv;
                float seed=dot(floor(i.ws*0.50),float3(2.07,8.35,3.54));
                half3 eye=GetWorldSpaceNormalizeViewDir(i.ws);
                if(_Spin!=0)
                {
                    float s,c;sincos(t*_Spin,s,c);
                    uv=mul(float2x2(c,s,-s,c),uv-.5)+.5;
                }
                uv.x+=t*_Flow;
                half4 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv)*i.tint;
                if(_Scan>0)
                {
                    half rasterInk=cos(i.ws.y*345-t*9.5)*saturate(1.0-fwidth(i.ws.y)*54.0);
                    half sweep=saturate(1.0-abs(frac(.25*i.ws.y-.22*t)-.5)*14);
                    c.rgb*=1+_Scan*(rasterInk*.162+sweep*.31+.045*sin(t*7.7));
                }
                if(_Pulse>0) c.rgb*=1.0+_Pulse*(.52*sin(t*2.56+seed)+.48*cos(t*3.07+seed*3.1));
                if(_Fault>0)
                {
                    half outage=saturate((sin(t*1.63)+cos(t*.81)-1.33)*4)*step(.18,sin(t*41)+sin(t*16.3));
                    c.rgb*=1.0-_Fault*(outage+.03*cos(t*22.2));
                }
                if(_Reflection>0)
                {
                    half rim=1-saturate(abs(dot(eye,normalize(i.n))));
                    c.rgb*=.57+.62*rim;
                    c.a=saturate(c.a+rim*rim*_Reflection);
                }
                c.rgb=MixFog(c.rgb,i.fog);
                return c;
            }
            ENDHLSL
        }
    }
}
