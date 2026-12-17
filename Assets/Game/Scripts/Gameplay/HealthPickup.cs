using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>Glowing healing relic. Restores health when touched.</summary>
    public class HealthPickup : MonoBehaviour
    {
        public float amount = 35f;
        public Transform visual;
        float t;

        void Update()
        {
            t += Time.deltaTime;
            if (visual)
            {
                visual.localPosition = new Vector3(0, 1f + Mathf.Sin(t * 2.5f) * 0.12f, 0);
                visual.localRotation = Quaternion.Euler(0, t * 120f, 0);
            }
            var ph = PlayerHealth.Instance;
            if (ph != null && !ph.IsDead && ph.Current < ph.maxHealth && PlayerQuery.InSphere(transform.position + Vector3.up, 1.1f))
            {
                ph.Heal(amount);
                VFX.Burst(transform.position + Vector3.up, new Color(0.4f, 1f, 0.5f), 30, 3f, 0.25f, 1f, -0.3f);
                if (GameManager.Instance != null) GameManager.Instance.Notify($"+{amount:0} Health", new Color(0.5f, 1f, 0.55f));
                Destroy(gameObject);
            }
        }
    }
}
