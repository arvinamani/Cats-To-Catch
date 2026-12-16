using UnityEngine;

namespace LostCatsPrototype
{
    [RequireComponent(typeof(Camera))]
    public sealed class OverheadCameraFit : MonoBehaviour
    {
        [Min(1)] public float halfWidth = 21;
        [Min(1)] public float halfHeight = 15.5f;
        Camera view;
        void Awake() => view = GetComponent<Camera>();
        void LateUpdate() => view.orthographicSize = Mathf.Max(halfHeight, halfWidth / view.aspect);
    }
}
