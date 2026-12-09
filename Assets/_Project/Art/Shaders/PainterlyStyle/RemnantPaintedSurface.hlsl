            // All painterly variation is object anchored: no screen-space smearing or moving noise.
            float4 _RemnantPainterlySurface; // brush strength, world scale, highlight strength, albedo detail
            TEXTURE2D(_RemnantBrushMap); SAMPLER(sampler_RemnantBrushMap);
            TEXTURE2D(_RemnantPaintedAlbedo); SAMPLER(sampler_RemnantPaintedAlbedo);
            float4x4 _RemnantAccentWorldToLocal[10];
            float4 _RemnantAccentTint[10];
            int _RemnantReflectionCount;

            half3 PaintedReflections(float3 world, half3 normal, half3 view, half brush, half small, half response)
            {
                half3 result=0;
                if (response<.01h) return result;
                UNITY_LOOP for (int i=0; i<_RemnantReflectionCount; i++)
                {
                    float4x4 projection=_RemnantAccentWorldToLocal[i];
                    float3 p=mul(projection,float4(world,1)).xyz;
                    if (any(abs(p)>1.0)) continue;
                    half3 axis=SafeNormalize(projection[2].xyz);
                    half face=smoothstep(.15h,.84h,dot(axis,normal));
                    half lightAngle=lerp(1,face,_RemnantAccentTint[i].w);
                    half longitudinal=1.0h-smoothstep(.49h,1.0h,abs(p.x));
                    half across=1.0h-smoothstep(.16h,.95h,abs(p.y+brush*.14h));
                    half depth=1.0h-smoothstep(.42h,1.0h,abs(p.z));
                    half grit=smoothstep(.18h,.74h,.48h+brush*.43h+small*.32h);
                    half viewFactor=lerp(.72h,1.0h,saturate(1.0h-dot(normal,view)));
                    result+=_RemnantAccentTint[i].rgb*longitudinal*across*depth*grit*lightAngle*viewFactor*response;
                }
                return result;
            }

            half Brush(float3 local,half3 n)
            {
                half3 w=pow(abs(n),4);w/=max(dot(w,1.0h),0.001h);
                float scale=_RemnantPainterlySurface.y;
                half x=SAMPLE_TEXTURE2D(_RemnantBrushMap,sampler_RemnantBrushMap,local.zy*scale+float2(.19,.42)).r;
                half y=SAMPLE_TEXTURE2D(_RemnantBrushMap,sampler_RemnantBrushMap,local.xz*scale+float2(.51,.13)).r;
                half z=SAMPLE_TEXTURE2D(_RemnantBrushMap,sampler_RemnantBrushMap,local.xy*scale).r;
                return (dot(half3(x,y,z),w)-0.50h)*3.2h;
            }
            void PaintedLight(Light light,half3 n,half3 view,half roughness,half stroke,
                inout half3 diffuse,inout half3 specular)
            {
                half ndl=saturate(dot(n,light.direction));
                // Broad, slightly irregular light shapes instead of perfectly smooth PBR highlights.
                half shaped=smoothstep(.02h,.93h,ndl+stroke*.10h);
                shaped=lerp(ndl,shaped,.55h);
                half attenuation=light.distanceAttenuation*light.shadowAttenuation;
                diffuse+=light.color*shaped*attenuation;
                half nh=saturate(dot(n,SafeNormalize(light.direction+view)));
                half lobe=pow(nh,lerp(48.0h,12.0h,roughness));
                half highlight=smoothstep(.27h,.60h,lobe+stroke*.12h);
                specular+=light.color*highlight*attenuation*ndl;
            }

            half4 RemnantGraphicFragment(InputData inputData,SurfaceData surfaceData,float2 uv)
            {
                float3 local=TransformWorldToObject(inputData.positionWS);
                half3 localNormal=TransformWorldToObjectNormal(inputData.normalWS);
                half stroke=clamp(Brush(local,localNormal),-1.0h,1.0h);
                half broad=Brush(local*.27+float3(2.4,1.1,.8),localNormal);
                half small=Brush(local*3.0+float3(.3,1.7,.5),localNormal);
                half amount=_RemnantPainterlySurface.x;
                half3 n=NormalizeNormalPerPixel(inputData.normalWS);
                half4 mask=CalculateShadowMask(inputData);
                AmbientOcclusionFactor ao=CreateAmbientOcclusionFactor(inputData,surfaceData);
                Light main=GetMainLight(inputData,mask,ao);
                MixRealtimeAndBakedGI(main,n,inputData.bakedGI);
                half3 direct=0, specular=0;
                PaintedLight(main,n,inputData.viewDirectionWS,1.0h-surfaceData.smoothness,stroke*amount,direct,specular);
                #if defined(_ADDITIONAL_LIGHTS)
                    uint pixelLightCount=GetAdditionalLightsCount();
                    #if USE_FORWARD_PLUS
                    for(uint lightIndex=0;lightIndex<min(URP_FP_DIRECTIONAL_LIGHTS_COUNT,MAX_VISIBLE_LIGHTS);lightIndex++)
                    {
                        FORWARD_PLUS_SUBTRACTIVE_LIGHT_CHECK
                        Light light=GetAdditionalLight(lightIndex,inputData,mask,ao);
                        PaintedLight(light,n,inputData.viewDirectionWS,1.0h-surfaceData.smoothness,stroke*amount,direct,specular);
                    }
                    #endif
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light light=GetAdditionalLight(lightIndex,inputData,mask,ao);
                        PaintedLight(light,n,inputData.viewDirectionWS,1.0h-surfaceData.smoothness,stroke*amount,direct,specular);
                    LIGHT_LOOP_END
                #endif
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    direct+=inputData.vertexLighting;
                #endif
                half3 average=SAMPLE_TEXTURE2D_LOD(_BaseMap,sampler_BaseMap,float2(.5,.5),12).rgb*_BaseColor.rgb;
                #if defined(_REMNANT_PAINTED_ALBEDO) || defined(_REMNANT_PAINTED_MASONRY)
                    // Use the painted map at every setting. At low detail, larger mips
                    // retain the palette and broad tile shapes while suppressing chips and grain.
                    half detail=saturate(_RemnantPainterlySurface.w);
                    float mipBias=(1.0-detail)*(1.0-detail)*5.5;
                    half3 painted=SAMPLE_TEXTURE2D_BIAS(_RemnantPaintedAlbedo,sampler_RemnantPaintedAlbedo,uv,mipBias).rgb;
                    half3 paintedAverage=SAMPLE_TEXTURE2D_LOD(_RemnantPaintedAlbedo,sampler_RemnantPaintedAlbedo,float2(.5,.5),12).rgb;
                    half3 albedo=lerp(paintedAverage,painted,lerp(.30h,1.0h,detail))*_BaseColor.rgb;
                    #if defined(_REMNANT_PAINTED_MASONRY)
                    // The stone map supplies pigment. The original joints follow the curved masonry UVs.
                    const half3 luma=half3(.2126h,.7152h,.0722h);
                    half relative=dot(surfaceData.albedo,luma)/max(dot(average,luma),.01h);
                    albedo*=lerp(1.0h,lerp(.42h,1.0h,smoothstep(.35h,.94h,relative)),lerp(.64h,1.0h,detail));
                    #endif
                    // Let the authored material carry the marks. Keep only the broad pigment breakup.
                    amount*=.36h;
                #else
                    half3 albedo=lerp(average,surfaceData.albedo,_RemnantPainterlySurface.w);
                #endif
                // Pigment variations tint the surface, rather than adding a gray noise overlay.
                albedo*=1.0h+(stroke*.25h+broad*.17h+small*.07h)*amount;
                half3 pigmentColor=lerp(half3(.74h,.90h,1.10h),half3(1.13h,1.00h,.83h),saturate(stroke*1.3h+broad*.8h+.5h));
                albedo*=lerp(half3(1,1,1),pigmentColor,amount*.65h);
                albedo=pow(max(albedo,.001h),.92h);
                half3 light=max(inputData.bakedGI,0.0h)*surfaceData.occlusion*.75h+direct;
                half lum=dot(light,half3(.2126h,.7152h,.0722h));
                half pigment=stroke*amount*.07h;
                half middle=smoothstep(.12h+pigment,.68h+pigment,lum);
                half key=smoothstep(.72h+pigment,1.65h+pigment,lum);
                half value=lerp(.27h,1.00h,middle);
                value=lerp(value,1.75h,key);
                half3 palette=lerp(half3(.40h,.59h,.71h),half3(.84h,.89h,.91h),middle);
                palette=lerp(palette,half3(1.10h,.92h,.78h),key);
                half3 lightTint=lerp(half3(1,1,1),light/max(lum,.015h),.32h);
                half3 color=albedo*palette*value*lightTint;
                // Colored reflected light stays in the shadows; it never becomes a white rim.
                half grazing=pow(1.0h-saturate(dot(n,inputData.viewDirectionWS)),3.0h);
                color+=albedo*half3(.035h,.060h,.085h)*grazing*(1.0h-key)*surfaceData.occlusion;
                half breakup=smoothstep(.15h,.82h,.52h+stroke*.83h+small*.28h);
                half glaze=smoothstep(.25h,.55h,surfaceData.smoothness);
                color+=specular*(.025h+.13h*glaze+.33h*surfaceData.metallic)*breakup*_RemnantPainterlySurface.z;
                half coating=saturate(surfaceData.metallic*1.6h+smoothstep(.31h,.53h,surfaceData.smoothness)*.78h);
                color+=PaintedReflections(inputData.positionWS,n,inputData.viewDirectionWS,stroke,small,coating);
                color+=surfaceData.emission;
                return half4(color,surfaceData.alpha);
            }
            #define UniversalFragmentPBR(data, surface) RemnantGraphicFragment(data, surface, input.uv)
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            #undef UniversalFragmentPBR
