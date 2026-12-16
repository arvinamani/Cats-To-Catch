using System;
using System.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using static LostCatsPrototype.CatPerception;
using State = LostCatsPrototype.CatController.State;

namespace LostCatsPrototype
{
    [InitializeOnLoad]
    static class FirstPersonChecks
    {
        const string ScenePath = "Assets/Scenes/test scene.unity";
        const string Pending = "LostCats.FirstPerson.Run";
        const string Previous = "LostCats.FirstPerson.StartScene";

        static FirstPersonChecks() => EditorApplication.playModeStateChanged += Mode;

        [MenuItem("Tools/Lost Cats/Play test scene %#&u")]
        static void Play() => Begin("play");

        [MenuItem("Tools/Lost Cats/Check first-person controls and shelters %#&y")]
        static void Run() => Begin("test");

        static void Begin(string action)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            if (!scene) { Debug.LogError("Missing " + ScenePath); return; }
            SessionState.SetString(Previous,AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetString(Pending,action);
            // Test the saved scene in isolation without closing unsaved work in the editor.
            EditorSceneManager.playModeStartScene = scene;
            EditorApplication.EnterPlaymode();
        }

        static void Mode(PlayModeStateChange mode)
        {
            string action = SessionState.GetString(Pending,"");
            if (action == "") return;
            if (mode == PlayModeStateChange.EnteredEditMode)
            {
                string previous = SessionState.GetString(Previous,"");
                EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(previous) ? null :
                    AssetDatabase.LoadAssetAtPath<SceneAsset>(previous);
                SessionState.EraseString(Pending);
                SessionState.EraseString(Previous);
                return;
            }
            if (mode != PlayModeStateChange.EnteredPlayMode || action != "test") return;
            var game = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            if (game) game.StartCoroutine(Drive(game));
            else { Debug.LogError("[FPS] FAIL missing Game Manager"); EditorApplication.ExitPlaymode(); }
        }

        static IEnumerator Drive(GameManager game)
        {
            float savedStep = Time.captureDeltaTime;
            Time.captureDeltaTime = .05f;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                yield return null;
                yield return null;
                var checks = Checks(game,keyboard,mouse);
                while (true)
                {
                    bool more;
                    try { more = checks.MoveNext(); }
                    catch (Exception ex) { Debug.LogError("[FPS] FAIL " + ex); break; }
                    if (!more) { Debug.Log("[FPS] PASS complete first-person cycle"); break; }
                    yield return checks.Current;
                }
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
                Time.captureDeltaTime = savedStep;
                EditorApplication.ExitPlaymode();
            }
        }

        static void Check(bool ok,string name)
        {
            if (!ok) throw new Exception(name);
            Debug.Log("[FPS] PASS " + name);
        }

        static void Place(Transform target, Vector3 p, Vector3 forward)
        {
            target.SetPositionAndRotation(p,Quaternion.LookRotation(forward));
            Physics.SyncTransforms();
        }

