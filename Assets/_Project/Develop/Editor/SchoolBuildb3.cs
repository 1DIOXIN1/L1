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
    static void Settings()
    {
        var set=Copy<LightingSettings>(R+"Scenes/NewMetro/NewMetro_Lighting.lighting",L+"School_Lighting.lighting");
        var so=new SerializedObject(set);
        void I(string prop,int v){var p=so.FindProperty(prop);if(p!=null)p.intValue=v;}
        void F(string prop,float v){var p=so.FindProperty(prop);if(p!=null)p.floatValue=v;}
        I("m_LightmapMaxSize",2048);F("m_BakeResolution",11.5f);I("m_PVRDirectSampleCount",32);I("m_PVRSampleCount",96);I("m_PVREnvironmentSampleCount",48);
        I("m_PVRBounces",2);F("m_LightProbeSampleCountMultiplier",2);so.FindProperty("m_AO").boolValue=true;
        F("m_AOMaxDistance",1.14f);F("m_CompAOExponent",1.21f);F("m_CompAOExponentDirect",.12f);
        so.ApplyModifiedPropertiesWithoutUndo();
        Lightmapping.lightingSettings=set;
        Lightmapping.giWorkflowMode=Lightmapping.GIWorkflowMode.OnDemand;
    }
    static void Cam(Camera c)
    {
        c.transform.position=XYZ(-13.55f,.71f,1.56f);
        c.transform.rotation=Quaternion.Euler(1,90,0);
        c.fieldOfView=66;c.farClipPlane=170;c.nearClipPlane=.04f;c.allowHDR=true;
        c.clearFlags=CameraClearFlags.Skybox;
        var extra=c.GetUniversalAdditionalCameraData();
        extra.renderPostProcessing=true;extra.volumeLayerMask=1<<LayerMask.NameToLayer("PostProcessing");
        extra.volumeTrigger=c.transform;extra.antialiasing=AntialiasingMode.FastApproximateAntialiasing;
    }
    public static string Build()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode || Lightmapping.isRunning) return "Editor busy";
        for(int i=0;i<SceneManager.sceneCount;i++) if(SceneManager.GetSceneAt(i).isDirty)return "Unsaved "+SceneManager.GetSceneAt(i).name;
        Dirs();
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var map=Geometry();
        Settings();
        Atmosphere();
        Illuminate();
        Gameplay();
        var g=Make("Preview Camera");g.tag="EditorOnly";var cam=g.AddComponent<Camera>();cam.enabled=false;
        Cam(cam);
        Physics.SyncTransforms();
        if(!EditorSceneManager.SaveScene(scene,Sc))return "Save failed";
        var ss=EditorBuildSettings.scenes.ToList();
        if(!ss.Any(x=>x.path==Sc)){ss.Add(new EditorBuildSettingsScene(Sc,true));EditorBuildSettings.scenes=ss.ToArray();}
        AssetDatabase.SaveAssets();
        if(SceneView.lastActiveSceneView)
        {
            var sv=SceneView.lastActiveSceneView;
            sv.LookAtDirect(cam.transform.position+cam.transform.forward*5.5f,cam.transform.rotation,2.7f);sv.orthographic=false;
            sv.sceneLighting=true;sv.Repaint();
        }
        return "School saved. "+map.GetComponentsInChildren<MeshRenderer>().Length+" renderers, "+map.GetComponentsInChildren<Collider>().Length+" colliders, "+Object.FindObjectsOfType<Light>().Length+" lights";
    }
    public static string Capture(float x,float y,float z,float yaw,float pitch,float fov,string file,int width)
    {
        var g=Make("Readback");g.hideFlags=HideFlags.HideAndDontSave;var c=g.AddComponent<Camera>();c.enabled=false;Cam(c);
        c.transform.SetPositionAndRotation(XYZ(x,y,z),Quaternion.Euler(pitch,yaw,0));c.fieldOfView=fov;
        int h=width*9/16;
        var rt=RenderTexture.GetTemporary(width,h,24,RenderTextureFormat.ARGB32);
        var prev=RenderTexture.active;
        var tx=new Texture2D(width,h,TextureFormat.RGB24,false);
        try{
            c.targetTexture=rt;c.Render();
            RenderTexture.active=rt;
            tx.ReadPixels(new Rect(0,0,width,h),0,0);
            tx.Apply();File.WriteAllBytes(D+file+".jpg",tx.EncodeToJPG(94));
        }
        finally
        {
            c.targetTexture=null;RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(tx);Object.DestroyImmediate(g);
        }
        return file;
    }
    public static string Bake()
    {
        if(SceneManager.GetActiveScene().path!=Sc||Lightmapping.isRunning||EditorApplication.isPlaying)return "Not ready";
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        return Lightmapping.BakeAsync()?"Bake started":"Bake failed";
    }
}
