using System.Collections;
using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>Animated show/hide for CanvasGroup panels (uses unscaled time so it works while paused).</summary>
    public static class PanelAnim
    {
        public static IEnumerator Show(CanvasGroup g, float time = 0.35f)
        {
            g.gameObject.SetActive(true);
            g.interactable = true; g.blocksRaycasts = true;
            var t = g.transform;
            for (float e = 0; e < time; e += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, e / time);
                g.alpha = k; t.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, k);
                yield return null;
            }
            g.alpha = 1; t.localScale = Vector3.one;
        }

        public static void Hide(CanvasGroup g)
        {
            if (g == null) return;
            g.alpha = 0; g.interactable = false; g.blocksRaycasts = false;
            g.gameObject.SetActive(false);
        }
    }
}
