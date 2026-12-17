using System.Collections;
using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>Cracked wall that can be pushed to reveal a secret passage (+ points).</summary>
    public class HiddenPassage : MonoBehaviour, IInteractable
    {
        public Transform wall;
        public int points = 50;
        bool opened;

        public string Prompt => "Push the cracked wall";
        public bool CanInteract => !opened;

        public void Interact()
        {
            if (opened) return;
            opened = true;
            StartCoroutine(Open());
        }

        IEnumerator Open()
        {
            AudioManager.Instance.PlayAt("Crumble", wall.position);
            AudioManager.Instance.PlayAt("DoorOpen", wall.position, 0.7f);
            ThirdPersonCamera.Shake(0.08f, 1.2f);
            VFX.Burst(wall.position, new Color(0.6f, 0.55f, 0.45f, 0.7f), 40, 2.5f, 0.6f, 1.6f, 0.3f);
            Vector3 from = wall.localPosition, to = from + Vector3.down * 6.5f;
            for (float t = 0; t < 1.8f; t += Time.deltaTime)
            {
                wall.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0, 1, t / 1.8f)) + Random.insideUnitSphere * 0.02f;
                yield return null;
            }
            wall.gameObject.SetActive(false);
            GameSession.AddScore(points, "Secret Passage Found");
            if (GameManager.Instance != null) GameManager.Instance.Notify("A hidden passage is revealed!", UIStyle.Cyan);
        }
    }
}
