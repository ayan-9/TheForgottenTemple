using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>
    /// Procedural animation for the explorer: idle breathing, walk, run, jump/fall, three combo attacks,
    /// dodge roll, hit reaction and death. Reads state from the controller, combat and health components.
    /// </summary>
    public class PlayerAnimator : MonoBehaviour
    {
        public ProceduralRig rig;
        PlayerController controller;
        PlayerCombat combat;
        PlayerHealth health;
        float phase, idleT, deathT;

        void Awake()
        {
            controller = GetComponent<PlayerController>();
            combat = GetComponent<PlayerCombat>();
            health = GetComponent<PlayerHealth>();
            if (rig == null) rig = GetComponentInChildren<ProceduralRig>();
        }

        void LateUpdate()
        {
            if (rig == null) return;
            float dt = Time.deltaTime;

            if (health != null && health.IsDead)
            {
                deathT += dt;
                float k = Mathf.SmoothStep(0, 1, deathT / 0.9f);
                rig.BodyOffset(new Vector3(0, Mathf.Lerp(0, -0.75f, k), Mathf.Lerp(0, -0.4f, k)), new Vector3(Mathf.Lerp(0, -85f, k), 0, 0), 0);
                rig.Pose(rig.armL, new Vector3(-20, 0, -40)); rig.Pose(rig.armR, new Vector3(-20, 0, 40));
                rig.Pose(rig.legL, new Vector3(-10, 0, -8)); rig.Pose(rig.legR, new Vector3(5, 0, 8));
                rig.Pose(rig.shinL, Vector3.zero); rig.Pose(rig.shinR, new Vector3(25, 0, 0));
                rig.Pose(rig.head, new Vector3(-15, 20, 0));
                return;
            }

            float speed = controller.Speed01;
            float freq = Mathf.Lerp(7.5f, 11.5f, speed);
            phase += dt * freq * Mathf.Clamp01(speed * 3f);
            idleT += dt;
            float amount = Mathf.Clamp01(speed * 2.2f);

            if (controller.IsDodging)
            {
                float p = controller.DodgeProgress;
                rig.BodyOffset(new Vector3(0, -0.45f * Mathf.Sin(p * Mathf.PI), 0), new Vector3(360f * p, 0, 0), 0);
                rig.Pose(rig.legL, new Vector3(-70, 0, 0), 30); rig.Pose(rig.legR, new Vector3(-70, 0, 0), 30);
                rig.Pose(rig.shinL, new Vector3(110, 0, 0), 30); rig.Pose(rig.shinR, new Vector3(110, 0, 0), 30);
                rig.Pose(rig.armL, new Vector3(-60, 0, 0), 30); rig.Pose(rig.armR, new Vector3(-60, 0, 0), 30);
                rig.Pose(rig.spine, new Vector3(30, 0, 0), 30);
                return;
            }

            if (!controller.IsGrounded)
            {
                bool rising = controller.VerticalVelocity > 0;
                rig.Pose(rig.legL, new Vector3(rising ? -45 : -20, 0, -4)); rig.Pose(rig.legR, new Vector3(rising ? 10 : -5, 0, 4));
                rig.Pose(rig.shinL, new Vector3(rising ? 70 : 30, 0, 0)); rig.Pose(rig.shinR, new Vector3(rising ? 40 : 20, 0, 0));
                rig.Pose(rig.armL, new Vector3(-40, 0, -35)); rig.Pose(rig.armR, new Vector3(-40, 0, 35));
                rig.Pose(rig.forearmL, new Vector3(-30, 0, 0)); rig.Pose(rig.forearmR, new Vector3(-30, 0, 0));
                rig.Pose(rig.spine, new Vector3(rising ? -5 : 8, 0, 0));
                rig.BodyOffset(Vector3.zero, Vector3.zero);
            }
            else if (amount > 0.02f)
            {
                bool run = controller.IsSprinting;
                rig.Locomotion(phase, amount, run ? 50 : 32, run ? 48 : 32, run ? 14 : 5);
                float bob = Mathf.Abs(Mathf.Sin(phase)) * (run ? 0.07f : 0.04f) * amount;
                rig.BodyOffset(new Vector3(0, bob, 0), Vector3.zero, 30);
            }
            else
            {
                // Idle: breathing and a relaxed stance.
                float br = Mathf.Sin(idleT * 1.8f);
                rig.Pose(rig.spine, new Vector3(br * 1.5f, 0, 0), 6);
                rig.Pose(rig.head, new Vector3(-br, Mathf.Sin(idleT * 0.4f) * 8, 0), 4);
                rig.Pose(rig.armL, new Vector3(br * 2, 0, -8), 6); rig.Pose(rig.armR, new Vector3(br * 2, 0, 8), 6);
                rig.Pose(rig.forearmL, new Vector3(-12, 0, 0), 6); rig.Pose(rig.forearmR, new Vector3(-18, 0, 0), 6);
                rig.Pose(rig.legL, new Vector3(0, 0, -3), 8); rig.Pose(rig.legR, new Vector3(0, 0, 3), 8);
                rig.Pose(rig.shinL, Vector3.zero, 8); rig.Pose(rig.shinR, Vector3.zero, 8);
                rig.Pose(rig.hips, Vector3.zero, 8);
                rig.BodyOffset(new Vector3(0, br * 0.008f, 0), Vector3.zero, 8);
            }

            // Upper-body attack layer overrides the right arm and spine.
            if (combat != null && combat.IsAttacking)
            {
                float p = combat.AttackProgress;
                float wind = Mathf.Clamp01(p / 0.3f), strike = Mathf.Clamp01((p - 0.3f) / 0.3f);
                switch (combat.ComboIndex)
                {
                    case 0: // diagonal slash from upper right
                        rig.Pose(rig.armR, new Vector3(Mathf.Lerp(-150 * wind, -40, strike), 0, Mathf.Lerp(40 * wind, -40, strike)), 40);
                        rig.Pose(rig.spine, new Vector3(5, Mathf.Lerp(-25 * wind, 30, strike), 0), 30);
                        break;
                    case 1: // backhand slash
                        rig.Pose(rig.armR, new Vector3(Mathf.Lerp(-90 * wind, -80, strike), 0, Mathf.Lerp(-60 * wind, 70, strike)), 40);
                        rig.Pose(rig.spine, new Vector3(5, Mathf.Lerp(30 * wind, -30, strike), 0), 30);
                        break;
                    default: // overhead finisher
                        rig.Pose(rig.armR, new Vector3(Mathf.Lerp(-175 * wind, -50, strike), 0, 10), 40);
                        rig.Pose(rig.armL, new Vector3(Mathf.Lerp(-160 * wind, -50, strike), 0, -10), 40);
                        rig.Pose(rig.spine, new Vector3(Mathf.Lerp(-12 * wind, 20, strike), 0, 0), 30);
                        break;
                }
                rig.Pose(rig.forearmR, new Vector3(-20, 0, 0), 40);
            }

            if (health != null && health.HurtTimer > 0)
            {
                float h = health.HurtTimer / 0.35f;
                rig.Pose(rig.spine, new Vector3(-18 * h, 0, 6 * h), 40);
                rig.Pose(rig.head, new Vector3(-20 * h, 0, 0), 40);
            }
        }
    }
}
