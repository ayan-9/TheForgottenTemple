using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>
    /// Pressure plate / hidden tripwire. When the player steps on it, it sinks and activates its targets
    /// (dart launchers, spike traps, doors...). Hidden plates have no visible plate.
    /// </summary>
    public class PressurePlate : MonoBehaviour
    {
        public Transform plate;
        public MonoBehaviour[] targets; // ITriggerable
        public Vector3 zoneSize = new Vector3(1.9f, 1.2f, 1.9f);
        public float rearmTime = 2f;
        public bool hidden;

        bool pressed;
        float rearm;
        Vector3 plateRest;

        void Awake() { if (plate) plateRest = plate.localPosition; }

        void Update()
        {
            rearm -= Time.deltaTime;
            bool on = PlayerQuery.InBox(transform, new Vector3(0, 0.6f, 0), zoneSize);
            if (plate) plate.localPosition = Vector3.Lerp(plate.localPosition, plateRest + (on ? Vector3.down * 0.08f : Vector3.zero), Time.deltaTime * 12f);
            if (on && !pressed && rearm <= 0)
            {
                rearm = rearmTime;
                AudioManager.Instance.PlayAt(hidden ? "TrapActivate" : "PuzzleClick", transform.position, 0.9f);
                foreach (var t in targets) (t as ITriggerable)?.Trigger();
            }
            pressed = on;
        }
    }
}
