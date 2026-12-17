using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>Sets the respawn point used after falling into a pit.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public class Checkpoint : MonoBehaviour
    {
        BoxCollider zone;
        bool reached;

        void Awake() { zone = GetComponent<BoxCollider>(); zone.isTrigger = true; }

        void Update()
        {
            if (reached || !PlayerQuery.InCollider(zone) || PlayerHealth.Instance == null) return;
            reached = true;
            PlayerHealth.Instance.SetRespawnPoint(transform.position + Vector3.up * 0.1f, transform.rotation);
        }
    }
}
