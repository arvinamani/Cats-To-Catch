using UnityEngine;

namespace LostCatsPrototype
{
    public sealed class TownTraffic : MonoBehaviour
    {
        public GameManager game;
        public TownStreets streets;
        [Header("Two-way roads")]
        [Tooltip("Distance from the road centre to the centre of a driving lane.")]
        [Min(1.8f)] public float laneOffset = 2.5f;
        [Tooltip("Distance before the junction centre where the turn starts.")]
        [Min(4)] public float turnStart = 6.5f;
        [Tooltip("Each left or right turn has weight 1. Higher values favour driving straight.")]
        [Range(.1f, 5)] public float straightWeight = 1;
        public Color routeColor = new Color(.1f,.85f,1);
        public TrafficCar[] Cars { get; private set; }

        void Awake() => Cars = GetComponentsInChildren<TrafficCar>(true);

        // On very short spurs the car cannot clear the junction and queue to
        // come back. Keep the junction booked for its whole turnaround.
        public bool ShortSpur(RoadJunction a, RoadJunction b) =>
            b.IsEnd && Vector3.Distance(a.Position,b.Position) < turnStart + 12;

        void OnDrawGizmosSelected()
        {
            Gizmos.color = routeColor;
            foreach (var node in GetComponentsInChildren<RoadJunction>())
            {
                if (node.exits == null) continue;
                foreach (var from in node.exits)
                foreach (var next in node.exits)
                {
                    if (!from || !next || (!node.IsEnd && from == next)) continue;
                    var path = new RoadLeg(this,from,node,next);
                    var last = path.Sample(0);
                    var approach = path.Sample(path.Approach);
                    Gizmos.DrawLine(last.position, approach.position);
                    var mid = path.Sample(path.Approach * .5f);
                    Gizmos.DrawRay(mid.position,mid.rotation * new Vector3(.7f,0,-1.4f));
                    last = approach;
                    for (int i=1; i<=16; i++)
                    {
                        var p = path.Sample(Mathf.Lerp(path.Approach,path.Length,i/16f));
                        Gizmos.DrawLine(last.position,p.position);
                        last = p;
                    }
                }
            }
        }
    }

    // Each leg starts at the exit of a junction, follows the right-hand
    // lane and ends after traversing the next junction at constant arc speed.
    public readonly struct RoadLeg
    {
        public readonly float Approach, Length;
        public readonly bool Straight;
        readonly Vector3 start, forward, pivot;
        readonly float degreesPerMetre;

        public RoadLeg(TownTraffic roads, RoadJunction from, RoadJunction to, RoadJunction exit)
        {
            Vector3 delta = to.Position - from.Position;
            forward = delta.normalized;
            Vector3 right = Vector3.Cross(Vector3.up,forward);
            float offset = roads.laneOffset;
            float departure = from.IsEnd ? 0 : roads.turnStart;
            start = from.Position + forward * departure + right * offset;
            Approach = delta.magnitude - departure - (to.IsEnd ? 0 : roads.turnStart);

            float angle = to.IsEnd ? -180 :
                Vector3.SignedAngle(forward,exit.Position - to.Position,Vector3.up);
            Straight = Mathf.Abs(angle) < 1;
            float radius = to.IsEnd ? offset : roads.turnStart - Mathf.Sign(angle) * offset;
            pivot = start + forward * Approach + right * (Mathf.Sign(angle) * radius);
            degreesPerMetre = Mathf.Sign(angle) * Mathf.Rad2Deg / radius;
            Length = Approach + (Straight ? 2 * roads.turnStart : Mathf.Abs(angle) * Mathf.Deg2Rad * radius);
        }

        public Pose Sample(float metres)
        {
            if (Straight || metres <= Approach)
                return new Pose(start + forward * metres,Quaternion.LookRotation(forward));
            Quaternion turn = Quaternion.AngleAxis((metres - Approach) * degreesPerMetre,Vector3.up);
            return new Pose(pivot + turn * (start + forward * Approach - pivot),
                Quaternion.LookRotation(turn * forward));
        }
    }
}
