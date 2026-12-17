using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ForgottenTemple
{
    /// <summary>
    /// The Heart of Eternity. Can only be claimed after the Joker Guardian is defeated. Interacting plays the
    /// activation sequence (artifact rises, cinematic orbit, light surge, particles, audio, white flash) and
    /// then opens the Victory panel.
    /// </summary>
    public class ArtifactCollectible : MonoBehaviour, IInteractable
    {
        public Transform crystal;
        public Transform[] rings;
        public Light mainLight;
        public ParticleSystem ambientParticles;
        public Light[] chamberLights;

        bool claimed;
        float t;

        public string Prompt => GameSession.BossDefeated ? "Claim the Heart of Eternity" : "A guardian's power still protects the Heart...";
        public bool CanInteract => !claimed && GameSession.BossDefeated;

        void Update()
        {
            if (claimed) return;
            t += Time.deltaTime;
            if (crystal)
            {
                crystal.localPosition = new Vector3(0, 2.3f + Mathf.Sin(t * 1.4f) * 0.12f, 0);
                crystal.localRotation = Quaternion.Euler(0, t * 35f, 0);
            }
            if (mainLight) mainLight.intensity = 6f + Mathf.Sin(t * 2.2f) * 1.2f;
        }

        public void Interact()
        {
            if (!CanInteract) return;
            claimed = true;
            StartCoroutine(Activate());
        }

        IEnumerator Activate()
        {
            var gm = GameManager.Instance;
            var cam = ThirdPersonCamera.Instance;
            gm.BeginCutscene();
            PlayerController.Instance.FaceTowards(transform.position);
            AudioManager.Instance.FadeOutMusic(1f);
            AudioManager.Instance.Play("ArtifactActivate");

            Vector3 focus = crystal.position;
            StartCoroutine(cam.Orbit(transform.position + Vector3.up * 2.4f, 6.5f, 1.2f,
                Quaternion.LookRotation(PlayerController.Instance.transform.position - transform.position).eulerAngles.y, 160f, 5f));

            // rise, spin up, surge of light
            float startY = crystal.localPosition.y;
            for (float e = 0; e < 4.2f; e += Time.deltaTime)
            {
                float k = e / 4.2f;
                crystal.localPosition = new Vector3(0, Mathf.Lerp(startY, startY + 1.2f, Mathf.SmoothStep(0, 1, k)), 0);
                crystal.Rotate(0, (90f + 900f * k * k) * Time.deltaTime, 0, Space.Self);
                if (rings != null)
                    for (int i = 0; i < rings.Length; i++)
                    {
                        rings[i].Rotate((i == 0 ? Vector3.right : Vector3.forward) * (60f + 600f * k) * Time.deltaTime, Space.Self);
                        rings[i].localScale = Vector3.one * Mathf.Lerp(1f, 1.6f, k);
                    }
                if (mainLight) mainLight.intensity = Mathf.Lerp(6f, 40f, k * k);
                if (chamberLights != null) foreach (var l in chamberLights) if (l) l.color = Color.Lerp(l.color, UIStyle.Cyan, Time.deltaTime);
                if (Random.value < 0.3f) VFX.Burst(crystal.position, Random.value < 0.5f ? UIStyle.Cyan : UIStyle.Gold, 8, 4f + 6f * k, 0.25f, 1.2f);
                ThirdPersonCamera.Shake(0.03f + 0.12f * k, 0.1f);
                yield return null;
            }

            VFX.Burst(crystal.position, UIStyle.Cyan, 200, 14f, 0.5f, 2.5f);
            VFX.Burst(crystal.position, UIStyle.Gold, 150, 10f, 0.4f, 2.5f);
            yield return Flash();
            GameSession.AddScore(ScoreTable.ArtifactClaimed, "Heart of Eternity Claimed");
            gm.Notify("The Heart of Eternity is yours!", UIStyle.Cyan);
            AudioManager.Instance.PlayMusic("Final", 2f);
            yield return new WaitForSeconds(1.5f);
            gm.TriggerVictory();
        }

        IEnumerator Flash()
        {
            var go = new GameObject("ArtifactFlash");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 500;
            var img = new GameObject("White", typeof(RectTransform)).AddComponent<Image>();
            img.transform.SetParent(go.transform, false);
            var rt = img.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            img.raycastTarget = false;
            for (float e = 0; e < 0.25f; e += Time.deltaTime) { img.color = new Color(0.85f, 1f, 1f, e / 0.25f); yield return null; }
            yield return new WaitForSeconds(0.2f);
            for (float e = 0; e < 1.4f; e += Time.deltaTime) { img.color = new Color(0.85f, 1f, 1f, 1f - e / 1.4f); yield return null; }
            Destroy(go);
        }
    }
}
