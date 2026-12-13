using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace _Project.Develop.Runtime.Rendering
{
    [DisallowMultipleComponent]
    public sealed class MetroAmbience : MonoBehaviour
    {
        public Material atlas;
        public Transform[] cables, signs;
        [Header("Intervals in seconds (0 = off)")]
        [Min(0)] public float patrolInterval=24, emergencyInterval=85, dripInterval=2.4f;
        [Range(0,2)] public float sway=1, draft=1, embers=1, panelLights=1;
        public bool posters=true, prints=true;
        public float detailRange=22;
        static readonly Vector3[] Leaks={new(14.55f,.015f,-6.85f),new(10,.015f,-9.6f),new(20.8f,.015f,-5.3f),new(3.2f,.015f,-4.65f)};
        static readonly Vector3[] Windows={new(25.01f,18,40.75f),new(25.01f,18,52.75f),new(-4.72f,18,40.78f),new(-4.72f,18,52.78f),new(1.14f,18,58.61f),new(19.14f,18,58.61f)};
        readonly List<Vector3> pos=new(1700), uv=new(1700);
        readonly List<Color> colors=new(1700);
        readonly List<int> indices=new(2550);
        Vector3 eye,right,up;
        Mesh mesh;
        GameObject batch;
        Light spot,alarm;
        Camera viewer;
        float time, nextPass, nextAlarm, passStart=-100, alarmStart=-100;
        int window=-1,previousWindow=-1;
        Vector3 alarmPos;
        Vector3[] origins;
        Quaternion[] rotations;
        int Total => cables.Length+signs.Length;
        Transform Part(int i)=>i<cables.Length?cables[i]:signs[i-cables.Length];
        static float Hash(int i)=>Mathf.Repeat(Mathf.Sin(i*23.87f)*1428.3f,1);
        static Color Cold=>new(.51f,.82f,1.1f,1);
        static Color Fire=>new(1.8f,.48f,.075f,1);
        static readonly Vector3 X=Vector3.right,Y=Vector3.up,Z=Vector3.forward;

        Light Lamp(string label,LightType type,Color color,float radius)
        {
            var obj=new GameObject(label){hideFlags=HideFlags.DontSave};
            obj.transform.SetParent(batch.transform,false);
            var light=obj.AddComponent<Light>();
            light.type=type;light.range=radius;light.color=color;light.enabled=false;
            light.renderMode=LightRenderMode.ForcePixel;
            return light;
        }

        [Header("Air and distant tremors")]
        [Range(0,1)] public float wind=.8f, railMist=.64f, condensation=.65f, tremor=.55f;
        [Min(0)] public float rumbleInterval=100;
        float gust, pulse, nextRumble, impactTime=-100;
        AudioSource thunder;
        AudioClip rumble;
        Renderer canvas;
        MaterialPropertyBlock fabricBlock;
        int fabricIndex=-1;
        static readonly int Cloth=Shader.PropertyToID("_MetroCloth");
        static readonly int Wind=Shader.PropertyToID("_MetroWind");
        Gameplay.Features.Main.Characters.PlayerCharacter.PlayerCamera playerView;

        void PrepareAir()
        {
            nextRumble=time+Random.Range(32f,58f);
            var tent=GameObject.Find("Camp_tent_storm_fly_frame_and_tied_entrance");
            if(tent && tent.TryGetComponent(out canvas))
            {
                var materials=canvas.sharedMaterials;
                for(int i=0;i<materials.Length;i++)
                {
                    if(!materials[i] || !materials[i].name.StartsWith("Faded_canvas"))continue;
                    fabricBlock=new MaterialPropertyBlock();
                    fabricIndex=i;
                    canvas.GetPropertyBlock(fabricBlock,i);
                    fabricBlock.SetFloat(Cloth,1);
                    canvas.SetPropertyBlock(fabricBlock,i);
                    break;
                }
            }
            thunder=batch.AddComponent<AudioSource>();
            thunder.playOnAwake=false;
            thunder.spatialBlend=.22f;
            thunder.dopplerLevel=0;
            thunder.minDistance=10;
            const int hz=16000;
            var samples=new float[hz*4];
            var rand=new System.Random(404);
            float low=0;
            for(int i=0;i<samples.Length;i++)
            {
                float t=i/(float)hz;
                low+=.061f*((float)rand.NextDouble()*2-1-low);
                float body=Mathf.Sin(6.283f*(44*t+4*(1-Mathf.Exp(-9*t))))+.56f*Mathf.Sin(6.283f*71*t);
                float envelope=Mathf.Min(1,t*38)*Mathf.Exp(-1.45f*t);
                samples[i]=Mathf.Clamp((.33f*body+low*1.55f)*envelope,-.97f,.97f);
            }
            rumble=AudioClip.Create("Tunnel resonance",samples.Length,1,hz,false);
            rumble.SetData(samples,0);
        }

        [ContextMenu("Preview distant rumble in Play Mode")]
        void CallRumble()=>nextRumble=time;

        void Air()
        {
            if(rumbleInterval>0 && time>=nextRumble)
            {
                nextRumble=time+Mathf.Max(12,rumbleInterval*Random.Range(.76f,1.3f));
                impactTime=time;
                thunder.pitch=Random.Range(.89f,1.04f);
                thunder.PlayOneShot(rumble,.46f);
                if(!playerView)playerView=viewer.GetComponentInParent<Gameplay.Features.Main.Characters.PlayerCharacter.PlayerCamera>();
                if(playerView)playerView.AddStationImpulse(tremor);
            }
            float age=time-impactTime;
            pulse=age<4?Mathf.Exp(-age*1.6f)*Mathf.Sin(age*23):0;
            gust=wind*(.16f+.84f*Mathf.SmoothStep(0,1,Mathf.PerlinNoise(.21f*time,7.3f)*2-.55f));
            Shader.SetGlobalFloat(Wind,eye.y<10?gust:0);
            if(age<3 && eye.y<8)
            {
                for(int i=0;i<cables.Length;i++)
                {
                    if(!cables[i] || !Near(origins[i]))continue;
                    for(int j=0;j<20;j++)
                    {
                        float t=age-Hash(j+8)*.68f;
                        if(t<=0||t>=2)continue;
                        Vector3 p=origins[i]+Y*(.3f-.86f*t*t)+Z*(Hash(j)*2-1)+X*(Hash(j+6)-.5f+t*.26f);
                        Quad(p,right*.012f,up*.016f,new Color(.73f,.62f,.48f,.65f*(1-t*.5f)));
                    }
                }
            }
            if(eye.y>12)
            {
                if(condensation<=0)return;
                for(int i=0;i<Windows.Length;i++)
                {
                    Vector3 p=Windows[i];
                    if((p-eye).sqrMagnitude>100)continue;
                    Vector3 normal=i<2?X:i<4?-X:Z;
                    Vector3 side=Vector3.Cross(normal,Y);
                    for(int j=0;j<34;j++)
                    {
                        float t=Mathf.Repeat(time*(.019f+.027f*Hash(j))+Hash(j+30),1);
                        Vector3 bead=p-normal*.21f+side*(Hash(j+53)*2.95f-1.475f)+Y*(1.12f-2.85f*t);
                        float a=condensation*Mathf.Sin(t*Mathf.PI);
                        Quad(bead,side*.012f,Y*.022f,new Color(.65f,.82f,.91f,a*.62f),5);
                        Quad(bead+Y*.114f,side*.006f,Y*.119f,new Color(.45f,.68f,.84f,a*.185f),5);
                    }
                }
                return;
            }
            for(int i=0;i<14;i++)
            {
                Vector3 p=new(-5+i*2.35f+.8f*Mathf.Sin(time*.27f+i),-.43f+.09f*Mathf.Sin(time*.51f+i),-13.6f+Hash(i)*1.6f);
                if(!Near(p)||railMist<=0)continue;
                Quad(p,X*3.1f,Y*.68f,new Color(.38f,.54f,.69f,railMist*.23f),6);
            }
            if(gust<.08f)return;
            for(int i=0;i<52;i++)
            {
                float t=Mathf.Repeat(time*(.19f+.12f*Hash(i+8))+Hash(i),1);
                Vector3 p=i<26?new Vector3(23-12*t,.17f+Hash(i)*.97f,-11.3f+Hash(i+12)*1.7f):
                    new Vector3(7.7f+Hash(i+9)*4.7f,.12f+Hash(i)*.96f,-5*t);
                if(!Near(p))continue;
                p.y+=.23f*Mathf.Sin(7*t+i);
                Glow(p,.019f,Cold,.28f*gust*Mathf.Sin(t*Mathf.PI));
            }
        }

        void Init()
        {
            if(batch) return;
            batch=new GameObject("Station FX | live"){hideFlags=HideFlags.DontSave};
            batch.transform.SetParent(transform,false);
            mesh=new Mesh{name="Station FX batch",hideFlags=HideFlags.DontSave};mesh.MarkDynamic();
            batch.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=batch.AddComponent<MeshRenderer>();renderer.sharedMaterial=atlas;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            spot=Lamp("Patrol | arc lamp",LightType.Spot,new Color(.53f,.78f,1),16);
            spot.spotAngle=24;spot.innerSpotAngle=13;spot.shadows=LightShadows.Soft;spot.shadowStrength=.91f;
            alarm=Lamp("Emergency | beacon",LightType.Point,new Color(1,.038f,.009f),7);
            origins=new Vector3[Total];rotations=new Quaternion[Total];
            for(int i=0;i<Total;i++)if(Part(i)){origins[i]=Part(i).position;rotations[i]=Part(i).rotation;}
            nextAlarm=time+Random.Range(18,34);
            PrepareAir();
        }
        void OnDisable()
        {
            if(!batch)return;
            for(int i=0;i<Mathf.Min(Total,origins.Length);i++)if(Part(i))Part(i).SetPositionAndRotation(origins[i],rotations[i]);
            Shader.SetGlobalFloat(Wind,0);
            if(canvas && fabricIndex>=0){fabricBlock.SetFloat(Cloth,0);canvas.SetPropertyBlock(fabricBlock,fabricIndex);}
            if(rumble){if(Application.isPlaying)Destroy(rumble);else DestroyImmediate(rumble);}
            batch.SetActive(false);
            if(Application.isPlaying){Destroy(batch);Destroy(mesh);}
            else{DestroyImmediate(batch);DestroyImmediate(mesh);}
            batch=null;
        }
        void LateUpdate()
        {
            if(!viewer || !viewer.isActiveAndEnabled)
            {
                viewer=Camera.main;
                foreach(var cam in Camera.allCameras)
                {
                    if(cam.targetTexture || cam.orthographic || cam.cameraType!=CameraType.Game) continue;
                    if(!viewer) viewer=cam;
                    if(cam.TryGetComponent<AudioListener>(out var listener) && listener.enabled){viewer=cam;break;}
                }
            }
            if(!viewer)return;
            Init();time+=Time.deltaTime;
            RenderAt(viewer);
        }
        void Quad(Vector3 p,Vector3 x,Vector3 y,Color c,int kind=1,float u=0,float v=0,float w=1,float h=1)
        {
            int k=pos.Count;
            pos.Add(p-x-y);pos.Add(p+x-y);pos.Add(p+x+y);pos.Add(p-x+y);
            uv.Add(new(u,v,kind));uv.Add(new(u+w,v,kind));uv.Add(new(u+w,v+h,kind));uv.Add(new(u,v+h,kind));
            for(int i=0;i<4;i++)colors.Add(c);
            indices.Add(k);indices.Add(k+1);indices.Add(k+2);indices.Add(k);indices.Add(k+2);indices.Add(k+3);
        }
        void Glow(Vector3 p,float size,Color c,float opacity)
        {
            c.a=opacity;Quad(p,right*size,up*size,c,2);
        }
        bool Near(Vector3 p)=>(eye-p).sqrMagnitude<detailRange*detailRange;
        void RenderAt(Camera cam)
        {
            eye=cam.transform.position;right=cam.transform.right;up=cam.transform.up;
            pos.Clear();uv.Clear();colors.Clear();indices.Clear();
            Air();
            if(eye.y>12){Patrol(); alarm.enabled=false;}
            else
            {
                spot.enabled=false;window=-1;nextPass=time+2;
                Platform();Emergency();
            }
            mesh.Clear();mesh.SetVertices(pos);mesh.SetColors(colors);mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0,true);
        }
        [ContextMenu("Preview patrol in Play Mode")]
        void CallPatrol(){window=-1;nextPass=time;}
        [ContextMenu("Preview emergency in Play Mode")]
        void CallAlarm(){nextAlarm=time;}
        void Patrol()
        {
            spot.enabled=false;
            if(patrolInterval<=0)return;
            if(window<0 && time>=nextPass)
            {
                float best=32;
                for(int i=0;i<Windows.Length;i++)
                {
                    Vector3 delta=Windows[i]-eye;
                    float score=delta.magnitude-6*Vector3.Dot(viewer.transform.forward,delta.normalized)+(i==previousWindow?3:0);
                    if(score<best){best=score;window=i;}
                }
                if(window<0)return;
                passStart=time;previousWindow=window;
            }
            if(window<0)return;
            if(Vector3.Distance(eye,Windows[window])>34){window=-1;nextPass=time+2;return;}
            float t=(time-passStart)/7.6f;
            if(t>=1){window=-1;nextPass=time+patrolInterval*Random.Range(.7f,1.25f);return;}
            Vector3 win=Windows[window];
            Vector3 outward=window<2?X:window<4?-X:Z;
            Vector3 side=Vector3.Cross(outward,Y);
            float sweep=Mathf.SmoothStep(-1,1,t);
            float a=Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Min(t,1-t)*5));
            Vector3 src=win+outward*4.25f+side*(sweep*4.5f)+Y*(1.93f+.13f*Mathf.Sin(t*6.28f));
            Vector3 aperture=win+side*(sweep*1.14f)+Y*(.17f+.19f*Mathf.Cos(6.28f*t));
            Vector3 axis=(aperture-src).normalized;
            spot.transform.SetPositionAndRotation(src,Quaternion.LookRotation(axis));
            spot.enabled=a>.01f;spot.intensity=94*a;
            Vector3 across=Vector3.Cross(axis,eye-src).normalized;
            if(across.sqrMagnitude<.1f)across=right;
            Color shell=new(.054f,.072f,.095f,a);
            Quad(src+outward*.12f,side*.56f,Y*.085f,shell);
            Quad(src+outward*.1f,side*.245f,Y*.158f,shell);
            for(int i=-1;i<=1;i+=2)
            {
                Vector3 motor=src+outward*.095f+side*(i*.5f);
                Quad(motor,side*.118f,Y*.127f,shell);
                Quad(motor+Y*.136f,side*.201f,Y*.029f,shell);
                Glow(motor+Y*.08f-outward*.025f,.061f,new Color(1,.044f,.009f),a);
            }
            float facing=Mathf.Clamp01(Vector3.Dot(axis,(eye-src).normalized));
            Glow(src,.85f,Cold,a*(.28f+facing));
            Glow(src,.145f,Color.white,a*2);

            Quad(src,right*.92f,up*.036f,new Color(.49f,.78f,1,a*facing*.52f),5);
            // Narrow at the source, clipped at opaque depth. The shaft fits the window opening.
            float length=Mathf.Min(12,(src.y-15.15f)/Mathf.Max(.15f,-axis.y));
            for(int i=0;i<20;i++)
            {
                float u=i*.05f;
                float width=.065f+length*.155f*u;
                Quad(src+axis*(length*(u+.025f)),across*width,axis*(length*.025f),new Color(.49f,.79f,1,.45f*a),4,0,u,1,.05f);
                pos[pos.Count-2]+=across*(length*.155f*.05f);pos[pos.Count-1]-=across*(length*.155f*.05f);
            }
        }
        void Emergency()
        {
            alarm.enabled=false;
            if(emergencyInterval<=0)return;
            if(time>=nextAlarm)
            {
                alarmStart=time;nextAlarm=time+Mathf.Max(6,emergencyInterval*Random.Range(.78f,1.3f));
                alarmPos=eye.x<10?new Vector3(2.6f,3.99f,-.52f):new Vector3(16.21f,3.99f,-.52f);
            }
            float t=time-alarmStart;
            if(t<0||t>4.6f||!Near(alarmPos))return;
            float a=Mathf.Sin(t*Mathf.PI/4.6f)*(.62f+.38f*Mathf.Sin(5.1f*t));
            alarm.transform.position=alarmPos-Y*.45f-Z*.45f;alarm.intensity=a*15;alarm.enabled=true;
            Glow(alarmPos,.63f,new Color(1,.02f,0),a*.46f);
        }
        void Sway()
        {
            for(int i=0;i<Total;i++)
            {
                Transform part=Part(i);
                if(!part)continue;
                bool sign=i>=cables.Length;
                float phase=sign?0:i*1.23f;
                float wave=Mathf.Sin(time*(sign?1.38f:1.75f)+phase)+.28f*Mathf.Sin(time*2.7f+phase);
                Vector3 anchor=sign?new Vector3(7.25f,4.1f,-3.93f):origins[i]+Y*.28f;
                Quaternion turn=Quaternion.AngleAxis((wave*(.7f+gust*.7f)+pulse*2)*(sign?.92f:5.2f)*sway,Z);
                part.SetPositionAndRotation(anchor+turn*(origins[i]-anchor),turn*rotations[i]);
            }
        }
        void Platform()
        {
            Sway();
            if(posters)
            {
                Color paper=new(.67f,.63f,.55f,.96f);
                Quad(new(15.15f,1.95f,.018f),X*.45f,Y*.67f,paper,0,0,.25f,.5f,.75f);
                Quad(new(16.03f,1.89f,.018f),X*.32f+Y*.018f,Y*.49f-X*.027f,paper,0,.5f,.25f,.5f,.75f);
                Quad(new(4.85f,1.94f,.018f),X*.41f-Y*.015f,Y*.61f+X*.022f,paper,0,0,.25f,.5f,.75f);
            }
            for(int i=0;i<Leaks.Length;i++)
            {
                Vector3 p=Leaks[i];
                if(!Near(p))continue;
                if(prints)for(int j=0;j<7;j++)
                {
                    float side=j%2==0?1:-1;
                    Vector3 foot=p+Z*(.48f+j*.52f)+X*(side*.119f+j*.065f);
                    float yaw=.12f+side*.13f;
                    Vector3 front=Z*Mathf.Cos(yaw)+X*Mathf.Sin(yaw);
                    Quad(foot,Vector3.Cross(Y,front)*.086f,front*.16f,new Color(.076f,.063f,.055f,.45f-j*.047f),0,.001f,.002f,.123f,.238f);
                }
                if(dripInterval<=0)continue;
                float cycle=Mathf.Max(2,dripInterval*(.87f+.13f*i));
                float t=Mathf.Repeat(time+i*1.57f,cycle);
                float ceiling=i==1?8.45f:i==2?7.95f:8.40f;
                float impact=Mathf.Sqrt(ceiling/4.905f);
                if(t<impact)
                {
                    Vector3 drop=p+Y*(ceiling-4.905f*t*t);
                    Quad(drop,right*.011f,Y*(.022f+.071f*t),new Color(.54f,.79f,1,.76f),5);
                }
                else
                {
                    t-=impact;
                    for(int j=0;j<2;j++)
                    {
                        float age=t-j*.16f;
                        if(age<0||age>.91f)continue;
                        float size=.045f+age*.48f;
                        Quad(p,X*size,Z*size,new Color(.45f,.69f,.86f,(1-age/.91f)*.31f),3);
                    }
                    for(int j=0;j<8;j++)
                    {
                        float y=(.74f+Hash(10+j)*.79f)*t-4.905f*t*t;
                        if(y<=0)continue;
                        Glow(p+Y*y+(X*Mathf.Sin(j*2.4f)+Z*Mathf.Cos(j*2.4f))*.68f*t,.019f,Cold,.9f);
                    }
                }
            }
            Vector3 hub=new(7.15f,.024f,-6.45f);
            if(Near(hub)&&draft>0)for(int i=0;i<11;i++)
            {
                float t=time*(.3f+Hash(i)*.45f)+i*2.4f;
                float lift=Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*1.5f)),8)*draft;
                float angle=i*2.4f+draft*(.75f+gust)*(.32f*Mathf.Sin(t)+.09f*Mathf.Sin(t*2.7f));
                Vector3 dir=X*Mathf.Cos(angle)+Z*Mathf.Sin(angle);
                Vector3 p=hub+dir*(.55f+Hash(i+24)*1.44f+lift*.28f)+Y*(lift*.14f+.006f);
                Vector3 x=Vector3.Cross(Y,dir)*(.043f+.045f*Hash(i+9));
                Vector3 y=dir*.103f+Y*(lift*.077f);
                Quad(p,x,y,new Color(.49f,.455f,.394f,.94f),0,i%2*.50f+.06f,.49f,.24f,.27f);
            }
            Vector3 pan=new(-4.60f,.445f,-9.13f);
            if(Near(pan)&&embers>0)
            {
                Glow(pan,.43f,Fire,embers*(.54f+.12f*Mathf.Sin(time*6)));
                for(int i=0;i<40;i++)
                {
                    float t=time*.43f+i*.913f,a=i*2.4f;
                    Vector3 offset=(X*Mathf.Sin(a)+Z*Mathf.Cos(a))*(.04f+.193f*Hash(i+45));
                    if(i<19) Glow(pan+offset,.058f,Fire,embers*(.71f+.33f*Mathf.Sin(t*9)));
                    else
                    {
                        float age=Mathf.Repeat(t,1);
                        Vector3 p=pan+offset+Y*(age*(1.12f+Hash(i)))+X*(age*(.34f+gust*.38f))+Z*(.1f*Mathf.Sin(t*5));
                        if(i%3==0) Quad(p,right*.012f,up*.016f,new Color(.59f,.54f,.49f,(1-age)*.7f*embers));
                        else Glow(p,.019f+Hash(i)*.018f,Fire,(1-age)*embers);
                    }
                }
            }
            if(panelLights>0 && Near(new Vector3(19,1,-1)))for(int i=0;i<3;i++)
            {
                float a=Hash(Mathf.FloorToInt(time*(1.8f+i))+i*12)>.32f?1:.08f;
                Vector3 p=new(20.302f-i*.91f,1.64f,-.827f);
                Glow(p,.12f,Fire,a*panelLights*.55f);Glow(p,.038f,Fire,a*panelLights);
            }
        }
    }
}