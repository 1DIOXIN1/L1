#ifndef REMNANT_FORGE_WATER
#define REMNANT_FORGE_WATER
float4 _ForgeV2;
float WaterHash(float2 v)
{
    float3 q=frac(v.xyx*float3(.1031,.103,.0973));
    q+=dot(q,q.yzx+33.33);
    return frac((q.x+q.y)*q.z);
}
float WaterNoise(float2 p)
{
    float2 i=floor(p),f=frac(p);
    f=f*f*(3-2*f);
    return lerp(lerp(WaterHash(i),WaterHash(i+float2(1,0)),f.x),
                lerp(WaterHash(i+float2(0,1)),WaterHash(i+1),f.x),f.y);
}
// Station leaks and damp patches follow the platform, independent of UV islands.
float WetPlatform(float3 p)
{
    if(_ForgeV2.x<=0 || abs(p.y-.0113)>.022 || p.z>-.4 || p.z< -11.92) return 0;
    float2 q=p.xz;
    float d=min(length((q-float2(14.55,-6.85))*float2(.47,1.3)),
                length((q-float2(10,-9.6))*float2(.35,1.13)));
    d=min(d,length((q-float2(20.8,-5.3))*float2(.55,.78)));
    d=min(d,length((q-float2(3.2,-4.65))*float2(.55,1.15)));
    if(d>1.55) return 0;
    float contour=WaterNoise(q*1.9)*.74+WaterNoise(q*7)*.32+WaterNoise(q*21)*.11;
    return _ForgeV2.x*(1-smoothstep(.43,.64,d+contour-.58));
}
float2 DropWave(float2 p)
{
    float2 cell=floor(p);
    float seed=WaterHash(cell);
    float age=frac(_Time.y*.64+seed*9);
    float2 v=frac(p)-.5+(float2(seed,frac(seed*27))-.5)*.24;
    float r=length(v);
    float t=r-age*.36;
    return v/max(.01,r)*sin(t*115)*saturate(1-abs(t)*15)*(1-age)*smoothstep(0,.1,age);
}
#endif