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
    const string SD=A+"Shaders/RemnantSkybox/School_After_Rain/";
    static void Evening()
    {
        const string file=SD+"S07_DuskClouds.png";
        var ti=(TextureImporter)AssetImporter.GetAtPath(file);
        if(ti.maxTextureSize!=4096||ti.wrapModeV!=TextureWrapMode.Clamp)
        {
            ti.maxTextureSize=4096;ti.alphaIsTransparency=false;ti.mipmapEnabled=true;ti.sRGBTexture=true;
            ti.textureCompression=TextureImporterCompression.CompressedHQ;
            ti.wrapModeU=TextureWrapMode.Repeat;ti.wrapModeV=TextureWrapMode.Clamp;
            ti.filterMode=FilterMode.Trilinear;ti.anisoLevel=2;
            ti.SaveAndReimport();
        }
        Shader shader=Load<Shader>(SD+"SchoolLastLight.shader");
        if(!shader||ShaderUtil.ShaderHasError(shader))throw new Exception("Dusk sky shader compilation failed.");
        const string mp=SD+"School_After_Rain.mat";
        var sky=Load<Material>(mp);
        if(!sky){sky=new Material(shader);AssetDatabase.CreateAsset(sky,mp);}
        sky.SetTexture("_Clouds",Load<Texture2D>(file));
        sky.SetFloat("_Heading",7.5f);
        sky.SetFloat("_Brightness",.92f);
        sky.SetFloat("_Wind",.73f);
        sky.SetFloat("_Moon",.88f);
        sky.SetColor("_Ground",C("344155"));
        EditorUtility.SetDirty(sky);RenderSettings.skybox=sky;
        var cfg=Load<ScriptableObject>(Res+"Configs/Atmosphere/School_Atmosphere.asset");
        var so=new SerializedObject(cfg);
        void SetC(string n,string hex){so.FindProperty(n).colorValue=C(hex);}
        void SetF(string n,float x){so.FindProperty(n).floatValue=x;}
        SetC("fogColor","344155");SetF("fogDensity",.0135f);
        SetC("ambientSkyColor","7c8eaa");SetC("ambientEquatorColor","625e70");SetC("ambientGroundColor","41353b");
        SetF("ambientIntensity",1f);SetF("saturation",-7);SetF("contrast",3);SetF("postExposure",.47f);
        SetF("dustEmissionRate",18);SetF("dustBoxSize",10);SetF("dustSize",.014f);
        SetC("dustColor","cde0f123");SetF("bloomIntensity",.41f);SetF("bloomThreshold",.963f);
        so.ApplyModifiedPropertiesWithoutUndo();
        RenderSettings.fog=true; RenderSettings.fogColor=C("344155");RenderSettings.fogMode=FogMode.Exponential;RenderSettings.fogDensity=.0135f;
        RenderSettings.ambientMode=AmbientMode.Trilight;
        RenderSettings.ambientSkyColor=C("7c8eaa");RenderSettings.ambientEquatorColor=C("625e70");RenderSettings.ambientGroundColor=C("41353b");
        RenderSettings.ambientIntensity=1f;RenderSettings.reflectionIntensity=.65f;RenderSettings.defaultReflectionResolution=128;
        var profile=Load<VolumeProfile>(V+"School_Evening.asset");
        void Edit<TV>(Action<TV> edit) where TV : VolumeComponent
        {
            if(!profile.TryGet<TV>(out var c))return;
            edit(c);EditorUtility.SetDirty(c);
        }
        Edit<ColorAdjustments>(c=>{c.postExposure.Override(.47f);c.contrast.Override(3);c.saturation.Override(-7);c.colorFilter.Override(C("fffaf8"));});
        Edit<Vignette>(c=>{c.intensity.Override(.168f);c.smoothness.Override(.57f);});
        Edit<WhiteBalance>(c=>{c.temperature.Override(-3);c.tint.Override(2);});
        Edit<FilmGrain>(c=>c.intensity.Override(.094f));
        Edit<Bloom>(c=>{c.intensity.Override(.41f);c.threshold.Override(.963f);c.scatter.Override(.63f);c.dirtIntensity.Override(.065f);c.tint.Override(C("fff2e4"));});
        Edit<ShadowsMidtonesHighlights>(c=>{
            c.shadows.Override(new Vector4(.956f,.987f,1f,.037f));
            c.midtones.Override(new Vector4(1f,1f,1f,.021f));
            c.highlights.Override(new Vector4(1f,.95f,.867f,.009f));
        });
        Edit<SplitToning>(c=>{c.shadows.Override(new Color(.478f,.494f,.518f));c.highlights.Override(new Color(.559f,.51f,.461f));c.balance.Override(2);});
        Edit<ColorLookup>(c=>c.contribution.Override(.29f));
        foreach(var c in profile.components.Where(p=>p.name=="Forge Halation"))
        {
            var s=new SerializedObject(c);
            s.FindProperty("cinematicDepth").FindPropertyRelative("m_Value").floatValue=.71f;
            s.FindProperty("strength").FindPropertyRelative("m_Value").floatValue=.65f;
            s.ApplyModifiedPropertiesWithoutUndo();
        }
    }
    public static string SchoolDusk()
    {
        CheckSchool();Evening();SaveSchool();return RenderSettings.skybox.name;
    }
    static string AddSceneSet(string key,string prefabName,string label)
    {
        var list=Revision(key,out var meshes);
        var temp=Make(prefabName);
        GameObject prefab;
        try
        {
            NewParts(list,meshes,temp.transform);
            prefab=PrefabUtility.SaveAsPrefabAsset(temp,P+prefabName+".prefab",out bool success);
            if(!success)throw new Exception("Could not save "+key);
        }
        finally{Object.DestroyImmediate(temp);}
        RemoveSchoolRoot(label);
        var sceneObject=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
        sceneObject.name=label;
        return label+" : "+list.Length+" meshes / "+list.Sum(k=>k.count/3)+" triangles";
    }
}
