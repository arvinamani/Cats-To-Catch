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

        void OnDisable() => SetPaused(false);

        protected override CatFood DropPortion()
        {
            if (Paused || !ground) return null;
            var ray = new Ray(eyes.transform.position,eyes.transform.forward);
            if (!Physics.Raycast(ray,out var hit,foodReach,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                || hit.collider != ground || hit.normal.y < .9f) return null;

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
