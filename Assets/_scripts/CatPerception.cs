using UnityEngine;

namespace LostCatsPrototype
{
    [System.Serializable]
    public sealed class CatPerception
    {
        [Tooltip("Horizontal range in world units. A visible player triggers flight during patrol or food approach. Walls block sight. Drag the Scene ring to adjust.")]
        [Min(.1f)] public float detectionRadius = 5;
        [Min(.1f)] public float foodRadius = 7;
        [Min(0)] public float foodSafetyDistance = 3;
        [Min(0)] public float shelterSafetyDistance = 3;
        public static float Distance(Vector3 a, Vector3 b)
        {
            a.y = b.y;
            return (a-b).magnitude;
        }

        public bool Visible(NavigationGrid grid, Vector3 point, Vector3 player) =>
            grid.Visible(point + Vector3.up * .35f, player + Vector3.up * .65f);

        public bool Detects(NavigationGrid grid, Vector3 point, Vector3 player) =>
            Distance(point, player) <= detectionRadius && Visible(grid, point, player);

        public bool SafeFood(CatFood item, Vector3 cat, Vector3 player) =>
            item != null && !item.Consumed && item.isActiveAndEnabled &&
            Distance(item.transform.position, cat) <= foodRadius &&
            Distance(item.transform.position, player) >= foodSafetyDistance;
    }
}
