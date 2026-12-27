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

 public static string Grounds(){
 CheckSchool();
 foreach(string k in new[]{"Art_Campus","Art_Broadcast","Art_Fabric"}){
 var m=Copy<Material>(K+"S07_Art_Screen.mat",K+"S07_"+k+".mat");
 m.SetTexture("_BaseMap",Load<Texture2D>(T+"Art_Campus.png"));
 float v=k=="Art_Fabric"?.6f:1.04f;
 m.SetColor("_BaseColor",new Color(v,v,v,1));m.SetFloat("_Cull",0);
 m.SetFloat("_Fault",k=="Art_Broadcast"?.45f:0);m.SetFloat("_Scan",k=="Art_Fabric"?0:.36f);
 EditorUtility.SetDirty(m);
 }
 string msg=AddSceneSet("Campus","School_Campus","Campus • grounds");
 var school=PrefabUtility.LoadPrefabContents(Model);
 try{
 var old=school.transform.Find("Maintenance • Access/Cloakroom breach/Field power racks");
 if(old){Object.DestroyImmediate(old.gameObject);PrefabUtility.SaveAsPrefabAsset(school,Model);}
 }finally{PrefabUtility.UnloadPrefabContents(school);}
 var lights=GameObject.Find("Lighting • School").transform;
 Cleanup(lights,"Campus");
 var group=Make("Campus",lights).transform;
 foreach(var l in lights.GetComponentsInChildren<Light>()){
 var p=l.transform.position/S;
 if(l.name.StartsWith("Skylight")){
 p.x=l.name.Contains("west")?-19.5f:16.5f;
 l.transform.position=p*S;l.intensity=2.3f;l.range=14;l.spotAngle=96;}
 if(l.name.Contains("Strip.065")&&p.z>30.8f&&p.z<31.4f)l.transform.position-=Vector3.forward*1.27f*S;
 }
 void lamp(string n,float x,float y,float z,float i,float range,string c="ffbd75",float angle=0){
 var o=Make(n,group);o.transform.position=XYZ(x,y,z);o.transform.rotation=Quaternion.Euler(90,0,0);
 var lt=o.AddComponent<Light>();lt.type=angle>0?LightType.Spot:LightType.Point;
 lt.lightmapBakeType=LightmapBakeType.Baked;lt.range=range;lt.intensity=i;lt.color=C(c);lt.shadows=LightShadows.Soft;lt.shadowRadius=.32f;
 if(angle>0){lt.spotAngle=angle;lt.innerSpotAngle=angle*.48f;}
 }
 foreach(int s in new[]{-1,1}){
 lamp("Boulevard",-26,6.45f*s,3.8f,6.4f,12,"ffc47e",121);
 lamp("Porch",-17.44f,s*3.86f,2.95f,2.15f,6.5f);
 lamp("Crest",-20.23f,s*2.7f,3.03f,1.8f,7,"95dbff");
 lamp("Banner",-16.3f,s*7.52f,6.5f,1.18f,6.2f,s>0?"90d8ff":"ffb16d");
 lamp("Gate",-35.09f,s*3.8f,2.03f,.9f,5,"ffa564");
 }
 lamp("Doors",-17.54f,0,3.22f,3.8f,8.5f,"ffc989",112);
 lamp("Directory",-27.6f,4.4f,1.15f,.7f,3.9f,"83ccff");
 lamp("Atrium",-12,11.3f,2.44f,2,7,"92bef4");
 lamp("Return",-6.08f,6.4f,5.84f,1.7f,5.6f);
 lamp("Service",1.3f,32.62f,6.95f,1.85f,6);
 lamp("Store",-6.4f,24.5f,7.13f,1.95f,6,"9ed6fa");
 foreach(var q in new[]{XYZ(-3.59f,43.5f,3.29f),XYZ(3,28,3.26f),XYZ(3,12,7.27f),XYZ(3,30,7.23f),XYZ(-5.6f,6.43f,7.25f),XYZ(-4.4f,24.6f,7.21f)})
 lamp("Air return",q.x/S,q.z/S,q.y/S,.38f,3.2f,"ffa95a");
 var list=new List<Vector3>();
 foreach(float x in new[]{-35.8f,-31,-26,-21,-16.7f,18,24,41})
 foreach(float y in new[]{-57,-32,-19,-12,-6,-2,2,6,11,15,25,40,58,70})
 foreach(float z in new[]{-.32f,1.2f,4.7f,9.3f})list.Add(XYZ(x,y,z));
 group.gameObject.AddComponent<LightProbeGroup>().probePositions=list.ToArray();
 SaveSchool();return msg;
 }
 public static string YardCheck(){string s=Walk();return string.Join("\n",s.Split('\n').Where(z=>z.Contains("FAIL")||z.Contains("failures")||z.Contains("Window")));}
}
