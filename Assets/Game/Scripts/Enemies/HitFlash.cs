using System.Collections;
using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>Briefly tints every renderer of a character when it takes a hit.</summary>
    public class HitFlash : MonoBehaviour
    {
        public Color flashColor = new Color(1f, 0.85f, 0.6f);
        Renderer[] renderers;
        MaterialPropertyBlock mpb;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        Coroutine running;

        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>();
            mpb = new MaterialPropertyBlock();
        }

        public void Flash()
        {
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            mpb.SetColor(BaseColor, flashColor);
            foreach (var r in renderers) if (r && !(r is ParticleSystemRenderer) && !(r is TrailRenderer)) r.SetPropertyBlock(mpb);
            yield return new WaitForSeconds(0.08f);
            foreach (var r in renderers) if (r && !(r is ParticleSystemRenderer) && !(r is TrailRenderer)) r.SetPropertyBlock(null);
            running = null;
        }
    }
}
