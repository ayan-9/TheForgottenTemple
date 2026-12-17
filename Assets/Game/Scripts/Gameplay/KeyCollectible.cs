using System.Collections;
using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>An Ancient Key (Rust Key model). Collected by walking into it: sound, VFX, notification, score, objective.</summary>
    public class KeyCollectible : MonoBehaviour
    {
        [Range(0, 2)] public int keyIndex;
        public Transform visual;
        public Light glow;
        [TextArea] public string objectiveAfter;
        public MonoBehaviour[] triggerOnCollect; // ITriggerable (doors etc.)
        public float pickupRadius = 1.4f;

        bool collected;
        float t;

        void Start()
        {
            if (GameSession.Keys[keyIndex])
            {
                collected = true;
                gameObject.SetActive(false);
                foreach (var m in triggerOnCollect) (m as ITriggerable)?.Trigger();
            }
        }

        void Update()
        {
            t += Time.deltaTime;
            if (visual)
            {
                visual.localRotation = Quaternion.Euler(0, t * 90f, 0) * Quaternion.Euler(0, 0, 20f);
                visual.localPosition = new Vector3(0, 1.2f + Mathf.Sin(t * 2f) * 0.12f, 0);
            }
            if (glow) glow.intensity = 2.2f + Mathf.Sin(t * 4f) * 0.6f;
            if (!collected && PlayerQuery.InSphere(transform.position + Vector3.up * 1.1f, pickupRadius)) StartCoroutine(Collect());
        }

        IEnumerator Collect()
        {
            collected = true;
            GameSession.CollectKey(keyIndex);
            AudioManager.Instance.Play("KeyCollect");
            VFX.Burst(visual ? visual.position : transform.position, UIStyle.Gold, 40, 4f, 0.25f, 1.2f, -0.2f);
            var gm = GameManager.Instance;
            if (gm != null)
            {
                string[] names = { "First", "Second", "Third" };
                gm.Notify($"{names[keyIndex]} Ancient Key Collected!  ({GameSession.KeyCount}/3)", UIStyle.Gold);
                if (GameSession.KeyCount == 3) gm.Notify("All Three Ancient Keys Collected!", UIStyle.Cyan);
                if (!string.IsNullOrEmpty(objectiveAfter)) gm.SetObjective(objectiveAfter);
            }
            foreach (var m in triggerOnCollect) (m as ITriggerable)?.Trigger();

            // shrink into the player
            var start = visual ? visual.localScale : Vector3.one;
            for (float e = 0; e < 0.4f; e += Time.deltaTime)
            {
                if (visual) visual.localScale = Vector3.Lerp(start, Vector3.zero, e / 0.4f);
                if (glow) glow.intensity *= 0.9f;
                yield return null;
            }
            gameObject.SetActive(false);
        }
    }
}
