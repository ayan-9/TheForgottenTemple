using System.Collections;
using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>Hidden wall switch / lever. Pull with E to activate doors or other mechanisms.</summary>
    public class Lever : MonoBehaviour, IInteractable
    {
        public Transform handle;
        public MonoBehaviour[] targets; // ITriggerable
        public string prompt = "Pull the ancient lever";
        [TextArea] public string message = "Somewhere, a heavy door grinds open...";
        [TextArea] public string objectiveAfter;
        bool used;

        public string Prompt => prompt;
        public bool CanInteract => !used;

        public void Interact()
        {
            if (used) return;
            used = true;
            StartCoroutine(Pull());
        }

        IEnumerator Pull()
        {
            AudioManager.Instance.PlayAt("PuzzleClick", transform.position);
            var from = handle ? handle.localRotation : Quaternion.identity;
            var to = from * Quaternion.Euler(-80, 0, 0);
            for (float t = 0; t < 0.5f; t += Time.deltaTime)
            {
                if (handle) handle.localRotation = Quaternion.Slerp(from, to, t / 0.5f);
                yield return null;
            }
            foreach (var m in targets) (m as ITriggerable)?.Trigger();
            if (GameManager.Instance != null)
            {
                if (!string.IsNullOrEmpty(message)) GameManager.Instance.Notify(message, UIStyle.Cyan);
                if (!string.IsNullOrEmpty(objectiveAfter)) GameManager.Instance.SetObjective(objectiveAfter);
            }
        }
    }
}
