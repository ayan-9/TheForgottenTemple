using System.Collections;
using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>Wall-mounted launcher that fires a volley of darts along its forward axis when triggered.</summary>
    public class DartLauncher : MonoBehaviour, ITriggerable
    {
        public Transform[] muzzles;
        public Material dartMaterial;
        public int volley = 3;
        public float interval = 0.12f;
        public float speed = 17f;
        public float damage = 14f;

        public void Trigger() => StartCoroutine(Fire());

        IEnumerator Fire()
        {
            for (int v = 0; v < volley; v++)
            {
                foreach (var m in muzzles)
                {
                    if (m == null) continue;
                    var d = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    d.name = "Dart";
                    Destroy(d.GetComponent<Collider>());
                    d.transform.SetPositionAndRotation(m.position, m.rotation * Quaternion.Euler(90, 0, 0));
                    d.transform.localScale = new Vector3(0.05f, 0.3f, 0.05f);
                    if (dartMaterial) d.GetComponent<Renderer>().sharedMaterial = dartMaterial;
                    var dart = d.AddComponent<Dart>();
                    dart.velocity = m.forward * speed; dart.damage = damage;
                }
                AudioManager.Instance.PlayAt("TrapActivate", transform.position, 0.6f, 1.3f);
                yield return new WaitForSeconds(interval);
            }
        }
    }

    /// <summary>Dart projectile (spawned at runtime, not saved in scenes).</summary>
    public class Dart : MonoBehaviour
    {
        public Vector3 velocity;
        public float damage;
        float life;

        void Update()
        {
            life += Time.deltaTime;
            Vector3 step = velocity * Time.deltaTime;
            if (life > 0.08f && Physics.Raycast(transform.position, velocity.normalized, out _, step.magnitude, ~(1 << PlayerQuery.PlayerLayer), QueryTriggerInteraction.Ignore))
            { Destroy(gameObject); return; }
            transform.position += step;
            if (PlayerHealth.Instance != null && PlayerQuery.InSphere(transform.position, 0.35f))
            {
                PlayerHealth.Instance.TakeDamage(damage, transform.position - velocity.normalized);
                Destroy(gameObject); return;
            }
            if (life > 4f) Destroy(gameObject);
        }
    }
}
