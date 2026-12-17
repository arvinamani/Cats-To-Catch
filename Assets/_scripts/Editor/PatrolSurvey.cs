using UnityEditor.SceneManagement;
using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
namespace LostCatsPrototype {
[InitializeOnLoad] static class PatrolSurvey{
    const string pending="PatrolSurvey.Active";
    static void Log(string s)=>Debug.Log("[Patrol] "+s);
    static GameManager Game=>Object.FindAnyObjectByType<GameManager>();
    static CatController[] Cats=>Object.FindObjectsByType<CatController>(FindObjectsInactive.Include);
    static string Full(Transform t)=>t?(t.parent?Full(t.parent)+"/":"")+t.name:"none";
    static PatrolSurvey(){EditorApplication.playModeStateChanged+=Changed;}
    [MenuItem("Tools/Lost Cats/Inspect routes %#&h")]
    static void Survey(){
        var g=Game;
        var grid=g.grid;
        Log($"dirty={SceneManager.GetActiveScene().isDirty} playing={Application.isPlaying} registered="+string.Join(",",g.cats.Select(c=>c?c.name:"none")));
        grid.Rebuild();
        Log($"cell={grid.cellSize} radius={grid.AgentSize(out _)} mask={grid.ObstacleMask}");
        var mc=Cats.First(c=>c.name=="Menuc");
        var testpath=new List<Vector3>();
        for(int i=0;i<4;i++){
            var start=mc.patrolPoints[i].position;
            var goal=mc.patrolPoints[(i+1)%4].position;
            Log($"route {i+1} y={grid.SurfaceY(start)} valid={grid.Walkable(start)} reachable={grid.FindPath(start,goal,testpath)} path={string.Join(" ",testpath)}");
        }
        for(int i=0;i<=12;i++){
            Vector3 v=new Vector3(-6f+.1f*i,0,-16.25f);
            v.y=grid.SurfaceY(v);
            var gg=Physics.OverlapCapsule(v+Vector3.up*.31f,v+Vector3.up*.38f,.29f,grid.ObstacleMask,QueryTriggerInteraction.Ignore);
            Log($"door {v.ToString("F3")} "+string.Join(";",Physics.RaycastAll(v+Vector3.up*.8f, Vector3.down,1.5f).Select(h=>h.collider.name+"@"+h.point.y))+" overlap=" +string.Join(" ",gg.Select(c=>c.name+"@"+c.ClosestPointOnBounds(v).ToString("F2"))));
        }
        var map=new List<string>();
        for(int z=-90;z>=-260;z--){
            var line="";
            for(int x=-110;x<=80;x++){
                var v = new Vector3(x*.1f,0,z*.1f);
                line+=!grid.Walkable(v)?"#":grid.SurfaceY(v)>.45?"-":grid.SurfaceY(v)>.14?"s":grid.SurfaceY(v)>.09?"=":".";
            }
            map.Add(line);
        }
        System.IO.File.WriteAllLines("Temp/MenucPassages.txt",map);
        var cols=Physics.OverlapBox(new Vector3(-5,.6f,-21),new Vector3(8,.59f,10),Quaternion.identity,grid.ObstacleMask,QueryTriggerInteraction.Ignore);
        var list=cols.Where(c=>!g.IsFloor(c)).OrderBy(c=>c.name).Select(c=>$"{c.name} {c.GetType().Name} {c.bounds.center.ToString("F3")} {c.bounds.size.ToString("F3")} top={c.bounds.max.y:F3}");
        System.IO.File.WriteAllLines("Temp/MenucFloorSurvey.txt",list);
        foreach(var sz in new[]{.3888f,.24f}){
            var oldsize=grid.cellSize;
            try {
                grid.cellSize=sz;grid.Rebuild();
                var way=mc.patrolPoints;
                Log($"fine {sz} startDoor={grid.FindPath(way[0].position,new Vector3(-3,0,-16.4f),testpath)} path={string.Join(" ",testpath)}");
                Log($"fine {sz} garage={grid.FindPath(way[0].position,way[3].position,testpath)} path={string.Join(" ",testpath)}");
            }finally{grid.cellSize=oldsize;}
        }
        grid.Rebuild();
        foreach(var cat in Cats){
            foreach(var t in cat.patrolPoints.Append(cat.transform)){
                var down=Physics.RaycastAll(t.position+Vector3.up,Vector3.down,2,grid.ObstacleMask,QueryTriggerInteraction.Ignore);
                Log(t.name+" beneath "+string.Join(",",down.Select(h=>h.collider.name+"@"+h.point.y.ToString("F3"))));
            }
        }
        string Blocks(Vector3 p){
            float r=grid.AgentSize(out _).x;
            return string.Join(",",Physics.OverlapCapsule(new Vector3(p.x,grid.Coverage.center.y+r+.02f,p.z),new Vector3(p.x,grid.Coverage.center.y+.42f,p.z),r,grid.ObstacleMask,QueryTriggerInteraction.Ignore).Where(c=>!(c is CharacterController)&&!g.IsFloor(c)).Select(c=>c.name));
        }
        var path=new List<Vector3>();
        foreach(var c in Cats){
            var motor=c.GetComponent<PathFollowingMotor>();
            var rig=c.GetComponent<CatAnimation>()?.rig;
            var p=c.transform.position;
            Log($"{Full(c.transform)} prefab={PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(c)} label={c.catName} enabled={c.isActiveAndEnabled} session={c.session==g} motor={motor.isActiveAndEnabled} grid={motor.grid==grid} animation={Full(rig?rig.transform:null)}");
            Log($"{c.name} start={p} valid={grid.Walkable(p)} blockedBy={Blocks(p)} speeds={c.patrolSpeed}/{c.fleeSpeed} spots={c.hidingSpots.Length}");
            foreach(var t in c.patrolPoints)Log(t?$"{Full(t)} pos={t.position} valid={grid.Walkable(t.position)} path={grid.FindPath(p,t.position,path)} blockedBy={Blocks(t.position)}":"null waypoint");
        }
        foreach(var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Where(t=>t.parent&&Full(t).StartsWith("Patrol Routes/")))Log($"route {Full(t)} {t.position}");
    }
    [MenuItem("Tools/Lost Cats/Test routes %#&b")]
    static void Test(){
        if(EditorApplication.isPlayingOrWillChangePlaymode||SceneManager.GetActiveScene().name!="Main"||EditorSceneManager.playModeStartScene)return;
        SessionState.SetBool(pending,true);EditorApplication.EnterPlaymode();
    }
    static void Changed(PlayModeStateChange state){
        if(!SessionState.GetBool(pending,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode)Game.StartCoroutine(Watch());
        if(state==PlayModeStateChange.EnteredEditMode){SessionState.EraseBool(pending);Log("back to edit dirty="+SceneManager.GetActiveScene().isDirty);}
    }
    static IEnumerator Watch(){
        float dt=Time.captureDeltaTime;
        try{
            Time.captureDeltaTime=.05f;
            var grid=Game.grid;
            var m=Game.cats.First(c=>c.name=="Menuc");
            if(!grid.FindPath(m.patrolPoints[0].position,m.patrolPoints[1].position,new List<Vector3>())){
                Log("trying .24 spacing");
                grid.cellSize=.24f;grid.Rebuild();
            }
            var all=Cats.Where(c=>c.isActiveAndEnabled).ToArray();
            var last=all.Select(c=>c.transform.position).ToArray();
            var lengths=new float[all.Length];
            var trace=all.Select(c=>new List<string>()).ToArray();
            Log("game cats="+string.Join(",",Game.cats.Select(c=>c?c.name:"missing")));
            var menuc=all.Single(c=>c.name=="Menuc");
            var arrivals=new List<int>();
            for(int i=0;i<1600;i++){
                yield return null;
                if(Game.Paused){Log("paused");break;}
                for(int k=0;k<all.Length;k++){
                    var c=all[k];
                    lengths[k]+=Vector3.Distance(c.transform.position,last[k]);
                    last[k]=c.transform.position;
                    var txt=c.CurrentState+" "+c.Decision;
                    if(trace[k].LastOrDefault()!=txt)trace[k].Add(txt);
                    if(c==menuc){
                        for(int j=0;j<4;j++)if(CatPerception.Distance(last[k],c.patrolPoints[j].position)<.1f && arrivals.LastOrDefault()!=j+1){
                            arrivals.Add(j+1);
                            Log($"arrived {j+1} t={i*.05f:F2} pos={last[k]}");
                        }
                    }
                    if(i==22||(i%70==30&&c==menuc))Log($"{c.name} at {last[k]} state {txt} pathEnd={(c.Motor.Path.Count>0?c.Motor.Path.Last().ToString():"none")} motor={c.Motor.Velocity} next={(c.Motor.HasPath?c.Motor.Path[c.Motor.Waypoint].ToString():"-")} rig={c.GetComponent<CatAnimation>()?.rig.GetFloat("Speed")}");
                }
            }
            Log("Menuc arrivals="+string.Join(",",arrivals));
            for(int k=0;k<all.Length;k++)Log($"{all[k].name} travelled {lengths[k]:F1} trace "+string.Join(" | ",trace[k].Take(12)));
        }finally{Time.captureDeltaTime=dt;EditorApplication.ExitPlaymode();}
    }
}
}
