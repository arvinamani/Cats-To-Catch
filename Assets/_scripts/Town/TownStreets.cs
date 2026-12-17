using System.Collections.Generic;
using UnityEngine;

namespace LostCatsPrototype
{
    public sealed class TownStreets : MonoBehaviour
    {
        public GameManager game;
        [Tooltip("World positions on sidewalks. Pedestrians never choose the middle of a crossing as a stop.")]
        public List<Vector3> points = new List<Vector3>();
        public LayerMask obstacles = Physics.DefaultRaycastLayers;
        [Min(0)] public float clearance = .07f;
        public bool showPoints;

        [Header("Pedestrian routes")]
        [Min(.1f)] public float tileSize = 5;
        [Min(.1f)] public float crossingWidth = 2.8f;
        public List<Vector2Int> sidewalks = new List<Vector2Int>();
        public List<Vector2Int> northSouthCrossings = new List<Vector2Int>();
        public List<Vector2Int> eastWestCrossings = new List<Vector2Int>();
        public TownWanderer[] Walkers { get; private set; }

        readonly RaycastHit[] hits = new RaycastHit[16];
        readonly HashSet<Vector2Int> pavement = new HashSet<Vector2Int>();

        void Awake()
        {
            Walkers = GetComponentsInChildren<TownWanderer>();
            pavement.UnionWith(sidewalks);
        }

        public Vector2Int Tile(Vector3 p) => new Vector2Int(Mathf.FloorToInt(p.x / tileSize), Mathf.FloorToInt(p.z / tileSize));

        public bool OnSidewalk(Vector3 p) => pavement.Contains(Tile(p));

        public bool Allowed(Vector3 p)
        {
            var cell = Tile(p);
            if (pavement.Contains(cell)) return true;
            if (northSouthCrossings.Contains(cell))
                return Mathf.Abs(p.x - (cell.x + .5f) * tileSize) <= crossingWidth * .5f;
            if (eastWestCrossings.Contains(cell))
                return Mathf.Abs(p.z - (cell.y + .5f) * tileSize) <= crossingWidth * .5f;
            return false;
        }

        public bool Clear(CharacterController body, Vector3 goal)
        {
            Vector3 start = body.transform.position;
            Vector3 delta = goal - start;
            delta.y = 0;
            if (!OnSidewalk(goal)) return false;
            // Test the whole segment so two valid stops can't create a shortcut
            // across a road, front garden, or the inside of a street corner.
            int samples = Mathf.CeilToInt(delta.magnitude / .2f);
            for (int i = 1; i <= samples; i++)
                if (!Allowed(start + delta * ((float)i / samples))) return false;

            float radius = body.radius + clearance;
            Vector3 bottom = start + Vector3.up * (radius + .04f + game.curbHeight);
            Vector3 top = start + Vector3.up * Mathf.Max(radius + .04f, body.height - radius);
            int count = Physics.CapsuleCastNonAlloc(bottom, top, radius, delta.normalized, hits,
                delta.magnitude, obstacles, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var c = hits[i].collider;
                if (c == body || game.IsFloor(c) || c.TryGetComponent<CatController>(out _)) continue;
                return false;
            }
            return count < hits.Length;
        }

        void OnDrawGizmosSelected()
        {
            if (!showPoints) return;
            Gizmos.color = new Color(.15f,.85f,1,.8f);
            foreach (var p in points) Gizmos.DrawSphere(p + Vector3.up * .08f, .12f);
            Gizmos.color = new Color(1,.77f,.15f,.7f);
            foreach (var cell in northSouthCrossings)
                Gizmos.DrawWireCube(Center(cell),new Vector3(crossingWidth,.1f,tileSize));
            foreach (var cell in eastWestCrossings)
                Gizmos.DrawWireCube(Center(cell),new Vector3(tileSize,.1f,crossingWidth));
        }

        Vector3 Center(Vector2Int cell) => new Vector3((cell.x + .5f) * tileSize, .15f, (cell.y + .5f) * tileSize);
    }
}
