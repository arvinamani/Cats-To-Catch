using System.Collections.Generic;
using UnityEngine;

namespace LostCatsPrototype
{
    // One walkable surface per XZ location. Upper storeys remain obstacles.
    public sealed class NavigationGrid : MonoBehaviour
    {
        [Header("Coverage")]
        [Tooltip("Follow the ground collider's world bounds in X and Z. Disable for a grid centered on this Transform.")]
        public bool autoFitGround = true;
        [Tooltip("Optional. If empty, use the Ground assigned to the Game Manager that references this grid.")]
        public Collider groundOverride;
        [InspectorName("Manual Size"), Tooltip("Cells along world X and Z when fitting is off or no ground is assigned.")]
        public Vector2Int size = new Vector2Int(80, 60);
        [Min(.1f), Tooltip("World units per cell. Smaller values give finer paths and take more time to build.")]
        public float cellSize = .5f;
        [Header("Raised floors")]
        [Tooltip("Recognize the town's low floor tiles, rugs, decks and concrete steps on obstacle layers.")]
        public bool detectTownFloors = true;
        [Tooltip("Other walkable platforms on obstacle layers. Assign only the supporting colliders.")]
        public Collider[] additionalFloors;
        [Min(0), Tooltip("Highest floor above the ground in metres. Zero disables raised floors.")]
        public float maxFloorHeight = .65f;
        [Min(0), Tooltip("Largest single step up or down in metres. Also sets the cat controller's step offset on raised-floor maps.")]
        public float maxStep = .26f;
        [Header("Obstacles")]
        [Min(0), Tooltip("Additional room around Character Controllers using this grid, in metres. Smaller margins allow tighter turns.")]
        public float safetyMargin = .05f;
        [Min(.01f), InspectorName("Fallback Radius"), Tooltip("Used only when no path-following controller is assigned to this grid.")]
        public float clearance = .38f;
        [Tooltip("Numeric layer of the walls and buildings. Layer 8 is unnamed in this project.")]
        [Range(0,31)] public int wallLayer = 8;
        [Tooltip("Include Default for scenery with ordinary colliders. The assigned ground, character controllers and triggers are ignored.")]
        public LayerMask obstacleMask;
        public int ObstacleMask => (1 << wallLayer) | obstacleMask.value;
        [Header("Debug")]
        [Tooltip("Show walkable and blocked cells in Play Mode when AI debugging and Gizmos are enabled.")]
        public bool drawCells;

        public Vector2Int CellCount { get; private set; }
        public Bounds Coverage { get; private set; }
        GameManager manager;
        Vector3 origin;
        float spacing;
        Vector2 footprint;
        PathFollowingMotor[] motors;
        int builtMask;
        [System.NonSerialized] bool[] blocked, closed;
        [System.NonSerialized] float[] cost, heights;
        readonly HashSet<Collider> floors = new HashSet<Collider>();
        // Door frames include a walkable sill and solid jambs in the same mesh.
        readonly HashSet<Collider> thresholds = new HashSet<Collider>();
        bool settingsChanged;
        float baseY;
        public bool HasRaisedFloors => floors.Count > 0;
        public bool IsRaisedFloor(Collider shape) => floors.Contains(shape);

        void OnValidate() => settingsChanged = true;
        [System.NonSerialized] int[] parent;
        readonly List<int> open = new List<int>();

        public Collider Ground
        {
            get
            {
                if (groundOverride) return groundOverride;
                return manager && manager.grid == this ? manager.ground : null;
            }
        }

        // Only resolve the owner on initialization or explicit refresh, never per path request.
        public void ResolveManager()
        {
            if (manager && manager.grid == this) return;
            manager = null;
            foreach (var candidate in FindObjectsByType<GameManager>(FindObjectsInactive.Include))
                if (candidate.grid == this) { manager = candidate; break; }
        }

        // One shared map must accommodate every motor that follows paths on it.
        public void ResolveMotors() => motors = FindObjectsByType<PathFollowingMotor>(FindObjectsInactive.Include);

