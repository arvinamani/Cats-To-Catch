using System.Collections.Generic;
using UnityEngine;

namespace LostCatsPrototype
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class PathFollowingMotor : MonoBehaviour
    {
        public NavigationGrid grid;
        [Min(.1f)] public float speed = 3f;
        [Min(.1f)] public float acceleration = 16f;
        [Min(.1f)] public float arrivalRadius = .65f;
        [Min(.1f)] public float avoidanceLookAhead = .6f;
        public List<Vector3> Path { get; } = new List<Vector3>();
        public Vector3 Velocity { get; private set; }
        public Vector3 Steering { get; private set; }
        public bool HasPath => waypoint < Path.Count;
        public int Waypoint => waypoint;
        public Vector3? FailedGoal { get; private set; }
        readonly List<Vector3> plan = new List<Vector3>();
        int waypoint;
        float stalled;
        Vector3? lastStall;
        CharacterController body;
        CharacterController Body => body ? body : body = GetComponent<CharacterController>();
        public float WorldRadius
        {
            get
            {
                var scale = transform.lossyScale;
                return Body.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            }
        }
        public float WorldHeight => Body.height * Mathf.Abs(transform.lossyScale.y);

        void Awake() => body = GetComponent<CharacterController>();

        public bool GoTo(Vector3 destination)
        {
            if (grid == null || !grid.FindPath(transform.position, destination, plan))
            {
                FailedGoal = destination;
                return false;
            }
            Follow(plan);
            return true;
        }

        public void Follow(List<Vector3> route)
        {
            Path.Clear();
            Path.AddRange(route);
            waypoint = 0;
            lastStall = null;
            stalled = 0;
            FailedGoal = null;
        }

        public void Stop()
        {
            Path.Clear();
            waypoint = 0;
            Velocity = Steering = Vector3.zero;
        }

        void Update()
        {
            // Bound the integration step even when the editor misses frames.
            float left = Time.deltaTime;
            while (HasPath && left > 0)
            {
                float dt = Mathf.Min(left, .02f);
                Tick(dt);
                left -= dt;
            }
        }

        void Tick(float dt)
        {
            Vector3 pos = transform.position;
            pos.y = grid.SurfaceY(pos);
            Vector3 delta = Path[waypoint] - pos;
            delta.y = 0; // The CharacterController climbs steps and follows gravity.
            float distance = delta.magnitude;
            if (distance < .06f)
            {
                if (++waypoint == Path.Count) { Stop(); return; }
                if (!grid.Clear(pos, Path[waypoint])) Replan();
                return;
            }

            // Seek and brake for the next turn. Ease in at the final point.
            float limit = Mathf.Min(speed, Mathf.Sqrt(2 * acceleration * distance));
            if (waypoint == Path.Count - 1)
                limit = Mathf.Min(limit, speed * distance / arrivalRadius);
            Vector3 desired = delta.normalized * limit;

            // Local avoidance removes the component driving into an imminent wall.
            Vector3 probe = Velocity.sqrMagnitude > .01f ? Velocity.normalized : delta.normalized;
            if (grid.Probe(pos + Vector3.up * (.5f * WorldHeight), WorldRadius, probe,
                Mathf.Min(distance, avoidanceLookAhead), out var hit)
                && Vector3.Dot(desired, hit.normal) < 0)
                desired = Vector3.ProjectOnPlane(desired, hit.normal);
            desired.y = 0;
            Vector3 next = Vector3.MoveTowards(Velocity, desired, acceleration * dt);
            Steering = (next - Velocity) / dt;
            Velocity = next;
            Vector3 step = Vector3.ClampMagnitude(next * dt, distance);
            if (!grid.Clear(pos, pos + step))
            {
                // Reject unsafe inertia on sharp turns or a sudden destination change.
                Velocity = Vector3.zero;
                Replan();
                return;
            }
            if (grid.HasRaisedFloors)
            {
                float offset = Mathf.Min(grid.maxStep / Mathf.Max(.001f, Mathf.Abs(transform.lossyScale.y)), body.height);
                if (!Mathf.Approximately(body.stepOffset, offset)) body.stepOffset = offset;
            }
            body.Move(step + Vector3.down * (2 * dt));
            if (Velocity.sqrMagnitude > .04f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(Velocity), 720 * dt);
            Vector3 moved = transform.position - pos;
            moved.y = 0;
            stalled = Vector3.Dot(moved, delta.normalized) > .01f * dt ? 0 : stalled + dt;
            if (stalled <= .65f) return;

            // Do not keep requesting the same path from the same blocked position.
            if (lastStall.HasValue && Vector3.Distance(lastStall.Value, pos) < WorldRadius)
            {
                FailedGoal = Path[Path.Count - 1];
                Stop();
                return;
            }
            grid.RefreshNear(pos, Mathf.Max(2f, avoidanceLookAhead));
            Replan();
            lastStall = pos;
        }

        void Replan()
        {
            Vector3 goal = Path[Path.Count - 1];
            if (!GoTo(goal)) Stop();
        }

        void OnDrawGizmos()
        {
            if (!Application.isPlaying || !CatSession.DebugVisible) return;
            Gizmos.color = Color.cyan;
            Vector3 p = transform.position + Vector3.up * .12f;
            for (int i = waypoint; i < Path.Count; i++)
            {
                Vector3 q = Path[i] + Vector3.up * .12f;
                Gizmos.DrawLine(p,q);
                p = q;
            }
            if (HasPath) Gizmos.DrawWireSphere(p,.18f);
            Gizmos.color = Color.yellow;
            Gizmos.DrawRay(transform.position + Vector3.up*.25f, Velocity*.4f);
            Gizmos.color = Color.magenta;
            Gizmos.DrawRay(transform.position + Vector3.up*.25f, Steering*.1f);
            if (FailedGoal.HasValue)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawWireCube(FailedGoal.Value, Vector3.one * .5f);
            }
        }
    }
}
