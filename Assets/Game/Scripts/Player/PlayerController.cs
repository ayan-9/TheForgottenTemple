using UnityEngine;
using UnityEngine.InputSystem;

namespace ForgottenTemple
{
    /// <summary>
    /// Third-person CharacterController movement: camera-relative WASD, sprint, jump, gravity, dodge roll,
    /// smooth rotation, footsteps and landing sounds. Exposes state for the procedural animator.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }

        [Header("Movement")]
        public float walkSpeed = 3.8f;
        public float runSpeed = 7f;
        public float acceleration = 14f;
        public float turnSpeed = 12f;
        public float jumpHeight = 1.35f;
        public float gravity = -22f;

        [Header("Dodge")]
        public float dodgeSpeed = 10f;
        public float dodgeDuration = 0.42f;
        public float dodgeCooldown = 0.8f;

        [Header("References")]
        public Transform cameraTransform;

        public bool InputEnabled { get; set; } = true;
        public float Speed01 { get; private set; }
        public bool IsGrounded { get; private set; } = true;
        public bool IsSprinting { get; private set; }
        public bool IsDodging => dodgeTimer > 0;
        public float DodgeProgress => 1f - Mathf.Clamp01(dodgeTimer / dodgeDuration);
        public float VerticalVelocity => verticalVel;
        public float MoveSpeedMultiplier { get; set; } = 1f;

        // Walkthrough recording hooks (never set during normal play).
        public static bool ScriptedControl;
        public static Vector3 ScriptedMove;
        public static bool ScriptedSprint, ScriptedJump;

        CharacterController cc;
        PlayerHealth health;
        Vector3 planarVel, impulse, dodgeDir;
        float verticalVel, dodgeTimer, dodgeCd, stepDistance, airTime;
        bool wasGrounded = true;

        void Awake()
        {
            Instance = this;
            cc = GetComponent<CharacterController>();
            health = GetComponent<PlayerHealth>();
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            bool alive = health == null || !health.IsDead;
            bool canControl = InputEnabled && alive && (GameManager.Instance == null || GameManager.Instance.IsPlaying);

            Vector2 input = Vector2.zero;
            bool sprint = false, jump = false, dodge = false;
            var kb = Keyboard.current; var mouse = Mouse.current;
            if (canControl && kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) input.y += 1;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) input.y -= 1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) input.x += 1;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) input.x -= 1;
                sprint = kb.leftShiftKey.isPressed;
                jump = kb.spaceKey.wasPressedThisFrame;
                dodge = kb.leftCtrlKey.wasPressedThisFrame || (mouse != null && mouse.rightButton.wasPressedThisFrame);
            }
            input = Vector2.ClampMagnitude(input, 1f);

            // Camera-relative direction.
            Vector3 fwd = Vector3.forward, right = Vector3.right;
            if (cameraTransform != null)
            {
                fwd = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized;
                right = Vector3.Cross(Vector3.up, fwd);
            }
            Vector3 wishDir = fwd * input.y + right * input.x;

            // Scripted control (used only by the recorded walkthrough): world-space direction instead of keys.
            if (ScriptedControl && canControl)
            {
                wishDir = Vector3.ClampMagnitude(new Vector3(ScriptedMove.x, 0, ScriptedMove.z), 1f);
                input = new Vector2(0, wishDir.magnitude);
                sprint = ScriptedSprint;
                jump = ScriptedJump;
                ScriptedJump = false;
            }

            // Dodge roll: short burst with invulnerability.
            dodgeCd -= dt;
            if (dodge && dodgeCd <= 0 && IsGrounded && dodgeTimer <= 0)
            {
                dodgeDir = wishDir.sqrMagnitude > 0.01f ? wishDir.normalized : transform.forward;
                dodgeTimer = dodgeDuration; dodgeCd = dodgeCooldown;
                if (health != null) health.SetInvulnerable(dodgeDuration + 0.05f);
                AudioManager.Instance.Play("Dodge", 0.7f);
            }

            IsSprinting = sprint && input.sqrMagnitude > 0.01f && dodgeTimer <= 0;
            float targetSpeed = (IsSprinting ? runSpeed : walkSpeed) * MoveSpeedMultiplier;
            Vector3 targetVel = wishDir * targetSpeed;
            if (dodgeTimer > 0)
            {
                dodgeTimer -= dt;
                planarVel = dodgeDir * dodgeSpeed;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dodgeDir), dt * 20f);
            }
            else
            {
                planarVel = Vector3.MoveTowards(planarVel, targetVel, acceleration * dt * (IsGrounded ? 1f : 0.4f));
                if (wishDir.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(wishDir), dt * turnSpeed);
            }

            // Gravity and jumping.
            IsGrounded = cc.isGrounded;
            if (IsGrounded && verticalVel < 0) verticalVel = -2f;
            if (jump && IsGrounded && dodgeTimer <= 0)
            {
                verticalVel = Mathf.Sqrt(jumpHeight * -2f * gravity);
                AudioManager.Instance.Play("Jump", 0.6f);
            }
            verticalVel += gravity * dt;
            impulse = Vector3.MoveTowards(impulse, Vector3.zero, 18f * dt);

            Vector3 motion = (planarVel + impulse) * dt + Vector3.up * verticalVel * dt;
            cc.Move(motion);
            IsGrounded = cc.isGrounded;

            // Landing.
            if (!IsGrounded) airTime += dt;
            if (IsGrounded && !wasGrounded)
            {
                if (airTime > 0.35f) AudioManager.Instance.Play("Land", 0.7f);
                airTime = 0;
            }
            wasGrounded = IsGrounded;

            // Footsteps.
            float horizSpeed = new Vector3(cc.velocity.x, 0, cc.velocity.z).magnitude;
            Speed01 = Mathf.Clamp01(horizSpeed / runSpeed);
            if (IsGrounded && horizSpeed > 0.5f && dodgeTimer <= 0)
            {
                stepDistance += horizSpeed * dt;
                float stride = IsSprinting ? 2.3f : 1.7f;
                if (stepDistance > stride)
                {
                    stepDistance = 0;
                    AudioManager.Instance.Play("Footstep", IsSprinting ? 0.55f : 0.4f, Random.Range(0.85f, 1.15f));
                }
            }
        }

        /// <summary>Pushes the player (used for knock-back from traps and attacks).</summary>
        public void AddImpulse(Vector3 v)
        {
            impulse += new Vector3(v.x, 0, v.z);
            if (v.y > 0) verticalVel = Mathf.Max(verticalVel, v.y);
        }

        /// <summary>Instantly moves the player (respawn, scene start).</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            cc.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            cc.enabled = true;
            planarVel = impulse = Vector3.zero; verticalVel = 0;
        }

        public void FaceTowards(Vector3 point)
        {
            var d = Vector3.ProjectOnPlane(point - transform.position, Vector3.up);
            if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
        }
    }
}
