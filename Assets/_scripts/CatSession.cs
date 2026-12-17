using System.Collections.Generic;
using UnityEngine;

namespace LostCatsPrototype
{
    // Shared rules for the first-person test and the original overhead scene.
    public abstract class CatSession : MonoBehaviour
    {
        [Header("Scene")]
        public Transform player;
        public CatController[] cats;

        [Header("Rescue rules")]
        [Tooltip("Time limit in seconds. Use zero for untimed testing.")]
        [Min(0)] public float duration = 480;
        [Min(0)] public int startingFood = 3;
        [Tooltip("Show AI diagnostics at the start of Play Mode.")]
        public bool showDebug = true;

        public readonly List<CatFood> Foods = new List<CatFood>();
        public static bool DebugVisible { get; private set; }
        public bool Finished { get; private set; }
        public int Captured { get; private set; }
        public int FoodLeft { get; private set; }
        public float Remaining { get; private set; }
        public string Message { get; protected set; } = "";

        protected virtual void Start()
        {
            Remaining = duration;
            FoodLeft = startingFood;
            DebugVisible = showDebug;
            // Contact is handled by range and sight. A resting cat must never
            // become a solid obstacle between the player and a wall.
            var body = player.GetComponent<CharacterController>();
            foreach (var cat in cats)
                if (cat && body) Physics.IgnoreCollision(body, cat.GetComponent<CharacterController>());
        }

        protected virtual void Update()
        {
            if (Finished || duration <= 0) return;
            Remaining = Mathf.Max(0, Remaining - Time.deltaTime);
            if (Remaining <= 0) Finish(false);
        }

        public void ToggleDebug() => DebugVisible = !DebugVisible;

        public CatController Catchable()
        {
            CatController closest = null;
            float best = float.PositiveInfinity;
            foreach (var cat in cats)
            {
                if (!cat || !cat.CanCapture()) continue;
                float d = (cat.transform.position - player.position).sqrMagnitude;
                if (d < best) { best = d; closest = cat; }
            }
            return closest;
        }

        public void TryCapture()
        {
            if (Finished) return;
            var closest = Catchable();
            if (closest) closest.Capture();
            else Message = "No visible cat in reach.";
        }

        public bool PlaceFood()
        {
            if (Finished) return false;
            if (FoodLeft <= 0) { Message = "No food remaining."; return false; }
            var portion = DropPortion();
            if (!portion) { Message = "Choose open ground for food."; return false; }
            Foods.Add(portion);
            FoodLeft--;
            Message = "Food placed. Step out of sight, then approach while the cat eats.";
            return true;
        }

        protected abstract CatFood DropPortion();

        internal void RegisterCapture(CatController cat)
        {
            Captured++;
            Message = cat.catName + " rescued.";
            if (Captured >= cats.Length) Finish(true);
        }

        protected virtual void Finish(bool success)
        {
            Finished = true;
            foreach (var cat in cats) if (cat && cat.Motor) cat.Motor.Stop();
            Message = success ? "All cats rescued!" : "Time ran out.";
        }
    }
}
