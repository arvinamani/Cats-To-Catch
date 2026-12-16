using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace LostCatsPrototype
{
    public static class OverheadSceneBuilder
    {
        const string Root="Assets/LostCatsPrototype";
        const int ObstacleLayer=8;
        [MenuItem("Tools/Lost Cats/Create Cat Prototype Scene")]
        public static void Build()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            if(!AssetDatabase.IsValidFolder(Root))AssetDatabase.CreateFolder("Assets","LostCatsPrototype");
            if(!AssetDatabase.IsValidFolder(Root+"/Generated"))AssetDatabase.CreateFolder(Root,"Generated");
            var floor=Mat("Ground",new Color(.65f,.70f,.65f));var wall=Mat("Obstacles",new Color(.36f,.42f,.46f));
            var playerMat=Mat("Player",new Color(.22f,.57f,.88f));var hideMat=Mat("Shelter",new Color(.28f,.62f,.40f));
            var foodMat=Mat("Food",new Color(.92f,.22f,.40f));
            var patrolMat=Mat("Patrol",new Color(.30f,.75f,.80f));
            var catMats=new[]{Mat("CatOrange",new Color(.93f,.53f,.22f)),Mat("CatCream",new Color(.91f,.85f,.71f)),Mat("CatDark",new Color(.25f,.26f,.30f))};
            var environment=new GameObject("Greybox Environment").transform;
            Cube("Ground",new Vector3(0,-.1f,0),new Vector3(40,.2f,30),floor,environment,false);
            Cube("North Boundary",new Vector3(0,.7f,14.8f),new Vector3(40,1.4f,.4f),wall,environment,true);
            Cube("South Boundary",new Vector3(0,.7f,-14.8f),new Vector3(40,1.4f,.4f),wall,environment,true);
            Cube("West Boundary",new Vector3(-19.8f,.7f,0),new Vector3(.4f,1.4f,30),wall,environment,true);
            Cube("East Boundary",new Vector3(19.8f,.7f,0),new Vector3(.4f,1.4f,30),wall,environment,true);
            Cube("Building A",new Vector3(-10,1.5f,4),new Vector3(6,3,5),wall,environment,true);
            Cube("Building B",new Vector3(10,1.5f,4),new Vector3(6,3,5),wall,environment,true);
            Cube("Building C",new Vector3(0,1.5f,-6),new Vector3(7,3,4),wall,environment,true);
            Cube("Park Wall",new Vector3(0,.8f,5),new Vector3(5,1.6f,.6f),wall,environment,true);
            Cube("Alley Obstacle",new Vector3(-10,.7f,-7),new Vector3(3,1.4f,2),wall,environment,true);
            Cube("Parking Obstacle",new Vector3(11,.7f,-7),new Vector3(3,1.4f,2),wall,environment,true);
            var grid=new GameObject("A* Grid").AddComponent<NavigationGrid>();grid.obstacleMask=1<<ObstacleLayer;
            var session=new GameObject("Prototype Session").AddComponent<OverheadGameManager>();session.foodMaterial=foodMat;
            var player=Agent("Player",new Vector3(0,0,12),playerMat,grid,true);session.player=player.transform;session.playerMotor=player.GetComponent<PathFollowingMotor>();session.playerMotor.speed=5f;
            var camera=new GameObject("Main Camera").AddComponent<Camera>();camera.tag="MainCamera";camera.orthographic=true;camera.orthographicSize=15.5f;camera.transform.position=new Vector3(0,39,-28);camera.transform.LookAt(new Vector3(0,0,2));camera.gameObject.AddComponent<OverheadCameraFit>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.15f,.18f,.20f);session.view=camera;
            var light=new GameObject("Directional Light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.2f;light.transform.rotation=Quaternion.Euler(45,-35,0);
            RenderSettings.ambientLight=new Color(.65f,.65f,.65f);
            var markerRoot=new GameObject("AI Locations").transform;
            Vector3[][] routes={new[]{P(-15,-1),P(-15,9),P(-5,9),P(-5,-1)},new[]{P(5,-1),P(15,-1),P(15,9),P(5,9)},new[]{P(-7,-11),P(7,-11),P(7,-3),P(-7,-3)}};
            Vector3[][] shelters={new[]{P(-10,8),P(-14,4),P(-5,4)},new[]{P(10,8),P(14,4),P(5,4)},new[]{P(0,-9),P(-10,-9),P(11,-9)}};
            var cats=new List<CatController>();
            for(int i=0;i<3;i++)
            {
                var cat=Agent("Cat "+(i+1),routes[i][0],catMats[i],grid,false).AddComponent<CatController>();cat.catName=new[]{"Orange","Cream","Dark"}[i];cat.session=session;
                var group=new GameObject(cat.catName+" Locations").transform;group.SetParent(markerRoot);
                cat.patrolPoints=Markers("Patrol",routes[i],group,patrolMat);cat.hidingSpots=Markers("Shelter",shelters[i],group,hideMat);
                cats.Add(cat);
            }
            session.cats=cats.ToArray();
            string path=AssetDatabase.GenerateUniqueAssetPath(Root+"/Generated/CatPrototype.unity");
            EditorSceneManager.MarkSceneDirty(scene);if (!EditorSceneManager.SaveScene(scene,path)) throw new System.IO.IOException(path);Selection.activeGameObject=session.gameObject;
            Debug.Log("Cat prototype scene created: "+path+". Press Play; F1 toggles diagnostics.");
        }
        static Vector3 P(float x,float z)=>new Vector3(x,0,z);
        static Transform[] Markers(string name,Vector3[] positions,Transform parent,Material mat)
        {
            var result=new Transform[positions.Length];
            for(int i=0;i<positions.Length;i++)
            {
                var obj=new GameObject(name+" "+(i+1));obj.transform.SetParent(parent);obj.transform.position=positions[i];result[i]=obj.transform;
                if(mat!=null)Cube(name+" Marker",positions[i]+Vector3.up*.025f,name=="Patrol" ? new Vector3(.28f,.05f,.28f) : new Vector3(.8f,.05f,.8f),mat,obj.transform,false).GetComponent<Collider>().enabled=false;
            }
            return result;
        }
        static GameObject Agent(string name,Vector3 position,Material mat,NavigationGrid grid,bool player)
        {
            var root=new GameObject(name);root.transform.position=position;
            var controller=root.AddComponent<CharacterController>();controller.height=player ? 1.65f : .65f;controller.radius=player ? .32f : .24f;controller.center=Vector3.up*controller.height*.5f;controller.stepOffset=.08f;controller.skinWidth=.04f;controller.minMoveDistance=0;
            var motor=root.AddComponent<PathFollowingMotor>();motor.grid=grid;
            if(player)Shape(PrimitiveType.Capsule,"Player Body",root.transform,new Vector3(0,.82f,0),new Vector3(.64f,.82f,.64f),mat);
            else
            {
                Shape(PrimitiveType.Sphere,"Body",root.transform,new Vector3(0,.28f,0),new Vector3(.45f,.45f,.72f),mat);
                Shape(PrimitiveType.Sphere,"Head",root.transform,new Vector3(0,.43f,.34f),new Vector3(.36f,.36f,.36f),mat);
                Shape(PrimitiveType.Cube,"Left Ear",root.transform,new Vector3(-.11f,.65f,.34f),new Vector3(.10f,.15f,.10f),mat);
                Shape(PrimitiveType.Cube,"Right Ear",root.transform,new Vector3(.11f,.65f,.34f),new Vector3(.10f,.15f,.10f),mat);
                var tail=Shape(PrimitiveType.Capsule,"Tail",root.transform,new Vector3(0,.39f,-.43f),new Vector3(.11f,.24f,.11f),mat);tail.transform.localRotation=Quaternion.Euler(-40,0,0);
            }
            return root;
        }
        static GameObject Shape(PrimitiveType type,string name,Transform parent,Vector3 localPos,Vector3 scale,Material mat)
        {
            var obj=GameObject.CreatePrimitive(type);obj.name=name;obj.transform.SetParent(parent,false);obj.transform.localPosition=localPos;obj.transform.localScale=scale;
            Object.DestroyImmediate(obj.GetComponent<Collider>());obj.GetComponent<Renderer>().sharedMaterial=mat;return obj;
        }
        static GameObject Cube(string name,Vector3 pos,Vector3 scale,Material mat,Transform parent,bool obstacle)
        {
            var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);obj.name=name;obj.transform.SetParent(parent);obj.transform.position=pos;obj.transform.localScale=scale;obj.GetComponent<Renderer>().sharedMaterial=mat;if(obstacle)obj.layer=ObstacleLayer;return obj;
        }
        static Material Mat(string name,Color color)
        {
            string path=Root+"/Generated/"+name+".mat";var existing=AssetDatabase.LoadAssetAtPath<Material>(path);if(existing!=null)return existing;
            var rp=QualitySettings.renderPipeline ?? GraphicsSettings.currentRenderPipeline;string pipeline=rp==null?"":rp.GetType().Name;
            string shaderName=pipeline.Contains("HDRender")?"HDRP/Lit":pipeline.Contains("Universal")?"Universal Render Pipeline/Lit":"Standard";
            var shader=Shader.Find(shaderName);if(shader==null)shader=Shader.Find("Standard");if(shader==null)shader=Shader.Find("Unlit/Color");
            var material=new Material(shader);material.name=name;
            if(material.HasProperty("_BaseColor"))material.SetColor("_BaseColor",color);else if(material.HasProperty("_Color"))material.SetColor("_Color",color);
            AssetDatabase.CreateAsset(material,path);return material;
        }
    }
}

