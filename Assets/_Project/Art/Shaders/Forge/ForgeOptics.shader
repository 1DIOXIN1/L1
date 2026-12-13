Shader "Hidden/REMNANT/Forge Optics"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Forge Optics"
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float4 _Style, _ForgeGrade, _ForgeDetail;
            TEXTURE2D(_ForgeExposure);

            float LuminanceForge(float3 c) { return dot(c,float3(.2126,.7152,.0722)); }
            float Depth(float2 uv) { return LinearEyeDepth(SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture,sampler_CameraDepthTexture,UnityStereoTransformScreenSpaceTex(uv),0).r,_ZBufferParams); }
            half3 Scene(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv,0).rgb; }

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"
            #include "ForgeWater.hlsl"
            float _ForgeHalation, _ForgeCinema;
            float4 _ForgeEffects;
            float _ForgeLampCount;
            float4 _ForgeLampPos[10], _ForgeLampTint[10], _ForgeLampAxis[10];

            // Integrate an approximate soft beam along the visible camera segment.
            float3 Beams(float3 ray, float reach)
            {
                float3 sum = 0;
                int count = min((int)_ForgeLampCount,4+3*(int)_ForgeEffects.z);
                [loop] for(int i=0;i<count;i++)
                {
                    float3 origin = _ForgeLampPos[i].xyz - _WorldSpaceCameraPos;
                    float3 axis = _ForgeLampAxis[i].xyz;
                    float span = min(5.,rsqrt(_ForgeLampPos[i].w)*.4);
                    float projected = dot(origin,ray);
                    if (projected < -span*1.25 || projected > reach+span*1.25) continue;
                    float3 lateral=origin-ray*projected;
                    if(dot(lateral,lateral)>span*span*1.6) continue;
                    float k = dot(axis,ray);
                    float along = clamp((dot(origin,ray)*k-dot(origin,axis))/max(.05,1-k*k),0,span);
                    float3 centre = origin+axis*along;
                    float t = dot(centre,ray);
                    float axisCos=_ForgeLampAxis[i].w;
                    // Integrate scattering through the visible slice of each spotlight.
                    float width=.12+along*clamp(1-axisCos,.18,.52);
                    float halfSpan=min(span,1.5*width*rsqrt(max(.05,1-k*k)));
                    float start=max(0,t-halfSpan), stop=min(reach,t+halfSpan);
                    if(stop<=start || length(centre-ray*t)>width*1.7) continue;
                    int taps=_ForgeEffects.z>1 ? 7 : 2+2*(int)_ForgeEffects.z;
                    float ds=(stop-start)/taps;
                    float beam=0;
                    [loop] for(int j=0;j<taps;j++)
                    {
                        float depth=start+(j+.5)*ds;
                        float3 rel=ray*depth-origin;
                        float h=dot(rel,axis);
                        float radius=.12+max(h,0)*clamp(1-axisCos,.18,.52);
                        float radial=saturate(1-max(0,dot(rel,rel)-h*h)/(radius*radius));
                        beam+=radial*radial*smoothstep(-.05,.14,h)*(1-smoothstep(0,span,h))*exp2(-depth*.033);
                    }
                    float4 tint=_ForgeLampTint[i];
                    sum+=tint.rgb*tint.w*beam*ds*_ForgeEffects.y;
                    if(_ForgeV2.y>0 && beam>0 && t<15)
                    {
                        // Sparse drifting motes anchored in world space within each cone.
                        float3 motePoint=ray*t+_WorldSpaceCameraPos;
                        float3 flow=float3(.035,-.054,.021)*_Time.y;
                        float3 cell=floor((motePoint-flow)*5);
                        float a=WaterHash(cell.xy+cell.z);
                        float3 seed=float3(a,frac(37*a),frac(71*a));
                        float3 centreWS=(cell+.25+seed*.5)/5+flow;
                        centreWS.x+=.018*sin(_Time.y+a*23);
                        float3 offset=centreWS-_WorldSpaceCameraPos;
                        float radius=max(.004,t/_ScaledScreenParams.y);
                        float dust=saturate(1-length(offset-ray*dot(ray,offset))/radius);
                        sum+=tint.rgb*dust*dust*saturate(beam*ds)*5*_ForgeV2.y*saturate((15-t)*.18);
                    }
                }
                return sum*.079;
            }

            // Only trace upward-facing floors. Reject discontinuities and fade
            // near the screen border where the ray no longer has reliable data.
            float3 FloorSSR(float3 p, float3 viewRay, float3 n, float3 baseColor,float wet)
            {
                float3 dir = reflect(viewRay,n);
                float3 start = p + n*.035;
                int steps = _ForgeEffects.z>1 ? 20 : 10;
                float prev = 0;
                [loop] for(int s=1;s<=steps;s++)
                {
                    float q = (float)s/steps;
                    float t = q*(2+10*q);
                    float4 clip = TransformWorldToHClip(start+dir*t);
                    if(clip.w<=0) break;
                    float2 at = ComputeScreenPos(clip).xy/clip.w;
                    if(any(at<=0)||any(at>=1)) break;
                    float delta = clip.w-Depth(at);
                    if(delta>0)
                    {
                        if(delta>t-prev+.24) break;
                        float lo = prev, hi = t;
                        [loop] for (int j=0; j<2+(int)_ForgeEffects.z; j++)
                        {
                            float mid = (lo+hi)*.5;
                            float4 probe = TransformWorldToHClip(start+dir*mid);
                            float2 pt = ComputeScreenPos(probe).xy/probe.w;
                            if(probe.w > Depth(pt)) { hi=mid; at=pt; }
                            else lo=mid;
                        }
                        float2 border = min(at,1-at);
                        float weight = saturate(min(border.x,border.y)*12)*(1-q*q)*smoothstep(.2,1.3,hi);
                        float2 blur = (1+q*4)/_ScaledScreenParams.xy;
                        float3 reflected = Scene(at);
                        if(_ForgeEffects.z>1) reflected = .4*reflected+.15*(Scene(at+blur)+Scene(at-blur)
                            +Scene(at+float2(blur.x,-blur.y))+Scene(at+float2(-blur.x,blur.y)));
                        else reflected=.5*reflected+.25*(Scene(at+blur)+Scene(at-blur));
                        #if defined(UNITY_COLORSPACE_GAMMA)
                            reflected = SRGBToLinear(reflected);
                        #endif
                        float fresnel = .15+.75*Pow4(1-saturate(-dot(viewRay,n)));
                        return lerp(baseColor,min(reflected,1.3),weight*fresnel*lerp(_ForgeEffects.x,1,wet));
                    }
                    prev = t;
                }
                return baseColor;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float2 pixel = rcp(_ScaledScreenParams.xy);
                float z = Depth(uv);
                float3 source = max(Scene(uv),0);
                float luma = LuminanceForge(source);
                float detail = 0, occlusion = 0;
                float3 halo = 0;
                float spread = clamp(_ScaledScreenParams.y * .0045, 2.2, 3.5);
                float radius = clamp(.045 * _ScaledScreenParams.y / max(z,.3), 1.5, 10);
                const float2 axis[4] = {float2(1,0),float2(0,1),float2(.707,.707),float2(.707,-.707)};
                [unroll] for (int i=0;i<4;i++)
                {
                    if(_ForgeEffects.z<.5 && i>=2) continue;
                    float2 offset = pixel * axis[i];
                    float a = z - Depth(uv + offset * radius);
                    float b = z - Depth(uv - offset * radius);
                    // Opposing taps cancel the slope of flat floors and walls.
                    float delta = max(abs(a),abs(b));
                    if(_ForgeGrade.z>0 && (_ForgeEffects.z>1 || (_ForgeEffects.z>.5 && i<2)))
                    {
                        float2 inner = offset*radius*.39;
                        float2 diff = z-float2(Depth(uv+inner),Depth(uv-inner));
                        occlusion += .55*saturate((diff.x+diff.y-.001*z)*24)*(1-smoothstep(.08,.27,max(abs(diff.x),abs(diff.y))));
                    }
                    occlusion += saturate((a+b-.003*z)*13) * (1-smoothstep(.15,.55,delta));
                    float3 left = Scene(uv+offset*1.4), right = Scene(uv-offset*1.4);
                    float mean = LuminanceForge(left+right)*.5;
                    halo += max(0,left-.78)+max(0,right-.78);
                    halo += .42*(max(0,Scene(uv+offset*spread)-.78)+max(0,Scene(uv-offset*spread)-.78));
                    detail += clamp(luma-mean,-.28*luma,.28*luma);
                }
                float3 c = source * (1 + detail*.32*_ForgeGrade.y/max(.012,luma));
                c *= (1 - occlusion*.19*_ForgeGrade.z) * _ForgeGrade.w;
                #if defined(UNITY_COLORSPACE_GAMMA)
                c = SRGBToLinear(c);
                #endif
                float y = LuminanceForge(c);
                float light = smoothstep(.055,.65,y);
                c = lerp(y.xxx,c,.73 + .11*light);
                c *= lerp(float3(.91,.985,1.08),float3(1.055,1.02,.92),light);
                c *= lerp(.69, 1.23, smoothstep(.015,.36,y));
                c += float3(.0015,.002,.003);
                // Soft shoulder retains the colour of lamps and sunlit surfaces.
                c /= 1 + .26*max(0,LuminanceForge(c)-.52);
                c += min(.16,halo*.042);
                // Reuse the surrounding bright samples. Keep cyan lights and the core intact.
                float warmRim = max(0, halo.r - .64 * halo.b);
                float shoulder = 1 - smoothstep(.32, .94, luma);
                c += float3(1,.205,.048) * min(.23,warmRim*.16) * shoulder * _ForgeHalation;
                if(_ForgeV2.z>0 && z>1)
                {
                    float3 flare=0;
                    [unroll] for(int k=1;k<=5;k++)
                    {
                        if(k>2+2*_ForgeEffects.z) continue;
                        float2 dx=float2(pixel.x*k*k*1.6,0);
                        float3 tap=max(0,Scene(uv+dx)-.85)+max(0,Scene(uv-dx)-.85);
                        flare+=tap*saturate(1-k*.16);
                    }
                    c+=min(.13,flare*.062)*_ForgeV2.z;
                }
                if(unity_OrthoParams.w < .5 && (_ForgeEffects.x>0 || _ForgeEffects.y>0 || _ForgeV2.y>0 || _ForgeDetail.z>0))
                {
                    float raw = SampleSceneDepth(uv);
                    #if !UNITY_REVERSED_Z
                        raw = lerp(UNITY_NEAR_CLIP_VALUE,1,raw);
                    #endif
                    float3 p = ComputeWorldSpacePosition(uv,raw,UNITY_MATRIX_I_VP);
                    float3 ray = p-_WorldSpaceCameraPos;
                    float reach = max(.001,length(ray));
                    ray /= reach;
                    // Balanced reconstructs the floor plane instead of requiring a normals prepass.
                    float3 plane=cross(ddy(p),ddx(p));
                    float3 n=plane*rsqrt(max(1e-18,dot(plane,plane)));
                    n*=dot(n,ray)>0 ? -1 : 1;
                    if(_ForgeEffects.z>1 && _ForgeEffects.x>0 && ray.y<-.035 && z<26 && z>.8) n=SampleSceneNormals(uv);
                    if(_ForgeEffects.x>0 && n.y>.93 && ray.y<-.035 && z<26 && z>.8)
                    {
                        float mask = smoothstep(.93,.99,n.y)*(1-smoothstep(15,26,z));
                        float wet=WetPlatform(p);
                        if(wet>0) n.xz+=DropWave(p.xz)*wet*.035;
                        c = lerp(c,FloorSSR(p,ray,normalize(n),c,wet),mask);
                    }
                    if(_ForgeEffects.y>0 || _ForgeV2.y>0) c += Beams(ray,reach);
                    if (_ForgeDetail.z>0)
                    {
                        float dist=min(reach,55);
                        float optical=dist*exp2(-.21*max(0,_WorldSpaceCameraPos.y+ray.y*dist*.5));
                        c=lerp(c,float3(.115,.145,.18),1-exp2(-optical*.024*_ForgeDetail.z));
                    }
                }
                c*=LOAD_TEXTURE2D(_ForgeExposure,int2(0,0)).r;
                float extinction = 1-exp2(-max(z-3,0)*.032);
                float atmosphere = extinction * _ForgeGrade.x * (1-smoothstep(.94,1,z/_ProjectionParams.z));
                c = lerp(c,float3(.17,.205,.24),atmosphere);
                // Separate pools of tungsten light from colder distant architecture.
                if (_ForgeCinema > 0)
                {
                    float lum = LuminanceForge(c);
                    float warm = smoothstep(.015,.16,c.r-c.b)*smoothstep(.055,.38,lum);
                    float farMask = smoothstep(5,28,z)*(1-smoothstep(.86,1,z/_ProjectionParams.z));
                    float shade = 1-smoothstep(.035,.29,lum);
                    float3 grade = c * lerp(float3(.71,.81,.97),float3(1.03,1.02,1.0),1-shade);
                    grade += float3(.003,.005,.009)*shade;
                    grade *= lerp(1.0,float3(1.19,.97,.72),warm);
                    grade = lerp(grade,float3(.079,.122,.18),farMask*(1-warm)*.205);
                    c = lerp(c,grade,_ForgeCinema);
                }
                float2 p = uv*2-1;
                c *= 1-.105*smoothstep(.38,1.95,dot(p,p));
                #if defined(UNITY_COLORSPACE_GAMMA)
                c = LinearToSRGB(c);
                #endif
                return half4(lerp(source,c,_Style.x),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Forge Meter"
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Meter
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            TEXTURE2D(_ForgeHistory);
            float4 _ForgeMeter;
            half4 Meter(Varyings input):SV_Target
            {
                float sum=0, weights=0;
                [loop] for(uint i=0u;i<96u;i++)
                {
                    float2 uv=(float2(i%12u,i/12u)+.5)/float2(12,8);
                    float2 p=uv*2-1;
                    float weight=1/(1+3*dot(p,p));
                    float3 rgb=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv,0).rgb;
                    #if defined(UNITY_COLORSPACE_GAMMA)
                        rgb=SRGBToLinear(max(rgb,0));
                    #endif
                    sum+=weight*log2(clamp(dot(rgb,float3(.2126,.7152,.0722)),.012,1.2));
                    weights+=weight;
                }
                float ev=clamp(log2(.102)-sum/weights,-1.15,1.12)*_ForgeMeter.x;
                float old=log2(max(.01,LOAD_TEXTURE2D(_ForgeHistory,int2(0,0)).r));
                float a=1-exp(-_ForgeMeter.y*(ev>old?1.45:3.1));
                float value=exp2(lerp(old,ev,a));
                return half4(value,value,value,1);
            }
            ENDHLSL
        }
    }
}


