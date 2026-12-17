using UnityEngine;

namespace LostCatsPrototype
{
    [RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
    public sealed class TrafficCar : MonoBehaviour
    {
        [Header("Starting street")]
        public TownTraffic traffic;
        public RoadJunction startFrom, startTowards;
        [Range(0,1)] public float startFraction;
        [Header("Driving")]
        [Min(0)] public float cruiseSpeed = 8;
        [Min(1)] public float cornerSpeed = 4;
        [Min(.1f)] public float acceleration = 3;
        [Min(.1f)] public float braking = 6;
        [Min(.5f)] public float gap = 2;
        [Min(0), Tooltip("Hearts lost per impact, in half-heart steps.")]
        public float hitDamage = 2.5f;
        public Transform[] wheels;
        [Min(.1f)] public float wheelRadius = .36f;

        public RoadJunction From { get; private set; }
        public RoadJunction Towards { get; private set; }
        public RoadJunction Exit { get; private set; }
        public RoadLeg Leg { get; private set; }
        public float Distance { get; private set; }
        public float Speed { get; private set; }
        Rigidbody body;
        float halfLength, halfWidth;
        bool admitted, released;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            var shape = GetComponent<BoxCollider>();
            halfLength = shape.size.z * .5f;
            halfWidth = shape.size.x * .5f;
            Begin(startFrom, startTowards);
            if (!enabled) return;
            Distance = startFraction * Leg.Approach;
            var pose = Leg.Sample(Distance);
            body.position = pose.position;
            body.rotation = pose.rotation;
        }

        void Begin(RoadJunction from, RoadJunction towards)
        {
            From = from;
            Towards = towards;
            Exit = towards.ChooseExit(from, traffic.straightWeight);
            if (!Exit)
            {
                Debug.LogError($"No exit from {towards.name} for {name}. Check the junction connections.", this);
                enabled = false;
                return;
            }
            Leg = new RoadLeg(traffic,from,towards,Exit);
            admitted = released = false;
        }

        void OnDisable()
        {
            if (From) From.Release(this);
            if (Towards) Towards.Release(this);
            admitted = false;
        }

        [ContextMenu("Preview start position")]
        public void Place()
        {
            if (!traffic || !startFrom || !startTowards || Application.isPlaying) return;
            var path = new RoadLeg(traffic,startFrom,startTowards,startFrom);
            var pose = path.Sample(startFraction * path.Approach);
            transform.SetPositionAndRotation(pose.position, pose.rotation);
        }

        // The first few metres beyond a curve are the outbound lane.
        // Include them so the driver sees a crossing on the far side.
        Pose LookAhead(float distance)
        {
            float beyond = Distance + distance - Leg.Length;
            if (beyond <= 0) return Leg.Sample(Distance + distance);
            var pose = Leg.Sample(Leg.Length);
            pose.position += pose.forward * beyond;
            return pose;
        }

        float FreeSpace()
        {
            float free = float.PositiveInfinity;
            float approach = Leg.Approach - Distance;
            float stop = Speed * Speed / (2 * braking);
            bool first = true;
            foreach (var other in traffic.Cars)
            {
                if (other == this || !other || !other.isActiveAndEnabled) continue;
                float ahead;
                if (other.From == From && other.Towards == Towards && other.Distance > Distance)
                {
                    first = false;
                    ahead = other.Distance - Distance;
                }
                else if (other.From == Towards && other.Towards == Exit)
                    ahead = Leg.Length - Distance + other.Distance;
                else continue;
                free = Mathf.Min(free, ahead - halfLength - other.halfLength - gap);
            }

            if (!admitted && approach < stop + halfLength + gap + 3)
            {
                admitted = first && Towards.Request(this);
                if (!admitted) free = Mathf.Min(free, approach - halfLength - gap);
            }

            // Check the actual lane through the turn for pedestrians walking
            // into it. Player impacts are handled by the trigger separately.
            float horizon = stop + 2;
            foreach (var walker in traffic.streets.Walkers)
            {
                if (!walker || !walker.isActiveAndEnabled) continue;
                var pos = walker.transform.position;
                if ((pos - body.position).sqrMagnitude > (horizon+halfLength+4)*(horizon+halfLength+4)) continue;
                // Once the front has passed a pedestrian, let the rear
                // clear instead of braking next to someone waiting to cross.
                var local = Quaternion.Inverse(body.rotation) * (pos - body.position);
                bool entering = local.z > halfLength + .55f && walker.Walking && !walker.Talking;
                Vector3 step = entering ? Vector3.ClampMagnitude(walker.Destination - pos, walker.walkSpeed * 1.4f) : Vector3.zero;
                for (float d = 0; d <= horizon; d += .4f)
                {
                    var pose = LookAhead(d);
                    var inverse = Quaternion.Inverse(pose.rotation);
                    var current = inverse * (pos - pose.position);
                    var predicted = current + inverse * step;
                    bool InLane(Vector3 p) => Mathf.Abs(p.x) < halfWidth + .43f &&
                        p.z >= -halfLength && p.z <= halfLength + .9f;
                    if (!InLane(current) && !InLane(predicted)) continue;
                    free = Mathf.Min(free, d - .45f);
                    break;
                }
            }
            return Mathf.Max(0,free);
        }

        void FixedUpdate()
        {
            if (traffic.game.Paused || traffic.game.Finished) return;
            float dt = Time.fixedDeltaTime;
            float target = cruiseSpeed;
            if (!Leg.Straight)
            {
                float turnSpeed = Towards.IsEnd ? Mathf.Min(cornerSpeed, 3) : cornerSpeed;
                float remaining = Mathf.Max(0, Leg.Approach - Distance);
                target = Mathf.Min(target, Mathf.Sqrt(turnSpeed*turnSpeed + 2*braking*remaining));
            }
            float room = FreeSpace();
            target = Mathf.Min(target, Mathf.Sqrt(2 * braking * room));
            Speed = Mathf.MoveTowards(Speed, target, dt * (target < Speed ? braking : acceleration));
            float travel = Mathf.Min(room, Speed * dt);
            Speed = travel / dt;
            Distance += travel;
            if (!released && Distance > halfLength + .5f && !traffic.ShortSpur(From,Towards))
            {
                From.Release(this);
                released = true;
            }
            if (Distance >= Leg.Length)
            {
                Distance -= Leg.Length;
                Begin(Towards,Exit);
            }
            Pose pose = Leg.Sample(Distance);
            body.MovePosition(pose.position);
            body.MoveRotation(pose.rotation);
            foreach (var wheel in wheels)
                if (wheel) wheel.Rotate(Vector3.right, travel / wheelRadius * Mathf.Rad2Deg, Space.Self);
        }

        void OnTriggerEnter(Collider other)
        {
            if (Speed > .1f && other.TryGetComponent<PlayerHealth>(out var player))
                player.TakeDamage(hitDamage);
        }
    }
}
