using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>Pendulum mace hanging from the ceiling. Damages and knocks back the player on contact.</summary>
    public class SwingingTrap : MonoBehaviour
    {
        public Transform pivot;
        public Transform head;
        public float maxAngle = 60f;
        public float period = 2.6f;
        public float phaseOffset;
        public float hitRadius = 0.95f;
        public float damage = 22f;

        float lastSign;

        void Update()
        {
            float a = Mathf.Sin((Time.time / period + phaseOffset) * Mathf.PI * 2f);
            pivot.localRotation = Quaternion.Euler(0, 0, a * maxAngle);

            // whoosh as it passes the bottom, only when the player is near
            float sign = Mathf.Sign(a);
            if (sign != lastSign && PlayerController.Instance != null &&
                Vector3.Distance(PlayerController.Instance.transform.position, head.position) < 14f)
                AudioManager.Instance.PlayAt("Swing", head.position, 0.6f);
            lastSign = sign;

            if (PlayerHealth.Instance != null && PlayerQuery.InSphere(head.position, hitRadius))
            {
                PlayerHealth.Instance.TakeDamage(damage, head.position);
                // extra sideways knock in the direction of the swing
                if (PlayerController.Instance != null)
                    PlayerController.Instance.AddImpulse(pivot.right * Mathf.Sign(Mathf.Cos((Time.time / period + phaseOffset) * Mathf.PI * 2f)) * 7f);
            }
        }
    }
}
