using UnityEngine;

namespace LostCatsPrototype
{
    [DisallowMultipleComponent]
    public sealed class PlayerHealth : MonoBehaviour
    {
        public GameManager game;
        public HeartMeter meter;
        [Range(1, 10)] public int hearts = 5;
        [Min(0), Tooltip("Grace period after an impact, in seconds.")]
        public float protection = 1.5f;

        public int HalfHearts { get; private set; }
        float vulnerableAt;

        void Awake()
        {
            HalfHearts = hearts * 2;
            if (meter) meter.Show(hearts, HalfHearts);
        }

        public void TakeDamage(float amount)
        {
            if (!isActiveAndEnabled || game.Finished || game.Paused || Time.time < vulnerableAt || HalfHearts <= 0) return;
            int damage = Mathf.RoundToInt(amount * 2);
            if (damage <= 0) return;
            HalfHearts = Mathf.Max(0, HalfHearts - damage);
            vulnerableAt = Time.time + protection;
            if (meter) meter.Show(hearts, HalfHearts);
            if (HalfHearts == 0) game.OutOfHealth();
        }
    }
}
