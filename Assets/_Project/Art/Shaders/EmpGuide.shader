Shader "Remnant/EMP Guide"
{
 Properties
 {
  _Mode ("Path / field / contact / target", Float) = 0
  [Enum(UnityEngine.Rendering.CompareFunction)] _Depth ("Depth",Float)=4
  [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull",Float)=0
 }
 SubShader
 {
  Tags { "Queue"="Transparent+50" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "DisableBatching"="True" }
  Pass
  {
   Cull [_Cull] ZWrite Off ZTest [_Depth] Blend One OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float _Mode;
   CBUFFER_END
   struct V {float4 pos:SV_POSITION; float2 uv:TEXCOORD0;};
   V vert(float4 p:POSITION,float2 uv:TEXCOORD0)
   {
    V o;o.pos=TransformObjectToHClip(p.xyz);o.uv=uv;return o;
   }
   float stroke(float d,float w,float aa){return 1-smoothstep(w,w+aa,abs(d));}
   half4 frag(V i):SV_Target
   {
    float t=_Time.y;
    float3 cyan=float3(.035,.68,1.15), ice=float3(.65,1.25,1.45);
    float2 p=i.uv*2-1;
    if(_Mode<.5)
    {
     float x=i.uv.x;
     float a=abs(p.y);
     float phase=frac(x*.73-t*1.35);
     float dash=1-smoothstep(.22,.31,abs(phase-.5));
     float head=smoothstep(.24,.77,phase)*dash;
     float spine=1-smoothstep(.1,.26,a);
     float falloff=saturate(1-a);
     float fade=smoothstep(.12,.75,x);
     float pulse=1-smoothstep(.04,.18,abs(phase-.65));
     float halo=falloff*falloff*(.26+dash*.47);
     float3 tracer=spine*(.22+head*1.28)*ice+cyan*(halo+pulse*falloff*.64);
     return half4(tracer*fade,fade*(1-smoothstep(.44,1.,a))*.82);
    }
    if(_Mode<1.5)
    {
     float2 uv=i.pos.xy/_ScaledScreenParams.xy;
     float depth=SampleSceneDepth(uv);
     #if !UNITY_REVERSED_Z
      depth=lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
     #endif
     float3 world=ComputeWorldSpacePosition(uv,depth,UNITY_MATRIX_I_VP);
     float3 q=TransformWorldToObject(world)*2;
     float r=length(q);
     float aa=clamp(fwidth(r),.001,.018);
     float edge=stroke(r-.988,.005,aa);
     float inner=stroke(r-.952,.0015,aa);
     float2 axis=abs(q.xz);
     float tick=frac(atan2(q.z,q.x+.00001)*15.27887+.5);
     float marks=stroke(tick-.5,.04,.055)*step(.912,r)*step(r,.974);
     float anchors=stroke(min(axis.x,axis.y),.016,aa)*step(.87,r)*step(r,.99);
     float scan=frac(t*.76);
     float sweep=stroke(r-scan,.005,.024)*sin(scan*3.14159);
     float inside=1-smoothstep(.988,1,r);
     float grid=1-smoothstep(.01,.042,min(abs(frac(world.x*2)-.5),abs(frac(world.z*2)-.5)));
     float beam=edge*.89+inner*.46+marks*.56;
     float3 color=cyan*(beam+inside*(.085+.045*grid+.17*sweep+.25*exp(-abs(r-.99)*35)))+ice*(anchors*.83+edge*.26);
     return half4(color,saturate(.17*inside+beam*.65+anchors*.5));
    }
    float d=length(p);
    if(_Mode<2.5)
    {
     float gap=step(.16,min(abs(p.x),abs(p.y)));
     float ret=stroke(d-.61,.047,.045)*gap+stroke(d-.81,.012,.046)*(1-gap);
     float dotMask=1-smoothstep(.105,.18,d);
     return half4(ice*(ret+dotMask)+cyan*exp(-d*4)*.7,saturate(ret+dotMask+.28*(1-smoothstep(.45,.82,d))));
    }
    // Diamond and cut-out lightning bolt, with a dark backing for bright scenes.
    float diamond=abs(p.x)+abs(p.y);
    float border=stroke(diamond-.86,.044,.055);
    float face=1-smoothstep(.78,.93,diamond);
    float bolt=step(-.54,p.y)*step(p.y,.54)*stroke(p.x-p.y*.48+(p.y>0?.11:-.11),.102,.045);
    bolt=max(bolt,stroke(p.y,0.04,.025)*step(abs(p.x),.22));
    return half4(float3(.006,.026,.05)*face+cyan*border*(.84+.16*sin(6*t))+ice*bolt,saturate(.9*face+border));
   }
   ENDHLSL
  }
 }
}