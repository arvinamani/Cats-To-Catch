using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;
namespace LostCatsPrototype
{
    [InitializeOnLoad]
    static class ScaleSurvey
    {
        const string Main="Assets/Scenes/Main.unity";
        static GameManager Game=>Object.FindAnyObjectByType<GameManager>();
        static void Log(string s)=>Debug.Log("[Scale] "+s);
        static Bounds MeshBounds(TownWanderer w){
            var mesh=new Mesh();
            var b=new Bounds(w.transform.position+Vector3.up*.9f,Vector3.zero);
            foreach(var r in w.GetComponentsInChildren<SkinnedMeshRenderer>()){
                if(!r.enabled)continue;
                r.BakeMesh(mesh);
                foreach(var v in mesh.vertices)b.Encapsulate(r.transform.TransformPoint(v));
            }
            Object.DestroyImmediate(mesh);
            return b;
        }
        static string Floor(Vector3 p)=>string.Join(" ",Physics.RaycastAll(new Vector3(p.x,1.25f,p.z),Vector3.down,3,~0,QueryTriggerInteraction.Ignore).Where(h=>!(h.collider is CharacterController)).Select(h=>h.collider.name+"@"+h.point.y.ToString("F3")));
        static void Survey(){
            Physics.SyncTransforms();
            var game=Game;
            Log($"dirty={SceneManager.GetActiveScene().isDirty} ground {game.ground.name} {game.ground.bounds} layer={game.ground.gameObject.layer}");
            var cc=game.player.GetComponent<CharacterController>();
            Log($"player {game.player.position} scale {game.player.lossyScale} camera {game.eyes.transform.position} local {game.eyes.transform.localPosition} fov {game.eyes.fieldOfView} height {cc.height} radius {cc.radius} skin {cc.skinWidth} {Floor(game.player.position)}");
            foreach(var w in Object.FindObjectsByType<TownWanderer>()){
                var b=MeshBounds(w);
                var r=w.GetComponent<PedestrianStride>().rig;
                Log($"{w.name} pos={w.transform.position} body={w.GetComponent<CharacterController>().height} rig={r.transform.localScale} feet={b.min.y:F3} top={b.max.y:F3} size={b.size} ankle={r.GetBoneTransform(HumanBodyBones.LeftFoot).position.y:F3} {Floor(w.transform.position)}");
            }
            foreach(var cat in game.cats)if(cat)Log($"{cat.name} active={cat.isActiveAndEnabled} root={cat.transform.position} {cat.GetComponent<CharacterController>().bounds} {Floor(cat.transform.position)}");
            foreach(var car in Object.FindObjectsByType<TrafficCar>()){
                var art=car.transform.GetChild(0);Log($"{car.name} pos={car.transform.position} model={art.localScale} bounds={art.GetComponent<Renderer>().bounds} wheel={car.wheels[0].GetComponent<Renderer>().bounds.min.y:F3} {Floor(car.transform.position)}");
            }
            foreach(var g in Object.FindObjectsByType<Collider>().Where(c=>c.name.StartsWith("SM_Env_Sidewalk")||c.name.StartsWith("SM_Env_Road")).GroupBy(c=>c.name.Split(' ')[0]))Log($"{g.Key} colliders {g.Count()} bounds={g.First().bounds}");
            Log($"Road {Floor(new Vector3(0,0,2.5f))} pavement {Floor(new Vector3(2.5f,0,-2.5f))} crossing {Floor(new Vector3(12.5f,0,2.5f))}");
        }
        const string Pending="Scale.Verify";
        static ScaleSurvey(){EditorApplication.playModeStateChanged+=Changed;}
        [MenuItem("Tools/Lost Cats/Test ground %#&k")]
        static void Verify(){
            if(EditorApplication.isPlayingOrWillChangePlaymode||SceneManager.GetActiveScene().path!=Main||EditorSceneManager.playModeStartScene||!Object.FindAnyObjectByType<TownTraffic>())return;
            SessionState.SetBool(Pending,true);
            EditorApplication.EnterPlaymode();
        }
        static void Changed(PlayModeStateChange mode){
            if(!SessionState.GetBool(Pending,false))return;
            if(mode==PlayModeStateChange.EnteredPlayMode)Game.StartCoroutine(Drive());
            if(mode==PlayModeStateChange.EnteredEditMode){
                SessionState.EraseBool(Pending);
                Log("returned to edit mode");
            }
        }
        static IEnumerator Drive(){
            float saved=Time.captureDeltaTime;
            var checks=Test();
            try{
                Time.captureDeltaTime=.04f;
                while(true){
                    bool more;
                    try{more=checks.MoveNext();}
                    catch(Exception ex){Log("FAIL "+ex);break;}
                    if(!more){Log("PASS complete");break;}
                    yield return checks.Current;
                }
            }finally{
                Time.captureDeltaTime=saved;
                EditorApplication.ExitPlaymode();
            }
        }
        static void Require(bool ok,string why){if(!ok)throw new Exception(why);}
        static IEnumerator Test(){
            for(int i=0;i<5;i++)yield return null;
            var game=Game;
            var walkers=Object.FindObjectsByType<TownWanderer>();
            var cars=Object.FindObjectsByType<TrafficCar>();
            var cat=game.cats.First(c=>c&&c.isActiveAndEnabled);
            var player=game.player;
            var cc=player.GetComponent<CharacterController>();
            var hp=player.GetComponent<PlayerHealth>();
            var cam=game.eyes.transform;
            var streets=walkers[0].streets;
            Log($"start floor={game.ground.bounds.max.y:F3} player={player.position.y:F3} camera={cam.position.y:F3} grounded={cc.isGrounded} officer={Object.FindAnyObjectByType<OfficerDialogue>().CanTalk} paused={game.Paused} cat={cat.transform.position}");
            foreach(var w in walkers){
                var b=MeshBounds(w);
                Log($"{w.name} height={b.size.y:F3} foot={b.min.y:F3} ground={Support(w.transform.position):F3}");
            }
            var nodes=Object.FindObjectsByType<RoadJunction>();
            var max=new Vector3(1.29f,.82f,3.13f);
            int paths=0;
            var blocked=new HashSet<string>();
            foreach(var node in nodes)
            foreach(var from in node.exits)
            foreach(var next in node.exits){
                if(from==next&&!node.IsEnd)continue;
                paths++;
                var path=new RoadLeg(cars[0].traffic,from,node,next);
                for(float d=0;d<=path.Length;d+=.4f){
                    var pose=path.Sample(d);
                    foreach(var c in Physics.OverlapBox(pose.position+Vector3.up*1.09f,max,pose.rotation,~0,QueryTriggerInteraction.Ignore)){
                        if(c is CharacterController||c==game.ground)continue;
                        blocked.Add(c.name);
                    }
                }
            }
            Log($"lane clearance {paths} blocked={string.Join(",",blocked)}");
            var prev=cat.transform.position;
            float movedCat=0;
            var feet=new List<float>();
            var walked=new float[8];
            var travelled=new float[5];
            int overlap=0,cross=0;
            string worst="";
            float high=-10;
            int off=0;
            var boxes=cars.Select(c=>c.GetComponent<BoxCollider>()).ToArray();
            for(int j=0;j<1150;j++){
                Require(!game.Paused&&!game.Finished,"paused or over");
                movedCat+=Vector3.Distance(prev,cat.transform.position);
                prev=cat.transform.position;
                for(int i=0;i<5;i++){
                    var car=cars[i];travelled[i]+=car.Speed*Time.deltaTime;
                    for(int k=0;k<i;k++){
                        var t=cars[k].transform;
                        if(Physics.ComputePenetration(boxes[i],car.transform.position,car.transform.rotation,boxes[k],t.position,t.rotation,out _,out var dep))overlap++;
                    }
                    foreach(var w in walkers){
                        var pos=car.transform.InverseTransformPoint(w.transform.position)-boxes[i].center;
                        if(Mathf.Abs(pos.x)<boxes[i].size.x/2 && Mathf.Abs(pos.z)<boxes[i].size.z/2)overlap++;
                    }
                }
                for(int i=0;i<walkers.Length;i++){
                    var w=walkers[i];
                    walked[i]+=w.Speed*Time.deltaTime;
                    if(!streets.OnSidewalk(w.transform.position))cross++;
                    if(!streets.Allowed(w.transform.position))off++;
                    if(j%11!=0)continue;
                    var b=MeshBounds(w);
                    float gap=b.min.y-Support(w.transform.position);
                    feet.Add(gap);
                    if(gap>high){high=gap;worst=w.name+" "+w.transform.position+" "+Floor(w.transform.position);}
                }
                yield return null;
            }
            feet.Sort();
            Log($"foot gap min={feet.First():F3} mean={feet.Average():F3} median={feet[feet.Count/2]:F3} p95={feet[(int)(.95f*feet.Count)]:F3} max={feet.Last():F3} at {worst}");
            Log($"pedestrians {string.Join(",",walked.Select(x=>x.ToString("F1")))} off={off} crossings={cross} cat={movedCat:F1} at {prev} speed={cat.Motor.Velocity} {cat.Decision}");
            Log($"cars min {travelled.Min()} overlap {overlap} hp={hp.HalfHearts}");

            var start=cam.rotation;
            var suspect=new Vector3(1.55f,.07f,-2.15f);
            foreach(var nearby in Physics.OverlapSphere(suspect+Vector3.up*.4f,.45f,~0,QueryTriggerInteraction.Ignore))
                Log($"near blocked test {nearby.name} floor={game.IsFloor(nearby)} bounds={nearby.bounds}");
            foreach(var target in new[]{new Vector3(.2f,.07f,-2.9f),new Vector3(-1.25f,.01f,1.8f)}){
                cam.rotation=Quaternion.LookRotation(target-cam.position);
                bool ok=game.PlaceFood();
                Log($"food {target} ok={ok} msg={game.Message} nav={game.grid.Walkable(target)}");
            }
            if(game.Foods.Count<2){
                for(float x=-2;x<2.2f && game.Foods.Count<2;x+=.5f)
                for(float z=-.8f;z>=-2.9f && game.Foods.Count<2;z-=.5f){
                    var dst=new Vector3(x,.07f,z);
                    cam.rotation=Quaternion.LookRotation(dst-cam.position);
                    if(game.PlaceFood())Log($"clear sidewalk food at {game.Foods.Last().transform.position}");
                }
            }
            Log("dishes "+string.Join(", ",game.Foods.Select(f=>f.transform.position)));
            cam.rotation=start;
            Require(movedCat>3&&walked.Min()>5&&travelled.Min()>75&&overlap==0&&off==0&&game.Foods.Count>=2,"movement or food");
            Require(feet[(int)(.95f*feet.Count)]<.045f&&feet[feet.Count/2]>-.03f,"ground");
            var vehicle=cars.First(t=>t.Speed>3&&t.Leg.Length-t.Distance>9);
            var q=vehicle.Leg.Sample(vehicle.Distance+7);
            cc.enabled=false;player.position=q.position+Vector3.up*.12f;cc.enabled=true;Physics.SyncTransforms();
            for(int i=0;i<95&&hp.HalfHearts==10;i++)yield return null;
            Require(hp.HalfHearts==5,"impact");
        }
        static float Support(Vector3 p){
            return Physics.RaycastAll(new Vector3(p.x,.45f,p.z),Vector3.down,.6f,~0,QueryTriggerInteraction.Ignore)
                .Where(h=>Game.IsFloor(h.collider)).Select(h=>h.point.y).DefaultIfEmpty(.01f).Max();
        }
    }
}
