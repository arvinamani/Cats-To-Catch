using System.Collections.Generic;
using UnityEngine;

namespace LostCatsPrototype
{
    public sealed class GameManager : CatSession
    {
        [Header("Food placement")]
        public NavigationGrid grid;
        public CatFood foodPrefab;
        public Transform foodContainer;
        public Camera eyes;
        [Tooltip("Assign the walkable floor. Walls and other solid objects stop placement.")]
        public Collider ground;
        [Min(0), Tooltip("Height above the ground treated as walkable paving for cats, pedestrians and food. Set to zero for a single floor.")]
        public float curbHeight;
        [Tooltip("Maximum distance from the camera to the aimed point on the ground.")]
        [Min(.1f)] public float foodReach = 3.5f;
        [Min(.05f)] public float dishRadius = .28f;
        readonly List<Vector3> route = new List<Vector3>();
        public bool Paused { get; private set; }
        float previousRate;

        public void SetPaused(bool pause)
        {
            if (pause == Paused) return;
            Paused = pause;
            if (pause) previousRate = Time.timeScale;
            Time.timeScale = pause ? 0 : previousRate;
        }

        public void OutOfHealth()
        {
            if (Finished) return;
            Finish(false);
            Message = "Out of hearts. Rescue over.";
        }

        void OnDisable() => SetPaused(false);

        public bool IsFloor(Collider surface)
        {
            if (surface == ground) return true;
            if (!ground || !surface || curbHeight <= 0 || surface is CharacterController) return false;
            var bounds = surface.bounds;
            float floor = ground.bounds.max.y;
            return bounds.min.y <= floor + .01f && bounds.max.y >= floor - .02f &&
                   bounds.max.y <= floor + curbHeight;
        }

        protected override CatFood DropPortion()
        {
            if (Paused || !ground) return null;
            var ray = new Ray(eyes.transform.position,eyes.transform.forward);
            if (!Physics.Raycast(ray,out var hit,foodReach,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                || !IsFloor(hit.collider) || hit.normal.y < .9f) return null;

            Vector3 point = hit.point;
            if (!grid.Walkable(point) || !grid.FindPath(player.position,point,route) ||
                !grid.Visible(player.position + Vector3.up * .25f,point + Vector3.up * .25f) ||
                grid.HasObstacle(point + Vector3.up * .1f, dishRadius))
                return null;
            foreach (var food in Foods)
                if (food && !food.Consumed && CatPerception.Distance(point,food.transform.position) < 2 * dishRadius)
                    return null;
            return Instantiate(foodPrefab,point,Quaternion.identity,foodContainer);
        }
    }
}
