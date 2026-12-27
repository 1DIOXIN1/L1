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
    static string PrintPoint(Vector3 pt)
    {
        return string.Format("({0:0.00},{1:0.00},{2:0.00})",pt.x/S,pt.z/S,pt.y/S);
    }
    public static string Walk()
    {
        var sb=new System.Text.StringBuilder();
        var ph=Object.FindObjectsOfType<VentHatchInteractable>().Select(t=>t.GetComponent<BoxCollider>()).ToArray();
        var gate=Object.FindObjectOfType<MetalDetector>().GetComponent<BoxCollider>();
        var s=SceneManager.GetActiveScene();
        var playerPrefab=Load<GameObject>(Res+"Prefabs/Entities/Player.prefab");
        if(playerPrefab==null)return "Player missing";
        var src=playerPrefab.GetComponentInChildren<CharacterController>(true);
        int failed=0,passed=0;
        var log=new System.Text.StringBuilder();
        foreach(string rule in File.ReadAllLines(D+"routes.txt"))
        {
            if(string.IsNullOrWhiteSpace(rule)||rule.StartsWith("#"))continue;
            var parts=rule.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
            var g=Make("Sweep");g.hideFlags=HideFlags.HideAndDontSave;g.layer=src.gameObject.layer;
            try
            {
                var cc=g.AddComponent<CharacterController>();cc.height=2f;
                cc.radius=src.radius;cc.stepOffset=src.stepOffset;cc.slopeLimit=src.slopeLimit;cc.skinWidth=src.skinWidth;
                cc.minMoveDistance=src.minMoveDistance;
                float[] val(string seq)=>seq.Split(',').Select(s=>float.Parse(s,System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                var start=val(parts[1]);
                g.transform.position=XYZ(start[0],start[1],start[2])+Vector3.up*1.019f;
                Physics.SyncTransforms();
                bool closed=parts[0].StartsWith("Hold")||parts[0]=="Vest"||parts[0]=="Security";
                if(!closed)foreach(var b in ph)Physics.IgnoreCollision(cc,b,true);
                Vector3 Foot()=>g.transform.position-Vector3.up*(cc.height*.5f);
                void settle(){for(int j=0;j<52;j++)cc.Move(Vector3.down*.087f);}
                string reason=null;bool tripped=false;
                for(int i=1;i<parts.Length;i++)
                {
                    if(parts[i]=="c"||parts[i]=="s")
                    {
                        Vector3 feet=Foot();cc.height=parts[i]=="s"?2f:1.15f;
                        g.transform.position=feet+Vector3.up*(cc.height*.5f);Physics.SyncTransforms();
                        if(!closed)foreach(var b in ph)Physics.IgnoreCollision(cc,b,true);
                        continue;
                    }
                    if(i==1){if(i+1==parts.Length||parts[i+1]!="c")settle();continue;}
                    var a=val(parts[i]);Vector3 pos=XYZ(a[0],a[1],0f);int stall=0;float best=500;
                    for(int j=0;j<1750;j++)
                    {
                        var dir=pos-g.transform.position;dir.y=0;float dist=dir.magnitude;
                        if(dist<.055f)break;
                        if(dist<best-.002){best=dist;stall=0;}else stall++;
                        if(stall>32||j==1749||g.transform.position.y<-12)
                        {
                            var at=g.transform.position;var cap=Vector3.up*(cc.height*.5f-cc.radius);
                            var contacts=Physics.CapsuleCastAll(at+cap,at-cap,.39f,dir.normalized,.355f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                               .Where(h=>h.collider!=cc&& (closed||!ph.Contains(h.collider))&&h.normal.y<.72f).Select(h=>h.collider is MeshCollider m ?m.sharedMesh.name:h.collider.name);
                            reason=PrintPoint(Foot())+" to "+parts[i]+" "+string.Join(",",contacts.Distinct().Take(5));
                            break;
                        }
                        float step=Mathf.Min(cc.height>1.3f?.068f:.042f,dist);
                        cc.Move(dir.normalized*step+Vector3.down*.025f);
                        if(cc.bounds.Intersects(gate.bounds))tripped=true;
                        if(j%6==0)log.AppendLine(parts[0]+" "+PrintPoint(Foot()));
                    }
                    if(reason!=null)break;
                    settle();log.AppendLine(parts[0]+" at "+PrintPoint(Foot()));
                }
                bool expectAlarm=parts[0].StartsWith("Main")||parts[0].StartsWith("Lane");
                bool ok=closed==(reason!=null)&&expectAlarm==tripped;
                if(ok)passed++;else failed++;
                sb.AppendLine(parts[0]+(ok?" ok ":" FAIL ")+(reason??PrintPoint(Foot()))+(tripped?" gate":""));
            }
            finally{Object.DestroyImmediate(g);}
        }
        File.WriteAllText(D+"walktrace.txt",log.ToString());
        string msg=passed+" passed, "+failed+" failures, scene dirty="+s.isDirty+"\n"+sb;
        File.WriteAllText(D+"walk.txt",msg);
        return msg;
    }
}
