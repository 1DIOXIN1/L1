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
    static void Gameplay()
    {
        var g=Make("School / Mission");
        var spawn=Make("Arrival • main entrance",g.transform).AddComponent<PlayerSpawnPoint>();
        spawn.transform.SetPositionAndRotation(XYZ(-13.55f,.71f,0)+Vector3.up*1.065f,Quaternion.Euler(0,90,0));
        var reg=Make("Interactables",g.transform).AddComponent<InteractableRegistry>();
        var archive=Make("Archive cartridge",reg.transform);
        archive.transform.position=XYZ(-9.82f,.25f,-3.34f);
        var hint=Make("HintAnchor",archive.transform);
        hint.transform.localPosition=Vector3.up*.21f;
        var bc=archive.AddComponent<BoxCollider>();bc.isTrigger=true;
        bc.size=new Vector3(.37f,.37f,.47f);
        var item=archive.AddComponent<StealItemInteractable>();
        var so=new SerializedObject(item);so.FindProperty("itemId").stringValue="school_archive";
        so.FindProperty("hintAnchor").objectReferenceValue=hint.transform;so.ApplyModifiedPropertiesWithoutUndo();
        var rg=new SerializedObject(reg);var field=rg.FindProperty("interactables");
        field.arraySize=1;field.GetArrayElementAtIndex(0).objectReferenceValue=item;rg.ApplyModifiedPropertiesWithoutUndo();
        var bootstrap=g.AddComponent<GameplayBootstrap>();
        Ref(bootstrap,"playerSpawnPoint",spawn);
        Ref(bootstrap,"interactableRegistry",reg);
        var module=GameObject.Find("School_Interior/B1/Datacentre/Module");
        if(module)
        {
            foreach(var r in module.GetComponentsInChildren<MeshRenderer>())
            {
                var obj=Make(r.name,archive.transform);
                obj.transform.position=r.transform.position;
                obj.AddComponent<MeshFilter>().sharedMesh=r.GetComponent<MeshFilter>().sharedMesh;
                obj.AddComponent<MeshRenderer>().sharedMaterial=r.sharedMaterial;
            }
            module.SetActive(false);
        }
    }
    static void Atmosphere()
    {
        var parent=Make("Evening • dust and grade").transform;
        var atm=(GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Res+"Prefabs/Atmosphere/LevelAtmosphere.prefab"),parent);
        var config=Copy<ScriptableObject>(Res+"Configs/Atmosphere/NewMetro_Atmosphere.asset",Res+"Configs/Atmosphere/School_Atmosphere.asset");
        var so=new SerializedObject(config);
        void SetC(string n,string hex){so.FindProperty(n).colorValue=C(hex);}
        void SetF(string n,float x){so.FindProperty(n).floatValue=x;}
        SetC("fogColor","24313e");SetF("fogDensity",.017f);SetF("fogStartDistance",6);SetF("fogEndDistance",77);
        SetC("ambientSkyColor","637891");SetC("ambientEquatorColor","485568");SetC("ambientGroundColor","342b31");
        SetF("ambientIntensity",1f);SetF("saturation",-9);SetF("contrast",5);SetF("postExposure",.39f);
        SetF("dustEmissionRate",23);SetF("dustBoxSize",11);SetF("dustSize",.017f);
        SetC("dustColor","d6c6a834");SetF("bloomIntensity",.55f);SetF("bloomThreshold",1.01f);
        so.ApplyModifiedPropertiesWithoutUndo();
        var profile=Copy<VolumeProfile>(A+"Rendering/Forge/Forge_Nightshift.asset",V+"School_Evening.asset");
        void Edit<TV>(Action<TV> edit) where TV : VolumeComponent
        {
            if(!profile.TryGet<TV>(out var c))return;
            edit(c);EditorUtility.SetDirty(c);
        }
        Edit<ColorAdjustments>(c=>{c.postExposure.Override(.39f);c.contrast.Override(6);c.saturation.Override(-9);c.colorFilter.Override(C("fff9f4"));});
        Edit<Vignette>(c=>{c.intensity.Override(.185f);c.smoothness.Override(.54f);});
        Edit<WhiteBalance>(c=>{c.temperature.Override(-3);c.tint.Override(2);});
        Edit<FilmGrain>(c=>c.intensity.Override(.103f));
        Edit<Bloom>(c=>{c.intensity.Override(.56f);c.threshold.Override(1.02f);c.scatter.Override(.59f);c.dirtIntensity.Override(.093f);});
        var preset=Copy<ScriptableObject>(A+"Rendering/Forge/Forge_Preset.asset",V+"School_Forge.asset");
        Ref(preset,"colorProfile",profile);
        var ps=new SerializedObject(preset);ps.FindProperty("displayName").stringValue="School / After Class";ps.ApplyModifiedPropertiesWithoutUndo();
        var la=atm.GetComponent<LevelAtmosphere>();Ref(la,"config",config);Ref(la,"forgePreset",preset);
        PrefabUtility.RecordPrefabInstancePropertyModifications(la);
        var vg=Make("Grade / School Evening",parent);vg.layer=LayerMask.NameToLayer("PostProcessing");
        var v=vg.AddComponent<Volume>();v.sharedProfile=profile;v.priority=2;v.isGlobal=true;
        RenderSettings.fog=true; RenderSettings.fogColor=C("24313e");RenderSettings.fogMode=FogMode.Exponential;RenderSettings.fogDensity=.017f;
        RenderSettings.skybox=Load<Material>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("Remnant_BlueNight t:Material",new[]{A})[0]));
        RenderSettings.ambientMode=AmbientMode.Trilight;
        RenderSettings.ambientSkyColor=C("637891");RenderSettings.ambientEquatorColor=C("485568");RenderSettings.ambientGroundColor=C("342b31");
        RenderSettings.ambientIntensity=1f;RenderSettings.reflectionIntensity=.51f;RenderSettings.defaultReflectionResolution=128;
    }
    static void Illuminate()
    {
        var root=Make("Lighting • School").transform;
        Light Add(string name,Vector3 p,string color,float intensity,float range,float angle=0,bool realtime=false,Vector3 dir=default)
        {
            var g=Make(name,PathOf(root,realtime?"Local / Live":(p.y<-.01f?"B1 / Baked":p.y>4.49f?"02 / Baked":"01 / Baked")));
            g.transform.position=p;
            g.transform.rotation=Quaternion.LookRotation(dir.sqrMagnitude==0?Vector3.down:dir,Vector3.forward);
            var lt=g.AddComponent<Light>();lt.type=angle>0?LightType.Spot:LightType.Point;
            if(angle>0){lt.spotAngle=angle;lt.innerSpotAngle=angle*.48f;}
            lt.lightmapBakeType=realtime?LightmapBakeType.Realtime:LightmapBakeType.Baked;lt.range=range;
            lt.color=C(color);lt.intensity=intensity;lt.bounceIntensity=1.09f;
            lt.shadows=realtime?LightShadows.None:LightShadows.Soft;lt.shadowRadius=angle>0?.36f:.22f;lt.shadowBias=.033f;
            return lt;
        }
        int j=0;
        foreach(var d in data.lights)
        {
            bool tube=d.id=="Vent", cellar=d.z<0;
            var p=XYZ(d.x,d.y,d.z)-Vector3.up*(tube?.091f:.195f);
            string col=d.c.StartsWith("ff")?"ffbe80":"a6d9fc";
            string id=(++j).ToString("00")+" • "+d.id;
            if(tube) {Add(id,p,"ffad5c",.92f,3.55f);continue;}
            if(d.id.StartsWith("Stair_")){Add(id,p,col,5.1f,11.3f,96);continue;}
            Add(id,p,col,cellar?3.4f:4.7f,cellar?8.2f:9.55f,127);
            Add(id+" / diffusion",p-Vector3.up*.16f,col,1.48f,7f);
            if(d.mode=="Fault") Add(id+" / pulse",p,col,.19f,3.2f,0,true);
        }
        void Pt(string n,float x,float y,float z,string c,float i,float range,float cone=0)=>Add(n,XYZ(x,y,z),c,i,range,cone);
        Pt("B1 • south descent",11.92f,-24.12f,-1.47f,"ffc07e",3,7.85f);
        Pt("B1 • stairhead",5.5f,-27.1f,-.11f,"fb8349",1.48f,5.6f);
        Pt("B1 • access",3.17f,-25.843f,1.97f,"ff8151",1.22f,4.4f);
        Pt("B1 • landing",8.6f,-27.08f,-1.05f,"cce0ff",1.99f,5.91f);
        Pt("B1 • server lobby",-4.59f,-1.23f,-2.36f,"ffa95f",1.52f,5.5f);
        Pt("B1 • access node",-8.95f,0,-1.42f,"79dcff",2.57f,6.6f,118);
        Pt("B1 • racks",-6.62f,0,-1.48f,"ffe4ad",2f,5.4f);
        for(int s=-1;s<2;s+=2)
        {
            Pt("B1 • maintenance",-8.17f,2.01f*s,-1.48f,"a2e3ff",1.72f,4.7f);
            Pt("B1 • coolant",-8.02f,3.35f*s,-3.62f,"3a97b6",.65f,3.7f);
        }
        Pt("B1 • node",-.15f,1,-1.64f,"58b0df",1.56f,6.5f);
        Pt("Entry", -10.14f,0,3.21f,"ffce92",2.5f,6f);
        Pt("Stairwell",7,-24.26f,3.58f,"ffb774",2.13f,7f);
        Pt("Return stairwell",7,36.4f,3.68f,"a3d8ff",2.32f,7f);
        Pt("Slide", -3.64f,31.2f,3.07f,"ffb765",1.33f,5f);
        Pt("Archive bay",-8f,0,-2.39f,"8ad9ff",2.8f,5f);
        Pt("Archive dock",-9.05f,.24f,-2.76f,"ffba7d",1.23f,4f);
        Pt("Library",-6.9f,15.1f,6.53f,"ffca8a",2.01f,7f);
        Pt("Class",-6.6f,37.5f,2.77f,"90c5ff",2.03f,7f);
        Pt("North",-11.3f,50.1f,2.68f,"b9dfff",1.78f,7f);
        Pt("01 • orientation",-4.84f,0,3.41f,"ffc989",3.87f,8.6f,114);
        Pt("01 • security",-8.21f,-3.03f,2.55f,"7bbdff",1.55f,6);
        Pt("01 • south end",0,-30.45f,3.28f,"c4defd",2.85f,8.7f,124);
        Pt("01 • northern junction",0,16.98f,3.21f,"ffcd8e",4.1f,9.25f,126);
        Pt("01 • lounge",-18.34f,57.59f,3.48f,"ffbf78",3.94f,9.5f,126);
        Pt("01 • lounge",-21.84f,53.42f,3.46f,"a5d6fd",3.5f,8f,122);
        Pt("01 • lounge",-15.28f,50.96f,3.46f,"ffd29a",4.0f,8.15f,122);
        Pt("01 • cafeteria door",-1.56f,47.02f,3.41f,"ffbc82",2.36f,7.5f);
        Pt("01 • mural",-24.43f,51f,2.22f,"ffb65c",1.64f,6.32f);
        Pt("01 • south atrium",-11.3f,5.48f,2.94f,"d5e0fd",2.13f,7.5f);
        Pt("02 • atrium",-7.13f,-3.3f,7.37f,"9bd5ff",4f,11.6f,123);
        Pt("02 • projection",-8.45f,36.16f,7.4f,"bbdcf6",2.86f,7.6f,117);
        Pt("02 • classroom",6.4f,12.58f,7.1f,"ffba7d",2.16f,6.9f,121);
        Add("Access • projection",XYZ(-4.84f,0,1.38f),"5fcdff",1.1f,3.33f,0,true);
        Add("Server • blue",XYZ(-9.55f,.25f,-3.08f),"50ceff",.75f,2.55f,0,true);
        foreach(float z in new[]{2.1f,6.1f})foreach(float y in new[]{-27f,-14f,0f,14f,27f,37.2f})
        {
            Add("Skylight • west",XYZ(-16.1f,y,z+.48f),"79baff",6.8f,15f,102,false,new Vector3(1,-.28f,.22f));
            Add("Skylight • east",XYZ(13.45f,y,z+.5f),"739fda",4.9f,13.4f,112,false,new Vector3(-1,-.29f,-.14f));
        }
        foreach(float y in new[]{-7f,10f,22f,35f})foreach(float z in new[]{2.42f,6.5f})
            Pt("Dusk • spill",-.16f,y,z,"83aadb",1.1f,8.81f);
        foreach(float y in new[]{-12f,4f,19f})Pt("Emergency",-1.48f,y,-2.14f,"799fce",1.07f,7.9f);
        var moon=Make("Last light • windows",root).AddComponent<Light>();moon.type=LightType.Directional;
        moon.transform.rotation=Quaternion.LookRotation(new Vector3(1,-.35f,.48f));
        moon.lightmapBakeType=LightmapBakeType.Baked;moon.color=C("90b8eb");moon.intensity=.68f;moon.shadows=LightShadows.Soft;moon.shadowAngle=3.12f;
        RenderSettings.sun=moon;
        var probe=Make("School • probe lattice",root).AddComponent<LightProbeGroup>();
        var positions=new List<Vector3>();
        for(float x=-14.1f;x<12;x+=3.13f)
        for(float y=-32;y<44.6f;y+=3.34f)
        foreach(float z in new[]{.48f,2.06f,3.32f,4.47f,6.11f,7.32f})
            if((x>=-2.7f&&x<2.1f)||y>7.5f||x<-2.7f&&y>-7.1f||y>-29&&y<-23.1f)positions.Add(XYZ(x,y,z));
        for(float x=-24.59f;x<7.7f;x+=3.5f)for(float y=45.4f;y<62;y+=3.25f)foreach(float z in new[]{.58f,2.56f,3.33f})positions.Add(XYZ(x,y,z));
        for(float x=-10.64f;x<12.93f;x+=2.97f)for(float y=-27.15f;y<44;y+=2.96f)foreach(float z in new[]{-3.98f,-2.96f,-1.68f})
            if(x<2.1f&&x>-4.9f||y<-23f||Mathf.Abs(y)<5f&&x<0)positions.Add(XYZ(x,y,z));
        probe.probePositions=positions.ToArray();
    }

}
