using System.Collections;
using UnityEngine;

namespace ForgottenTemple
{
    public enum DoorCondition { Manual, Keys, PuzzleSolved, BossDefeated }

    /// <summary>
    /// Stone door / gate that slides open (or slams shut). Can open automatically when its condition is met
    /// (keys collected, puzzle solved, boss defeated) or when triggered by a lever, key or puzzle.
    /// Shows a "locked" prompt when the player walks up to it.
    /// </summary>
    public class DoorUnlockSystem : MonoBehaviour, ITriggerable, IInteractable
    {
        public DoorCondition condition = DoorCondition.Manual;
        public int requiredKeys = 3;
        public Transform movingPart;
        public Vector3 openOffset = new Vector3(0, -6.2f, 0);
        public float openDuration = 2.4f;
        public bool startOpen;
        public string lockedPrompt = "The door is sealed";
        public string openedMessage;

        public bool IsOpen { get; private set; }
        Vector3 closedPos;
        Coroutine moving;

        void Awake()
        {
            if (movingPart == null) movingPart = transform;
            closedPos = movingPart.localPosition;
            if (startOpen) { IsOpen = true; movingPart.localPosition = closedPos + openOffset; }
        }

        void Update()
        {
            if (IsOpen || condition == DoorCondition.Manual) return;
            if (ConditionMet()) Open();
        }

        bool ConditionMet()
        {
            switch (condition)
            {
                case DoorCondition.Keys: return GameSession.KeyCount >= requiredKeys;
                case DoorCondition.PuzzleSolved: return GameSession.PuzzleSolved;
                case DoorCondition.BossDefeated: return GameSession.BossDefeated;
            }
            return false;
        }

        public void Trigger() => Open();

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            if (moving != null) StopCoroutine(moving);
            moving = StartCoroutine(Move(closedPos + openOffset, openDuration, "DoorOpen"));
            if (!string.IsNullOrEmpty(openedMessage) && GameManager.Instance != null) GameManager.Instance.Notify(openedMessage, UIStyle.Cyan);
        }

        public void Close(bool slam = true)
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (moving != null) StopCoroutine(moving);
            moving = StartCoroutine(Move(closedPos, slam ? 0.45f : openDuration, slam ? "GateSlam" : "DoorOpen"));
        }

        IEnumerator Move(Vector3 target, float duration, string sound)
        {
            AudioManager.Instance.PlayAt(sound, movingPart.position, 1f);
            ThirdPersonCamera.Shake(sound == "GateSlam" ? 0.25f : 0.05f, sound == "GateSlam" ? 0.5f : duration);
            Vector3 from = movingPart.localPosition;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float k = sound == "GateSlam" ? (t / duration) * (t / duration) : Mathf.SmoothStep(0, 1, t / duration);
                movingPart.localPosition = Vector3.Lerp(from, target, k);
                yield return null;
            }
            movingPart.localPosition = target;
            if (sound == "GateSlam") VFX.Burst(movingPart.position - Vector3.up * 2.5f, new Color(0.6f, 0.55f, 0.45f, 0.6f), 30, 3f, 0.6f, 1.5f, 0.1f);
        }

        // Locked prompt.
        public string Prompt
        {
            get
            {
                if (IsOpen) return null;
                if (condition == DoorCondition.Keys) return $"Sealed  -  requires {requiredKeys} Ancient Keys  ({GameSession.KeyCount}/{requiredKeys})";
                return lockedPrompt;
            }
        }
        public bool CanInteract => false;
        public void Interact() { }
    }
}
