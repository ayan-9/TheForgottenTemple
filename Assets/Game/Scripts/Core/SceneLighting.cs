using UnityEngine;
using UnityEngine.Rendering;

namespace ForgottenTemple
{
    /// <summary>
    /// Applies the scene's ambient light at runtime. The project uses fully real-time lighting (nothing is baked),
    /// so the ambient probe is built here from three colours (sky / horizon / ground) instead of a lighting bake.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class SceneLighting : MonoBehaviour
    {
        public Color sky = new Color(0.4f, 0.4f, 0.42f);
        public Color equator = new Color(0.3f, 0.27f, 0.24f);
        public Color ground = new Color(0.12f, 0.1f, 0.08f);
        [Range(0, 3)] public float intensity = 1f;

        void Awake() => Apply();

        public void Apply()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = sky * intensity;
            RenderSettings.ambientEquatorColor = equator * intensity;
            RenderSettings.ambientGroundColor = ground * intensity;

            // Build an L2 probe: horizon colour everywhere, extra sky light from above, ground bounce from below.
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(equator * intensity);
            var up = new Color(Mathf.Max(0, sky.r - equator.r), Mathf.Max(0, sky.g - equator.g), Mathf.Max(0, sky.b - equator.b)) * intensity;
            sh.AddDirectionalLight(Vector3.down, up, 1.2f);      // light travelling downward = coming from the sky
            sh.AddDirectionalLight(Vector3.up, ground * intensity, 0.6f);
            RenderSettings.ambientProbe = sh;
        }
    }
}
