using System;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine;
using UnityEngine.SceneManagement;
using static LostCatsPrototype.CatPerception;
using State = LostCatsPrototype.CatController.State;

namespace LostCatsPrototype
{
    // Exercises the generated layout. Fixtures only alter transient Play Mode objects.
    [InitializeOnLoad]
    static class OverheadPlayChecks
    {
        const string Pending = "LostCatsPrototype.PendingChecks";
        static OverheadPlayChecks() => EditorApplication.playModeStateChanged += OnMode;

        [MenuItem("Tools/Lost Cats/Run Cat Play Checks %#&t")]
        static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!SceneManager.GetActiveScene().path.StartsWith("Assets/LostCatsPrototype/Generated/CatPrototype"))
            {
                Debug.LogWarning("Open the generated CatPrototype scene first.");
                return;
            }
            SessionState.SetBool(Pending,true);
            EditorApplication.EnterPlaymode();
        }

        static void OnMode(PlayModeStateChange mode)
        {
            if (!SessionState.GetBool(Pending,false)) return;
            if (mode == PlayModeStateChange.EnteredEditMode) SessionState.EraseBool(Pending);
            if (mode != PlayModeStateChange.EnteredPlayMode) return;
            SessionState.EraseBool(Pending);
            var session = UnityEngine.Object.FindAnyObjectByType<OverheadGameManager>();
            if (session != null) session.StartCoroutine(Drive(session));
            else { Debug.LogError("[LostCats] Session missing"); EditorApplication.ExitPlaymode(); }
        }

        static IEnumerator Drive(OverheadGameManager session)
        {
            yield return null;
            float oldStep = Time.captureDeltaTime;
            Time.captureDeltaTime = .1f;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var checks = Checks(session, keyboard);
            try
            {
                while (true)
                {
                    bool more;
                    try { more = checks.MoveNext(); }
                    catch (Exception ex) { Debug.LogError("[LostCats] FAIL " + ex); break; }
                    if (!more) { Debug.Log("[LostCats] PASS complete Play Mode cycle"); break; }
                    yield return checks.Current;
                }
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                Time.captureDeltaTime = oldStep;
                EditorApplication.ExitPlaymode();
            }
        }

        static Vector3 P(float x, float z) => new Vector3(x,0,z);
        static void Place(PathFollowingMotor motor, Vector3 p)
        {
            motor.Stop();
            var controller = motor.GetComponent<CharacterController>();
            controller.enabled = false;
            motor.transform.position = p;
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        static void Check(bool ok, string label)
        {
            if (!ok) throw new Exception(label);
            Debug.Log("[LostCats] PASS " + label);
        }

        static void Tap(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        }

        static IEnumerator Checks(OverheadGameManager s, Keyboard keyboard)
        {
            var player = s.playerMotor;
            var grid = player.grid;
            var a = s.cats[0];
            var b = s.cats[1];
            var c = s.cats[2];
            var path = new List<Vector3>();
            Check(s.cats.Length == 3 && s.FoodLeft == 3 && s.view != null && s.foodMaterial.shader.isSupported, "scene references and material");
            foreach (var cat in s.cats)
            {
                foreach (var p in cat.patrolPoints)
                    if (!grid.FindPath(cat.transform.position,p.position,path)) throw new Exception("Unreachable patrol " + cat.name);
                foreach (var p in cat.hidingSpots)
                    if (!grid.FindPath(cat.transform.position,p.position,path)) throw new Exception("Unreachable shelter " + cat.name);
            }
            Check(!grid.FindPath(P(0,0),P(10,4),path) && !grid.FindPath(P(0,0),P(30,0),path)
                && path.Count == 0, "valid patrols and shelters, blocked and off-map failure");

            // Two opposite cells are free, but neither orthogonal neighbour is.
            var fixture = new GameObject("Diagonal fixture");
            fixture.transform.position = P(100,100);
            var tiny = fixture.AddComponent<NavigationGrid>();
            tiny.size = new Vector2Int(2,2);
            tiny.cellSize = 2;
            foreach (int x in new[]{-1,1})
            {
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.layer = 8;
                wall.transform.SetParent(fixture.transform,false);
                wall.transform.localPosition = P(x,-x);
            }
            tiny.Rebuild();
            Check(tiny.Walkable(P(99,99)) && tiny.Walkable(P(101,101)) &&
                !tiny.FindPath(P(99,99),P(101,101),path), "isolated diagonal rejected");
            UnityEngine.Object.Destroy(fixture);

            bool debug = OverheadGameManager.DebugVisible;
            Tap(keyboard, Key.F1);
            yield return null;
            yield return null;
            Check(debug != OverheadGameManager.DebugVisible, "F1 input toggles debug");
            s.ToggleDebug();
            int[] visited = new int[3];
            float end = Time.time + 29;
            while (Time.time < end)
            {
                for (int i=0; i<3; i++)
                {
                    var cat = s.cats[i];
                    if (cat.CurrentState != State.Patrol || cat.Motor.Velocity.magnitude > cat.patrolSpeed + .01f ||
                        !grid.Walkable(cat.transform.position)) throw new Exception("Patrol " + cat.name + " " + cat.CurrentState);
                    for (int j=0; j<4; j++)
                        if (Distance(cat.transform.position,cat.patrolPoints[j].position) < .2f) visited[i] |= 1 << j;
                }
                yield return null;
            }
            Check(visited[0]==15 && visited[1]==15 && visited[2]==15, "three full patrol loops " + string.Join(",",visited));
            foreach (var cat in s.cats) { cat.enabled = false; cat.Motor.Stop(); }
            Check(s.MoveAt(s.view.WorldToScreenPoint(P(0,0))) && player.Path.Count > 1 &&
                !player.GoTo(P(10,4)) && player.HasPath, "screen click detour and invalid click preserves route");
            end = Time.time + 7;
            while (player.HasPath && Time.time < end)
            {
                if (!grid.Walkable(s.player.position) || player.Velocity.magnitude > player.speed + .01f)
                    throw new Exception("Player clearance/speed");
                yield return null;
            }
            Check(Distance(s.player.position,P(0,0)) < .1f && player.Velocity == Vector3.zero, "player steering and arrival " + s.player.position);
            foreach (Vector3 goal in new[] { P(16,8), P(-17,10), P(15,-12), P(-16,-12), P(0,12) })
            {
                if (!player.GoTo(goal)) throw new Exception("Detour plan failed " + goal);
                end = Time.time + 14;
                while (player.HasPath && Time.time < end)
                {
                    if (!grid.Walkable(player.transform.position)) throw new Exception("Detour clearance");
                    yield return null;
                }
                Check(Distance(player.transform.position,goal) < .1f,"obstacle detour " + goal + " reached " + player.transform.position);
            }
            Check(!a.escape.RouteSafe(P(-3,0),new List<Vector3>{P(3,0)},0,P(0,0)),
                "escape route through player rejected");
            a.enabled = true;
            Place(a.Motor,P(0,4));
            Place(player,P(0,6));
            float radius = a.captureRadius;
            a.captureRadius = 3;
            Check(!a.SeesPlayer && !a.CanCapture(), "wall blocks perception and capture");
            a.captureRadius = radius;
            Place(player,P(10,4));
            Check(!s.PlaceFood() && s.FoodLeft == 3,"invalid food placement costs nothing");
            Place(a.Motor,P(-15,-1));
            Place(player,P(-15,-4));
            var spots = a.hidingSpots;
            a.hidingSpots = new Transform[] { null, player.transform };
            yield return new WaitForSeconds(.4f);
            Check(a.CurrentState == State.Flee && a.Shelter == null && a.Motor.HasPath, "visible threat and fallback escape");
            a.hidingSpots = spots;
            yield return new WaitForSeconds(.8f);
            var initial = a.Shelter;
            Check(initial != null && !b.escape.Available(b,initial),"reachable shelter reserved");
            Place(player,initial.position);
            yield return new WaitForSeconds(.3f);
            Check(a.Shelter != null && a.Shelter != initial, "unsafe shelter reselected");
            Place(player,P(0,12));
            end = Time.time + 10;
            while (a.CurrentState != State.Hide && Time.time < end) yield return null;
            Check(a.CurrentState == State.Hide && a.SecondsLeft > 59 && !a.Motor.HasPath,
                "hide timer starts on arrival " + a.transform.position);
            Place(player,a.transform.position + Vector3.forward);
            s.TryCapture();
            Check(s.Captured == 0 && !a.CanCapture(), "hidden capture denied");
            yield return new WaitForSeconds(61);
            Check(a.CurrentState == State.Hide && a.SecondsLeft == 0, "60 second hide expires but threat keeps cat sheltered");
            Place(player,P(0,12));
            yield return new WaitForSeconds(.4f);
            Check(a.CurrentState == State.Patrol && a.Motor.HasPath && a.Shelter == null, "safe patrol resumes");

            Place(a.Motor,P(-15,-1));
            Place(player,P(-15,-4));
            end = Time.time + 10;
            while (a.CurrentState != State.Hide && Time.time < end) yield return null;
            Check(a.CurrentState == State.Hide, "second escape and hide");
            Vector3 lure = a.Shelter.position + Vector3.forward * 2;
            Place(player,lure);
            Tap(keyboard, Key.F);
            yield return null;
            yield return null;
            Check(s.Foods.Count == 1 && s.FoodLeft == 2, "F input places food once");
            yield return new WaitForSeconds(.5f);
            Check(a.CurrentState == State.Hide, "unsafe lure ignored");
            Place(player,P(0,12));
            yield return new WaitForSeconds(.4f);
            Check(a.CurrentState == State.ApproachFood && a.Shelter == null,"safe lure interrupts hiding");
            yield return new WaitForSeconds(1.5f);
            Check(a.CurrentState == State.Eat && s.Foods[0].Consumed && !s.Foods[0].TryConsume(),"eat and single consumption");
            Place(player,lure + Vector3.right * 3);
            player.GoTo(lure);
            yield return new WaitForSeconds(1);
            Check(a.CurrentState == State.Eat && a.CanCapture(),"player approach tolerated during eating");
            Tap(keyboard, Key.E);
            yield return null;
            yield return null;
            Check(s.Captured == 1, "E input captures eating cat");
            a.Capture();
            Check(a.CurrentState == State.Captured && !a.gameObject.activeSelf && s.Captured == 1,"capture exactly once");

            Place(player,P(-15,-5));
            s.PlaceFood();
            Place(player,P(0,12));
            Place(b.Motor,P(-15,-3));
            Place(c.Motor,P(-15,-10));
            b.enabled = c.enabled = true;
            yield return new WaitForSeconds(.4f);
            Check(b.CurrentState == State.ApproachFood && c.CurrentState == State.ApproachFood,"two cats approach one portion");
            yield return new WaitForSeconds(1.4f);
            Check(b.CurrentState == State.Eat && c.CurrentState == State.Patrol,"other cat abandons consumed food");
            yield return new WaitForSeconds(4);
            Check(b.CurrentState == State.Patrol, "eating window expires");
            Place(player,b.transform.position + Vector3.forward);
            yield return new WaitForSeconds(.2f);
            Check(b.CurrentState == State.Flee, "threat interrupts patrol");
            Place(player,b.transform.position + Vector3.forward);
            s.TryCapture();
            Check(s.Captured == 2, "capture in flight");
            Place(player,c.transform.position + Vector3.right);
            s.TryCapture();
            Check(s.Captured == 3 && s.Finished && !s.PlaceFood() && !player.HasPath,"all rescued, terminal state");
        }
    }
}
