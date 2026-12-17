using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ForgottenTemple.EditorTools
{
    /// <summary>UI construction (uGUI, legacy Text with the Cinzel font) styled after the mood board.</summary>
    public static partial class TempleBuilder
    {
        static Font HeadFont => AssetDatabase.LoadAssetAtPath<Font>(Root + "/Resources/Fonts/Cinzel.ttf") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        static Font BodyFont => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        static readonly Color Parch = new Color(0.91f, 0.85f, 0.71f);
        static readonly Color CyanC = new Color(0f, 0.9f, 1f);
        static readonly Color CrimsonC = new Color(0.85f, 0.02f, 0.16f);
        static readonly Color AmberC = new Color(1f, 0.48f, 0.16f);

        // ------------------------------------------------------------------ primitives
        static GameObject Canvas(string name, int order)
        {
            var g = new GameObject(name);
            var c = g.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order;
            var s = g.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 0.5f;
            g.AddComponent<GraphicRaycaster>();
            return g;
        }

        static void EventSystemObj()
        {
            var g = new GameObject("EventSystem");
            g.AddComponent<EventSystem>();
            g.AddComponent<InputSystemUIInputModule>();
        }

        static RectTransform R(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            var g = new GameObject(name, typeof(RectTransform));
            g.transform.SetParent(parent, false);
            var r = (RectTransform)g.transform;
            r.anchorMin = r.anchorMax = anchor; r.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }

        static RectTransform Stretch(string name, Transform parent)
        {
            var r = R(name, parent, Vector2.zero, Vector2.zero, Vector2.zero);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }

        static Image Pic(RectTransform r, string sprite, Color c, bool sliced = true, bool raycast = false)
        {
            var i = r.gameObject.AddComponent<Image>();
            i.sprite = sprite != null ? Spr(sprite) : null;
            i.type = sliced && i.sprite != null && i.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            i.color = c; i.raycastTarget = raycast;
            return i;
        }

        static Text Txt(Transform parent, string name, string text, int size, Color c, Vector2 anchor, Vector2 pos, Vector2 box, TextAnchor align = TextAnchor.MiddleCenter,
                        bool heading = true, bool shadow = true, FontStyle style = FontStyle.Normal)
        {
            var r = R(name, parent, anchor, pos, box);
            var t = r.gameObject.AddComponent<Text>();
            t.font = heading ? HeadFont : BodyFont; t.fontSize = size; t.color = c; t.alignment = align; t.text = text;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true; t.raycastTarget = false; t.fontStyle = style;
            if (shadow)
            {
                var s = r.gameObject.AddComponent<Shadow>(); s.effectColor = new Color(0, 0, 0, 0.85f); s.effectDistance = new Vector2(2, -2);
            }
            return t;
        }

        static CanvasGroup Group(RectTransform r) => r.gameObject.AddComponent<CanvasGroup>();

        static Button Btn(Transform parent, string name, string label, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize = 30)
        {
            var r = R(name, parent, anchor, pos, size);
            var bg = Pic(r, "ui_button", Color.white, true, true);
            var glowR = R("Glow", r, new Vector2(0.5f, 0.5f), Vector2.zero, size + new Vector2(26, 26));
            var glow = Pic(glowR, "ui_button_glow", new Color(1f, 0.65f, 0.25f, 1f));
            glowR.SetAsFirstSibling();
            var b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            var cb = b.colors; cb.normalColor = Color.white; cb.highlightedColor = new Color(1.15f, 1.05f, 0.9f); cb.pressedColor = new Color(0.75f, 0.65f, 0.5f);
            cb.selectedColor = Color.white; cb.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f); cb.colorMultiplier = 1.2f; b.colors = cb;
            var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
            var t = Txt(r, "Label", label, fontSize, Gold, new Vector2(0.5f, 0.5f), new Vector2(0, -2), size, TextAnchor.MiddleCenter, true, true);
            t.fontStyle = FontStyle.Bold;
            var fx = r.gameObject.AddComponent<UIButtonFx>(); fx.glow = glow;
            return b;
        }

        static RectTransform FramePanel(Transform parent, string name, Vector2 size, Color? tint = null)
        {
            var r = R(name, parent, new Vector2(0.5f, 0.5f), Vector2.zero, size);
            Pic(r, "ui_panel", tint ?? Color.white, true, true);
            return r;
        }

        static void Divider(Transform parent, Vector2 anchor, Vector2 pos, float width)
        {
            var r = R("Divider", parent, anchor, pos, new Vector2(width, 24));
            Pic(r, "ui_divider", Color.white, false);
        }

        static Slider SliderRow(Transform parent, string label, float y, float min, float max, out Text valueText)
        {
            var row = R(label + "Row", parent, new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(620, 54));
            Txt(row, "Label", label, 24, Parch, new Vector2(0, 0.5f), new Vector2(110, 0), new Vector2(220, 50), TextAnchor.MiddleLeft, true, false).rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var sr = R("Slider", row, new Vector2(0.5f, 0.5f), new Vector2(70, 0), new Vector2(300, 22));
            var s = sr.gameObject.AddComponent<Slider>();
            var bgR = Stretch("Background", sr); Pic(bgR, "ui_bar", Color.white);
            var fillArea = Stretch("Fill Area", sr); fillArea.offsetMin = new Vector2(4, 4); fillArea.offsetMax = new Vector2(-4, -4);
            var fill = Stretch("Fill", fillArea); var fi = Pic(fill, "ui_white", Gold, false);
            var handleArea = Stretch("Handle Slide Area", sr); handleArea.offsetMin = new Vector2(10, 0); handleArea.offsetMax = new Vector2(-10, 0);
            var handle = R("Handle", handleArea, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34, 34));
            var hi = Pic(handle, "ui_knob", Color.white, false, true);
            s.fillRect = fill; s.handleRect = handle; s.targetGraphic = hi; s.direction = Slider.Direction.LeftToRight;
            s.minValue = min; s.maxValue = max; s.value = (min + max) / 2;
            var nav = s.navigation; nav.mode = Navigation.Mode.None; s.navigation = nav;
            valueText = Txt(row, "Value", "100%", 22, Gold, new Vector2(1, 0.5f), new Vector2(-40, 0), new Vector2(90, 50), TextAnchor.MiddleRight, false, false);
            return s;
        }

        static Toggle ToggleRow(Transform parent, string label, float y)
        {
            var row = R(label + "Row", parent, new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(620, 54));
            Txt(row, "Label", label, 24, Parch, new Vector2(0, 0.5f), new Vector2(110, 0), new Vector2(220, 50), TextAnchor.MiddleLeft, true, false);
            var tr = R("Toggle", row, new Vector2(0.5f, 0.5f), new Vector2(-60, 0), new Vector2(40, 40));
            var bg = Pic(tr, "ui_bar", Color.white, true, true);
            var ck = R("Checkmark", tr, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30, 30));
            var ci = Pic(ck, "ui_check", CyanC, false);
            var t = tr.gameObject.AddComponent<Toggle>(); t.targetGraphic = bg; t.graphic = ci; t.isOn = true;
            var nav = t.navigation; nav.mode = Navigation.Mode.None; t.navigation = nav;
            return t;
        }

        static Dropdown DropdownRow(Transform parent, string label, float y)
        {
            var row = R(label + "Row", parent, new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(620, 54));
            Txt(row, "Label", label, 24, Parch, new Vector2(0, 0.5f), new Vector2(110, 0), new Vector2(220, 50), TextAnchor.MiddleLeft, true, false);
            var res = new DefaultControls.Resources { standard = Spr("ui_bar"), background = Spr("ui_panel"), checkmark = Spr("ui_check"), dropdown = Spr("ui_knob"), knob = Spr("ui_knob") };
            var dd = DefaultControls.CreateDropdown(res);
            dd.name = "Dropdown";
            var r = (RectTransform)dd.transform;
            r.SetParent(row, false); r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.anchoredPosition = new Vector2(70, 0); r.sizeDelta = new Vector2(300, 40);
            foreach (var t in dd.GetComponentsInChildren<Text>(true)) { t.font = HeadFont; t.fontSize = 22; t.color = Parch; }
            foreach (var img in dd.GetComponentsInChildren<Image>(true))
                if (img.sprite == Spr("ui_panel")) img.color = new Color(1, 1, 1, 1);
            var item = dd.transform.Find("Template/Viewport/Content/Item");
            if (item) { var bgImg = item.Find("Item Background")?.GetComponent<Image>(); if (bgImg) { bgImg.sprite = Spr("ui_white"); bgImg.color = new Color(0.2f, 0.15f, 0.08f, 1f); } }
            var arrow = dd.transform.Find("Arrow"); if (arrow) ((RectTransform)arrow).sizeDelta = new Vector2(18, 18);
            var d = dd.GetComponent<Dropdown>();
            var nav = d.navigation; nav.mode = Navigation.Mode.None; d.navigation = nav;
            return d;
        }

        // ------------------------------------------------------------------ shared panels
        static SettingsMenu BuildSettings(Transform canvas)
        {
            var host = new GameObject("Settings", typeof(RectTransform)); host.transform.SetParent(canvas, false);

            var sm = host.AddComponent<SettingsMenu>();
            var panel = FramePanel(host.transform, "SettingsPanel", new Vector2(760, 720));
            sm.panel = Group(panel);
            Txt(panel, "Title", "SETTINGS", 52, Gold, new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(700, 70));
            Divider(panel, new Vector2(0.5f, 1), new Vector2(0, -104), 520);
            sm.masterSlider = SliderRow(panel, "Master Volume", -160, 0, 1, out sm.masterValue);
            sm.musicSlider = SliderRow(panel, "Music Volume", -225, 0, 1, out sm.musicValue);
            sm.sfxSlider = SliderRow(panel, "Sound Effects", -290, 0, 1, out sm.sfxValue);
            sm.sensitivitySlider = SliderRow(panel, "Mouse Sensitivity", -355, 0.2f, 3f, out sm.sensitivityValue);
            sm.qualityDropdown = DropdownRow(panel, "Graphics Quality", -430);
            sm.fullscreenToggle = ToggleRow(panel, "Fullscreen", -500);
            sm.backButton = Btn(panel, "BackButton", "BACK", new Vector2(0.5f, 0), new Vector2(0, 80), new Vector2(320, 66));
            return sm;
        }

        // ------------------------------------------------------------------ main menu
        static MainMenuManager BuildMainMenuUI()
        {
            EventSystemObj();
            var canvas = Canvas("MainMenuCanvas", 10);
            var t = canvas.transform;

            // readability gradient + vignette
            var grad = Stretch("LeftGradient", t); Pic(grad, "ui_gradient", new Color(0, 0, 0, 0.85f), false);
            grad.anchorMax = new Vector2(0.62f, 1);
            var vig = Stretch("Vignette", t); Pic(vig, "ui_vignette", new Color(0, 0, 0, 0.9f), false);

            var mm = canvas.AddComponent<MainMenuManager>();

            // title block
            var title = R("Title", t, new Vector2(0, 1), new Vector2(520, -250), new Vector2(900, 380));
            mm.titleGroup = Group(title);
            Txt(title, "Secrets", "SECRETS OF THE", 46, Gold, new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(900, 60)).fontStyle = FontStyle.Bold;
            var big = Txt(title, "Jungle", "JUNGLE TEMPLE", 104, Gold, new Vector2(0.5f, 1), new Vector2(0, -130), new Vector2(980, 130));
            big.fontStyle = FontStyle.Bold;
            var o = big.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0.25f, 0.13f, 0.02f, 1f); o.effectDistance = new Vector2(3, -3);
            Divider(title, new Vector2(0.5f, 1), new Vector2(0, -212), 700);
            var ribbon = R("Ribbon", title, new Vector2(0.5f, 1), new Vector2(0, -275), new Vector2(640, 70));
            Pic(ribbon, "ui_button", new Color(1f, 0.9f, 0.75f));
            Txt(ribbon, "Sub", "THE HEART OF ETERNITY", 36, Parch, new Vector2(0.5f, 0.5f), new Vector2(0, -2), new Vector2(640, 70)).fontStyle = FontStyle.Bold;

            // buttons
            var main = R("MainButtons", t, new Vector2(0, 0.5f), new Vector2(520, -200), new Vector2(460, 300));
            mm.mainPanel = Group(main);
            mm.startButton = Btn(main, "StartGame", "START GAME", new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(430, 76), 32);
            mm.settingsButton = Btn(main, "Settings", "SETTINGS", new Vector2(0.5f, 1), new Vector2(0, -135), new Vector2(430, 76), 32);
            mm.exitButton = Btn(main, "ExitGame", "EXIT GAME", new Vector2(0.5f, 1), new Vector2(0, -230), new Vector2(430, 76), 32);

            mm.footerText = Txt(t, "Footer", "", 20, new Color(0.85f, 0.78f, 0.62f, 0.8f), new Vector2(0, 0), new Vector2(520, 40), new Vector2(900, 40), TextAnchor.MiddleCenter, false);

            // profile / expedition log
            var prof = FramePanel(t, "ProfilePanel", new Vector2(760, 700));
            prof.anchorMin = prof.anchorMax = new Vector2(0.5f, 0.5f); prof.anchoredPosition = new Vector2(330, 0);
            mm.profilePanel = Group(prof);
            Txt(prof, "Title", "EXPEDITION LOG", 50, Gold, new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(700, 70));
            Divider(prof, new Vector2(0.5f, 1), new Vector2(0, -102), 520);
            Txt(prof, "NameLabel", "Explorer Name", 24, Parch, new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(600, 40));
            var inR = R("NameInput", prof, new Vector2(0.5f, 1), new Vector2(0, -205), new Vector2(480, 62));
            var inBg = Pic(inR, "ui_bar", Color.white, true, true);
            var inText = Txt(inR, "Text", "", 30, Gold, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440, 56), TextAnchor.MiddleCenter, true, false);
            inText.supportRichText = false;
            var ph = Txt(inR, "Placeholder", "Enter your name...", 26, new Color(1, 1, 1, 0.3f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440, 56), TextAnchor.MiddleCenter, false, false);
            ph.fontStyle = FontStyle.Italic;
            var input = inR.gameObject.AddComponent<InputField>();
            input.targetGraphic = inBg; input.textComponent = inText; input.placeholder = ph; input.caretColor = CyanC; input.customCaretColor = true;
            var nav = input.navigation; nav.mode = Navigation.Mode.None; input.navigation = nav;
            mm.nameInput = input;
            mm.profileStatsText = Txt(prof, "Stats", "", 26, Parch, new Vector2(0.5f, 1), new Vector2(0, -390), new Vector2(600, 280), TextAnchor.MiddleCenter, false);
            mm.beginButton = Btn(prof, "Begin", "BEGIN EXPEDITION", new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(460, 76), 30);
            mm.backButton = Btn(prof, "Back", "BACK", new Vector2(0.5f, 0), new Vector2(0, 65), new Vector2(300, 60), 26);

            var settings = BuildSettings(t);
            ((RectTransform)settings.panel.transform).anchoredPosition = new Vector2(330, 0);
            mm.settings = settings;
            return mm;
        }

        // ------------------------------------------------------------------ gameplay UI
        static void BuildGameplayUI(GameManager gm)
        {
            EventSystemObj();
            // ---------------------------------------------------------------- HUD
            var hudCanvas = Canvas("HUDCanvas", 5);
            var h = hudCanvas.transform;
            var hud = hudCanvas.AddComponent<HUDManager>();
            hud.root = hudCanvas.AddComponent<CanvasGroup>();
            hud.root.blocksRaycasts = false;

            var dmg = Stretch("DamageVignette", h); hud.damageVignette = Pic(dmg, "ui_vignette", new Color(0.85f, 0.02f, 0.16f, 0), false);

            // profile block (top-left)
            var prof = R("Profile", h, new Vector2(0, 1), new Vector2(40, -40), new Vector2(560, 150), new Vector2(0, 1));
            var pbg = R("Backdrop", prof, new Vector2(0, 1), new Vector2(0, 0), new Vector2(560, 150), new Vector2(0, 1));
            Pic(pbg, "ui_gradient", new Color(0, 0, 0, 0.6f), false);
            var portraitR = R("Portrait", prof, new Vector2(0, 1), new Vector2(66, -66), new Vector2(112, 112));
            var portraitTex = Spr("portrait");
            var mask = R("Mask", portraitR, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(100, 100));
            Pic(mask, "ui_circle", Color.white, false).gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var pic = R("Image", mask, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(100, 100));
            var picImg = pic.gameObject.AddComponent<Image>(); picImg.sprite = portraitTex; picImg.color = portraitTex ? Color.white : new Color(0.3f, 0.2f, 0.1f); picImg.raycastTarget = false;
            Pic(R("Ring", portraitR, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120, 120)), "ui_ring", Color.white, false);
            hud.nameText = Txt(prof, "Name", "Explorer", 32, Gold, new Vector2(0, 1), new Vector2(330, -30), new Vector2(300, 44), TextAnchor.MiddleLeft);
            hud.nameText.fontStyle = FontStyle.Bold;
            hud.scoreText = Txt(prof, "Score", "SCORE 0", 22, Parch, new Vector2(0, 1), new Vector2(330, -66), new Vector2(300, 32), TextAnchor.MiddleLeft);
            var barR = R("HealthBar", prof, new Vector2(0, 1), new Vector2(330, -108), new Vector2(300, 28));
            Pic(barR, "ui_bar", Color.white);
            var trail = Stretch("Trail", barR); trail.offsetMin = new Vector2(4, 4); trail.offsetMax = new Vector2(-4, -4);
            hud.healthTrail = Pic(trail, "ui_white", new Color(1f, 0.9f, 0.6f, 0.8f), false);
            hud.healthTrail.type = Image.Type.Filled; hud.healthTrail.fillMethod = Image.FillMethod.Horizontal;
            var fill = Stretch("Fill", barR); fill.offsetMin = new Vector2(4, 4); fill.offsetMax = new Vector2(-4, -4);
            hud.healthFill = Pic(fill, "ui_white", new Color(0.35f, 0.8f, 0.3f), false);
            hud.healthFill.type = Image.Type.Filled; hud.healthFill.fillMethod = Image.FillMethod.Horizontal;
            hud.healthText = Txt(barR, "Value", "100 / 100", 16, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300, 28), TextAnchor.MiddleCenter, false);

            // keys (top-right)
            var keys = R("Keys", h, new Vector2(1, 1), new Vector2(-40, -40), new Vector2(420, 96), new Vector2(1, 1));
            Pic(keys, "ui_panel", Color.white);
            Txt(keys, "Label", "ANCIENT KEYS", 18, AmberC, new Vector2(0, 1), new Vector2(110, -24), new Vector2(200, 30), TextAnchor.MiddleCenter);
            hud.keyIcons = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                var k = R("Key" + i, keys, new Vector2(0, 0), new Vector2(50 + i * 62, 36), new Vector2(54, 54));
                hud.keyIcons[i] = Pic(k, "ui_key", new Color(1, 1, 1, 0.18f), false);
            }
            hud.keysText = Txt(keys, "Count", "0 / 3", 44, Gold, new Vector2(1, 0.5f), new Vector2(-75, -4), new Vector2(150, 70), TextAnchor.MiddleCenter);
            hud.keysText.fontStyle = FontStyle.Bold;

            // objective (under keys)
            var obj = R("Objective", h, new Vector2(1, 1), new Vector2(-40, -150), new Vector2(420, 120), new Vector2(1, 1));
            Pic(obj, "ui_panel", new Color(1, 1, 1, 0.92f));
            hud.objectiveGroup = Group(obj);
            Txt(obj, "Header", "OBJECTIVE", 18, AmberC, new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(380, 30));
            hud.objectiveText = Txt(obj, "Text", "", 21, Parch, new Vector2(0.5f, 0.5f), new Vector2(0, -14), new Vector2(370, 80), TextAnchor.MiddleCenter, false);

            // controls hint (bottom-left)
            Txt(h, "Controls", "WASD Move   Shift Sprint   Space Jump   LMB Attack   RMB/Ctrl Dodge   E Interact   Esc Pause",
                16, new Color(1, 1, 1, 0.45f), new Vector2(0, 0), new Vector2(560, 26), new Vector2(1100, 30), TextAnchor.MiddleLeft, false);

            // prompt
            var pr = R("Prompt", h, new Vector2(0.5f, 0), new Vector2(0, 230), new Vector2(640, 60));
            Pic(pr, "ui_button", new Color(1, 1, 1, 0.95f));
            hud.promptGroup = Group(pr);
            hud.promptText = Txt(pr, "Text", "", 24, Parch, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620, 56));

            // notification
            var nt = R("Notification", h, new Vector2(0.5f, 1), new Vector2(0, -70), new Vector2(980, 84));
            Pic(nt, "ui_panel", Color.white);
            hud.notifyGroup = Group(nt);
            hud.notifyText = Txt(nt, "Text", "", 32, Gold, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(940, 80));
            hud.notifyText.fontStyle = FontStyle.Bold;

            hud.pointsText = Txt(h, "Points", "", 30, Gold, new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(700, 50));

            // area title
            var area = R("AreaTitle", h, new Vector2(0.5f, 0.5f), new Vector2(0, 170), new Vector2(1400, 200));
            hud.areaGroup = Group(area);
            hud.areaSmallText = Txt(area, "Small", "", 28, AmberC, new Vector2(0.5f, 0.5f), new Vector2(0, 50), new Vector2(1200, 40));
            hud.areaBigText = Txt(area, "Big", "", 76, Gold, new Vector2(0.5f, 0.5f), new Vector2(0, -15), new Vector2(1400, 100));
            hud.areaBigText.fontStyle = FontStyle.Bold;
            Divider(area, new Vector2(0.5f, 0.5f), new Vector2(0, -80), 700);

            // boss bar
            var boss = R("BossBar", h, new Vector2(0.5f, 0), new Vector2(0, 90), new Vector2(1000, 80));
            hud.bossGroup = Group(boss);
            hud.bossNameText = Txt(boss, "Name", "", 30, CrimsonC, new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(1000, 40));
            hud.bossNameText.fontStyle = FontStyle.Bold;
            var bb = R("Bar", boss, new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(1000, 30));
            Pic(bb, "ui_bar", Color.white);
            var bt = Stretch("Trail", bb); bt.offsetMin = new Vector2(4, 4); bt.offsetMax = new Vector2(-4, -4);
            hud.bossTrail = Pic(bt, "ui_white", new Color(1f, 0.85f, 0.5f, 0.85f), false); hud.bossTrail.type = Image.Type.Filled; hud.bossTrail.fillMethod = Image.FillMethod.Horizontal;
            var bf = Stretch("Fill", bb); bf.offsetMin = new Vector2(4, 4); bf.offsetMax = new Vector2(-4, -4);
            hud.bossFill = Pic(bf, "ui_white", CrimsonC, false); hud.bossFill.type = Image.Type.Filled; hud.bossFill.fillMethod = Image.FillMethod.Horizontal;

            // briefing overlay
            var brief = Stretch("Briefing", h);
            Pic(brief, "ui_white", new Color(0, 0, 0, 0.88f), false);
            hud.briefingGroup = Group(brief);
            Txt(brief, "Header", "THE FORGOTTEN TEMPLE", 54, Gold, new Vector2(0.5f, 0.5f), new Vector2(0, 190), new Vector2(1400, 80)).fontStyle = FontStyle.Bold;
            Divider(brief, new Vector2(0.5f, 0.5f), new Vector2(0, 140), 700);
            hud.briefingText = Txt(brief, "Text", "", 34, Parch, new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(1200, 240), TextAnchor.MiddleCenter, false, true, FontStyle.Italic);
            hud.briefingHint = Txt(brief, "Hint", "", 22, new Color(1, 1, 1, 0.6f), new Vector2(0.5f, 0.5f), new Vector2(0, -190), new Vector2(800, 40));

            // ---------------------------------------------------------------- menus canvas
            var menuCanvas = Canvas("MenuCanvas", 20);
            var m = menuCanvas.transform;

            // pause
            var pauseHost = new GameObject("Pause", typeof(RectTransform)); pauseHost.transform.SetParent(m, false);
            var pm = pauseHost.AddComponent<PauseMenuManager>();
            var pausePanel = Stretch("PausePanel", pauseHost.transform);
            Pic(pausePanel, "ui_white", new Color(0, 0, 0, 0.6f), false, true);
            pm.panel = Group(pausePanel);
            var pf = FramePanel(pausePanel, "Frame", new Vector2(560, 620));
            Txt(pf, "Title", "PAUSED", 60, Gold, new Vector2(0.5f, 1), new Vector2(0, -70), new Vector2(500, 80)).fontStyle = FontStyle.Bold;
            Divider(pf, new Vector2(0.5f, 1), new Vector2(0, -118), 420);
            pm.resumeButton = Btn(pf, "Resume", "RESUME", new Vector2(0.5f, 1), new Vector2(0, -190), new Vector2(400, 72));
            pm.restartButton = Btn(pf, "Restart", "RESTART", new Vector2(0.5f, 1), new Vector2(0, -280), new Vector2(400, 72));
            pm.settingsButton = Btn(pf, "Settings", "SETTINGS", new Vector2(0.5f, 1), new Vector2(0, -370), new Vector2(400, 72));
            pm.mainMenuButton = Btn(pf, "MainMenu", "MAIN MENU", new Vector2(0.5f, 1), new Vector2(0, -460), new Vector2(400, 72));
            Txt(pf, "Hint", "Restart returns you to the start of this area.", 17, new Color(1, 1, 1, 0.5f), new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(500, 30), TextAnchor.MiddleCenter, false);
            pm.settings = BuildSettings(m);

            // victory
            var vHost = new GameObject("Victory", typeof(RectTransform)); vHost.transform.SetParent(m, false);
            var vm = vHost.AddComponent<VictoryManager>();
            var vp = Stretch("VictoryPanel", vHost.transform);
            Pic(vp, "ui_vignette", new Color(0, 0.05f, 0.07f, 0.95f), false, true);
            Pic(Stretch("Dim", vp), "ui_white", new Color(0, 0, 0, 0.45f), false);
            vm.panel = Group(vp);
            var vf = FramePanel(vp, "Frame", new Vector2(980, 820));
            var vglow = R("Glow", vf, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1010, 850)); Pic(vglow, "ui_button_glow", new Color(0f, 0.9f, 1f, 0.6f)); vglow.SetAsFirstSibling();
            vm.titleText = Txt(vf, "Title", "VICTORY!", 110, Gold, new Vector2(0.5f, 1), new Vector2(0, -95), new Vector2(940, 130));
            vm.titleText.fontStyle = FontStyle.Bold;
            var vo = vm.titleText.gameObject.AddComponent<Outline>(); vo.effectColor = new Color(0.3f, 0.15f, 0f); vo.effectDistance = new Vector2(3, -3);
            vm.subtitleText = Txt(vf, "Subtitle", "", 34, CyanC, new Vector2(0.5f, 1), new Vector2(0, -185), new Vector2(940, 50));
            Divider(vf, new Vector2(0.5f, 1), new Vector2(0, -225), 640);
            vm.scoreText = Txt(vf, "Score", "", 52, Gold, new Vector2(0.5f, 1), new Vector2(0, -290), new Vector2(940, 70));
            vm.statsText = Txt(vf, "Stats", "", 28, Parch, new Vector2(0.5f, 1), new Vector2(0, -445), new Vector2(800, 220), TextAnchor.MiddleCenter, false);
            vm.bestText = Txt(vf, "Best", "", 30, Parch, new Vector2(0.5f, 1), new Vector2(0, -585), new Vector2(800, 46));
            vm.playAgainButton = Btn(vf, "PlayAgain", "PLAY AGAIN", new Vector2(0.5f, 0), new Vector2(-300, 90), new Vector2(280, 72), 26);
            vm.mainMenuButton = Btn(vf, "MainMenu", "MAIN MENU", new Vector2(0.5f, 0), new Vector2(0, 90), new Vector2(280, 72), 26);
            vm.exitButton = Btn(vf, "Exit", "EXIT", new Vector2(0.5f, 0), new Vector2(300, 90), new Vector2(280, 72), 26);

            // game over
            var gHost = new GameObject("GameOver", typeof(RectTransform)); gHost.transform.SetParent(m, false);
            var go = gHost.AddComponent<GameOverManager>();
            var gp = Stretch("GameOverPanel", gHost.transform);
            Pic(gp, "ui_vignette", new Color(0.25f, 0, 0.02f, 0.95f), false, true);
            Pic(Stretch("Dim", gp), "ui_white", new Color(0, 0, 0, 0.55f), false);
            go.panel = Group(gp);
            var gf = FramePanel(gp, "Frame", new Vector2(900, 680), new Color(1f, 0.75f, 0.75f));
            go.titleText = Txt(gf, "Title", "GAME OVER", 100, CrimsonC, new Vector2(0.5f, 1), new Vector2(0, -95), new Vector2(860, 120));
            go.titleText.fontStyle = FontStyle.Bold;
            var goo = go.titleText.gameObject.AddComponent<Outline>(); goo.effectColor = new Color(0.1f, 0f, 0f); goo.effectDistance = new Vector2(3, -3);
            Divider(gf, new Vector2(0.5f, 1), new Vector2(0, -170), 600);
            go.messageText = Txt(gf, "Message", "", 30, Parch, new Vector2(0.5f, 1), new Vector2(0, -225), new Vector2(820, 50), TextAnchor.MiddleCenter, false, true, FontStyle.Italic);
            go.scoreText = Txt(gf, "Score", "", 40, Gold, new Vector2(0.5f, 1), new Vector2(0, -330), new Vector2(820, 110));
            go.bestText = Txt(gf, "Best", "", 26, Parch, new Vector2(0.5f, 1), new Vector2(0, -425), new Vector2(820, 40));
            go.retryButton = Btn(gf, "Retry", "RETRY", new Vector2(0.5f, 0), new Vector2(-280, 85), new Vector2(260, 72), 26);
            go.mainMenuButton = Btn(gf, "MainMenu", "MAIN MENU", new Vector2(0.5f, 0), new Vector2(0, 85), new Vector2(260, 72), 26);
            go.exitButton = Btn(gf, "Exit", "EXIT", new Vector2(0.5f, 0), new Vector2(280, 85), new Vector2(260, 72), 26);

            gm.pauseMenu = pm; gm.victoryPanel = vm; gm.gameOverPanel = go;
        }
    }
}
