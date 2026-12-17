using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ForgottenTemple
{
    /// <summary>
    /// In-game HUD: profile (name + score), health bar, keys 0/3, objective, interaction prompt,
    /// queued notifications, point pop-ups, area titles, boss health bar, damage vignette and the intro briefing.
    /// All references are wired by the scene builder.
    /// </summary>
    public class HUDManager : MonoBehaviour
    {
        public static HUDManager Instance { get; private set; }

        public CanvasGroup root;
        [Header("Profile")] public Text nameText; public Text scoreText;
        [Header("Health")] public Image healthFill; public Image healthTrail; public Text healthText;
        [Header("Keys")] public Text keysText; public Image[] keyIcons;
        [Header("Objective")] public Text objectiveText; public CanvasGroup objectiveGroup;
        [Header("Prompt")] public CanvasGroup promptGroup; public Text promptText;
        [Header("Notification")] public CanvasGroup notifyGroup; public Text notifyText;
        [Header("Points")] public Text pointsText;
        [Header("Area title")] public CanvasGroup areaGroup; public Text areaSmallText; public Text areaBigText;
        [Header("Boss")] public CanvasGroup bossGroup; public Text bossNameText; public Image bossFill; public Image bossTrail;
        [Header("Effects")] public Image damageVignette;
        [Header("Briefing")] public CanvasGroup briefingGroup; public Text briefingText; public Text briefingHint;

        readonly Queue<(string, Color)> notifications = new Queue<(string, Color)>();
        bool notifying;
        float pointsTimer, vignette, bossTarget = 1, healthTarget = 1;
        Coroutine areaRoutine;

        static readonly Color KeyOff = new Color(1, 1, 1, 0.18f);

        void Awake()
        {
            Instance = this;
            if (promptGroup) promptGroup.alpha = 0;
            if (notifyGroup) notifyGroup.alpha = 0;
            if (bossGroup) bossGroup.alpha = 0;
            if (areaGroup) areaGroup.alpha = 0;
            if (briefingGroup) { briefingGroup.alpha = 0; briefingGroup.gameObject.SetActive(false); }
            if (pointsText) pointsText.text = "";
            if (damageVignette) damageVignette.color = new Color(UIStyle.Crimson.r, UIStyle.Crimson.g, UIStyle.Crimson.b, 0);
        }

        void OnEnable()
        {
            GameSession.ScoreChanged += RefreshScore;
            GameSession.KeyCollected += OnKey;
            GameSession.PointsAwarded += OnPoints;
        }

        void OnDisable()
        {
            GameSession.ScoreChanged -= RefreshScore;
            GameSession.KeyCollected -= OnKey;
            GameSession.PointsAwarded -= OnPoints;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            if (nameText) nameText.text = GameSession.PlayerName;
            RefreshScore();
            RefreshKeys();
            if (PlayerHealth.Instance != null)
            {
                PlayerHealth.Instance.HealthChanged += SetHealth;
                SetHealth(PlayerHealth.Instance.Current, PlayerHealth.Instance.maxHealth);
                if (healthTrail) healthTrail.fillAmount = healthTarget;
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (healthFill) healthFill.fillAmount = Mathf.MoveTowards(healthFill.fillAmount, healthTarget, dt * 2f);
            if (healthTrail) healthTrail.fillAmount = Mathf.MoveTowards(healthTrail.fillAmount, healthTarget, dt * 0.5f);
            if (bossFill) bossFill.fillAmount = Mathf.MoveTowards(bossFill.fillAmount, bossTarget, dt * 2f);
            if (bossTrail) bossTrail.fillAmount = Mathf.MoveTowards(bossTrail.fillAmount, bossTarget, dt * 0.4f);

            if (damageVignette)
            {
                vignette = Mathf.MoveTowards(vignette, 0, dt * 1.6f);
                float low = healthTarget < 0.3f ? 0.18f + 0.12f * Mathf.Sin(Time.unscaledTime * 5f) : 0f;
                var c = damageVignette.color; c.a = Mathf.Max(vignette, low); damageVignette.color = c;
            }

            if (pointsText && pointsTimer > 0)
            {
                pointsTimer -= dt;
                var c = pointsText.color; c.a = Mathf.Clamp01(pointsTimer * 2f); pointsText.color = c;
                pointsText.rectTransform.anchoredPosition += Vector2.up * dt * 20f;
            }
        }

        public void SetVisible(bool visible) { if (root) root.alpha = visible ? 1 : 0; }

        void RefreshScore()
        {
            if (scoreText) scoreText.text = "SCORE  " + GameSession.Score.ToString("N0");
            RefreshKeys();
        }

        void RefreshKeys()
        {
            if (keysText) keysText.text = $"{GameSession.KeyCount} / 3";
            if (keyIcons != null)
                for (int i = 0; i < keyIcons.Length; i++)
                    if (keyIcons[i]) keyIcons[i].color = GameSession.Keys[i] ? UIStyle.Gold : KeyOff;
        }

        void OnKey(int index)
        {
            RefreshKeys();
            if (keyIcons != null && index < keyIcons.Length && keyIcons[index]) StartCoroutine(Pop(keyIcons[index].transform, 1.8f));
        }

        void OnPoints(string reason, int pts)
        {
            if (!pointsText) return;
            pointsText.text = $"+{pts}  {reason}";
            pointsText.color = UIStyle.Gold;
            pointsText.rectTransform.anchoredPosition = new Vector2(pointsText.rectTransform.anchoredPosition.x, -150);
            pointsTimer = 2f;
            if (scoreText) StartCoroutine(Pop(scoreText.transform, 1.25f));
        }

        IEnumerator Pop(Transform t, float scale)
        {
            for (float e = 0; e < 0.35f; e += Time.unscaledDeltaTime)
            {
                float k = Mathf.Sin(e / 0.35f * Mathf.PI);
                t.localScale = Vector3.one * Mathf.Lerp(1, scale, k);
                yield return null;
            }
            t.localScale = Vector3.one;
        }

        public void SetHealth(float current, float max)
        {
            float prev = healthTarget;
            healthTarget = max > 0 ? current / max : 0;
            if (healthText) healthText.text = $"{Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
            if (healthTarget > prev && healthTrail) healthTrail.fillAmount = healthTarget;
            if (healthFill) healthFill.color = Color.Lerp(UIStyle.Crimson, new Color(0.35f, 0.8f, 0.3f), healthTarget);
        }

        public void FlashDamage() => vignette = 0.55f;

        public void SetObjective(string text)
        {
            if (objectiveText) objectiveText.text = text;
            if (objectiveGroup) StartCoroutine(FlashGroup(objectiveGroup));
        }

        IEnumerator FlashGroup(CanvasGroup g)
        {
            for (int i = 0; i < 3; i++)
            {
                g.alpha = 0.35f; yield return new WaitForSecondsRealtime(0.12f);
                g.alpha = 1f; yield return new WaitForSecondsRealtime(0.12f);
            }
        }

        public void SetPrompt(string text)
        {
            if (!promptGroup) return;
            bool show = !string.IsNullOrEmpty(text);
            if (show) promptText.text = text;
            promptGroup.alpha = Mathf.MoveTowards(promptGroup.alpha, show ? 1 : 0, Time.unscaledDeltaTime * 8f);
            if (!show && Time.timeScale == 0) promptGroup.alpha = 0;
        }

        public void Notify(string text, Color color)
        {
            notifications.Enqueue((text, color));
            if (!notifying) StartCoroutine(NotifyRoutine());
        }

        IEnumerator NotifyRoutine()
        {
            notifying = true;
            while (notifications.Count > 0)
            {
                var (text, color) = notifications.Dequeue();
                notifyText.text = text;
                notifyText.color = color;
                AudioManager.Instance.Play("Notify", 0.45f);
                var rt = (RectTransform)notifyGroup.transform;
                for (float t = 0; t < 0.3f; t += Time.unscaledDeltaTime)
                {
                    notifyGroup.alpha = t / 0.3f;
                    rt.localScale = Vector3.one * Mathf.Lerp(1.15f, 1f, t / 0.3f);
                    yield return null;
                }
                notifyGroup.alpha = 1; rt.localScale = Vector3.one;
                yield return new WaitForSecondsRealtime(notifications.Count > 0 ? 1.8f : 2.8f);
                for (float t = 0; t < 0.4f; t += Time.unscaledDeltaTime) { notifyGroup.alpha = 1 - t / 0.4f; yield return null; }
                notifyGroup.alpha = 0;
            }
            notifying = false;
        }

        public void ShowAreaTitle(string small, string big)
        {
            if (!areaGroup) return;
            areaSmallText.text = small.ToUpperInvariant();
            areaBigText.text = big;
            if (areaRoutine != null) StopCoroutine(areaRoutine);
            areaRoutine = StartCoroutine(AreaRoutine());
        }

        IEnumerator AreaRoutine()
        {
            yield return new WaitForSecondsRealtime(0.6f);
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime) { areaGroup.alpha = t; yield return null; }
            areaGroup.alpha = 1;
            yield return new WaitForSecondsRealtime(2.6f);
            for (float t = 0; t < 1.2f; t += Time.unscaledDeltaTime) { areaGroup.alpha = 1 - t / 1.2f; yield return null; }
            areaGroup.alpha = 0;
        }

        // ------------------------------------------------------------- boss bar
        public void ShowBoss(string bossName)
        {
            if (!bossGroup) return;
            bossNameText.text = bossName;
            bossTarget = 1; bossFill.fillAmount = 1; if (bossTrail) bossTrail.fillAmount = 1;
            StartCoroutine(FadeGroup(bossGroup, 1, 0.8f));
        }

        public void SetBossHealth(float normalized) => bossTarget = Mathf.Clamp01(normalized);
        public void HideBoss() { if (bossGroup) StartCoroutine(FadeGroup(bossGroup, 0, 1.5f)); }

        IEnumerator FadeGroup(CanvasGroup g, float to, float time)
        {
            float from = g.alpha;
            for (float t = 0; t < time; t += Time.unscaledDeltaTime) { g.alpha = Mathf.Lerp(from, to, t / time); yield return null; }
            g.alpha = to;
        }

        // ------------------------------------------------------------- briefing
        public IEnumerator ShowBriefing(string text)
        {
            if (!briefingGroup) yield break;
            briefingGroup.gameObject.SetActive(true);
            briefingText.text = "";
            yield return FadeGroup(briefingGroup, 1, 0.8f);
            // typewriter
            float timer = 0; int shown = 0;
            bool skip = false;
            while (shown < text.Length)
            {
                timer += Time.unscaledDeltaTime * 55f;
                shown = Mathf.Min(text.Length, (int)timer);
                briefingText.text = text.Substring(0, shown);
                if (AnyKey()) { skip = true; break; }
                yield return null;
            }
            briefingText.text = text;
            if (briefingHint) briefingHint.text = "Press any key to begin";
            yield return null;
            float wait = 0;
            while (wait < 8f) { if (AnyKey() && (!skip || wait > 0.3f)) break; wait += Time.unscaledDeltaTime; yield return null; }
            yield return FadeGroup(briefingGroup, 0, 0.6f);
            briefingGroup.gameObject.SetActive(false);
        }

        static bool AnyKey()
        {
            return (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) ||
                   (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
        }
    }
}
