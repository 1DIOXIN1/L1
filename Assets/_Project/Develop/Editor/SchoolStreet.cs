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

    static Material SchoolMat(string key, string sheet, string shaderName)
    {
        var path = K+"S07_"+key+".mat";
        var s=Shader.Find("REMNANT/School/"+shaderName);
        if(!s||ShaderUtil.ShaderHasError(s))throw new Exception("Invalid shader "+shaderName);
        var m=Load<Material>(path);
        if(!m){m=new Material(s);AssetDatabase.CreateAsset(m,path);}
        m.shader=s;
        if(!string.IsNullOrEmpty(sheet)){
            var tex=Load<Texture2D>(T+sheet+".png");
            if(!tex)throw new FileNotFoundException(sheet);
            m.SetTexture("_BaseMap",tex);
        }
        EditorUtility.SetDirty(m);
        return m;
    }
    public static string SchoolDistrict()
    {
        CheckSchool();var city=SchoolMat("City","CityGlass","Distant District");
        var msg=AddSceneSet("District","School_District","District • skyrail");
        var n=GameObject.Find("School_Interior").transform.Find("EX/Neighbourhood").gameObject;
        n.SetActive(false);PrefabUtility.RecordPrefabInstancePropertyModifications(n);
        var draw=GameObject.Find("District • skyrail").transform.Find("Skyrail/Night service/City");
        if(!draw)throw new Exception("Night service");
        GameObjectUtility.SetStaticEditorFlags(draw.gameObject,0);
        PrefabUtility.RecordPrefabInstancePropertyModifications(draw.gameObject);
        SaveSchool();return msg;
    }
}
