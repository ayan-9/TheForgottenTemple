using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace ForgottenTemple
{
    /// <summary>
    /// The Joker Guardian: a floating ancient trickster. NavMeshAgent movement plus a coroutine state machine with
    /// four telegraphed attacks: staff sweep (close), energy-orb volley (ranged), charge dash, and - below 50% health -
    /// a trickster teleport behind the player. Every attack has a wind-up glow so the player can react (dodge!).
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(BossHealth))]
    public class BossAI : MonoBehaviour
    {
        [Header("Rig & FX")]
        public ProceduralRig rig;
        public Transform staffTip;
        public Light staffLight;
        public Light eyeLight;
        public Material projectileMaterial;
        public Material telegraphMaterial;

        [Header("Arena")]
        public DoorUnlockSystem exitDoor;
        public GameObject healthPickupTemplate;
        public Transform[] pickupSpots;

        [Header("Tuning")]
        public float moveSpeed = 3.6f;
        public float meleeRange = 3.4f;
        public float meleeDamage = 20f;
        public float chargeDamage = 22f;
        public float projectileDamage = 11f;

        public bool Active { get; private set; }
        BossHealth health;
        NavMeshAgent agent;
        bool phase2, pendingPhaseShift;
        float projCd = 2f, chargeCd = 4f, teleportCd = 3f, t;
        Renderer[] renderers;

        // animation targets
        Vector3 aL = new Vector3(-10, 0, -25), aR = new Vector3(-35, 0, 25), fL = new Vector3(-30, 0, 0), fR = new Vector3(-50, 0, 0), sp, hd;
        Vector3 bodyPos, bodyRot;
        float poseSharp = 10f;

        static readonly Color Crimson = new Color(0.85f, 0.02f, 0.16f);

        void Awake()
        {
            health = GetComponent<BossHealth>();
            agent = GetComponent<NavMeshAgent>();
            renderers = GetComponentsInChildren<Renderer>();
            health.Damaged += OnDamaged;
            health.Died += OnDied;
            agent.speed = moveSpeed;
            agent.stoppingDistance = 2.4f;
            bodyPos = new Vector3(0, -3.2f, 0); // hidden under the floor until the intro
        }

        void Start()
        {
            if (rig && rig.body) rig.BodyOffset(bodyPos, Vector3.zero, 0);
        }

        void OnEnable() => PlayerCombat.Enemies.Add(transform);
        void OnDisable() => PlayerCombat.Enemies.Remove(transform);

        Transform Player => PlayerController.Instance ? PlayerController.Instance.transform : null;
        float DistToPlayer => Player ? Vector3.Distance(Flat(transform.position), Flat(Player.position)) : 999f;
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        // ----------------------------------------------------------------- intro
        /// <summary>Rises out of the floor laughing. Called by the arena trigger during the intro cinematic.</summary>
        public IEnumerator Intro()
        {
            bodyPos = new Vector3(0, -3f, 0);
            VFX.Burst(transform.position + Vector3.up * 0.5f, Crimson, 60, 5f, 0.5f, 1.8f, -0.3f);
            AudioManager.Instance.PlayAt("Teleport", transform.position);
            for (float e = 0; e < 1.6f; e += Time.deltaTime)
            {
                bodyPos = new Vector3(0, Mathf.Lerp(-3f, 0, Mathf.SmoothStep(0, 1, e / 1.6f)), 0);
                yield return null;
            }
            // arms wide - laugh
            aL = new Vector3(-20, 0, -110); aR = new Vector3(-20, 0, 110); hd = new Vector3(-25, 0, 0);
            AudioManager.Instance.PlayAt("BossLaugh", transform.position, 1f);
            if (eyeLight) eyeLight.intensity = 2.2f;
            for (float e = 0; e < 1.8f; e += Time.deltaTime) { sp = new Vector3(-10 + Mathf.Sin(e * 25f) * 4f, 0, 0); yield return null; }
            ResetPose();
        }

        public void Activate()
        {
            Active = true;
            health.Invulnerable = false;
            StartCoroutine(Brain());
        }

        // ----------------------------------------------------------------- brain
        IEnumerator Brain()
        {
            while (!health.IsDead)
            {
                bool playing = GameManager.Instance == null || GameManager.Instance.IsPlaying;
                if (!Active || !playing || Player == null || (PlayerHealth.Instance != null && PlayerHealth.Instance.IsDead))
                {
                    if (agent.isOnNavMesh) agent.isStopped = true;
                    yield return null; continue;
                }
                if (pendingPhaseShift) { pendingPhaseShift = false; yield return PhaseShift(); continue; }

                float d = DistToPlayer;
                if (phase2 && teleportCd <= 0 && Random.value < 0.4f) yield return Teleport();
                else if (d < meleeRange) yield return Melee(0.6f);
                else if (d > 6f && chargeCd <= 0 && Random.value < 0.45f) yield return Charge();
                else if (projCd <= 0 && d > 4f) yield return Volley();
                else yield return Chase(1.4f);
                yield return new WaitForSeconds(phase2 ? 0.2f : 0.45f);
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            t += dt;
            projCd -= dt; chargeCd -= dt; teleportCd -= dt;
            AnimateRig();
        }

        void Face(float sharp = 10f)
        {
            if (Player == null) return;
            var dir = Flat(Player.position - transform.position);
            if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * sharp);
        }

        void Stop() { if (agent.isOnNavMesh) { agent.isStopped = true; agent.velocity = Vector3.zero; } }

        IEnumerator Chase(float duration)
        {
            if (!agent.isOnNavMesh) yield break;
            agent.isStopped = false;
            agent.speed = phase2 ? moveSpeed * 1.35f : moveSpeed;
            for (float e = 0; e < duration && DistToPlayer > meleeRange * 0.85f; e += 0.15f)
            {
                agent.SetDestination(Player.position);
                yield return new WaitForSeconds(0.15f);
            }
            Stop();
        }

        IEnumerator Melee(float windup)
        {
            Stop();
            // telegraph: staff raised high, glowing crimson
            aR = new Vector3(-170, 0, 30); fR = new Vector3(-20, 0, 0); sp = new Vector3(-12, -30, 0);
            SetStaff(Crimson, 0);
            AudioManager.Instance.PlayAt("BossCharge", transform.position, 0.5f, 1.4f);
            for (float e = 0; e < windup; e += Time.deltaTime) { Face(8f); SetStaff(Crimson, 6f * e / windup); yield return null; }
            // sweep
            poseSharp = 28f;
            aR = new Vector3(-80, 0, -70); sp = new Vector3(10, 40, 0);
            AudioManager.Instance.PlayAt("BossAttack", transform.position);
            yield return new WaitForSeconds(0.12f);
            if (Player != null && PlayerHealth.Instance != null)
            {
                Vector3 to = Flat(Player.position - transform.position);
                if (to.magnitude < meleeRange + 0.6f && Vector3.Angle(transform.forward, to) < 110f)
                {
                    PlayerHealth.Instance.TakeDamage(meleeDamage, transform.position);
                    VFX.HitSpark(Player.position + Vector3.up, Crimson);
                }
            }
            VFX.Burst(staffTip.position, Crimson, 16, 3f, 0.25f, 0.4f);
            yield return new WaitForSeconds(0.25f);
            SetStaff(UIStyle.Cyan, 1.5f);
            poseSharp = 10f;
            ResetPose();
            yield return new WaitForSeconds(phase2 ? 0.35f : 0.6f);
        }

        IEnumerator Volley()
        {
            Stop();
            projCd = phase2 ? 3.2f : 4.5f;
            int waves = phase2 ? 2 : 1;
            for (int w = 0; w < waves; w++)
            {
                aR = new Vector3(-110, 0, 10); fR = new Vector3(-10, 0, 0); aL = new Vector3(-60, 0, -40);
                AudioManager.Instance.PlayAt("BossCharge", transform.position, 0.7f);
                for (float e = 0; e < 0.7f; e += Time.deltaTime) { Face(10f); SetStaff(UIStyle.Cyan, 1.5f + 8f * e / 0.7f); yield return null; }
                int count = phase2 ? 5 : 3;
                float spread = 16f;
                for (int i = 0; i < count; i++)
                {
                    float ang = (i - (count - 1) / 2f) * spread;
                    Vector3 target = Player.position + Vector3.up * 1.1f;
                    var dir = Quaternion.AngleAxis(ang, Vector3.up) * (target - staffTip.position).normalized;
                    SpawnOrb(staffTip.position, dir, (i % 2 == 0) ? Crimson : UIStyle.Cyan);
                }
                AudioManager.Instance.PlayAt("BossProjectile", staffTip.position);
                SetStaff(UIStyle.Cyan, 1.5f);
                aR = new Vector3(-60, 0, 20);
                yield return new WaitForSeconds(0.5f);
            }
            ResetPose();
            yield return new WaitForSeconds(0.6f);
        }

        void SpawnOrb(Vector3 pos, Vector3 dir, Color c)
        {
            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.name = "GuardianOrb";
            Destroy(orb.GetComponent<Collider>());
            orb.transform.position = pos;
            orb.transform.forward = dir;
            orb.transform.localScale = Vector3.one * 0.45f;
            var r = orb.GetComponent<Renderer>();
            if (projectileMaterial) r.sharedMaterial = projectileMaterial;
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", c); mpb.SetColor("_EmissionColor", c * 6f);
            r.SetPropertyBlock(mpb);
            var l = orb.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.range = 4f; l.intensity = 3f; l.shadows = LightShadows.None;
            var trail = orb.AddComponent<TrailRenderer>();
            trail.time = 0.25f; trail.startWidth = 0.35f; trail.endWidth = 0f;
            trail.sharedMaterial = VFX.GlowMaterial; trail.startColor = c; trail.endColor = new Color(c.r, c.g, c.b, 0);
            var p = orb.AddComponent<BossProjectile>();
            p.damage = projectileDamage; p.color = c; p.speed = phase2 ? 12.5f : 10.5f;
        }

        IEnumerator Charge()
        {
            Stop();
            chargeCd = phase2 ? 5f : 7f;
            // telegraph: crouch, glowing line on the floor
            aL = new Vector3(20, 0, -60); aR = new Vector3(20, 0, 60); sp = new Vector3(30, 0, 0); bodyPos = new Vector3(0, -0.4f, 0);
            AudioManager.Instance.PlayAt("BossCharge", transform.position, 1f);
            var line = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(line.GetComponent<Collider>());
            if (telegraphMaterial) line.GetComponent<Renderer>().sharedMaterial = telegraphMaterial;
            Vector3 dir = transform.forward;
            for (float e = 0; e < 0.85f; e += Time.deltaTime)
            {
                Face(6f);
                dir = transform.forward;
                line.transform.position = Flat(transform.position) + Vector3.up * (transform.position.y + 0.05f) + dir * 7f;
                line.transform.rotation = Quaternion.LookRotation(dir);
                line.transform.localScale = new Vector3(1.6f, 0.02f, 14f * Mathf.Clamp01(e / 0.4f));
                yield return null;
            }
            Destroy(line);
            // dash
            AudioManager.Instance.PlayAt("BossAttack", transform.position, 1f, 0.7f);
            aL = new Vector3(-30, 0, -20); aR = new Vector3(-90, 0, 10); sp = new Vector3(35, 0, 0); bodyPos = Vector3.zero;
            bool hit = false;
            for (float e = 0; e < 0.9f; e += Time.deltaTime)
            {
                Vector3 before = transform.position;
                if (agent.isOnNavMesh) agent.Move(dir * 17f * Time.deltaTime);
                if (!hit && Player != null && Vector3.Distance(Flat(transform.position), Flat(Player.position)) < 1.7f && PlayerHealth.Instance != null)
                {
                    hit = true;
                    PlayerHealth.Instance.TakeDamage(chargeDamage, transform.position);
                    if (PlayerController.Instance) PlayerController.Instance.AddImpulse(dir * 10f + Vector3.up * 4f);
                }
                if (e > 0.1f && (transform.position - before).magnitude < 17f * Time.deltaTime * 0.3f) break; // hit a wall
                if (e % 0.1f < Time.deltaTime) VFX.Burst(transform.position + Vector3.up * 0.3f, Crimson * 0.8f, 4, 1f, 0.4f, 0.5f);
                yield return null;
            }
            // dizzy recovery: the punish window
            ThirdPersonCamera.Shake(0.1f, 0.3f);
            aL = new Vector3(10, 0, -30); aR = new Vector3(10, 0, 30); sp = new Vector3(25, 0, 15); hd = new Vector3(20, 0, 20);
            yield return new WaitForSeconds(phase2 ? 0.8f : 1.2f);
            ResetPose();
        }

        IEnumerator Teleport()
        {
            Stop();
            teleportCd = 6f;
            health.Invulnerable = true;
            AudioManager.Instance.PlayAt("Teleport", transform.position);
            VFX.Burst(transform.position + Vector3.up * 1.4f, new Color(0.5f, 0.1f, 0.6f), 50, 5f, 0.4f, 0.9f);
            SetVisible(false);
            yield return new WaitForSeconds(0.55f);
            if (Player != null)
            {
                Vector3 behind = Player.position - Player.forward * 3.2f;
                if (NavMesh.SamplePosition(behind, out var hit, 3f, NavMesh.AllAreas)) agent.Warp(hit.position);
            }
            Face(100f);
            SetVisible(true);
            AudioManager.Instance.PlayAt("BossLaugh", transform.position, 0.6f, 1.3f);
            VFX.Burst(transform.position + Vector3.up * 1.4f, new Color(0.5f, 0.1f, 0.6f), 50, 5f, 0.4f, 0.9f);
            health.Invulnerable = false;
            yield return Melee(0.45f);
        }

        IEnumerator PhaseShift()
        {
            Stop();
            health.Invulnerable = true;
            aL = new Vector3(-20, 0, -110); aR = new Vector3(-20, 0, 110); hd = new Vector3(-30, 0, 0);
            AudioManager.Instance.PlayAt("BossLaugh", transform.position, 1f, 0.85f);
            ThirdPersonCamera.Shake(0.15f, 1.5f);
            if (GameManager.Instance) GameManager.Instance.Notify("The Guardian grows furious!", UIStyle.Crimson);
            if (eyeLight) { eyeLight.intensity = 2.8f; eyeLight.color = Crimson; }
            VFX.Burst(transform.position + Vector3.up * 1.5f, Crimson, 80, 7f, 0.4f, 1.2f);
            // healing relics appear so the fight stays fair
            if (healthPickupTemplate != null && pickupSpots != null)
                foreach (var s in pickupSpots)
                {
                    var hp = Instantiate(healthPickupTemplate, s.position, Quaternion.identity);
                    hp.SetActive(true);
                }
            yield return new WaitForSeconds(1.6f);
            ResetPose();
            health.Invulnerable = false;
            teleportCd = 1f;
        }

        void OnDamaged(float amount)
        {
            if (!phase2 && health.Normalized <= 0.5f) { phase2 = true; pendingPhaseShift = true; }
        }

        void SetVisible(bool v)
        {
            foreach (var r in renderers) if (r) r.enabled = v;
            if (eyeLight) eyeLight.enabled = v;
            if (staffLight) staffLight.enabled = v;
        }

        void SetStaff(Color c, float intensity)
        {
            if (staffLight) { staffLight.color = c; staffLight.intensity = intensity; }
        }

        void ResetPose()
        {
            aL = new Vector3(-10, 0, -25); aR = new Vector3(-35, 0, 25); fL = new Vector3(-30, 0, 0); fR = new Vector3(-50, 0, 0);
            sp = Vector3.zero; hd = Vector3.zero; bodyPos = Vector3.zero; bodyRot = Vector3.zero;
        }

        void AnimateRig()
        {
            if (rig == null) return;
            float hover = Mathf.Sin(t * 2.2f) * 0.12f;
            float sway = Mathf.Sin(t * 1.3f) * 4f;
            rig.Pose(rig.armL, aL + new Vector3(sway, 0, 0), poseSharp);
            rig.Pose(rig.armR, aR + new Vector3(-sway, 0, 0), poseSharp);
            rig.Pose(rig.forearmL, fL, poseSharp);
            rig.Pose(rig.forearmR, fR, poseSharp);
            rig.Pose(rig.spine, sp + new Vector3(0, 0, sway * 0.5f), poseSharp);
            // creepy head tilt
            rig.Pose(rig.head, hd + new Vector3(0, Mathf.Sin(t * 0.7f) * 15f, Mathf.Sin(t * 0.9f) * 12f), 6f);
            rig.BodyOffset(bodyPos + new Vector3(0, hover, 0), bodyRot, 8f);
        }

        // ----------------------------------------------------------------- death
        void OnDied()
        {
            StopAllCoroutines();
            StartCoroutine(DeathRoutine());
        }

        IEnumerator DeathRoutine()
        {
            Active = false;
            Stop();
            agent.enabled = false;
            PlayerCombat.Enemies.Remove(transform);
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            SetVisible(true);
            AudioManager.Instance.Play("BossDefeat");
            AudioManager.Instance.FadeOutMusic(2f);
            ThirdPersonCamera.Shake(0.2f, 2.5f);
            if (HUDManager.Instance) HUDManager.Instance.HideBoss();
            aL = new Vector3(-20, 0, -120); aR = new Vector3(-20, 0, 120); hd = new Vector3(-40, 0, 0);
            for (float e = 0; e < 2.4f; e += Time.deltaTime)
            {
                bodyRot = new Vector3(0, e * e * 220f, 0);
                bodyPos = new Vector3(0, e * 0.4f, 0);
                if (Random.value < 0.25f) VFX.Burst(transform.position + Vector3.up * 1.5f + Random.insideUnitSphere, Random.value < 0.5f ? Crimson : UIStyle.Gold, 10, 3f, 0.3f, 0.8f);
                yield return null;
            }
            VFX.Burst(transform.position + Vector3.up * 1.5f, UIStyle.Gold, 120, 9f, 0.45f, 2f, -0.1f);
            VFX.Burst(transform.position + Vector3.up * 1.5f, UIStyle.Cyan, 80, 6f, 0.35f, 2f);
            SetVisible(false);

            GameSession.BossDefeated = true;
            GameSession.AddScore(ScoreTable.BossDefeated, "Joker Guardian Defeated");
            var gm = GameManager.Instance;
            if (gm)
            {
                gm.Notify("BOSS DEFEATED!  The Joker Guardian falls.", UIStyle.Gold);
                gm.SetObjective("Enter the Heart Chamber and claim the Heart of Eternity");
            }
            yield return new WaitForSeconds(1.2f);
            if (exitDoor) exitDoor.Open();
            AudioManager.Instance.PlayMusic("Final", 3f);
        }
    }
}
