Shader "REMNANT/School/Drips"
{
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+15" "RenderType"="Transparent"}
  Pass
  {
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off
   Cull Off
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Input {float4 pos:POSITION;float2 uv:TEXCOORD0; float4 data:TEXCOORD1;};
   struct Pixel {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 anim:TEXCOORD1;};
   Pixel Vert(Input v){
    Pixel o;
    float3 p=TransformObjectToWorld(v.pos.xyz);
    float h=v.data.x;
    float t=frac((_Time.y+v.data.y)/(1.54+frac(v.data.y)*1.6))*(1.54+frac(v.data.y)*1.6)-sqrt(h/4.905);
    float mode=v.data.z;
    o.uv=v.uv;
    o.anim=float3(t,mode,saturate((23-distance(p,GetCameraPositionWS()))*.13));
    if(mode>0){
     float a=v.data.w;
     float3 right=UNITY_MATRIX_V[0].xyz;
     if(mode==1){
      float elapsed=t+sqrt(h/4.905);
      p.y+=max(0,h-4.905*elapsed*elapsed)+.065+.065*v.uv.y;
      p+=right*v.uv.x*.009;
      o.anim.z*=step(t,0);
     }else{
      float dt=max(0,t);
      p+=float3(cos(a),0,sin(a))*.63*dt;
      p.y+=max(0,dt*(1.24+.32*sin(4*a)-4.905*dt))+.009+.016*v.uv.y;
      p+=right*v.uv.x*.008;
      o.anim.z*=step(0,t)*saturate(2-8*t);
     }
    }else{p.xz+=v.uv*.64;}
    o.pos=TransformWorldToHClip(p);
    return o;
   }
   half4 Frag(Pixel i):SV_Target{
    float r=length(i.uv);
    float t=i.anim.x;
    if(i.anim.y>.5)return half4(.66,.84,1,i.anim.z*saturate(1-r*r)*.86);
    float shape=r+.08*sin(11*i.uv.x+5*i.uv.y)+.066*cos(16*i.uv.y-4*i.uv.x);
    float pool=saturate((.84-shape)*13);
    float2 w=abs(r-float2(t,t-.163)*.79);
    float ripple=dot(saturate(1-w*51),float2(.7,.36))*saturate(1.17-t)*step(0,t);
    return half4(lerp(half3(.09,.165,.215),half3(.7,.85,.98),saturate(2*ripple)),pool*(.32+ripple)*i.anim.z);
   }
   ENDHLSL
  }
 }
}
