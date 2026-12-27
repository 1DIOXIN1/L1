Shader "Remnant/FieldPulse"
{
 Properties { [PerRendererData] _MainTex ("Texture", 2D) = "white" {} _Mode ("Mode",Float)=0 _Fade ("Fade",Float)=1 _Depth ("Depth",Float)=4 }
 SubShader
 {
  Tags { "Queue"="Transparent+30" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Pass
  {
   ZTest [_Depth] Cull Off ZWrite Off Blend One One
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Input {float4 p:POSITION; float2 uv:TEXCOORD0; float4 c:COLOR;};
   struct Var {float4 p:SV_POSITION; float2 uv:TEXCOORD0; float3 n:TEXCOORD1; float3 eye:TEXCOORD2; float4 c:COLOR;};
   float _Mode, _Fade;
   Var vert(Input i){
     Var o; float3 world=TransformObjectToWorld(i.p.xyz);
     o.p=TransformWorldToHClip(world);o.uv=i.uv*2-1;o.c=i.c;
     o.n=mul((float3x3)unity_ObjectToWorld,i.p.xyz);o.eye=_WorldSpaceCameraPos-world;return o;
   }
   float hash(float x){return frac(sin(x*42.13)*13817.43);}
   float noise(float x){return lerp(hash(floor(x)),hash(floor(x)+1),frac(x));}
   half4 frag(Var i):SV_Target{
     float2 p=i.uv;float t=_Time.y;float3 blue=float3(.035,.46,1);
     if(_Mode<.5){
       float r=length(p);
       float energy=.89+.09*sin(t*16)+.07*sin(t*31);
       float3 col=blue*(1-smoothstep(.04,1.,r))*exp(-3*r)*2.5;
       col+=float3(.84,1,1)*exp(-r*r*79)*3;
       col+=blue*exp(-abs(p.y)*75)*(1-smoothstep(.0,.93,abs(p.x)));
       [unroll] for(int j=0;j<4;j++){
         float k=floor(t*(13+j))+j*114.5;
         float a=hash(k)*1.95+j*1.57;
         float2 dir=float2(cos(a),sin(a));
         float x=dot(p,dir),y=dot(p,float2(dir.y,-dir.x));
         float d=abs(y-(noise(13*x+k)+noise(33*x-k)*.4-.7)*(.055+.24*x));
         float mask=smoothstep(.02,.13,x)*(1-smoothstep(.38,.57+hash(k+1)*.26,x));
         col+=mask*(blue*exp(-d*39)+float3(.68,1,1)*exp(-d*210)*2.6);
       }
       return half4(col*energy,0);
     }
     if(_Mode<1.5){
       float3 n=normalize(i.n);float f=1-abs(dot(normalize(i.eye),n));
       float h=abs(n.y+.008*sin(n.x*49+t*14)*sin(n.z*42));
       float ring=exp(-h*55)+.35*exp(-abs(h-.06)*120);
       float ripples=pow(saturate(f),6)*(.35+.65*pow(sin(f*46-t*13),2));
       return half4(_Fade*(blue*(.025+ripples+.85*ring)+float3(.45,.84,1)*exp(-h*320)),0);
     }
     float2 q=abs(p);
     float edge=pow(saturate(dot(q,q)*.53),2.6)+.48*pow(max(q.x,q.y),7);
     float stripe=frac((p.x+p.y*.23)*51);
     float rays=smoothstep(.88,1,stripe)*smoothstep(.72,1,q.x)*noise(floor((p.x+p.y*.23)*51)+t*5);
     float level=_Mode>2.5?edge*.32+rays*.28:edge*(.35+.09*sin(t*9-q.y*6));
     return half4(i.c.rgb*i.c.a*level,0);
   }
   ENDHLSL
  }
 }
}