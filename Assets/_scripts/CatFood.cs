using UnityEngine;

namespace LostCatsPrototype
{
    public sealed class CatFood : MonoBehaviour
    {
        public bool Consumed { get; private set; }
        public bool TryConsume()
        {
            if (Consumed || !isActiveAndEnabled) return false;
            Consumed = true;
            gameObject.SetActive(false);
            return true;
        }
    }
}
