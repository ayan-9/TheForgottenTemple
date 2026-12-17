using System.Collections;
using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>Cracked floor tile: shakes when stepped on, then falls into the pit and resets later.</summary>
    public class CollapsingFloor : MonoBehaviour
    {
        public Transform tile;
        public float shakeTime = 0.65f;
        public float resetTime = 4f;
        public Vector3 detectSize = new Vector3(2.8f, 1f, 2.8f);

        Vector3 restPos;
        Collider[] cols;
        bool busy;

        void Awake()
        {
            if (tile == null) tile = transform;
            restPos = tile.localPosition;
            cols = tile.GetComponentsInChildren<Collider>();
        }

        void Update()
        {
            // The root sits (unscaled) at the top-centre of the tile; the detect box sits just above it.
            if (!busy && PlayerQuery.InBox(transform, new Vector3(0, 0.6f, 0), detectSize))
                StartCoroutine(Collapse());
        }

        IEnumerator Collapse()
        {
            busy = true;
            AudioManager.Instance.PlayAt("Crumble", tile.position, 0.9f);
            for (float t = 0; t < shakeTime; t += Time.deltaTime)
            {
                tile.localPosition = restPos + new Vector3(Random.Range(-1f, 1f), 0, Random.Range(-1f, 1f)) * 0.04f;
                yield return null;
            }
            VFX.Burst(tile.position, new Color(0.55f, 0.5f, 0.42f, 0.8f), 25, 2f, 0.35f, 1.2f, 1f);
            float v = 0;
            for (float t = 0; t < 1.6f; t += Time.deltaTime)
            {
                v += 22f * Time.deltaTime;
                tile.localPosition += Vector3.down * v * Time.deltaTime;
                tile.localRotation = Quaternion.Euler(t * 25f, 0, t * 15f);
                if (t > 0.15f) foreach (var c in cols) c.enabled = false;
                yield return null;
            }
            tile.gameObject.SetActive(false);
            yield return new WaitForSeconds(resetTime);
            tile.localPosition = restPos; tile.localRotation = Quaternion.identity;
            foreach (var c in cols) c.enabled = true;
            tile.gameObject.SetActive(true);
            busy = false;
        }
    }
}