        public Vector2 AgentSize(out bool hasMotors)
        {
            float radius = 0, height = 0;
            if (motors == null) ResolveMotors();
            foreach (var motor in motors)
            {
                if (!motor || motor.grid != this) continue;
                radius = Mathf.Max(radius, motor.WorldRadius);
                height = Mathf.Max(height, motor.WorldHeight);
            }
            hasMotors = radius > 0;
            if (!hasMotors)
            {
                radius = Mathf.Max(.01f, clearance);
                height = 1.66f;
            }
            radius += Mathf.Max(0, safetyMargin);
            return new Vector2(radius, Mathf.Max(height, 2 * radius));
        }

        public Bounds GetCoverage(out Vector2Int cells)
        {
            float step = Mathf.Max(.1f, cellSize);
            Vector3 center = transform.position;
            var floor = Ground;
            if (autoFitGround && floor && floor.enabled && floor.gameObject.activeInHierarchy)
            {
                var bounds = floor.bounds;
                center.x = bounds.center.x;
                // Keep long capsule sweeps above the curb so sidewalk tiles
                // do not fill the hit buffer or appear to be walls.
                center.y = bounds.max.y + (manager && manager.ground == floor ? manager.curbHeight : 0);
                center.z = bounds.center.z;
                cells = new Vector2Int(Mathf.Max(1, Mathf.CeilToInt(bounds.size.x / step)),
                                       Mathf.Max(1, Mathf.CeilToInt(bounds.size.z / step)));
                return new Bounds(center, new Vector3(bounds.size.x, 0, bounds.size.z));
            }
            cells = Vector2Int.Max(Vector2Int.one, size);
            return new Bounds(center, new Vector3(cells.x * step, 0, cells.y * step));
        }

        int Index(int x, int z) => x + z * CellCount.x;
        bool Walk(int x, int z) => x >= 0 && z >= 0 && x < CellCount.x && z < CellCount.y && !blocked[Index(x,z)];
        Vector3 Center(int i) => new Vector3(origin.x + (i % CellCount.x + .5f) * spacing,
            heights[i], origin.z + (i / CellCount.x + .5f) * spacing);
        void Awake() => Rebuild();

        // Only rescan static obstacles when the layout or navigation settings change.
        void Update()
        {
            var bounds = GetCoverage(out var cells);
            if (blocked == null || settingsChanged || bounds != Coverage || cells != CellCount || spacing != Mathf.Max(.1f, cellSize) ||
                AgentSize(out _) != footprint || ObstacleMask != builtMask)
                Rebuild();
        }

        public void Rebuild()
        {
            if (autoFitGround && !groundOverride) ResolveManager();
            Physics.SyncTransforms();
            Coverage = GetCoverage(out var cells);
            CellCount = cells;
            spacing = Mathf.Max(.1f, cellSize);
            ResolveMotors();
            footprint = AgentSize(out _);
            builtMask = ObstacleMask;
            origin = Coverage.center - new Vector3(cells.x, 0, cells.y) * (spacing * .5f);
            int n = cells.x * cells.y;
            if (blocked == null || blocked.Length != n)
            {
                blocked = new bool[n];
                closed = new bool[n];
                cost = new float[n];
                heights = new float[n];
                parent = new int[n];
            }
            settingsChanged = false;
            CollectFloors();
            Scan(0, 0, cells.x, cells.y);
        }

        void CollectFloors()
        {
            floors.Clear();
            thresholds.Clear();
            baseY = autoFitGround && Ground ? Ground.bounds.max.y : origin.y;
            if (maxFloorHeight <= 0) return;
            var center = Coverage.center;
            center.y = baseY + maxFloorHeight * .5f;
            var area = Coverage.extents + Vector3.up * (maxFloorHeight * .5f);
            foreach (var shape in Physics.OverlapBox(center, area, Quaternion.identity, ObstacleMask, QueryTriggerInteraction.Ignore))
            {
                if (shape == Ground || shape is CharacterController || shape.attachedRigidbody) continue;
                if (detectTownFloors && shape is MeshCollider && shape.name.Contains("_Door_"))
                    thresholds.Add(shape);
                float top = shape.bounds.max.y;
                if (top <= origin.y || top > baseY + maxFloorHeight) continue;
                if (additionalFloors != null && System.Array.IndexOf(additionalFloors, shape) >= 0)
                {
                    floors.Add(shape);
                    continue;
                }
                if (!detectTownFloors) continue;
                string asset = shape.name;
                if (asset.Contains("_Floor_") || asset.Contains("_Concrete_Steps_") ||
                    asset.Contains("_Deck_") || asset.Contains("_Rug_")) floors.Add(shape);
            }
        }

