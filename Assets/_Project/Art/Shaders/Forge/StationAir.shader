Shader "REMNANT/Station Air"
{
 Properties { _MainTex("Station print atlas",2D)="white"{} }
 SubShader {
 Tags { "Queue"="Transparent+25" "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" }
 Pass {
 Cull Off ZWrite Off Blend One OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
 struct V {float4 p:SV_POSITION; float3 uv:TEXCOORD0; half4 col:COLOR;};
 V Vert(float3 p:POSITION,float3 uv:TEXCOORD0,half4 col:COLOR) {
 V o;o.p=TransformObjectToHClip(p);o.uv=uv;o.col=col;return o;
 }
 half4 Frag(V i):SV_Target {
 float2 q=i.uv.xy*2-1;
 float r=length(q);
 float mode=i.uv.z;
 half4 col=i.col;
 if(mode<.5) {col*=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv.xy);return half4(col.rgb*col.a,col.a);}
 if(mode<1.5) return half4(col.rgb*col.a,col.a);
 float a=saturate(1-r);
 if(mode<2.5) a=pow(a,2.4)*2;
 else if(mode<3.5) a=(1-smoothstep(.02,.105,abs(r-.84)))*(.65+.35*q.y);
 else if(mode<4.5) a=pow(saturate(1-q.x*q.x),3)*smoothstep(0,.08,i.uv.y)*(1-smoothstep(.05,1,i.uv.y));
 else if(mode>5.5) {
    float wave=sin(q.x*7+_Time.y*.61)+sin(q.x*13-q.y*4-_Time.y*.45);
    a=a*a*(.69+.14*wave);
 }
 else a=(1-smoothstep(.1,1,abs(q.x)))*(1-abs(q.y));
 return half4(col.rgb*(a*col.a),0);
 }
 ENDHLSL
 }
 }
}