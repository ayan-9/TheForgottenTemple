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
            var gm = GameManager.Instance;
            if (gm != null)
            {
                if (!string.IsNullOrEmpty(message)) gm.Notify(message, UIStyle.Cyan);
                if (!string.IsNullOrEmpty(objectiveAfter)) gm.SetObjective(objectiveAfter);
            }

            // Show the player which door just opened (it is usually out of sight).
            DoorUnlockSystem door = null;
            foreach (var m in targets) if (m is DoorUnlockSystem d) { door = d; break; }
            var cam = ThirdPersonCamera.Instance;
            var player = PlayerController.Instance;
            if (door != null && cam != null && player != null && gm != null && gm.IsPlaying)
            {
                gm.BeginCutscene();
                Vector3 dp = door.transform.position;
                float side = Mathf.Sign(Vector3.Dot(player.transform.position - dp, door.transform.forward));
                if (side == 0) side = -1;
                Vector3 camPos = dp + door.transform.forward * side * 5.5f + Vector3.up * 3.2f;
                Vector3 look = dp + Vector3.up * 2.2f;
                Vector3 startPos = cam.transform.position, startLook = cam.transform.position + cam.transform.forward * 5f;
                yield return cam.Shot(startPos, camPos, startLook, look, 0.7f);
                yield return cam.Shot(camPos, camPos + (look - camPos).normalized * 0.8f, look, look, 2.2f);
                cam.SnapBehindTarget();
                cam.EndCinematic();
                gm.EndCutscene();
            }
        }
    }
}
