using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>Bottom of a pit: hurts the player and returns them to the last checkpoint.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public class KillZone : MonoBehaviour
    {
        public float damage = 20f;
        BoxCollider zone;

        void Awake() { zone = GetComponent<BoxCollider>(); zone.isTrigger = true; }

        void Update()
        {
            if (PlayerHealth.Instance != null && !PlayerHealth.Instance.IsDead && PlayerQuery.InCollider(zone))
                PlayerHealth.Instance.FallIntoPit(damage);
        }
    }
}