        // Sample actual supporting geometry so an overhanging prop cannot become a floor.
        public float SurfaceY(Vector3 point)
        {
            if (!HasRaisedFloors) return origin.y;
            point.y = baseY + maxFloorHeight + .05f;
            int count = Physics.RaycastNonAlloc(point, Vector3.down, hits, maxFloorHeight + .06f,
                ObstacleMask, QueryTriggerInteraction.Ignore);
            float y = origin.y;
            for (int i = 0; i < count; i++)
                if (hits[i].normal.y >= .7f && hits[i].point.y > y && IsRaisedFloor(hits[i].collider))
                    y = hits[i].point.y;
            // Include the leading edge of the capsule when stepping onto a sill.
            // Keep the mesh solid for all clearance and visibility tests.
            if (thresholds.Count != 0 && y > origin.y)
            {
                int n = Physics.BoxCastNonAlloc(point, new Vector3(footprint.x, .01f, footprint.x),
                    Vector3.down, hits, Quaternion.identity, maxFloorHeight + .06f, ObstacleMask,
                    QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                    if (hits[i].normal.y >= .7f && hits[i].point.y > y && thresholds.Contains(hits[i].collider))
                        y = hits[i].point.y;
            }
            return y;
        }

        // A newly placed obstacle may have invalidated the cached route. Refresh only
        // the nearby cells on a stall, not the whole town on every path request.
        public void RefreshNear(Vector3 point, float radius)
        {
            Physics.SyncTransforms();
            Vector3 local = (point - origin) / spacing;
            int x = Mathf.FloorToInt(local.x), z = Mathf.FloorToInt(local.z);
            int reach = Mathf.CeilToInt((radius + footprint.x) / spacing) + 1;
            Scan(Mathf.Max(0, x - reach), Mathf.Max(0, z - reach),
                Mathf.Min(CellCount.x, x + reach + 1), Mathf.Min(CellCount.y, z + reach + 1));
        }

        void Scan(int xMin, int zMin, int xMax, int zMax)
        {
            for (int z = zMin; z < zMax; z++)
            for (int x = xMin; x < xMax; x++)
            {
                int i = Index(x, z);
                heights[i] = SurfaceY(Center(i));
                blocked[i] = !Fits(Center(i));
            }
        }

        bool Inside(Vector3 p) => p.x >= Coverage.min.x && p.x < Coverage.max.x &&
                                  p.z >= Coverage.min.z && p.z < Coverage.max.z;

        // Test the controller at its real position, not every possible position in a cell.
        void Capsule(Vector3 p, out Vector3 bottom, out Vector3 top)
        {
            p.y += .02f;
            bottom = p + Vector3.up * footprint.x;
            top = p + Vector3.up * (footprint.y - footprint.x);
        }

        bool Fits(Vector3 point)
        {
            if (!Inside(point)) return false;
            Capsule(point, out var bottom, out var top);
            return !HasSolid(Physics.OverlapCapsuleNonAlloc(bottom, top, footprint.x, overlaps,
                ObstacleMask, QueryTriggerInteraction.Ignore));
        }

        public bool Walkable(Vector3 point)
        {
            if (blocked == null) return false;
            point.y = SurfaceY(point);
            return Fits(point);
        }

        // Town props can share a layer with the floor, player and cats. Apply the same
        // exclusions to the grid, steering, sight and food placement, without per-cell garbage.
        readonly Collider[] overlaps = new Collider[16];
        readonly RaycastHit[] hits = new RaycastHit[16];

        bool IsObstacle(Collider shape) => !(shape is CharacterController) && shape != Ground && !IsRaisedFloor(shape) &&
            !(manager && manager.ground == Ground && manager.IsFloor(shape));

        bool HasSolid(int count)
        {
            for (int i = 0; i < count; i++)
                if (IsObstacle(overlaps[i])) return true;
            return count == overlaps.Length; // Conservatively block an overflowing query.
        }

        public bool HasObstacle(Vector3 center, Vector3 halfExtents) =>
            HasSolid(Physics.OverlapBoxNonAlloc(center, halfExtents, overlaps, Quaternion.identity,
                ObstacleMask, QueryTriggerInteraction.Ignore));

        public bool HasObstacle(Vector3 center, float radius) =>
            HasSolid(Physics.OverlapSphereNonAlloc(center, radius, overlaps, ObstacleMask, QueryTriggerInteraction.Ignore));

        public bool Visible(Vector3 a, Vector3 b)
        {
            Vector3 delta = b - a;
            int count = Physics.RaycastNonAlloc(a, delta, hits, delta.magnitude, ObstacleMask, QueryTriggerInteraction.Ignore);
            return !ClosestObstacle(count, out _);
        }

        public bool Probe(Vector3 origin, float radius, Vector3 direction, float distance, out RaycastHit hit)
        {
            int count = Physics.SphereCastNonAlloc(origin, radius, direction, hits, distance,
                ObstacleMask, QueryTriggerInteraction.Ignore);
            return ClosestObstacle(count, out hit);
        }

        bool ClosestObstacle(int count, out RaycastHit hit)
        {
            hit = default;
            float closest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var shape = hits[i].collider;
                if (!IsObstacle(shape) || hits[i].distance >= closest) continue;
                hit = hits[i];
                closest = hit.distance;
            }
            return closest < float.PositiveInfinity;
        }

