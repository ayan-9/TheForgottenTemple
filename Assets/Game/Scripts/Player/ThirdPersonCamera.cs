using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ForgottenTemple
{
    /// <summary>
    /// Mouse-orbit third-person follow camera with collision avoidance, screen shake and simple cinematic shots
    /// (used by the boss introduction and the Heart of Eternity finale).
    /// </summary>
    public class ThirdPersonCamera : MonoBehaviour
    {
        public static ThirdPersonCamera Instance { get; private set; }

        public Transform target;
        public float distance = 4.8f;
        public float height = 1.6f;
        public float shoulderOffset = 0.45f;
        public float minPitch = -30f, maxPitch = 65f;
        public float baseSensitivity = 0.11f;
        public float collisionRadius = 0.25f;
        public LayerMask collisionMask = ~((1 << 2) | (1 << 8));

        public bool InCinematic { get; private set; }
        public static bool AutoFollow;
        public static float AutoPitch = 16f;
        public static float AutoYaw = float.NaN; // NaN = follow the target's facing
        float yaw, pitch = 12f, currentDistance, shakeAmp, shakeTime;
        Vector3 smoothPivot;

        void Awake()
        {
            Instance = this;
            currentDistance = distance;
            if (target != null)
            {
                yaw = target.eulerAngles.y;
                smoothPivot = target.position + Vector3.up * height;
            }
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        public static void Shake(float amplitude, float duration)
        {
            if (Instance == null) return;
            Instance.shakeAmp = Mathf.Max(Instance.shakeAmp, amplitude);
            Instance.shakeTime = Mathf.Max(Instance.shakeTime, duration);
        }

        public void SnapBehindTarget()
        {
            if (target == null) return;
            yaw = target.eulerAngles.y; pitch = 12f;
            smoothPivot = target.position + Vector3.up * height;
        }

        void LateUpdate()
        {
            if (target == null || InCinematic) { ApplyShake(); return; }
            bool playing = GameManager.Instance == null || GameManager.Instance.IsPlaying;
            var mouse = Mouse.current;
            if (playing && mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 d = mouse.delta.ReadValue() * baseSensitivity * SaveManager.MouseSensitivity;
                yaw += d.x;
                pitch = Mathf.Clamp(pitch - d.y, minPitch, maxPitch);
            }

            if (AutoFollow)
            {
                // Recorded walkthrough: drift smoothly behind the explorer.
                float k = 1f - Mathf.Exp(-2.5f * Time.unscaledDeltaTime);
                yaw = Mathf.LerpAngle(yaw, float.IsNaN(AutoYaw) ? target.eulerAngles.y : AutoYaw, k);
                pitch = Mathf.Lerp(pitch, AutoPitch, k);
            }

            Vector3 pivot = target.position + Vector3.up * height;
            smoothPivot = Vector3.Lerp(smoothPivot, pivot, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
            Vector3 shoulder = rot * Vector3.right * shoulderOffset;
            Vector3 origin = smoothPivot + shoulder * 0.5f;
            Vector3 dir = rot * Vector3.back;

            float wanted = distance;
            if (Physics.SphereCast(smoothPivot, collisionRadius, (origin + dir * distance - smoothPivot).normalized, out var hit,
                    Vector3.Distance(smoothPivot, origin + dir * distance), collisionMask, QueryTriggerInteraction.Ignore))
                wanted = Mathf.Max(0.6f, hit.distance - 0.1f);
            // pull in quickly, ease out slowly
            currentDistance = wanted < currentDistance ? wanted : Mathf.Lerp(currentDistance, wanted, Time.unscaledDeltaTime * 4f);

            transform.position = origin + dir * currentDistance;
            transform.rotation = rot;
            ApplyShake();
        }

        void ApplyShake()
        {
            if (shakeTime <= 0) return;
            shakeTime -= Time.unscaledDeltaTime;
            transform.position += Random.insideUnitSphere * shakeAmp * Mathf.Clamp01(shakeTime * 3f);
            if (shakeTime <= 0) shakeAmp = 0;
        }

        // ----------------------------------------------------------- cinematics
        public void BeginCinematic() { InCinematic = true; }

        public void EndCinematic()
        {
            InCinematic = false;
            if (target != null)
            {
                // continue from the current camera direction for a smooth hand-back
                var e = transform.eulerAngles;
                yaw = e.y; pitch = Mathf.Clamp(e.x > 180 ? e.x - 360 : e.x, minPitch, maxPitch);
                smoothPivot = target.position + Vector3.up * height;
                currentDistance = distance;
            }
        }

        /// <summary>Moves the camera between two poses while looking at a (moving) focus point.</summary>
        public IEnumerator Shot(Vector3 fromPos, Vector3 toPos, Vector3 lookFrom, Vector3 lookTo, float duration)
        {
            InCinematic = true;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / duration);
                transform.position = Vector3.Lerp(fromPos, toPos, k);
                transform.rotation = Quaternion.LookRotation(Vector3.Lerp(lookFrom, lookTo, k) - transform.position);
                ApplyShake();
                yield return null;
            }
            transform.position = toPos;
            transform.rotation = Quaternion.LookRotation(lookTo - toPos);
        }

        /// <summary>Orbits around a focus point.</summary>
        public IEnumerator Orbit(Vector3 focus, float radius, float heightAbove, float startAngle, float degrees, float duration)
        {
            InCinematic = true;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                float a = (startAngle + degrees * Mathf.SmoothStep(0, 1, t / duration)) * Mathf.Deg2Rad;
                transform.position = focus + new Vector3(Mathf.Sin(a) * radius, heightAbove, Mathf.Cos(a) * radius);
                transform.rotation = Quaternion.LookRotation(focus - transform.position);
                ApplyShake();
                yield return null;
            }
        }
    }
}
