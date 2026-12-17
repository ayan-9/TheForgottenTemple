using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>Flickering torch / brazier light.</summary>
    public class TorchFlicker : MonoBehaviour
    {
        public float baseIntensity = 2.5f;
        public float amount = 0.35f;
        public float speed = 9f;
        Light l; float seed;

        void Awake() { l = GetComponent<Light>(); seed = Random.value * 100f; }

        void Update()
        {
            if (l == null) return;
            float n = Mathf.PerlinNoise(seed, Time.time * speed);
            l.intensity = baseIntensity * (1f - amount + n * amount * 2f);
        }
    }
}
