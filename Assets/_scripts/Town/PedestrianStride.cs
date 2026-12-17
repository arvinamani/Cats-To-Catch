using UnityEngine;

namespace LostCatsPrototype
{
    // Pose the existing humanoid rig by distance travelled. Assigning a full
    // Animator Controller lets an authored animation take over instead.
    [RequireComponent(typeof(TownWanderer))]
    public sealed class PedestrianStride : MonoBehaviour
    {
        public Animator rig;
        [Min(.4f)] public float strideLength = 1.35f;
        [Range(0, 40)] public float legSwing = 22;
        [Range(0, 35)] public float armSwing = 16;
        [Range(0, .1f)] public float bounce = .042f;
        TownWanderer walker;
        Transform hips;
        Vector3 hipRest;
        float phase, weight;
        readonly Limb left = new Limb(), right = new Limb();

        sealed class Limb
        {
            Transform thigh, shin, foot, upper, forearm;
            Quaternion thighRest, shinRest, footRest, upperRest, forearmRest;

            public void Bind(Animator avatar, bool isLeft)
            {
                thigh = avatar.GetBoneTransform(isLeft ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
                shin = avatar.GetBoneTransform(isLeft ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                foot = avatar.GetBoneTransform(isLeft ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                upper = avatar.GetBoneTransform(isLeft ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                forearm = avatar.GetBoneTransform(isLeft ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                Transform hand = avatar.GetBoneTransform(isLeft ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                Quaternion basis = Quaternion.Inverse(avatar.transform.rotation);
                thighRest = basis * thigh.rotation;
                shinRest = basis * shin.rotation;
                footRest = basis * foot.rotation;
                Vector3 relaxed = Vector3.down + (isLeft ? Vector3.left : Vector3.right) * .14f;
                upperRest = Quaternion.FromToRotation(basis * (forearm.position - upper.position), relaxed) * basis * upper.rotation;
                forearmRest = Quaternion.FromToRotation(basis * (hand.position - forearm.position), relaxed) * basis * forearm.rotation;
            }

            public void Pose(Quaternion root, float angle, float blend, float legs, float arms)
            {
                float swing = Mathf.Cos(angle) * blend;
                float lift = Mathf.Max(0, -Mathf.Sin(angle)) * blend;
                float hip = -legs * swing - 18 * lift;
                float knee = 45 * lift + 4 * blend;
                thigh.rotation = root * Quaternion.Euler(hip, 0, 0) * thighRest;
                shin.rotation = root * Quaternion.Euler(hip + knee, 0, 0) * shinRest;
                foot.rotation = root * Quaternion.Euler(14 * lift, 0, 0) * footRest;
                upper.rotation = root * Quaternion.Euler(arms * swing, 0, 0) * upperRest;
                forearm.rotation = root * Quaternion.Euler(arms * swing - 12, 0, 0) * forearmRest;
            }
        }

        void Start()
        {
            walker = GetComponent<TownWanderer>();
            if (!rig || !rig.isHuman || rig.runtimeAnimatorController) { enabled = false; return; }
            hips = rig.GetBoneTransform(HumanBodyBones.Hips);
            hipRest = hips.localPosition;
            left.Bind(rig, true);
            right.Bind(rig, false);
        }

        void LateUpdate()
        {
            if (rig.runtimeAnimatorController) return;
            float speed = walker.Speed;
            weight = Mathf.MoveTowards(weight, speed > .05f ? 1 : 0, Time.deltaTime * 6);
            phase = Mathf.Repeat(phase + speed * Time.deltaTime * 2 * Mathf.PI / strideLength, 2 * Mathf.PI);
            hips.localPosition = hipRest;
            hips.position += Vector3.down * (bounce * weight * Mathf.Pow(Mathf.Cos(phase), 2));
            var basis = rig.transform.rotation;
            left.Pose(basis, phase, weight, legSwing, armSwing);
            right.Pose(basis, phase + Mathf.PI, weight, legSwing, armSwing);
        }
    }
}
