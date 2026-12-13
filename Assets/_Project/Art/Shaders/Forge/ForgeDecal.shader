Shader "REMNANT/Forge Wear Decal"
{
    Properties {
        _Ink("Tint and density", Color) = (.28,.21,.15,.45)
        _Kind("0 Stain, 1 Scuffs, 2 Runoff", Float) = 0
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-100" "RenderType"="Transparent" }
        Pass {
            Blend DstColor Zero
            ZWrite Off
            Offset -1,-1
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Ink;
                float _Kind;
            CBUFFER_END
            struct V {float4 p:SV_POSITION; float2 uv:TEXCOORD0;};
            V Vert(float3 p:POSITION,float2 uv:TEXCOORD0) {
                V o; o.p=TransformObjectToHClip(p);o.uv=uv;return o;
            }
            float Hash(float2 p) {
                float3 a=frac(p.xyx*float3(.1031,.103,.0973));
                a+=dot(a,a.yzx+33.33);
                return frac((a.x+a.y)*a.z);
            }
            float Noise(float2 uv) {
                float2 p=floor(uv), f=frac(uv);
                f=f*f*(3-2*f);
                return lerp(lerp(Hash(p),Hash(p+float2(1,0)),f.x),
                    lerp(Hash(p+float2(0,1)),Hash(p+1),f.x),f.y);
            }
            half4 Frag(V i):SV_Target {
                float2 p=i.uv*2-1;
                float2 uv=i.uv+frac(GetObjectToWorldMatrix()._m03_m23*.37);
                float edge=1-smoothstep(.72,1,max(abs(p.x),abs(p.y)));
                float grain=lerp(Noise(uv*96),.5,smoothstep(.35,1.8,length(fwidth(uv*96))));
                float patch=Noise(uv*6)*.6+Noise(uv*18)*.28+grain*.12;
                float d=length(p)+1.1*(patch-.5);
                float mask=(1-smoothstep(.34,.72,d))*(.14+grain*.38)
                          + .16*(1-smoothstep(0,.065,abs(d-.55)));
                if(_Kind>.5) {
                    float streaks=Noise(uv*float2(73,5));
                    mask=smoothstep(.47,.85,streaks)*smoothstep(.3,.72,patch)*(1-smoothstep(.3,1,length(p)));
                }
                if(_Kind>1.5) {
                    float run=.65*Noise(uv*float2(42,1.4))+.35*Noise(uv*float2(8,1));
                    mask=smoothstep(.33,.9,run+p.y*.34+patch*.25-.17)*(.29+grain*.41)*(1-smoothstep(.55,1,abs(p.x)));
                }
                return half4(lerp(float3(1,1,1),_Ink.rgb,saturate(edge*mask*_Ink.a)),1);
            }
            ENDHLSL
        }
    }
}