        float Heuristic(int a, int b)
        {
            int dx = Mathf.Abs(a % CellCount.x - b % CellCount.x), dz = Mathf.Abs(a / CellCount.x - b / CellCount.x);
            return Mathf.Max(dx,dz) + .41421356f * Mathf.Min(dx,dz);
        }

        // Endpoints are checked separately. Sweep the entire segment so thin objects
        // between two open nodes also block A* edges, shortcuts and motor steps.
        bool Passage(Vector3 a, Vector3 b)
        {
            Vector3 delta = b - a;
            delta.y = 0;
            float length = delta.magnitude;
            if (length < .00001f) return true;
            // Test intermediate steps even on long smoothed shortcuts. Combine
            // consecutive level samples into one cast on roads and flat floors.
            int samples = HasRaisedFloors ? Mathf.CeilToInt(length / .18f) : 1;
            Vector3 start = a;
            for (int i = 1; i <= samples; i++)
            {
                Vector3 end = i == samples ? b : a + delta * ((float)i / samples);
                if (i != samples) end.y = SurfaceY(end);
                float rise = Mathf.Abs(end.y - start.y);
                if (rise > maxStep + .001f) return false;
                if (i != samples && rise < .001f) continue;
                Capsule(start, out var bottom, out var top);
                Vector3 travel = end - start;
                int count = Physics.CapsuleCastNonAlloc(bottom, top, footprint.x, travel.normalized,
                    hits, travel.magnitude, ObstacleMask, QueryTriggerInteraction.Ignore);
                if (count == hits.Length || ClosestObstacle(count, out _)) return false;
                start = end;
            }
            return true;
        }

        public bool Clear(Vector3 a, Vector3 b)
        {
            if (blocked == null) return false;
            a.y = SurfaceY(a);
            b.y = SurfaceY(b);
            return Fits(a) && Fits(b) && Passage(a, b);
        }

