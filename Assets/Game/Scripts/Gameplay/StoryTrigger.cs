using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>
    /// One-shot trigger volume used for level scripting: notification, objective update, closing/opening doors,
    /// music change, camera shake, checkpoint, and an optional score award (e.g. surviving a trap section).
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class StoryTrigger : MonoBehaviour
    {
        [TextArea] public string notification;
        public Color notificationColor = new Color(0.91f, 0.72f, 0.29f);
        [TextArea] public string objective;
        public DoorUnlockSystem[] closeDoors;
        public MonoBehaviour[] triggerTargets;
        public string music;
        public float shake;
        public bool setCheckpoint;
        public int awardPoints;
        public string awardReason = "Trap Section Survived";

        BoxCollider zone;
        bool fired;

        void Awake() { zone = GetComponent<BoxCollider>(); zone.isTrigger = true; }

        void Update()
        {
            if (fired || !PlayerQuery.InCollider(zone)) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsPlaying) return;
            fired = true;
            var gm = GameManager.Instance;
            foreach (var d in closeDoors) if (d) d.Close(true);
            foreach (var m in triggerTargets) (m as ITriggerable)?.Trigger();
            if (!string.IsNullOrEmpty(music)) AudioManager.Instance.PlayMusic(music);
            if (shake > 0) ThirdPersonCamera.Shake(shake, 0.6f);
            if (setCheckpoint && PlayerHealth.Instance != null)
                PlayerHealth.Instance.SetRespawnPoint(transform.position + Vector3.up * 0.2f, transform.rotation);
            if (awardPoints > 0) GameSession.AddScore(awardPoints, awardReason);
            if (gm != null)
            {
                if (!string.IsNullOrEmpty(notification)) gm.Notify(notification, notificationColor);
                if (!string.IsNullOrEmpty(objective)) gm.SetObjective(objective);
            }
        }
    }
}
