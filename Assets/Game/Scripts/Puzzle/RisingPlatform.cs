using System.Collections;
using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>Stone block that rises from a pit to form a bridge when triggered.</summary>
    public class RisingPlatform : MonoBehaviour, ITriggerable
    {
        public Vector3 loweredOffset = new Vector3(0, -7f, 0);
        public float delay;
        public float duration = 1.6f;
        Vector3 raisedPos;
        bool risen;

        void Awake()
        {
            raisedPos = transform.localPosition;
            transform.localPosition = raisedPos + loweredOffset;
        }

        public void Trigger()
        {
            if (risen) return;
            risen = true;
            StartCoroutine(Rise());
        }

        IEnumerator Rise()
        {
            yield return new WaitForSeconds(delay);
            AudioManager.Instance.PlayAt("DoorOpen", transform.position, 0.6f, 1.2f);
            Vector3 from = transform.localPosition;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                transform.localPosition = Vector3.Lerp(from, raisedPos, Mathf.SmoothStep(0, 1, t / duration));
                yield return null;
            }
            transform.localPosition = raisedPos;
            VFX.Burst(transform.position + Vector3.up * 0.3f, new Color(0.6f, 0.55f, 0.45f, 0.7f), 15, 1.5f, 0.4f, 1f, 0.2f);
        }
    }
}
