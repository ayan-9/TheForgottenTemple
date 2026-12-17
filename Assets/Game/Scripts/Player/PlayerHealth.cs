using System;
using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>Player health, invulnerability frames, knock-back, healing, fall respawn and death.</summary>
    public class PlayerHealth : MonoBehaviour, IDamageable
    {
        public static PlayerHealth Instance { get; private set; }

        public float maxHealth = 100f;
        public float Current { get; private set; }
        public bool IsDead { get; private set; }
        public float HurtTimer { get; private set; }
        public event Action<float, float> HealthChanged;

        float invulnerableTimer;
        Vector3 respawnPoint; Quaternion respawnRot;
        PlayerController controller;

        void Awake()
        {
            Instance = this;
            Current = maxHealth;
            controller = GetComponent<PlayerController>();
            SetRespawnPoint(transform.position, transform.rotation);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start() => HealthChanged?.Invoke(Current, maxHealth);

        void Update()
        {
            if (invulnerableTimer > 0) invulnerableTimer -= Time.deltaTime;
            if (HurtTimer > 0) HurtTimer -= Time.deltaTime;
            // Safety net: anything that falls out of the world respawns.
            if (!IsDead && transform.position.y < -25f) FallIntoPit(20f);
        }

        public void SetInvulnerable(float seconds) => invulnerableTimer = Mathf.Max(invulnerableTimer, seconds);
        public void ClearInvulnerable() => invulnerableTimer = 0f;

        public void SetRespawnPoint(Vector3 pos, Quaternion rot) { respawnPoint = pos; respawnRot = rot; }

        public void TakeDamage(float amount, Vector3 sourcePosition)
        {
            if (IsDead || invulnerableTimer > 0 || amount <= 0) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsPlaying) return;
            Current = Mathf.Max(0, Current - amount);
            invulnerableTimer = 0.6f;
            HurtTimer = 0.35f;
            HealthChanged?.Invoke(Current, maxHealth);
            AudioManager.Instance.Play("PlayerHurt", 0.9f, UnityEngine.Random.Range(0.9f, 1.1f));
            ThirdPersonCamera.Shake(0.12f, 0.25f);
            if (HUDManager.Instance != null) HUDManager.Instance.FlashDamage();

            var away = transform.position - sourcePosition; away.y = 0;
            if (controller != null && away.sqrMagnitude > 0.001f) controller.AddImpulse(away.normalized * Mathf.Clamp(amount * 0.35f, 2f, 8f));

            if (Current <= 0) Die();
        }

        /// <summary>Used by pits / collapsing floors: hurts and puts the player back on the last checkpoint.</summary>
        public void FallIntoPit(float damage)
        {
            if (IsDead) return;
            invulnerableTimer = 0;
            TakeDamage(damage, transform.position);
            if (!IsDead && controller != null)
            {
                controller.Teleport(respawnPoint, respawnRot);
                if (ThirdPersonCamera.Instance != null) ThirdPersonCamera.Instance.SnapBehindTarget();
                if (GameManager.Instance != null) GameManager.Instance.Notify("You fell! Returned to the last checkpoint.", UIStyle.Amber);
            }
        }

        public void Heal(float amount)
        {
            if (IsDead) return;
            Current = Mathf.Min(maxHealth, Current + amount);
            HealthChanged?.Invoke(Current, maxHealth);
            AudioManager.Instance.Play("Heal", 0.8f);
        }

        void Die()
        {
            IsDead = true;
            if (GameManager.Instance != null) GameManager.Instance.PlayerDied();
        }
    }
}
