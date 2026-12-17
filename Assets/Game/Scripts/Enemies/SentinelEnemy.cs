using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace ForgottenTemple
{
    /// <summary>
    /// Stone sentinel that patrols the Labyrinth on the NavMesh, chases the player on sight and attacks
    /// with a telegraphed slam. Can be destroyed with the khopesh.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class SentinelEnemy : MonoBehaviour, IDamageable
    {
        public float maxHealth = 60f;
        public float sightRange = 11f;
        public float attackRange = 2.1f;
        public float damage = 12f;
        public float patrolRadius = 10f;
        public ProceduralRig rig;
        public Light eyeLight;

        public bool IsDead { get; private set; }
        float hp, phase, stagger, attackAnim = -1;
        NavMeshAgent agent;
        HitFlash flash;
        Vector3 home;
        enum State { Patrol, Chase, Attack }
        State state;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            flash = GetComponent<HitFlash>();
            hp = maxHealth;
            home = transform.position;
        }

        void OnEnable() => PlayerCombat.Enemies.Add(transform);
        void OnDisable() => PlayerCombat.Enemies.Remove(transform);

        void Start() => StartCoroutine(Brain());

        IEnumerator Brain()
        {
            yield return null;
            while (!IsDead)
            {
                var player = PlayerController.Instance;
                bool playing = GameManager.Instance == null || GameManager.Instance.IsPlaying;
                if (player == null || !agent.isOnNavMesh || !playing || (PlayerHealth.Instance != null && PlayerHealth.Instance.IsDead))
                {
                    if (agent.isOnNavMesh) agent.isStopped = true;
                    yield return null; continue;
                }
                if (stagger > 0) { agent.isStopped = true; yield return null; continue; }

                float d = Vector3.Distance(transform.position, player.transform.position);
                bool sees = d < sightRange && CanSee(player.transform);
                if (state == State.Patrol && sees) { state = State.Chase; AudioManager.Instance.PlayAt("BossHit", transform.position, 0.6f, 0.6f); }
                if (state == State.Chase && d > sightRange * 1.6f) state = State.Patrol;

                if (state == State.Patrol)
                {
                    agent.isStopped = false; agent.speed = 1.6f;
                    if (!agent.pathPending && agent.remainingDistance < 0.6f)
                    {
                        var rnd = home + Random.insideUnitSphere * patrolRadius; rnd.y = home.y;
                        if (NavMesh.SamplePosition(rnd, out var hit, 3f, NavMesh.AllAreas)) agent.SetDestination(hit.position);
                        // pause between patrol points, but react the moment the explorer comes into view
                        float pause = Random.Range(0.5f, 2f);
                        for (float w = 0; w < pause && !IsDead; w += Time.deltaTime)
                        {
                            if (PlayerController.Instance != null && Vector3.Distance(transform.position, PlayerController.Instance.transform.position) < sightRange
                                && CanSee(PlayerController.Instance.transform)) break;
                            yield return null;
                        }
                    }
                }
                else if (d > attackRange)
                {
                    agent.isStopped = false; agent.speed = 3.4f;
                    agent.SetDestination(player.transform.position);
                }
                else
                {
                    yield return Attack(player.transform);
                }
                yield return null;
            }
        }

        bool CanSee(Transform t)
        {
            Vector3 eye = transform.position + Vector3.up * 1.6f;
            // The eye starts inside our own capsule, which raycasts ignore, so only walls can block the view.
            return !Physics.Linecast(eye, t.position + Vector3.up * 1.2f, ~(1 << PlayerQuery.PlayerLayer), QueryTriggerInteraction.Ignore);
        }

        IEnumerator Attack(Transform target)
        {
            agent.isStopped = true;
            attackAnim = 0;
            if (eyeLight) eyeLight.intensity = 4f;
            // wind-up (telegraph)
            for (float t = 0; t < 0.6f && !IsDead; t += Time.deltaTime)
            {
                var dir = Vector3.ProjectOnPlane(target.position - transform.position, Vector3.up);
                if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 8f);
                attackAnim = t / 0.6f * 0.5f;
                yield return null;
            }
            if (IsDead) yield break;
            AudioManager.Instance.PlayAt("BossAttack", transform.position, 0.6f, 1.3f);
            for (float t = 0; t < 0.2f; t += Time.deltaTime) { attackAnim = 0.5f + t / 0.2f * 0.5f; yield return null; }
            Vector3 to = target.position - transform.position;
            if (to.magnitude < attackRange + 0.6f && Vector3.Angle(transform.forward, to) < 70 && stagger <= 0 && PlayerHealth.Instance != null)
                PlayerHealth.Instance.TakeDamage(damage, transform.position);
            if (eyeLight) eyeLight.intensity = 1.5f;
            yield return new WaitForSeconds(0.9f);
            attackAnim = -1;
        }

        void Update()
        {
            if (stagger > 0) stagger -= Time.deltaTime;
            Animate();
        }

        void Animate()
        {
            if (rig == null || IsDead) return;
            float speed = agent.velocity.magnitude;
            phase += Time.deltaTime * (4f + speed * 2f);
            rig.Locomotion(phase, Mathf.Clamp01(speed / 2.5f), 25, 28, 8);
            rig.BodyOffset(new Vector3(0, Mathf.Abs(Mathf.Sin(phase)) * 0.04f * Mathf.Clamp01(speed), 0), Vector3.zero);
            if (attackAnim >= 0)
            {
                float up = attackAnim < 0.5f ? attackAnim * 2f : 1f - (attackAnim - 0.5f) * 2f;
                rig.Pose(rig.armL, new Vector3(-170 * up - 20, 0, -10), 30);
                rig.Pose(rig.armR, new Vector3(-170 * up - 20, 0, 10), 30);
                rig.Pose(rig.spine, new Vector3(attackAnim < 0.5f ? -15 * up : 25, 0, 0), 30);
            }
            if (stagger > 0) rig.Pose(rig.spine, new Vector3(-20, 0, 0), 40);
        }

        public void TakeDamage(float amount, Vector3 source)
        {
            if (IsDead) return;
            hp -= amount;
            if (flash) flash.Flash();
            stagger = 0.35f;
            state = State.Chase;
            var away = Vector3.ProjectOnPlane(transform.position - source, Vector3.up).normalized;
            if (agent.isOnNavMesh) agent.Move(away * 0.35f);
            AudioManager.Instance.PlayAt("BossHit", transform.position, 0.8f, 1.2f);
            if (hp <= 0) StartCoroutine(Die());
        }

        IEnumerator Die()
        {
            IsDead = true;
            PlayerCombat.Enemies.Remove(transform);
            agent.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            AudioManager.Instance.PlayAt("EnemyDeath", transform.position);
            GameSession.AddScore(ScoreTable.EnemyDefeated, "Sentinel Destroyed");
            if (eyeLight) eyeLight.enabled = false;
            VFX.Burst(transform.position + Vector3.up, new Color(0.6f, 0.55f, 0.45f), 40, 3.5f, 0.45f, 1.4f, 1f);
            var start = transform.localScale;
            for (float t = 0; t < 0.8f; t += Time.deltaTime)
            {
                transform.localScale = Vector3.Lerp(start, new Vector3(start.x * 1.2f, 0.05f, start.z * 1.2f), t / 0.8f);
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
