using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ForgottenTemple
{
    /// <summary>Scene names in build order. Keeps string literals in one place.</summary>
    public static class Scenes
    {
        public const string MainMenu = "MainMenu";
        public const string Area1 = "Area1_TempleEntrance";
        public const string Area2 = "Area2_HallOfSymbols";
        public const string Area3 = "Area3_Labyrinth";
        public const string Area4 = "Area4_GuardianArena";
        public const string Area5 = "Area5_HeartChamber";
        public static readonly string[] Gameplay = { Area1, Area2, Area3, Area4, Area5 };
    }

    /// <summary>
    /// Persistent loader that fades to black, shows a loading screen with a lore tip and loads scenes asynchronously.
    /// Created on demand, so no scene needs to contain it.
    /// </summary>
    public class SceneLoader : MonoBehaviour
    {
        static SceneLoader instance;
        CanvasGroup group;
        Text titleText, tipText;
        Image barFill;
        bool loading;

        static readonly string[] Tips =
        {
            "Pressure plates with a glowing glyph are safe to step on.",
            "Cracked floor tiles will not hold your weight for long.",
            "Some walls in the Labyrinth are not as solid as they look. Look for cracks.",
            "Dodge (Right Mouse / Left Ctrl) makes you briefly untouchable.",
            "The Guardian telegraphs every attack. Watch for the glow.",
            "The mural always tells the truth.",
        };

        public static bool IsLoading => instance != null && instance.loading;

        public static void Load(string sceneName, string title = null)
        {
            if (instance == null)
            {
                var go = new GameObject("[SceneLoader]");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<SceneLoader>();
                instance.BuildUI();
            }
            if (instance.loading) return;
            instance.StartCoroutine(instance.LoadRoutine(sceneName, title));
        }

        void BuildUI()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0; group.blocksRaycasts = false;

            var bg = NewRect("Bg", transform);
            Stretch(bg);
            bg.gameObject.AddComponent<Image>().color = new Color(0.03f, 0.03f, 0.03f, 1f);

            var font = UIStyle.HeadingFont;
            titleText = NewText("Title", bg, font, 54, UIStyle.Gold);
            titleText.rectTransform.anchoredPosition = new Vector2(0, 60);
            tipText = NewText("Tip", bg, UIStyle.BodyFont, 26, new Color(0.85f, 0.8f, 0.7f));
            tipText.rectTransform.anchoredPosition = new Vector2(0, -120);
            tipText.fontStyle = FontStyle.Italic;

            var barBg = NewRect("BarBg", bg);
            barBg.sizeDelta = new Vector2(700, 10);
            barBg.anchoredPosition = new Vector2(0, -40);
            barBg.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.1f);
            var fill = NewRect("Fill", barBg);
            Stretch(fill);
            barFill = fill.gameObject.AddComponent<Image>();
            barFill.color = UIStyle.Cyan;
            barFill.sprite = UIStyle.WhiteSprite;
            barFill.type = Image.Type.Filled;
            barFill.fillMethod = Image.FillMethod.Horizontal;
            barFill.fillAmount = 0;
        }

        IEnumerator LoadRoutine(string sceneName, string title)
        {
            loading = true;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            group.blocksRaycasts = true;
            titleText.text = string.IsNullOrEmpty(title) ? "Loading..." : title;
            tipText.text = Tips[Random.Range(0, Tips.Length)];
            barFill.fillAmount = 0;
            AudioManager.Instance.FadeOutMusic(0.5f);
            yield return Fade(0, 1, 0.45f);

            var op = SceneManager.LoadSceneAsync(sceneName);
            op.allowSceneActivation = false;
            float shown = 0;
            while (op.progress < 0.9f || shown < 0.99f)
            {
                shown = Mathf.MoveTowards(shown, Mathf.Clamp01(op.progress / 0.9f), Time.unscaledDeltaTime * 1.6f);
                barFill.fillAmount = shown;
                yield return null;
            }
            op.allowSceneActivation = true;
            while (!op.isDone) yield return null;
            yield return null;
            yield return Fade(1, 0, 0.6f);
            group.blocksRaycasts = false;
            loading = false;
        }

        IEnumerator Fade(float a, float b, float t)
        {
            for (float e = 0; e < t; e += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.Lerp(a, b, e / t);
                yield return null;
            }
            group.alpha = b;
        }

        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        }

        static Text NewText(string name, RectTransform parent, Font font, int size, Color c)
        {
            var r = NewRect(name, parent);
            r.sizeDelta = new Vector2(1600, 120);
            var t = r.gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.color = c; t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }
    }
}
