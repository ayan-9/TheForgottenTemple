using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ForgottenTemple
{
    /// <summary>
    /// Three-hit khopesh combo on Left Mouse. Soft auto-aim turns toward the nearest enemy, hits are resolved
    /// with an overlap sphere in front of the player during the active frames of each swing.
    /// </summary>
    public class PlayerCombat : MonoBehaviour
    {
        /// <summary>Living enemies register here so the player can auto-aim.</summary>
        public static readonly List<Transform> Enemies = new List<Transform>();

        public float[] comboDamage = { 22f, 22f, 38f };
        public float swingDuration = 0.45f;
        public float hitTime = 0.18f;
        public float range = 1.25f;
        public float radius = 1.25f;
        public float autoAimRange = 4.5f;

        public bool IsAttacking => attackTimer > 0;
        public float AttackProgress => 1f - Mathf.Clamp01(attackTimer / swingDuration);
        public int ComboIndex { get; private set; }

        PlayerController controller;
        PlayerHealth health;
        float attackTimer, comboWindow;
        bool hitDone, queued;
        readonly HashSet<IDamageable> hitThisSwing = new HashSet<IDamageable>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Enemies.Clear();

        void Awake()
        {
            controller = GetComponent<PlayerController>();
            health = GetComponent<PlayerHealth>();
        }

        void Update()
        {
            bool canAct = !health.IsDead && controller.InputEnabled && (GameManager.Instance == null || GameManager.Instance.IsPlaying) && !controller.IsDodging;
            var mouse = Mouse.current; var kb = Keyboard.current;
            bool pressed = canAct && ((mouse != null && mouse.leftButton.wasPressedThisFrame) || (kb != null && kb.fKey.wasPressedThisFrame));

            if (pressed)
            {
                if (attackTimer <= 0) StartSwing();
                else if (AttackProgress > 0.45f) queued = true;
            }

            if (attackTimer > 0)
            {
                attackTimer -= Time.deltaTime;
                if (!hitDone && swingDuration - attackTimer >= hitTime) { hitDone = true; ResolveHit(); }
                if (attackTimer <= 0)
                {
                    controller.MoveSpeedMultiplier = 1f;
                    comboWindow = 0.35f;
                    if (queued && canAct) StartSwing();
                }
            }
            else if (comboWindow > 0)
            {
                comboWindow -= Time.deltaTime;
                if (comboWindow <= 0) ComboIndex = 0;
            }
        }

        void StartSwing()
        {
            queued = false;
            if (attackTimer <= 0 && comboWindow <= 0) ComboIndex = 0;
            else ComboIndex = (ComboIndex + 1) % comboDamage.Length;
            attackTimer = swingDuration * (ComboIndex == 2 ? 1.25f : 1f);
            hitDone = false;
            hitThisSwing.Clear();
            controller.MoveSpeedMultiplier = 0.35f;
            AudioManager.Instance.Play("PlayerAttack", 0.7f, ComboIndex == 2 ? 0.8f : Random.Range(0.95f, 1.1f));

            // Soft auto-aim.
            Transform best = null; float bestD = autoAimRange;
            foreach (var e in Enemies)
            {
                if (e == null) continue;
                float d = Vector3.Distance(e.position, transform.position);
                if (d < bestD) { bestD = d; best = e; }
            }
            if (best != null) controller.FaceTowards(best.position);
        }

        void ResolveHit()
        {
            Vector3 center = transform.position + Vector3.up * 1f + transform.forward * range;
            float dmg = comboDamage[ComboIndex];
            bool any = false;
            foreach (var col in Physics.OverlapSphere(center, radius, ~0, QueryTriggerInteraction.Collide))
            {
                if (col.transform.IsChildOf(transform)) continue;
                var target = col.GetComponentInParent<IDamageable>();
                if (target == null || target.IsDead || hitThisSwing.Contains(target)) continue;
                hitThisSwing.Add(target);
                target.TakeDamage(dmg, transform.position);
                any = true;
                VFX.HitSpark(col.ClosestPoint(center), UIStyle.Gold);
            }
            if (any)
            {
                AudioManager.Instance.Play("Impact", 0.8f, Random.Range(0.9f, 1.1f));
                ThirdPersonCamera.Shake(ComboIndex == 2 ? 0.1f : 0.05f, 0.12f);
            }
        }
    }
}
