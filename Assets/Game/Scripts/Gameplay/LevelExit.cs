using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>Trigger volume that takes the player to the next area once its condition is met.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public class LevelExit : MonoBehaviour
    {
        public string nextScene;
        public string loadingTitle;
        public DoorCondition condition = DoorCondition.Manual;
        public int requiredKeys = 1;
        public string lockedMessage = "The way is sealed.";

        BoxCollider zone;
        bool used;
        float messageCooldown;

        void Awake() { zone = GetComponent<BoxCollider>(); zone.isTrigger = true; }

        void Update()
        {
            if (used) return;
            messageCooldown -= Time.deltaTime;
            if (!PlayerQuery.InCollider(zone) || GameManager.Instance == null || !GameManager.Instance.IsPlaying) return;
            if (Met())
            {
                used = true;
                GameManager.Instance.CompleteArea(nextScene, loadingTitle);
            }
            else if (messageCooldown <= 0)
            {
                messageCooldown = 4f;
                GameManager.Instance.Notify(lockedMessage, UIStyle.Amber);
            }
        }

        bool Met()
        {
            switch (condition)
            {
                case DoorCondition.Keys: return GameSession.KeyCount >= requiredKeys;
                case DoorCondition.PuzzleSolved: return GameSession.PuzzleSolved;
                case DoorCondition.BossDefeated: return GameSession.BossDefeated;
            }
            return true;
        }
    }
}
