using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using _Project.Develop.Runtime.Gameplay.Infrastructure;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.PlayerCharacter;
using _Project.Develop.Runtime.Gameplay.Features.Main.Interactables;
using _Project.Develop.Runtime.Gameplay.Features.Main.Noise;
using _Project.Develop.Runtime.Gameplay.Features.Main.Atmosphere;
using Object=UnityEngine.Object;

public static partial class SchoolBuild
{
    [Serializable] public class RevisionPart:Part { public int idx; public string path,original; }
    [Serializable] public class RevisionData { public RevisionPart[] list; }
    static void CheckSchool()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Lightmapping.isRunning || EditorApplication.isCompiling)throw new InvalidOperationException("Editor is busy");
        var sc=SceneManager.GetActiveScene();
        if(sc.path!=Sc||sc.isDirty)throw new InvalidOperationException("Check scene first: "+sc.path+" dirty="+sc.isDirty);
        if(!GameObject.Find("School_Interior"))throw new InvalidOperationException("Need school");
    }
    static RevisionPart[] Revision(string name,out Dictionary<string,Mesh> meshes)
    {
        var list=JsonUtility.FromJson<RevisionData>(File.ReadAllText(D+name+".json")).list;
        meshes=Directory.GetFiles(M,"S07_"+name+"_*.fbx").SelectMany(f=>AssetDatabase.LoadAllAssetsAtPath(f.Replace('\\','/')).OfType<Mesh>()).ToDictionary(t=>t.name);
        foreach(var p in list.Where(k=>k.q>=0))
        {
            if(!meshes.TryGetValue(p.name,out var m))throw new InvalidOperationException("Missing mesh "+p.name);
            if((m.bounds.size-UnityPoint(p.size)).magnitude>.025f)throw new InvalidOperationException(p.name+" size "+m.bounds.size+" expected "+UnityPoint(p.size));
            if(p.q==1 && m.uv2.Length==0)throw new Exception("Missing UV2 "+p.name);
        }
        return list;
    }
    static void Cleanup(Transform t,string name)
    {
        var old=t.Find(name);
        if(old)Object.DestroyImmediate(old.gameObject);
    }
    static void RemoveSchoolRoot(string name)
    {
        var old=SceneManager.GetActiveScene().GetRootGameObjects().SingleOrDefault(g=>g.name==name);
        if(old)Object.DestroyImmediate(old);
    }
    static void SaveSchool()
    {
        var sc=SceneManager.GetActiveScene();Physics.SyncTransforms();
        EditorSceneManager.MarkSceneDirty(sc);
        AssetDatabase.SaveAssets();
        if(!EditorSceneManager.SaveScene(sc))throw new Exception("Failed school save");
    }
    static Material Existing(string kind)
    {
        var m=Load<Material>(K+"S07_"+kind+".mat");
        if(m)return m;
        if(materials==null)materials=new Dictionary<string,Material>();
        return Mat(kind);
    }
    static void NewParts(RevisionPart[] list,Dictionary<string,Mesh> meshes,Transform root,bool moving=false)
    {
        foreach(var p in list.Where(p=>p.idx<0&&p.q>=0))
        {
            Mesh mesh=meshes[p.name];
            var par=PathOf(root,p.room);
            var g=Make(p.kind,par);
            g.transform.localPosition=UnityPoint(p.p);
            g.AddComponent<MeshFilter>().sharedMesh=mesh;
            var mr=g.AddComponent<MeshRenderer>();
            mr.sharedMaterial=Existing(p.kind);
            bool luminous=p.q==0;
            bool baked=!moving&&(p.q==1||(p.q==2&&mesh.bounds.size.sqrMagnitude>4f&&p.count<3200));
            bool skyline=p.room.StartsWith("City / ");
            StaticEditorFlags flags=moving?0:StaticEditorFlags.BatchingStatic|StaticEditorFlags.OccludeeStatic;
            mr.shadowCastingMode=luminous||skyline?ShadowCastingMode.Off:ShadowCastingMode.On;
            mr.receiveShadows=!luminous&&!skyline;
            mr.reflectionProbeUsage=luminous||skyline?ReflectionProbeUsage.Off:ReflectionProbeUsage.Simple;
            if(baked)
            {
                flags|=StaticEditorFlags.ContributeGI|StaticEditorFlags.ReflectionProbeStatic;
                if(p.q==1&&mesh.bounds.size.sqrMagnitude>60)flags|=StaticEditorFlags.OccluderStatic;
                mr.receiveGI=ReceiveGI.Lightmaps;
                mr.lightProbeUsage=LightProbeUsage.Off;
                mr.scaleInLightmap=p.q==1?1f:.68f;
            }
            else
            {
                mr.receiveGI=ReceiveGI.LightProbes;
                mr.lightProbeUsage=luminous||skyline?LightProbeUsage.Off:LightProbeUsage.BlendProbes;
            }
            GameObjectUtility.SetStaticEditorFlags(g,flags);
            if(p.collide)
            {
                g.tag="Ground";
                g.AddComponent<MeshCollider>().sharedMesh=mesh;
            }
        }
        // Keep ownership tidy while retaining local origins on assembled pieces.
        if(!moving)foreach(var t in root.GetComponentsInChildren<Transform>().Where(t=>t!=root&&t.childCount>0&&t.Cast<Transform>().All(c=>c.GetComponent<MeshRenderer>())))
        {
            var kids=t.Cast<Transform>().ToArray();
            Vector3 center=kids.Select(k=>k.localPosition).Aggregate(Vector3.zero,(a,b)=>a+b)/kids.Length;
            foreach(var k in kids)k.localPosition-=center;
            t.localPosition=center;
        }
    }
    static string Doors(bool apply)
    {
        CheckSchool();var list=Revision("Access",out var meshes);
        var prefab=PrefabUtility.LoadPrefabContents(Model);
        int n=0,skip=0;
        var errors=new List<string>();
        try
        {
            var all=prefab.GetComponentsInChildren<MeshFilter>(true);
            foreach(var p in list.Where(p=>p.idx>=0))
            {
                var mf=all[p.idx];
                bool match(MeshFilter k)=> k.sharedMesh&&(k.sharedMesh.name==p.original||k.sharedMesh.name==p.name)&&AnimationUtility.CalculateTransformPath(k.transform,prefab.transform)==p.path;
                if(!match(mf))mf=all.SingleOrDefault(match);
                if(!mf){errors.Add(p.idx+" "+p.path+" missing "+p.original);continue;}
                if(p.q<0){if(apply)mf.gameObject.SetActive(false);skip++;continue;}
                Mesh mesh=meshes[p.name];
                var pt=UnityPoint(p.p);
                if((mf.transform.position-pt).magnitude>.001f || Quaternion.Angle(mf.transform.rotation,Quaternion.identity)>.01f || (mf.transform.lossyScale-Vector3.one).magnitude>.0001f)
                {errors.Add(p.name+" moved "+mf.transform.position+" vs "+pt);continue;}
                if(apply)
                {
                    mf.sharedMesh=mesh;
                    if(mf.TryGetComponent(out MeshCollider mc))mc.sharedMesh=mesh;
                }
                n++;
            }
            if(errors.Count>0)throw new Exception(errors.Count+" changed since snapshot "+string.Join(" | ",errors.Take(5)));
            if(apply)
            {
                const string key="Maintenance • Access";
                Cleanup(prefab.transform,key);
                NewParts(list.Where(k=>k.room!="Hatch model").ToArray(),meshes,Make(key,prefab.transform).transform);
                PrefabUtility.SaveAsPrefabAsset(prefab,Model,out var success);
                if(!success)throw new Exception("Failed prefab save");
            }
        }
        finally{PrefabUtility.UnloadPrefabContents(prefab);}
        return (apply?"Updated":"Checked")+" "+n+" meshes, "+skip+" placeholders, "+list.Count(p=>p.idx<0)+" new sections.";
    }
    static AudioSource Sound(GameObject g,string key,float level,float radius)
    {
        var a=g.AddComponent<AudioSource>();a.clip=Load<AudioClip>(A+"Sounds/School/"+key+".wav");
        if(!a.clip)throw new Exception("No audio "+key);
        a.playOnAwake=false;a.loop=false;a.volume=level;a.spatialBlend=1;
        a.dopplerLevel=0;a.minDistance=1.65f;a.maxDistance=radius;
        a.rolloffMode=AudioRolloffMode.Logarithmic;
        return a;
    }
    static void Gate(GameplayBootstrap b)
    {
        const string name="Security • metal detectors";
        Cleanup(b.transform,name);
        var g=Make(name,b.transform);g.transform.position=XYZ(-8.34f,-.062f,1.12f);
        var c=g.AddComponent<BoxCollider>();c.isTrigger=true;
        c.size=XYZ(.435f,6.20f,2.24f);
        Sound(g,"SecurityGate",.43f,32f);
        var a=g.AddComponent<MetalDetector>();
        var lamp=Make("Alarm wash",g.transform).AddComponent<Light>();
        lamp.transform.localPosition=XYZ(-.695f,0,1.03f);
        lamp.type=LightType.Point;lamp.lightmapBakeType=LightmapBakeType.Realtime;lamp.shadows=LightShadows.None;
        lamp.color=C("ff3522");lamp.range=7.8f;lamp.intensity=4;lamp.enabled=false;
        var led=Make("Gate indicators",g.transform);
        var red=Copy<Material>(K+"S07_LED.mat",K+"S07_GateAlert.mat");
        red.SetColor("_BaseColor",new Color(4.14f,.041f,.018f,1));
        EditorUtility.SetDirty(red);
        foreach(float y in new[]{-2.402f,-.84f,.713f,2.275f})foreach(int s in new[]{-1,1})
        {
            var bar=Make("Sensor status",led.transform);
            bar.AddComponent<MeshFilter>().sharedMesh=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var r=bar.AddComponent<MeshRenderer>();r.sharedMaterial=red;r.shadowCastingMode=ShadowCastingMode.Off;
            r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            bar.transform.position=XYZ(-8.335f+s*.307f,y,2.248f);
            bar.transform.localScale=XYZ(.018f,.948f,.064f);
        }
        led.SetActive(false);
        Ref(a,"warningLight",lamp);Ref(a,"alarmIndicators",led);
        Ref(b,"metalDetector",a);
    }
    static void Ventilation(InteractableRegistry reg)
    {
        var list=Revision("Access",out var meshes);
        const string nm="Air returns • hinged";
        Cleanup(reg.transform,nm);
        var par=Make(nm,reg.transform).transform;
        void Hatch(string id,float x,float y,float z,Vector3 face,float width,float height=1.21f,float angle=178f)
        {
            bool down=face==Vector3.down;
            var obj=Make(id,par);
            obj.transform.SetPositionAndRotation(XYZ(x,y,z),Quaternion.LookRotation(face,down?Vector3.right:Vector3.up));
            var hinge=Make("Hinge",obj.transform).transform;
            NewParts(list.Where(p=>p.room=="Hatch model").ToArray(),meshes,hinge,true);
            hinge.localScale=new Vector3(width/1.083f,height/1.21f,1);
            var hint=Make("HintAnchor",obj.transform).transform;
            hint.localPosition=Vector3.up*height*.52f*S;
            var c=obj.AddComponent<BoxCollider>();c.center=Vector3.up*height*.5f*S;
            c.size=new Vector3(width+.018f,height+.007f,.067f)*S;
            var a=Sound(obj,"ServiceHatch",.345f,7);var h=obj.AddComponent<VentHatchInteractable>();
            Ref(h,"hinge",hinge);Ref(h,"blocker",c);Ref(h,"latch",a);Ref(h,"hintAnchor",hint);
            var so=new SerializedObject(h);so.FindProperty("dropAngle").floatValue=angle;so.ApplyModifiedPropertiesWithoutUndo();
        }
        Hatch("01 • Canteen",-3.59f,45.045f,2.464f,Vector3.forward,1.102f);
        Hatch("02 • Recreation",3.86f,27.95f,2.464f,Vector3.right,1.105f);
        Hatch("03 • Supply stair",-4.221f,24.71f,6.464f,Vector3.left,1.207f,1.209f,179f);
        Hatch("04 • Staff",3.86f,12,6.464f,Vector3.right,1.337f);
        Hatch("05 • Projection",3.86f,29.665f,6.464f,Vector3.right,1.229f);
        Hatch("06 • Upper hall",2.01f,31,6.476f,Vector3.left,1.055f,1.19f,90f);
        Hatch("07 • Reading niche",-6.085f,6.45f,6.455f,Vector3.down,1.058f,1.013f,88f);
        var so=new SerializedObject(reg);var field=so.FindProperty("interactables");
        var children=reg.GetComponentsInChildren<Interactable>(true);
        field.arraySize=children.Length;
        for(int i=0;i<children.Length;i++)field.GetArrayElementAtIndex(i).objectReferenceValue=children[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }
    public static string SchoolPreflight()=>Doors(false);
    public static string SetSchoolAccess()
    {
        string msg=Doors(true);
        var spawn=Object.FindObjectOfType<PlayerSpawnPoint>();
        var boot=Object.FindObjectOfType<GameplayBootstrap>();
        var reg=Object.FindObjectOfType<InteractableRegistry>();
        spawn.name="Arrival • courtyard";
        spawn.transform.SetPositionAndRotation(XYZ(-33.542f,-.0105f,-.5483f)+Vector3.up*1.065f,Quaternion.Euler(0,90,0));
        Gate(boot);
        Ventilation(reg);
        var cam=GameObject.Find("Preview Camera").GetComponent<Camera>();
        cam.transform.SetPositionAndRotation(spawn.transform.position+Vector3.up*.68f,Quaternion.Euler(-7.3f,90,0));
        SaveSchool();
        return msg+" "+reg.Interactables.Count+" interactive objects, spawn "+spawn.transform.position+" lamps "+Object.FindObjectsOfType<Light>().Length;
    }
}
