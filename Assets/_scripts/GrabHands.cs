using UnityEngine;

namespace LostCatsPrototype
{
    // Authored local transforms are the resting pose. Both hands share mirrored offsets.
    public sealed class GrabHands : MonoBehaviour
    {
        [System.Serializable]
        public class Hand
        {
            public Transform wrist, fingers;
            Vector3 rest;
            Quaternion rotation, open;
            public void Cache()
            {
                rest = wrist.localPosition;
                rotation = wrist.localRotation;
                open = fingers.localRotation;
            }
            public void Apply(float side,Vector3 offset,float turn,float curl)
            {
                offset.x *= side;
                wrist.SetLocalPositionAndRotation(rest + offset,rotation * Quaternion.Euler(0,-side * turn,0));
                fingers.localRotation = open * Quaternion.Euler(curl,0,0);
            }
        }

        public Hand left, right;
        [Header("Contact pose relative to rest")]
        [Tooltip("Negative X brings both wrists inward. Y lifts them and Z extends them.")]
        public Vector3 reachOffset = new Vector3(-.17f,.15f,.3f);
        [Range(0,45)] public float turnIn = 15;
        [Range(0,100)] public float curl = 65;
        [Range(0,.5f)] public float holdFraction = .2f;
        bool initialized;

        void Awake()
        {
            left.Cache();
            right.Cache();
            initialized = true;
        }

        public void Rest()
        {
            if (initialized) Apply(0,0);
        }

        public void Pose(float time,float contact,float duration)
        {
            float outTime = Mathf.InverseLerp(0,contact,time);
            float returnTime = Mathf.InverseLerp(Mathf.Lerp(contact,duration,holdFraction),duration,time);
            float extension = Mathf.SmoothStep(0,1,outTime) * Mathf.SmoothStep(1,0,returnTime);
            float grip = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.7f,1,outTime)) *
                Mathf.SmoothStep(1,0,Mathf.InverseLerp(.2f,1,returnTime));
            Apply(extension,grip);
        }

        void Apply(float extension,float grip)
        {
            Vector3 offset = reachOffset * extension;
            left.Apply(-1,offset,turnIn*extension,curl*grip);
            right.Apply(1,offset,turnIn*extension,curl*grip);
        }
    }
}
