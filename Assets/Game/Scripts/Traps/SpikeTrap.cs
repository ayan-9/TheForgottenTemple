using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>
    /// Spike floor. Periodic mode cycles on a timer (with a visible "peek" warning before rising);
    /// Triggered mode fires a moment after the player steps on it, or when activated by a plate/tripwire.
    /// </summary>
    public class SpikeTrap : MonoBehaviour, ITriggerable
    {
        public enum Mode { Periodic, Triggered }
        public Mode mode = Mode.Periodic;
        public Transform spikes;
        public float hiddenY = -0.75f, warnY = -0.45f, raisedY = 0.05f;
        public float period = 3f, upTime = 1.1f, warnTime = 0.5f, offset;
        public float triggerDelay = 0.35f;
        public float damage = 20f;
        public Vector3 zoneSize = new Vector3(5.6f, 1.6f, 5.6f);

        float raised, triggeredTimer = -1, cooldown;
        bool wasUp;

        void Update()
        {
            float target;
            if (mode == Mode.Periodic)
            {
                float c = Mathf.Repeat(Time.time + offset, period);
                float upStart = period - upTime;
                target = c >= upStart ? 1f : (c >= upStart - warnTime ? 0.3f : 0f);
            }
            else
            {
                cooldown -= Time.deltaTime;
                if (triggeredTimer < 0 && cooldown <= 0 && PlayerQuery.InBox(transform, new Vector3(0, 0.8f, 0), zoneSize)) Trigger();
                if (triggeredTimer >= 0) triggeredTimer += Time.deltaTime;
                if (triggeredTimer > triggerDelay + upTime) { triggeredTimer = -1; cooldown = 1.2f; }
                target = triggeredTimer < 0 ? 0f : (triggeredTimer < triggerDelay ? 0.3f : 1f);
            }

            raised = Mathf.MoveTowards(raised, target, Time.deltaTime * (target > raised ? 14f : 3f));
            if (spikes)
            {
                float y = raised <= 0.3f ? Mathf.Lerp(hiddenY, warnY, raised / 0.3f) : Mathf.Lerp(warnY, raisedY, (raised - 0.3f) / 0.7f);
                // rattle during the warning
                float rattle = (target > 0.2f && target < 0.5f) ? Mathf.Sin(Time.time * 60f) * 0.02f : 0f;
                var p = spikes.localPosition; p.y = y + rattle; spikes.localPosition = p;
            }

            bool up = raised > 0.8f;
            if (up && !wasUp && PlayerController.Instance != null &&
                Vector3.Distance(PlayerController.Instance.transform.position, transform.position) < 18f)
                AudioManager.Instance.PlayAt("Spikes", transform.position, 0.8f);
            wasUp = up;

            if (up && PlayerHealth.Instance != null && PlayerQuery.InBox(transform, new Vector3(0, 0.8f, 0), zoneSize))
                PlayerHealth.Instance.TakeDamage(damage, transform.position + Vector3.down);
        }

        public void Trigger()
        {
            if (triggeredTimer >= 0 || cooldown > 0) return;
            triggeredTimer = 0;
            AudioManager.Instance.PlayAt("TrapActivate", transform.position, 0.7f);
        }
    }
}
