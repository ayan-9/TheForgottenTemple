using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>Slow cinematic drift for the main menu background camera.</summary>
    public class MenuCameraOrbit : MonoBehaviour
    {
        public Vector3 focus = new Vector3(0, 4, 0);
        public float radius = 26f;
        public float height = 5f;
        public float startAngle = 200f;
        public float swing = 22f;
        public float speed = 0.05f;

        void Update()
        {
            float a = (startAngle + Mathf.Sin(Time.time * speed) * swing) * Mathf.Deg2Rad;
            transform.position = focus + new Vector3(Mathf.Sin(a) * radius, height + Mathf.Sin(Time.time * speed * 1.7f) * 0.8f, Mathf.Cos(a) * radius);
            transform.rotation = Quaternion.LookRotation(focus - transform.position);
        }
    }
}
