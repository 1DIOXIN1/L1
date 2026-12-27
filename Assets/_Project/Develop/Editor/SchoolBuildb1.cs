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
using _Project.Develop.Runtime.Gameplay.Features.Main.Atmosphere;
using Object=UnityEngine.Object;

public static partial class SchoolBuild
{
    const string R="Assets/_Project/";
    const string D="W:/REMNANT/.school-work/";
    const string A=R+"Art/";
    const string Res=R+"Develop/Resources/";
    const string M=A+"Models/Environment/School/";
    const string T=A+"Textures/School/";
    const string P=A+"Prefabs/Environment/School/";
    const string K=A+"Materials/School/";
    const string V=A+"Rendering/School/";
    const string Sc=R+"Scenes/School.unity";
    const string L=R+"Scenes/School/";
    const string Model=P+"School_Interior.prefab";
    const float S=1.12f;
    [Serializable] public class Part{public string name,room,kind;public int q,count;public float[] p,size;public bool collide;}
    [Serializable] public class Lamp{public string id,mode,c;public float x,y,z;}
    [Serializable] public class Source{public Part[] list;public Lamp[] lights;}
    static Source data=>JsonUtility.FromJson<Source>(File.ReadAllText(D+"ready.json"));
    static Vector3 XYZ(float x,float y,float z)=>new Vector3(x,z,y)*S;
    static Vector3 UnityPoint(float[] a)=>new Vector3(a[0],a[2],a[1]);
    static Color C(string hex){ColorUtility.TryParseHtmlString("#"+hex,out var c);return c;}
    static TAsset Load<TAsset>(string path) where TAsset:Object=>AssetDatabase.LoadAssetAtPath<TAsset>(path);
    static TAsset Copy<TAsset>(string src,string dst) where TAsset:Object
    {
        if(!File.Exists(dst)&&!AssetDatabase.CopyAsset(src,dst))throw new Exception("Missing "+src);
        return Load<TAsset>(dst);
    }
    static void Ref(Object comp,string property,Object val)
    {
        var so=new SerializedObject(comp);
        so.FindProperty(property).objectReferenceValue=val;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
    static GameObject Make(string n,Transform parent=null)
    {
        var g=new GameObject(n);if(parent) g.transform.SetParent(parent,false);return g;
    }
    static Transform PathOf(Transform parent,string s)
    {
        foreach(var n in s.Split(new[]{" / "},StringSplitOptions.RemoveEmptyEntries))
            parent=parent.Find(n)??Make(n,parent).transform;
        return parent;
    }
    static void Dirs()
    {
        foreach(string dir in new[]{P,K,L,V})
        {
            string parent="Assets";
            foreach(string k in dir.Split('/').Skip(1).Where(s=>s.Length>0))
            {
                if(!AssetDatabase.IsValidFolder(parent+"/"+k))AssetDatabase.CreateFolder(parent,k);
                parent+="/"+k;
            }
        }
    }
    static Dictionary<string,Material> materials;
    static Material Mat(string k)
    {
        if(materials.TryGetValue(k,out var prev))return prev;
        bool glass=k=="Pane"||k=="Window"||k=="Wet";
        bool holo=k.StartsWith("Holo_");
        bool light=k=="Light"||k=="Fault"||k=="LED"||k=="Status";
        bool decal=k.StartsWith("Art_");
        bool usefx=glass||light||holo||k.StartsWith("Fx_")||decal;
        string path=K+"S07_"+k+".mat";
        var s=Shader.Find("REMNANT/School/"+(usefx?"Projection":"Weathered Interior"));
        if(!s||ShaderUtil.ShaderHasError(s))throw new Exception("Shader error "+s);
        var m=Load<Material>(path);
        if(!m){m=new Material(s);AssetDatabase.CreateAsset(m,path);}
        m.shader=s;
        m.enableInstancing=!usefx;
        m.doubleSidedGI=true;
        var id=glass?"Window":k;
        var tx=Load<Texture2D>(T+id+".png");
        if(tx)m.SetTexture("_BaseMap",tx);
        if(tx==null&&!light&&!k.StartsWith("Fx_"))throw new Exception("Missing map "+id);
        m.SetColor("_BaseColor",Color.white);
        if(usefx)
        {
            float strength=1,opacity=1,scan=0,pulse=0,fault=0,spin=0,flow=0;
            bool additive=false;
            if(glass){strength=1.15f;opacity=k=="Window"?.27f:k=="Wet"?.54f:.135f;}
            if(light){strength=k=="LED"?1.43f:k=="Status"?2.4f:2.86f;fault=k=="Fault"?.69f:0;pulse=k=="Status"?.43f:k=="LED"?.045f:0;}
            if(holo){strength=1.66f;scan=1;pulse=.067f;fault=.11f;additive=true;}
            if(k=="Holo_Ring"){spin=.42f;strength=1.52f;}
            if(k=="Holo_Spiral"){spin=-.31f;strength=1.75f;}
            if(k=="Holo_Globe"){flow=.025f;strength=1.42f;}
            if(k=="Holo_Field"){strength=1.18f;opacity=.4f;}
            if(k=="Holo_Beam"){opacity=.285f;strength=1.03f;}
            if(k=="Art_Screen"||k=="Art_Mast"){scan=.55f;strength=1.35f;pulse=.04f;}
            if(k=="Art_Paper"){strength=.43f;}
            if(k=="Art_Puddle"){opacity=.42f;strength=.73f;}
            if(k=="Fx_Halo"){strength=.42f;opacity=.53f;additive=true;}
            if(k=="Fx_Shaft"){strength=.40f;opacity=.48f;additive=true;}
            if(k=="Fx_Fog"){strength=.78f;opacity=.28f;}
            m.SetColor("_BaseColor",new Color(strength,strength,strength,opacity));
            m.SetFloat("_Scan",scan);m.SetFloat("_Pulse",pulse);m.SetFloat("_Fault",fault);m.SetFloat("_Spin",spin);m.SetFloat("_Flow",flow);
            m.SetFloat("_Target",additive?1:10);
            m.SetFloat("_ZWrite",light?1:0);
            m.SetFloat("_Cull",glass||holo||k.StartsWith("Fx_")?0:2);
            m.SetFloat("_Reflection",glass?.46f:0);
            m.renderQueue=light?2001:glass?2970:holo?3010:3000;
        }
        else
        {
            var nr=Load<Texture2D>(T+k+"_NR.png");
            m.SetTexture("_BumpMap",nr??Load<Texture2D>(T+"Ink_NR.png"));
            m.SetFloat("_BumpScale",nr?1.12f:.36f);
            m.SetFloat("_Smoothness",k=="Stone"?1.10f:k=="Alloy"?.99f:k=="Duct"?1.1f:1f);
            m.SetFloat("_Metallic",k=="Duct"?.33f:k=="Alloy"?.247f:k=="Panel"?.064f:0);
            m.SetColor("_EmissionColor",Color.black);
            if(k=="Foliage"){m.SetFloat("_Cull",0);m.SetFloat("_Cutoff",.42f);m.EnableKeyword("_ALPHATEST_ON");m.renderQueue=2450;m.SetColor("_EmissionColor",new Color(.23f,.22f,.19f));}
            if(k=="Posters")m.SetColor("_EmissionColor",new Color(.135f,.125f,.103f));
        }
        EditorUtility.SetDirty(m);
        materials[k]=m;return m;
    }
    static GameObject BuildGeometry()
    {
        var root=Make("School_Interior");
        var meshes=new Dictionary<string,Mesh>();
        foreach(string f in Directory.GetFiles(M,"S07_*.fbx"))
        foreach(var m in AssetDatabase.LoadAllAssetsAtPath(f.Replace('\\','/')).OfType<Mesh>())
            meshes[m.name]=m;
        var parts=data.list;
        materials=new Dictionary<string,Material>();
        foreach(var p in parts)
        {
            if(!meshes.TryGetValue(p.name,out var mesh))throw new Exception(p.name+" not found");
            if((mesh.bounds.size-UnityPoint(p.size)).magnitude>.025f)throw new Exception("Wrong bounds "+p.name+" "+mesh.bounds+" want "+UnityPoint(p.size));
            var par=PathOf(root.transform,p.room);
            var g=Make(p.kind,par);
            g.transform.position=UnityPoint(p.p);
            g.AddComponent<MeshFilter>().sharedMesh=mesh;
            var mr=g.AddComponent<MeshRenderer>();
            mr.sharedMaterial=Mat(p.kind);
            bool moving=p.room.EndsWith("L2_Fan_Rotor");
            StaticEditorFlags flags=moving?0:StaticEditorFlags.BatchingStatic|StaticEditorFlags.OccludeeStatic;
            mr.shadowCastingMode=p.q==0?ShadowCastingMode.Off:ShadowCastingMode.On;
            mr.receiveShadows=p.q!=0;
            bool baked=p.q==1||(p.q==2&&mesh.bounds.size.sqrMagnitude>4f&&p.count<3200);
            if(baked)
            {
                flags|=StaticEditorFlags.ContributeGI|StaticEditorFlags.ReflectionProbeStatic;
                if(p.q==1&&mesh.bounds.size.sqrMagnitude>25) flags|=StaticEditorFlags.OccluderStatic;
                if(mesh.uv2.Length==0) throw new Exception("No lm UV "+mesh.name);
                mr.receiveGI=ReceiveGI.Lightmaps;
                mr.scaleInLightmap=p.q==1?1f:.72f;
                mr.lightProbeUsage=LightProbeUsage.Off;
            }
            else
            {
                mr.receiveGI=ReceiveGI.LightProbes;
                mr.lightProbeUsage=p.q==0?LightProbeUsage.Off:LightProbeUsage.BlendProbes;
            }
            GameObjectUtility.SetStaticEditorFlags(g,flags);
            mr.reflectionProbeUsage=p.q==0?ReflectionProbeUsage.Off:ReflectionProbeUsage.Simple;
            if(p.collide && !p.kind.StartsWith("Print"))
            {
                if(p.kind=="Stone"||p.kind=="Basalt"||p.kind=="Duct")g.tag="Ground";
                g.AddComponent<MeshCollider>().sharedMesh=mesh;
            }
        }
        // Centre logical object pivots, preserve all mesh positions.
        foreach(var t in root.GetComponentsInChildren<Transform>().Where(t=>t.childCount>0&&t.GetChild(0).GetComponent<MeshFilter>()))
        {
            var children=t.Cast<Transform>().ToArray();
            Vector3 center=children[0].position;
            foreach(var child in children)child.position-=center;
            t.position=center;
        }
        return root;
    }
    static GameObject Geometry()
    {
        var root=BuildGeometry();
        var prefab=PrefabUtility.SaveAsPrefabAsset(root,Model);
        if(!prefab)throw new Exception("Prefab write");
        Object.DestroyImmediate(root);
        return (GameObject)PrefabUtility.InstantiatePrefab(prefab);
    }

}
