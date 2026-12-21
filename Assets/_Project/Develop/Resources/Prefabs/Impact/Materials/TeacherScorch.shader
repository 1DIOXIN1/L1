Shader "REMNANT/VFX/TeacherScorch"
{
    Properties
    {
        _MainTex ("Scorch masks", 2D) = "white" {}
        _Heat ("Heat", Range(0,1)) = 0
        _EdgeFade ("Segment blend", Float) = .2
        _SurfaceKind ("Surface", Float) = 0
        _Particle ("Particle mode", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent+12" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ScorchForward"
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half4 color : COLOR; };
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _Heat;
                float _EdgeFade;
                float _SurfaceKind;
                float _Particle;
            CBUFFER_END

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float Hash(float3 v)
            {
                v = frac(v * .1031);
                v += dot(v, v.yzx + 33.33);
                return frac((v.x + v.y) * v.z);
            }

            float Noise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3 - 2 * f);
                float a = lerp(Hash(i), Hash(i + float3(1,0,0)), f.x);
                float b = lerp(Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)), f.x);
                float c = lerp(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), f.x);
                float d = lerp(Hash(i + float3(0,1,1)), Hash(i + float3(1,1,1)), f.x);
                return lerp(lerp(a,b,f.y), lerp(c,d,f.y), f.z);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                if (_Particle > .5)
                {
                    float d = length((i.uv - .5) * 2);
                    float a = 1 - smoothstep(.16, 1, d);
                    return half4(i.color.rgb * lerp(2.2, 6.0, a), a * i.color.a);
                }

                half4 m = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float coarse = Noise(i.positionWS * 94);
                float fine = Noise(i.positionWS * 265 + 13.7);
                float cell = Noise(i.positionWS * 41);
                float metal = 1 - step(.25, abs(_SurfaceKind - 2));
                float wood = 1 - step(.25, abs(_SurfaceKind - 4));
                float debris = smoothstep(.57, .81, fine * .65 + coarse * .35);
                float soot = m.r * (.41 + .43 * coarse) * (.8 + .2 * m.b);
                float charBody = smoothstep(.17, .9, m.a) * (.61 + .39 * fine);
                float pits = smoothstep(.58, .92, fine) * m.a;
                float3 rim = lerp(float3(.107,.067,.042), float3(.075,.070,.062), metal);
                rim = lerp(rim, float3(.123,.057,.028), wood);
                float3 coal = lerp(float3(.046,.036,.027), float3(.105,.081,.054), pits);
                float3 rgb = lerp(rim, coal, charBody);
                rgb += debris * m.r * float3(.054,.043,.033);
                rgb *= lerp(.69, 1.15, coarse * .56 + m.b * .44);

                float heat = saturate(_Heat);
                float ember = smoothstep(.17, .50, cell + heat * .46) *
                              smoothstep(.34 - heat * .24, .81, .54 * coarse + .46 * fine);
                float glow = m.g * heat * (.20 + 1.12 * ember);
                float halo = m.a * heat * heat * (.12 + .25 * coarse);
                float flare = (.84 + .16 * sin(_Time.y * 22 + cell * 15)) * heat;
                rgb += float3(3.2,.19,.024) * glow * flare;
                rgb += float3(1.05,.072,.012) * halo;
                rgb += float3(3.2,1.28,.27) * m.g * glow * heat * heat * smoothstep(.57,.84,fine);
                float alpha = saturate(max(soot, charBody * .81) + glow * .32);
                float weight = saturate(min(i.uv.x, 1 - i.uv.x) / max(.001, _EdgeFade));
                // Adjacent stamps add optical density, not opacity, so their shared edges do not form bands.
                alpha = 1 - pow(max(.001, 1 - alpha), weight);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