        // A valid waypoint can be near a wall even when its cell centre is blocked.
        // Connect it only to a reachable node, never through an obstacle.
        int Anchor(Vector3 point)
        {
            Vector3 q = (point - origin) / spacing;
            int x = Mathf.FloorToInt(q.x), z = Mathf.FloorToInt(q.z);
            if (Walk(x, z) && Passage(point, Center(Index(x, z)))) return Index(x, z);
            int closest = -1;
            float best = float.PositiveInfinity;
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx == 0 && dz == 0) || !Walk(x+dx, z+dz)) continue;
                int index = Index(x+dx, z+dz);
                Vector3 center = Center(index);
                float distance = (center - point).sqrMagnitude;
                if (distance >= best || !Passage(point, center)) continue;
                best = distance;
                closest = index;
            }
            return closest;
        }

        // Fast path for open ground. Keep the same diagonal corner rule as A*
        // even on coarse grids where the capsule alone could fit between corners.
        bool OpenRun(int start, int end)
        {
            int x = start % CellCount.x, z = start / CellCount.x;
            int dx = end % CellCount.x - x, dz = end / CellCount.x - z;
            int steps = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz));
            int prevX = x, prevZ = z;
            for (int i = 1; i <= steps; i++)
            {
                float t = (float)i / steps;
                int nextX = x + Mathf.RoundToInt(dx * t), nextZ = z + Mathf.RoundToInt(dz * t);
                if (!Walk(nextX, nextZ) || !Walk(nextX, prevZ) || !Walk(prevX, nextZ)) return false;
                prevX = nextX;
                prevZ = nextZ;
            }
            return true;
        }

        public bool FindPath(Vector3 from, Vector3 to, List<Vector3> result)
        {
            result.Clear();
            if (blocked == null) Rebuild();
            from.y = SurfaceY(from);
            to.y = SurfaceY(to);
            if (!Fits(from) || !Fits(to)) return false;
            int start = Anchor(from), goal = Anchor(to);
            if (start < 0 || goal < 0) return false;

            if (OpenRun(start, goal) && Passage(from, to))
            {
                result.Add(to);
                return true;
            }

            System.Array.Clear(closed, 0, closed.Length);
            System.Array.Fill(cost, float.PositiveInfinity);
            open.Clear();
            open.Add(start);
            cost[start] = 0;
            parent[start] = -1;
            while (open.Count > 0)
            {
                int k = 0;
                float best = float.PositiveInfinity;
                for (int j = 0; j < open.Count; j++)
                {
                    int cell = open[j];
                    float f = cost[cell] + Heuristic(cell,goal);
                    if (f < best) { best = f; k = j; }
                }
                int current = open[k];
                open.RemoveAt(k);
                closed[current] = true;
                if (current == goal)
                {
                    for (int p = goal; p != -1; p = parent[p]) result.Add(Center(p));
                    result.Reverse();
                    result.Add(to);
                    int write = 0;
                    Vector3 anchor = from;
                    for (int i = 0; i < result.Count; i++)
                    {
                        if (Passage(anchor, result[i])) continue;
                        if (i == 0 || !Passage(result[i - 1], result[i]))
                        {
                            result.Clear();
                            return false;
                        }
                        anchor = result[i - 1];
                        result[write++] = anchor;
                    }
                    result.RemoveRange(write, result.Count - write);
                    result.Add(to);
                    return true;
                }
                int x = current % CellCount.x, z = current / CellCount.x;
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if ((dx == 0 && dz == 0) || !Walk(x+dx,z+dz)) continue;
                    bool diagonal = dx != 0 && dz != 0;
                    // A full capsule sweep tests the actual diagonal corridor in narrow
                    // doorways, where an adjacent cell centre may be inside a jamb.
                    if (diagonal && !HasRaisedFloors && (!Walk(x+dx,z) || !Walk(x,z+dz))) continue;
                    int next = Index(x+dx,z+dz);
                    float tentative = cost[current] + (diagonal ? 1.41421356f : 1f);
                    if (closed[next] || tentative >= cost[next] ||
                        !Passage(Center(current), Center(next))) continue;
                    if (float.IsPositiveInfinity(cost[next])) open.Add(next);
                    cost[next] = tentative;
                    parent[next] = current;
                }
            }
            return false;
        }

        void OnDrawGizmos()
        {
            if (!Application.isPlaying || !CatSession.DebugVisible || !drawCells || blocked == null) return;
            for (int i = 0; i < blocked.Length; i++)
            {
                Gizmos.color = blocked[i] ? new Color(1,0,0,.28f) : new Color(0,1,0,.08f);
                Gizmos.DrawCube(Center(i)+Vector3.up*.03f, new Vector3(spacing*.95f,.03f,spacing*.95f));
            }
        }
    }
}
