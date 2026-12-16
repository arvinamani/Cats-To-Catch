using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace LostCatsPrototype
{
    // Only used by the original overhead scene.
    public sealed class OverheadGameManager : CatSession
    {
        public PathFollowingMotor playerMotor;
        public Camera view;
        public Material foodMaterial;
        float Scale => Mathf.Clamp(Screen.width / 1200f, .7f, 2f);
        Rect Panel => new Rect(8, 6, Mathf.Min(570, Screen.width / Scale - 16), 76);

#if ENABLE_INPUT_SYSTEM
        // Action events also capture a complete press/release between rendered frames.
        readonly InputAction catchAction = new InputAction("Catch", InputActionType.Button, "<Keyboard>/e");
        readonly InputAction foodAction = new InputAction("Food", InputActionType.Button, "<Keyboard>/f");
        readonly InputAction debugAction = new InputAction("AI debug", InputActionType.Button, "<Keyboard>/f1");

        void OnEnable()
        {
            catchAction.Enable();
            foodAction.Enable();
            debugAction.Enable();
        }

        void OnDisable()
        {
            catchAction.Disable();
            foodAction.Disable();
            debugAction.Disable();
        }

        void OnDestroy()
        {
            catchAction.Dispose();
            foodAction.Dispose();
            debugAction.Dispose();
        }
#endif
        protected override void Start()
        {
            base.Start();
            Message = "Catch a visible cat in reach. After placing food, step away.";
        }

        protected override void Update()
        {
            base.Update();
            bool click = false, capture = false, drop = false, toggle = false;
            Vector2 pointer = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            if (m != null) { click = m.leftButton.wasPressedThisFrame; pointer = m.position.ReadValue(); }
            capture = catchAction.WasPressedThisFrame();
            drop = foodAction.WasPressedThisFrame();
            toggle = debugAction.WasPressedThisFrame();
#elif ENABLE_LEGACY_INPUT_MANAGER
            click = Input.GetMouseButtonDown(0);
            pointer = Input.mousePosition;
            capture = Input.GetKeyDown(KeyCode.E);
            drop = Input.GetKeyDown(KeyCode.F);
            toggle = Input.GetKeyDown(KeyCode.F1);
#endif
            if (toggle) ToggleDebug();
            if (Finished) return;
            if (click) MoveAt(pointer);
            if (capture) TryCapture();
            if (drop) PlaceFood();
        }


        public bool MoveAt(Vector2 pointer)
        {
            if (Finished || !view.pixelRect.Contains(pointer) ||
                Panel.Contains(new Vector2(pointer.x, Screen.height - pointer.y) / Scale)) return false;
            Ray ray = view.ScreenPointToRay(pointer);
            if (!new Plane(Vector3.up, playerMotor.grid.transform.position).Raycast(ray, out float distance)) return false;
            if (!Physics.Raycast(ray, distance, playerMotor.grid.ObstacleMask, QueryTriggerInteraction.Ignore)
                && playerMotor.GoTo(ray.GetPoint(distance)))
            {
                Message = "Move near a cat to catch it. Green squares mark shelters.";
                return true;
            }
            Message = "Blocked destination. Choose open ground.";
            return false;
        }

        protected override CatFood DropPortion()
        {
            if (!playerMotor.grid.Walkable(player.position)) return null;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Cat Food";
            go.transform.position = player.position + Vector3.up * .08f;
            go.transform.localScale = new Vector3(.55f,.08f,.55f);
            go.GetComponent<Collider>().enabled = false;
            go.GetComponent<Renderer>().sharedMaterial = foodMaterial;
            return go.AddComponent<CatFood>();
        }

        protected override void Finish(bool success)
        {
            base.Finish(success);
            playerMotor.Stop();
        }

        void OnGUI()
        {
            int seconds = Mathf.CeilToInt(Remaining);
            Matrix4x4 saved = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale,Scale,1));
            if (DebugVisible) OverheadDebugOverlay.Draw(this, Scale);
            GUI.Box(Panel, "");
            GUI.Label(new Rect(20,10,550,22), $"CATS  {Captured}/{cats.Length}       FOOD  {FoodLeft}       TIME  {seconds/60:00}:{seconds%60:00}");
            GUI.Label(new Rect(20,32,118,22), "Click to move");
            if (GUI.Button(new Rect(140,31,88,22), "E   Catch")) TryCapture();
            if (GUI.Button(new Rect(235,31,130,22), "F   Place food")) PlaceFood();
            if (GUI.Button(new Rect(372,31,124,22), "F1   Debug")) ToggleDebug();
            GUI.Label(new Rect(20,54,550,22), Message);
            GUI.matrix = saved;
        }
    }
}
