using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>Anything that can be hurt (player, guardian, sentinels).</summary>
    public interface IDamageable
    {
        void TakeDamage(float amount, Vector3 sourcePosition);
        bool IsDead { get; }
    }

    /// <summary>Anything the player can use with the Interact key (E).</summary>
    public interface IInteractable
    {
        string Prompt { get; }
        bool CanInteract { get; }
        void Interact();
    }

    /// <summary>Something a pressure plate, lever or puzzle can activate.</summary>
    public interface ITriggerable
    {
        void Trigger();
    }

    /// <summary>Static helpers for reliable player detection without relying on trigger callbacks.</summary>
    public static class PlayerQuery
    {
        public const int PlayerLayer = 2; // "Ignore Raycast": keeps the camera collision probe from hitting the player.

        public static bool InBox(Vector3 center, Vector3 halfExtents, Quaternion rotation)
        {
            if (PlayerController.Instance == null) return false;
            return Physics.CheckBox(center, halfExtents, rotation, 1 << PlayerLayer, QueryTriggerInteraction.Ignore);
        }

        public static bool InBox(Transform t, Vector3 localCenter, Vector3 size)
        {
            var world = t.TransformPoint(localCenter);
            var half = Vector3.Scale(size * 0.5f, t.lossyScale);
            half = new Vector3(Mathf.Abs(half.x), Mathf.Abs(half.y), Mathf.Abs(half.z));
            return InBox(world, half, t.rotation);
        }

        /// <summary>True when the player overlaps the given (usually trigger) box collider.</summary>
        public static bool InCollider(BoxCollider box)
        {
            return box != null && box.enabled && InBox(box.transform, box.center, box.size);
        }

        public static bool InSphere(Vector3 center, float radius)
        {
            if (PlayerController.Instance == null) return false;
            return Physics.CheckSphere(center, radius, 1 << PlayerLayer, QueryTriggerInteraction.Ignore);
        }
    }
}
