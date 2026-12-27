Shader "Remnant/EMP Shutdown"
{
 SubShader
 {
  Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Pass
  {
   ZWrite Off ZTest LEqual Offset -1,-1 Blend One OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float4 _Outage; // world bottom, inverse height, elapsed, remaining
   struct V {float4 pos:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1;};
   V vert(float4 p:POSITION,float3 n:NORMAL)
   {
    V o;
    o.world=TransformObjectToWorld(p.xyz);
    o.pos=TransformWorldToHClip(o.world);
    o.normal=TransformObjectToWorldNormal(n);
    return o;
   }
   half4 frag(V i):SV_Target
   {
    float h=saturate((i.world.y-_Outage.x)*_Outage.y);
    float up=1-smoothstep(0,.39,_Outage.w);
    float cut=1.1-1.25*saturate(_Outage.z/.49);
    float front=cut+up*1.27;
    float rim=1-saturate(dot(normalize(i.normal),normalize(_WorldSpaceCameraPos-i.world)));
    float cells=floor(i.world.x*18)+floor(i.world.z*18)*17;
    float err=frac(sin(cells*7.2+floor(_Outage.z*22))*843.29);
    float d=h-front+(err-.5)*.046;
    float band=exp2(-abs(d)*125)+.21*exp2(-abs(d)*21);
    float slits=.72+.28*cos(h*248);
    float pulse=saturate(1-_Outage.z*6);
    float3 tint=lerp(float3(.06,.68,1.3),float3(1,.32,.045),step(.001,up));
    float3 light=tint*(band*slits*(.62+rim)+pulse*(.12+rim*rim));
    float shut=smoothstep(-.05,.05,d);
    return half4(light+shut*float3(.002,.006,.009),shut*.085);
   }
   ENDHLSL
  }
 }
}