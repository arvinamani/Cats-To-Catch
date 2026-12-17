using UnityEngine;

namespace LostCatsPrototype
{
    // Only the child rig animates. The path motor owns the root transform.
    [DisallowMultipleComponent, RequireComponent(typeof(CatController))]
    [DefaultExecutionOrder(50)]
    public sealed class CatAnimation : MonoBehaviour
    {
        public Animator rig;
        [Tooltip("Seconds to blend between idle, walk, trot and run.")]
        [Min(0)] public float speedSmoothing = .08f;

        static readonly int Speed = Animator.StringToHash("Speed");
        static readonly int Hidden = Animator.StringToHash("Hidden");
        static readonly int Eating = Animator.StringToHash("Eating");
        CatController cat;

        void Awake() => cat = GetComponent<CatController>();

        void Update()
        {
            if (!rig || !rig.isActiveAndEnabled || !rig.runtimeAnimatorController || Time.deltaTime <= 0) return;

            // The blend tree reaches trot at the configured patrol speed
            // and run at the configured flee speed, even after Inspector edits.
            float speed = cat.Motor.Velocity.magnitude;
            float trot = Mathf.Max(.1f, cat.patrolSpeed);
            float run = Mathf.Max(trot + .1f, cat.fleeSpeed);
            float gait = speed <= trot ? speed / trot : 1 + Mathf.InverseLerp(trot,run,speed);
            rig.SetFloat(Speed, gait, speedSmoothing, Time.deltaTime);
            rig.SetBool(Hidden, cat.CurrentState == CatController.State.Hide);
            rig.SetBool(Eating, cat.CurrentState == CatController.State.Eat);
        }
    }
}
