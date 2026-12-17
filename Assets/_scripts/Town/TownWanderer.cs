using UnityEngine;

namespace LostCatsPrototype
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class TownWanderer : MonoBehaviour
    {
        public TownStreets streets;
        [Min(.1f)] public float walkSpeed = 1.4f;
        [Min(1), Tooltip("Maximum distance from this character's starting position.")]
        public float roamRadius = 55;
        [Min(2), Tooltip("Maximum length of one clear stretch before choosing another destination.")]
        public float maxLeg = 15;
        [Min(0)] public float startDelay;
        public Vector2 pauseSeconds = new Vector2(.5f, 2.4f);
        [Min(1)] public float turnSpeed = 300;
        public float Speed { get; private set; }
        public bool Talking { get; set; }
        public bool Walking { get; private set; }
        public Vector3 Destination { get; private set; }

        readonly Collider[] nearby = new Collider[12];
        CharacterController body;
        Vector3 home, previous;
        float wait, stalled;
        int lastIndex = -1;

        void Start()
        {
            body = GetComponent<CharacterController>();
            home = previous = transform.position;
            wait = startDelay;
            if (!streets || !streets.game) { enabled = false; return; }
            foreach (var cat in streets.game.cats)
                if (cat && cat.isActiveAndEnabled && cat.TryGetComponent(out CharacterController other))
                    Physics.IgnoreCollision(body, other);
        }

        void Choose()
        {
            Vector3 here = transform.position;
            var points = streets.points;
            int offset = Random.Range(0, points.Count);
            int best = -1;
            float bestScore = float.NegativeInfinity;
            for (int j = 0; j < points.Count; j++)
            {
                int i = (offset + j) % points.Count;
                if (i == lastIndex) continue;
                Vector3 point = points[i];
                point.y = here.y;
                float distance = (point - here).sqrMagnitude;
                if (distance < 1.44f || distance > maxLeg * maxLeg ||
                    (point - home).sqrMagnitude > roamRadius * roamRadius) continue;
                float score = Random.value + distance / (maxLeg * maxLeg) * .35f;
                if ((previous - point).sqrMagnitude < 1) score -= 1;
                if (score <= bestScore || !streets.Clear(body, point)) continue;
                best = i;
                bestScore = score;
            }
            if (best < 0) { wait = Random.Range(.45f, 1.2f); lastIndex = -1; return; }
            previous = here;
            Destination = points[best];
            lastIndex = best;
            Walking = true;
            stalled = 0;
        }

        void Face(Vector3 delta)
        {
            delta.y = 0;
            if (delta.sqrMagnitude > .0001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(delta), turnSpeed * Time.deltaTime);
        }

        void Update()
        {
            Speed = 0;
            float dt = Time.deltaTime;
            var game = streets.game;
            if (dt <= 0 || game.Finished || game.Paused) return;
            if (Talking) { Face(game.player.position - transform.position); return; }
            if (!Walking)
            {
                if (!body.isGrounded) body.Move(Vector3.down * (dt * 2));
                wait -= dt;
                if (wait <= 0) Choose();
                return;
            }
            Vector3 pos = transform.position;
            Vector3 delta = Destination - pos;
            delta.y = 0;
            if (delta.sqrMagnitude < .12f * .12f)
            {
                Walking = false;
                wait = Mathf.Max(0, Random.Range(pauseSeconds.x, pauseSeconds.y));
                return;
            }
            Face(delta);
            if (Vector3.Dot(transform.forward, delta.normalized) < .85f) return;
            Vector3 step = Vector3.ClampMagnitude(delta, walkSpeed * dt);
            if (!streets.Allowed(pos + step))
            {
                Walking = false;
                return;
            }
            // A vehicle already passing across the walker's path cannot
            // yield sideways. Wait until its rear has cleared the crossing.
            int count = Physics.OverlapSphereNonAlloc(pos + step + Vector3.up * .8f,
                body.radius + .16f, nearby, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
                if (nearby[i].TryGetComponent<TrafficCar>(out _)) return;

            body.Move(step + Vector3.down * (dt * 2));
            Vector3 moved = transform.position - pos;
            moved.y = 0;
            Speed = moved.magnitude / dt;
            stalled = Vector3.Dot(moved, delta.normalized) < step.magnitude * .35f ? stalled + dt : 0;
            if (stalled > .65f)
            {
                Walking = false;
                wait = Random.Range(.25f, .75f);
            }
        }

        void OnDrawGizmosSelected()
        {
            if (!Application.isPlaying || !Walking) return;
            Gizmos.color = new Color(.3f,.85f,1);
            Gizmos.DrawLine(transform.position + Vector3.up * .1f, Destination + Vector3.up * .1f);
        }
    }
}
