using UnityEngine;
using UnityEngine.InputSystem;

namespace ForgottenTemple
{
    /// <summary>Finds the nearest interactable in front of the player, shows the HUD prompt and handles the E key.</summary>
    public class PlayerInteractor : MonoBehaviour
    {
        public float radius = 2.4f;
        IInteractable current;
        readonly Collider[] buffer = new Collider[96];

        void Update()
        {
            current = null;
            bool playing = GameManager.Instance == null || GameManager.Instance.IsPlaying;
            if (playing && (PlayerHealth.Instance == null || !PlayerHealth.Instance.IsDead))
            {
                Vector3 c = transform.position + Vector3.up + transform.forward * 0.6f;
                int n = Physics.OverlapSphereNonAlloc(c, radius, buffer, ~0, QueryTriggerInteraction.Collide);
                float best = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    var it = buffer[i].GetComponentInParent<IInteractable>();
                    if (it == null || !((MonoBehaviour)it).isActiveAndEnabled) continue;
                    float d = (buffer[i].ClosestPoint(c) - c).sqrMagnitude;
                    if (!it.CanInteract) d += 100f; // something usable always wins over a locked/used thing nearby
                    if (d < best) { best = d; current = it; }
                }
            }

            if (HUDManager.Instance != null)
                HUDManager.Instance.SetPrompt(current != null ? (current.CanInteract ? "[E]  " + current.Prompt : current.Prompt) : null);

            var kb = Keyboard.current;
            if (current != null && current.CanInteract && kb != null && kb.eKey.wasPressedThisFrame)
                current.Interact();
        }
    }
}
