Shader "REMNANT/Sky/School After Rain"
{
    Properties
    {
        [NoScaleOffset] _Clouds ("Painted light / sky visibility", 2D) = "gray" {}
        _Brightness ("Sky brightness", Range(0, 2)) = .94
        _Heading ("Weather rotation", Range(-180, 180)) = 6
        _Wind ("Upper air speed", Range(0, 2)) = 1
        _Moon ("Moonlight", Range(0, 2)) = 1
        _Ground ("Low haze", Color) = (.17,.23,.31,1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "SchoolSky"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            CBUFFER_START(UnityPerMaterial)
                half4 _Ground;
                float _Brightness, _Heading, _Wind, _Moon;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 view : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.view = v.positionOS.xyz;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 view = normalize(i.view);
                float s,c;
                sincos(radians(_Heading),s,c);
                float3 d = view;
                d.xz = float2(c*view.x+s*view.z,c*view.z-s*view.x);
                float t = _Time.y * _Wind;
                // Drift the cloud deck in horizontal space, keeping the skyline and moon stationary.
                d.xz += max(0,d.y) * float2(.092*sin(.019*t),.17*sin(.023*t+.38));
                d.y *= .865;
                d = normalize(d);
                float2 uv = float2(atan2(d.x,d.z)*.15915494, asin(saturate(d.y))*.63661977);
                float2 dx = ddx(uv), dy = ddy(uv);
                dx.x -= round(dx.x);
                dy.x -= round(dy.x);
                half4 sky = SAMPLE_TEXTURE2D_GRAD(_Clouds,sampler_Clouds,uv,dx,dy);
                half3 col = sky.rgb;

                float3 luna = normalize(float3(.625,.615,.481));
                float3 delta = view - luna;
                float r2 = dot(delta,delta);
                float3 shade = delta - float3(.014,.007,-.023);
                half crescent = (1-smoothstep(.00118,.00135,r2)) * smoothstep(.00114,.00136,dot(shade,shade));
                half halo = .22*exp2(-r2*54) + .11*exp2(-r2*400);
                col += half3(.61,.785,1) * _Moon * (sky.a*crescent*1.63 + halo*(.15+.85*sky.a));
                col = lerp(_Ground.rgb,col,smoothstep(-.044,.056,view.y));
                #ifndef UNITY_COLORSPACE_GAMMA
                col = max(0,col);
                #endif
                return half4(col * _Brightness,1);
            }
            ENDHLSL
        }
    }
}
