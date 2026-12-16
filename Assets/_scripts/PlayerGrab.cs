using UnityEngine;

namespace LostCatsPrototype
{
    // Evaluate after locomotion and cat decisions, before the HUD.
    public sealed class PlayerGrab : MonoBehaviour
    {
        public enum Phase { Ready, Reach, Recovery }
        public FirstPersonPlayer player;
        public GrabHands hands;
        [Header("Targeting (metres)")]
        [Tooltip("Maximum distance from the eye to the nearest point of the cat capsule.")]
        [Min(.1f)] public float reach = 1.8f;
        [Tooltip("Aim forgiveness around the reticle. Does not increase reach.")]
        [Min(.01f)] public float aimRadius = .25f;
        [Header("Timing (seconds)")]
        [Min(.06f)] public float duration = .45f;
        [Min(.01f)] public float contactTime = .18f;
        [Min(0)] public float missRecovery = .35f;

        public Phase Current { get; private set; }
        public CatController Target { get; private set; }
        public bool Missed { get; private set; }
        readonly RaycastHit[] hits = new RaycastHit[32];
        float started;
        bool contacted;
        GameManager Game => player.gameManager;

        void OnValidate() => contactTime = Mathf.Clamp(contactTime,.01f,duration-.01f);

        public void Begin()
        {
            if (!isActiveAndEnabled || Current != Phase.Ready || Game.Finished || !player.Looking || Game.Paused) return;
            started = Time.time;
            contacted = Missed = false;
            Target = null;
            Current = Phase.Reach;
        }

        void LateUpdate()
        {
            if (!player.Looking || Game.Finished || Game.Paused)
            {
                Cancel();
                return;
            }

            float elapsed = Time.time - started;
            if (Current == Phase.Reach)
            {
                hands.Pose(elapsed,contactTime,duration);
                // Do this once, even if a long frame crosses both contact and retraction.
                if (!contacted && elapsed >= contactTime)
                {
                    contacted = true;
                    var cat = FindTarget();
                    Missed = !cat || !cat.TrySecure();
                }
                if (elapsed >= duration)
                    Current = Missed ? Phase.Recovery : Phase.Ready;
            }
            if (Current == Phase.Recovery && elapsed >= duration + missRecovery)
                Current = Phase.Ready;
            if (Current == Phase.Ready)
            {
                Missed = false;
                Target = FindTarget();
            }
        }

        public void Cancel()
        {
            Target = null;
            Missed = false;
            Current = Phase.Ready;
            if (hands) hands.Rest();
        }

        void OnDisable() => Cancel();

        CatController FindTarget()
        {
            Transform eye = player.eyes.transform;
            Vector3 origin = eye.position;
            int count = Physics.SphereCastNonAlloc(origin,aimRadius,eye.forward,hits,reach,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            CatController best = null;
            float bestAlignment = -1, bestDistance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var shape = hits[i].collider;
                if (!(shape is CharacterController capsule) || !shape.TryGetComponent(out CatController cat) ||
                    !cat.Exposed || cat.session != Game) continue;

                // The cats have upright CharacterControllers. Clamp to their central
                // segment, then subtract the radius to measure true surface reach.
                Bounds bounds = capsule.bounds;
                Vector3 center = bounds.center;
                float radius = bounds.extents.x;
                Vector3 axis = center;
                axis.y = Mathf.Clamp(origin.y,bounds.min.y + radius,bounds.max.y - radius);
                float distance = Vector3.Distance(origin,axis) - radius;
                if (distance > reach) continue;
                Vector3 direction = center - origin;
                float alignment = Vector3.Dot(direction.normalized,eye.forward);
                if (alignment <= 0 || alignment < bestAlignment ||
                    (Mathf.Approximately(alignment,bestAlignment) && distance >= bestDistance)) continue;

                // The first solid surface on the sight line must belong to this cat.
                if (!Physics.Raycast(origin,direction,out var hit,direction.magnitude,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) || hit.collider != shape) continue;
                best = cat;
                bestDistance = distance;
                bestAlignment = alignment;
            }
            return best;
        }
    }
}
