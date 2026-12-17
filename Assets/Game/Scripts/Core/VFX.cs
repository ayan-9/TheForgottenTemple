using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>Small runtime particle effects (hit sparks, bursts) built from a shared additive material.</summary>
    public static class VFX
    {
        static Material glow;

        public static Material GlowMaterial
        {
            get
            {
                if (glow == null) glow = Resources.Load<Material>("Materials/ParticleGlow");
                if (glow == null)
                {
                    var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                    glow = new Material(sh);
                }
                return glow;
            }
        }

        public static ParticleSystem Burst(Vector3 pos, Color color, int count, float speed, float size, float life, float gravity = 0f)
        {
            var go = new GameObject("VFX_Burst");
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.2f; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.5f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startColor = color;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0, (short)count) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.1f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(color, 0), new GradientColorKey(color, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            col.color = g;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0.2f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = GlowMaterial;
            ps.Play();
            return ps;
        }

        public static void HitSpark(Vector3 pos, Color color) => Burst(pos, color, 14, 5f, 0.18f, 0.35f, 0.5f);
    }
}
