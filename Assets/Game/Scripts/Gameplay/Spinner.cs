using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>Constant rotation + optional bobbing (artifact rings, decorations).</summary>
    public class Spinner : MonoBehaviour
    {
        public Vector3 degreesPerSecond = new Vector3(0, 30, 0);
        public float bobHeight;
        public float bobSpeed = 1.5f;
        Vector3 start;

        void Awake() => start = transform.localPosition;

        void Update()
        {
            transform.Rotate(degreesPerSecond * Time.deltaTime, Space.Self);
            if (bobHeight > 0) transform.localPosition = start + Vector3.up * Mathf.Sin(Time.time * bobSpeed) * bobHeight;
        }
    }
}
