using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>Guardian energy orb: flies forward with slight homing, damages the player, pops on walls.</summary>
    public class BossProjectile : MonoBehaviour
    {
        public float speed = 11f;
        public float damage = 12f;
        public float homing = 1.2f;
        public float lifetime = 4.5f;
        public Color color = new Color(0.85f, 0.05f, 0.2f);
        float life;

        void Update()
        {
            life += Time.deltaTime;
            var p = PlayerController.Instance;
            if (p != null && life < 0.9f)
            {
                Vector3 to = (p.transform.position + Vector3.up * 1.1f - transform.position).normalized;
                transform.forward = Vector3.RotateTowards(transform.forward, to, homing * Time.deltaTime, 0);
            }
            Vector3 step = transform.forward * speed * Time.deltaTime;
            if (life > 0.25f && Physics.SphereCast(transform.position, 0.15f, transform.forward, out var hit, step.magnitude,
                    ~(1 << PlayerQuery.PlayerLayer), QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<BossHealth>() == null)
            {
                Pop(); return;
            }
            transform.position += step;
            if (PlayerHealth.Instance != null && PlayerQuery.InSphere(transform.position, 0.55f))
            {
                PlayerHealth.Instance.TakeDamage(damage, transform.position - transform.forward);
                Pop(); return;
            }
            if (life > lifetime) Pop();
        }

        void Pop()
        {
            VFX.Burst(transform.position, color, 18, 3f, 0.3f, 0.5f);
            Destroy(gameObject);
        }
    }
}