        static IEnumerator Checks(GameManager game, Keyboard keyboard, Mouse mouse)
        {
            void Keys(params Key[] keys) => InputSystem.QueueStateEvent(keyboard,new KeyboardState(keys));
            var player = game.player;
            var fp = player.GetComponent<FirstPersonPlayer>();
            var grab = fp.grab;
            void MouseButtonDown() => InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
            void MouseUp() => InputSystem.QueueStateEvent(mouse,new MouseState());
            void Pitch(float degrees)
            {
                float diff = Mathf.DeltaAngle(fp.eyes.transform.localEulerAngles.x,degrees);
                InputSystem.QueueStateEvent(mouse,new MouseState { delta=new Vector2(0,diff/(fp.invertY?fp.sensitivity:-fp.sensitivity)) });
            }
            void Aim(Transform cat)
            {
                Vector3 to = cat.position + Vector3.up*.325f - fp.eyes.transform.position;
                player.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(to,Vector3.up));
                Pitch(-Mathf.Asin(to.normalized.y)*Mathf.Rad2Deg);
            }
            var a = game.cats[0];
            var b = game.cats[1];
            var c = game.cats[2];
            Check(SceneManager.GetActiveScene().path == ScenePath && fp.gameManager == game &&
                !fp.eyes.orthographic && fp.eyes.transform.parent == player && !player.GetComponent<PathFollowingMotor>(),
                "first-person camera and direct controller");
            foreach (var cat in game.cats)
                Check(cat.session == game && cat.Motor.grid == game.grid && cat.patrolPoints.Length == 4 &&
                    cat.hidingSpots.Length == 3 && cat.GetComponentsInChildren<Renderer>().Length == 1,
                    cat.catName + " references and single model");
            var grid = game.grid;
            var route = new System.Collections.Generic.List<Vector3>();
            Check(!grid.Walkable(new Vector3(10,0,4)) && !grid.Visible(new Vector3(0,.4f,4),new Vector3(0,.4f,6)) &&
                grid.FindPath(new Vector3(0,0,7),Vector3.zero,route) && route.Count > 1,
                "buildings block A* and park wall occludes sight");
            Place(player,new Vector3(0,0,11),Vector3.forward);
            Vector3[] moves = {Vector3.forward,Vector3.left,Vector3.back,Vector3.right,
                (Vector3.forward+Vector3.right).normalized};
            Key[][] inputs = {new[]{Key.W},new[]{Key.A},new[]{Key.S},new[]{Key.D},new[]{Key.W,Key.D}};
            for (int i=0;i<inputs.Length;i++)
            {
                Vector3 start = player.position;
                Keys(inputs[i]);
                for (int f=0;f<4;f++) yield return null;
                Keys();
                yield return null;
                Vector3 expected = start + moves[i] * (.2f * fp.walkSpeed);
                Check(Distance(player.position,expected)<.05f,string.Join("+",inputs[i])+" heading and speed "+player.position);
            }
            Vector3 sprintStart=player.position;
            Keys(Key.S,fp.sprintKey);
            for(int i=0;i<4;i++) yield return null;
            Keys();
            yield return null;
            Check(Mathf.Abs(Distance(sprintStart,player.position)-.2f*fp.sprintSpeed)<.04f,"Shift sprint speed");
            Vector3 before = player.position;
            var oldPitch = fp.eyes.transform.localEulerAngles.x;
            InputSystem.QueueStateEvent(mouse,new MouseState{delta=new Vector2(100,50)}.WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState());
            yield return null;
            Check(Mathf.Abs(Mathf.DeltaAngle(player.eulerAngles.y,100*fp.sensitivity))<.5f &&
                Mathf.Abs(Mathf.DeltaAngle(oldPitch,fp.eyes.transform.localEulerAngles.x))>1 &&
                Distance(before,player.position)<.01f,"mouse yaw and pitch without click movement");
            Check(grab.Current==PlayerGrab.Phase.Reach,"empty click starts reach");
            Keys(Key.Escape);
            yield return null;
            Keys();
            yield return null;
            Check(!fp.Looking && Cursor.lockState == CursorLockMode.None && game.Paused &&
                grab.Current==PlayerGrab.Phase.Ready,"Esc pauses and cancels pending grab");
            float frozen=game.Remaining;
            for(int i=0;i<5;i++) yield return null;
            Check(frozen==game.Remaining && game.Captured==0,"timer and contact stay paused");
            InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState());
            yield return null;
            Check(fp.Looking && Cursor.lockState==CursorLockMode.Locked && !game.Paused &&
                grab.Current==PlayerGrab.Phase.Ready,"resume click does not grab");
            Place(player,new Vector3(0,0,7),Vector3.back);
            Keys(Key.W);
            for (int f=0;f<12;f++) yield return null;
            Keys();
            yield return null;
            Check(player.position.z>5.5f && player.position.z<6,"solid wall blocks movement");
            Pitch(55);
            yield return null;
            Check(!game.PlaceFood() && game.FoodLeft==game.startingFood,"food blocked by solid wall");
            Pitch(-15);
            yield return null;
            Check(!game.PlaceFood() && game.FoodLeft==game.startingFood,"sky placement costs nothing");
            bool debug = CatSession.DebugVisible;
            Keys(fp.debugKey);
            yield return null;
            Keys();
            yield return null;
            Check(debug!=CatSession.DebugVisible,"debug key toggles HUD");
            b.enabled = c.enabled = false;
            b.Motor.Stop();
            c.Motor.Stop();
            a.Motor.Stop();
            Place(a.transform,new Vector3(-15,0,-1),Vector3.forward);
            Place(player,new Vector3(-15,0,-4),Vector3.forward);
            float end = Time.time+10;
            while(a.CurrentState!=State.Hide && Time.time<end) yield return null;
            Check(a.CurrentState==State.Hide && !a.Exposed,"cat reaches cover and hides");
            var old = a.Shelter;
            Vector3 lane = old.position.z > 7 ? Vector3.right : Vector3.forward;
            Place(player,old.position-lane*2, lane);
            yield return new WaitForSeconds(.35f);
            Check(a.CurrentState==State.Hide,"nearby player outside marker does not flush cat");
            Place(player,old.position-lane*1.1f,lane);
            Aim(a.transform);
            yield return null;
            MouseButtonDown();
            yield return null;
            MouseUp();
            yield return new WaitForSeconds(.3f);
            Check(grab.Missed && game.Captured==0 && a.CurrentState==State.Hide,"aimed hidden cat is safe");
            yield return new WaitForSeconds(.55f);
            Place(player,old.position-lane*2,lane);
            Keys(Key.W);
            for (int f=0;f<10;f++) yield return null;
            Keys();
            yield return null;
            Check(Distance(player.position,old.position)<.12f,"walk directly onto occupied shelter");
            yield return new WaitForSeconds(.5f);
            Check(a.Shelter!=old && a.CurrentState==State.Flee && Distance(a.transform.position,old.position)>1,
                "camped shelter released and cat moving");
            end=Time.time+10;
            while(a.CurrentState!=State.Hide && Time.time<end) yield return null;
            Check(a.CurrentState==State.Hide && a.Shelter!=old,"alternate shelter reached");
            Keys(Key.S);
            for (int f=0;f<8;f++) yield return null;
            Keys();
            yield return null;
            Check(Distance(player.position,old.position)>1.3f,"can back away after camping");
            Vector3 meal = a.Shelter.position+Vector3.forward*2;
            Place(player,meal+Vector3.forward*1.5f,Vector3.back);
            Pitch(Mathf.Atan2(fp.eyes.transform.localPosition.y+.04f,1.5f)*Mathf.Rad2Deg);
            yield return null;
            Keys(fp.foodKey);
            yield return null;
            Keys();
            yield return null;
            Check(game.FoodLeft==game.startingFood-1 && game.Foods.Count==1 &&
                Distance(game.Foods[0].transform.position,meal)<.1f,"F places food at the aimed ground point");
            Check(!game.PlaceFood() && game.FoodLeft==game.startingFood-1,"stacked food rejected");
            Place(player,new Vector3(0,0,12),Vector3.back);
            end=Time.time+6;
            while(a.CurrentState!=State.Eat && Time.time<end) yield return null;
            Check(a.CurrentState==State.Eat && game.Foods[0].Consumed,"safe food draws cat out");

            Place(player,meal+Vector3.right,Vector3.left);
            Aim(a.transform);
            Keys(Key.E);
            yield return null;
            Keys();
            yield return null;
            Check(game.Captured==0 && grab.Target==a,"ready reticle, E cannot capture");
            Vector3 idle=grab.hands.left.wrist.localPosition;
            MouseButtonDown();
            yield return null;
            MouseUp();
            yield return null;
            MouseButtonDown();
            yield return null;
            MouseUp();
            Check(game.Captured==0 && Vector3.Distance(idle,grab.hands.left.wrist.localPosition)>.02f,
                "hands move before contact without early capture");
            for(int i=0;i<3;i++) yield return null;
            Check(a.CurrentState==State.Captured && game.Captured==1,"one catch at contact despite repeated clicks");
            yield return new WaitForSeconds(.35f);
            Check(grab.Current==PlayerGrab.Phase.Ready && Vector3.Distance(idle,grab.hands.left.wrist.localPosition)<.001f,
                "success retracts both hands without miss delay");

            // Isolate aim tests from patrol decisions, leaving real colliders and motors enabled.
            foreach(var cat in new[]{b,c})
            {
                cat.perception.detectionRadius=.01f;
                cat.patrolPoints=Array.Empty<Transform>();
                cat.enabled=true;
            }
            Place(player,Vector3.zero,Vector3.forward);
            Place(b.transform,Vector3.forward*1.15f,Vector3.forward);
            Place(c.transform,Vector3.right*5,Vector3.forward);
            Aim(b.transform);
            yield return null;
            yield return null;
            Check(grab.Target==b,"stationary target selected");
            var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position=new Vector3(0,.95f,.55f);
            wall.transform.localScale=new Vector3(2,1.9f,.1f);
            Physics.SyncTransforms();
            MouseButtonDown();
            yield return null;
            MouseUp();
            yield return new WaitForSeconds(.3f);
            Check(grab.Missed && game.Captured==1,"intervening cover blocks a close grab");
            UnityEngine.Object.Destroy(wall);
            yield return new WaitForSeconds(.2f);
            MouseButtonDown();
            yield return null;
            MouseUp();
            yield return null;
            Check(grab.Current==PlayerGrab.Phase.Recovery && game.Captured==1,"click ignored during recovery");
            yield return new WaitForSeconds(.3f);
            Check(grab.Current==PlayerGrab.Phase.Ready && grab.Target==b,"aim available again after recovery");

            player.rotation=Quaternion.LookRotation(Vector3.right);
            MouseButtonDown();
            Keys(Key.S);
            yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState{delta=new Vector2(20,0)});
            yield return null;
            Keys();
            yield return new WaitForSeconds(.2f);
            Check(grab.Missed && game.Captured==1 && player.position.x<-.1f && player.eulerAngles.y>91,
                "off-aim miss while movement and look stay responsive");
            yield return new WaitForSeconds(.6f);

            Place(player,Vector3.zero,Vector3.forward);
            Place(b.transform,Vector3.forward*2.5f,Vector3.forward);
            Aim(b.transform);
            yield return null;
            yield return null;
            Check(!grab.Target,"out-of-range cat has no ready prompt");
            MouseButtonDown();
            yield return null;
            MouseUp();
            yield return new WaitForSeconds(.3f);
            Check(grab.Missed && game.Captured==1,"aim radius does not extend reach");
            yield return new WaitForSeconds(.6f);

            Place(b.transform,Vector3.forward*1.45f,Vector3.forward);
            Aim(b.transform);
            yield return null;
            yield return null;
            Check(grab.Target==b,"camera reach replaces old flat radius");
            MouseButtonDown();
            yield return null;
            MouseUp();
            b.patrolSpeed=6;
            b.Motor.acceleration=40;
            b.Motor.GoTo(Vector3.forward*3.5f);
            yield return new WaitForSeconds(.3f);
            Check(grab.Missed && b.transform.position.z>1.8f && game.Captured==1,"moving cat escapes between input and contact");
            yield return new WaitForSeconds(.6f);

            b.Motor.Stop();
            Place(b.transform,Vector3.forward*1.15f,Vector3.forward);
            Place(c.transform,new Vector3(.44f,0,1.15f),Vector3.forward);
            Aim(b.transform);
            yield return null;
            yield return null;
            Check(grab.Target==b,"centered cat wins overlapping aim query");
            MouseButtonDown();
            yield return null;
            MouseUp();
            yield return new WaitForSeconds(.5f);
            Check(game.Captured==2 && b.CurrentState==State.Captured && c.Exposed,"only one cat per grab");

            Place(c.transform,Vector3.forward,Vector3.forward);
            c.perception.detectionRadius=5;
            Aim(c.transform);
            yield return null;
            Keys(Key.W);
            MouseButtonDown();
            yield return null;
            MouseUp();
            yield return null;
            Check(c.CurrentState==State.Flee && c.Motor.HasPath,"cat keeps fleeing during reach");
            yield return new WaitForSeconds(.25f);
            Keys();
            Check(grab.Missed && game.Captured==2,"running over a cat without tracking it misses");
            yield return new WaitForSeconds(.6f);

            // Follow the cat once it is running. Start behind it on a clear lane.
            c.Motor.Stop();
            Place(c.transform,new Vector3(-4,0,-9),Vector3.left);
            Place(player,new Vector3(-2.6f,0,-9),Vector3.left);
            c.hidingSpots = new[]{c.hidingSpots[1]};
            end = Time.time+2;
            while(c.Motor.Velocity.magnitude<4 && Time.time<end) yield return null;
            Check(c.CurrentState==State.Flee && c.Motor.Velocity.magnitude>=4,"cat at flight speed before sprint grab");
            Place(player,c.transform.position-c.Motor.Velocity.normalized*1.55f,-Vector3.right);
            Aim(c.transform);
            yield return null;
            Keys(Key.W,fp.sprintKey);
            MouseButtonDown();
            yield return null;
            MouseUp();
            yield return null;
            Pitch(52);
            yield return null;
            Check(game.Captured==2 && c.CurrentState==State.Flee,"live chase continues until contact");
            yield return new WaitForSeconds(.2f);
            Keys();
            Check(game.Finished && game.Captured==3 && !game.PlaceFood(),"sprint grab during pursuit and terminal state");
            MouseButtonDown();
            yield return null;
            MouseUp();
            yield return null;
            Check(grab.Current==PlayerGrab.Phase.Ready && game.Captured==3,"match end suppresses grabs");
        }
    }
}
