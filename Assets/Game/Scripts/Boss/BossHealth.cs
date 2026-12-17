using System;
using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>Joker Guardian health. Drives the HUD boss bar and notifies the AI (phase change, death).</summary>
    public class BossHealth : MonoBehaviour, IDamageable
    {
        public float maxHealth = 650f;
        public float Current { get; private set; }
        public bool IsDead { get; private set; }
        public bool Invulnerable { get; set; } = true;
        public float Normalized => Current / maxHealth;

        public event Action<float> Damaged;
        public event Action Died;

        HitFlash flash;

        void Awake()
        {
            Current = maxHealth;
            flash = GetComponent<HitFlash>();
        }

        public void TakeDamage(float amount, Vector3 source)
        {
            if (IsDead || Invulnerable) return;
            Current = Mathf.Max(0, Current - amount);
            if (flash) flash.Flash();
            AudioManager.Instance.PlayAt("BossHit", transform.position, 0.9f, UnityEngine.Random.Range(0.85f, 1.05f));
            if (HUDManager.Instance != null) HUDManager.Instance.SetBossHealth(Normalized);
            Damaged?.Invoke(amount);
            if (Current <= 0)
            {
                IsDead = true;
                Died?.Invoke();
            }
        }
    }
}
