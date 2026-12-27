using System;
using UnityEngine;
using UnityEngine.UI;

namespace Ovion
{
    /// <summary>Animated floating sparkles behind the main menu.</summary>
    public sealed class MenuSparkles : MonoBehaviour
    {
        private RectTransform[] _items;
        private float[] _speed, _phase;

        public void Build(int count)
        {
            _items = new RectTransform[count];
            _speed = new float[count];
            _phase = new float[count];
            var rnd = new System.Random(7);
            for (int i = 0; i < count; i++)
            {
                Color c = i % 3 == 0 ? UIFactory.Sakura : (i % 3 == 1 ? UIFactory.Accent : UIFactory.Gold);
                c.a = 0.35f + (float)rnd.NextDouble() * 0.45f;
                var img = UIFactory.Image(transform, "Spark", c, UIFactory.Soft);
                float s = 6f + (float)rnd.NextDouble() * 22f;
                img.rectTransform.Place(new Vector2((float)rnd.NextDouble(), (float)rnd.NextDouble()), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(s, s));
                _items[i] = img.rectTransform;
                _speed[i] = 0.01f + (float)rnd.NextDouble() * 0.03f;
                _phase[i] = (float)rnd.NextDouble() * 10f;
            }
        }

        private void Update()
        {
            if (_items == null) return;
            float t = Time.unscaledTime;
            for (int i = 0; i < _items.Length; i++)
            {
                var a = _items[i].anchorMin;
                a.y += _speed[i] * Time.unscaledDeltaTime;
                if (a.y > 1.05f) a.y = -0.05f;
                a.x += Mathf.Sin(t * 0.5f + _phase[i]) * 0.0004f;
                _items[i].anchorMin = _items[i].anchorMax = a;
            }
        }
    }

    public sealed class MainMenuScreen : UIWindow, IBuildable
    {
        private UIManager _ui;
        private Button _continue;
        private GameObject _newGamePanel;
        private InputField _seed;
        private Text _version;

        public void Build(UIManager ui)
        {
            _ui = ui;
            // The live sky scene shows through on the right; a navy fade on the left carries the menu.
            var bg = UIFactory.Image(transform, "Background", new Color(0.02f, 0.04f, 0.12f, 0.92f), UIFactory.HGradient, true);
            bg.rectTransform.Stretch(0, 0, 0, 0);
            bg.rectTransform.anchorMax = new Vector2(0.75f, 1f);
            var tint = UIFactory.Image(transform, "Tint", new Color(0.12f, 0.08f, 0.35f, 0.25f), null, false);
            tint.rectTransform.Stretch();
            var glow = UIFactory.Image(transform, "Glow", new Color(1f, 0.55f, 0.8f, 0.16f), UIFactory.Soft);
            glow.rectTransform.Place(new Vector2(0.75f, 0.65f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 1100));
            var glow2 = UIFactory.Image(transform, "Glow2", new Color(0.4f, 0.6f, 1f, 0.3f), UIFactory.Soft);
            glow2.rectTransform.Place(new Vector2(0.17f, 0.78f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 500));
            var sparkles = UIFactory.Rect("Sparkles", transform).Stretch();
            sparkles.gameObject.AddComponent<MenuSparkles>().Build(46);

            // Logo: letter-spaced white wordmark with a violet-blue glow, star accent, and a small caps tagline.
            var titleGlow = UIFactory.Image(transform, "TitleGlow", new Color(0.4f, 0.45f, 1f, 0.45f), UIFactory.Soft);
            titleGlow.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(540, -205), new Vector2(1000, 300));
            var title = UIFactory.Label(transform, "Title", "O V I O N", 140, TextAnchor.MiddleCenter, Color.white);
            title.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(90, -110), new Vector2(900, 190));
            title.fontStyle = FontStyle.Bold;
            var outline = title.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.65f, 0.55f, 1f, 0.9f);
            outline.effectDistance = new Vector2(2, -2);
            var star = UIFactory.Image(transform, "Star", new Color(0.8f, 0.9f, 1f, 0.9f), UIFactory.Soft);
            star.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(540, -128), new Vector2(26, 220));
            var star2 = UIFactory.Image(transform, "Star2", new Color(0.8f, 0.9f, 1f, 0.9f), UIFactory.Soft);
            star2.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(540, -128), new Vector2(160, 18));
            var sub = UIFactory.Label(transform, "Subtitle", "OPEN WORLD  ·  SURVIVAL  ·  RPG", 26, TextAnchor.MiddleCenter, new Color(0.82f, 0.88f, 1f));
            sub.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(90, -296), new Vector2(900, 40));
            var tag = UIFactory.Label(transform, "Tagline", "Explore. Survive. Build. Your Own Story...", 24, TextAnchor.MiddleLeft, new Color(0.85f, 0.88f, 1f, 0.85f));
            tag.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(150, 110), new Vector2(900, 40));
            tag.fontStyle = FontStyle.Italic;

            var col = UIFactory.Rect("Buttons", transform).Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(150, -90), new Vector2(380, 430));
            UIFactory.VerticalLayout(col.gameObject, 14, new RectOffset(0, 0, 0, 0), TextAnchor.UpperLeft);
            _continue = MenuButton(col, "▶   Continue", () => { if (!_ui.Boot.ContinueGame()) GameEvents.Notify("No save found.", GameEvents.WarnColor); }, true);
            MenuButton(col, "✦   New Game", () => _newGamePanel.SetActive(!_newGamePanel.activeSelf));
            MenuButton(col, "❖   Load Game", () => _ui.OpenSaveLoad(false, this));
            MenuButton(col, "⚙   Settings", () => _ui.OpenSettings(this));
            MenuButton(col, "✕   Quit", () => _ui.Boot.Quit());

            // New game panel with seed input.
            var panel = UIFactory.Panel(transform, "NewGamePanel");
            panel.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(580, -40), new Vector2(560, 300));
            _newGamePanel = panel.gameObject;
            var h = UIFactory.Label(panel.transform, "Header", "Create a New World", 32, TextAnchor.MiddleCenter, UIFactory.Gold);
            h.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -20), new Vector2(520, 50));
            var l = UIFactory.Label(panel.transform, "SeedLabel", "World seed (text or number, empty = random):", 20, TextAnchor.MiddleLeft, UIFactory.TextDim);
            l.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -84), new Vector2(500, 30));
            _seed = UIFactory.InputField(panel.transform, "Seed", "e.g. sakura-dawn", "");
            ((RectTransform)_seed.transform).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -140), new Vector2(500, 56));
            var start = UIFactory.PrimaryButton(panel.transform, "Start", "Begin Adventure", () => _ui.Boot.StartNewGame(_seed.text), 26);
            ((RectTransform)start.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(110, 24), new Vector2(270, 62));
            var rnd = UIFactory.Button(panel.transform, "Random", "Random Seed", () => _seed.text = UnityEngine.Random.Range(10000, 99999999).ToString(), 22);
            ((RectTransform)rnd.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-150, 24), new Vector2(200, 62));
            _newGamePanel.SetActive(false);

            var helpBg = UIFactory.Pill(transform, "ControlsBg", new Color(0.02f, 0.035f, 0.09f, 0.78f));
            helpBg.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 20), new Vector2(1540, 62));
            var help = UIFactory.Label(helpBg.transform, "Controls",
                "WASD move · Mouse look · Shift sprint · Space jump · Ctrl crouch · E interact · LMB attack/gather/place · RMB cast · Q next spell\n" +
                "F use item · G drop · R rotate piece · X deconstruct · 1-8 hotbar · Tab inventory · C craft · K spells · M map · F5 quicksave · F9 quickload · Esc pause",
                17, TextAnchor.MiddleCenter, UIFactory.TextDim);
            help.rectTransform.Stretch(18, 18, 4, 4);
            _version = UIFactory.Label(transform, "Version", "OVION v" + OvionVersion.Game, 16, TextAnchor.LowerRight, UIFactory.TextDim);
            _version.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20, -16), new Vector2(400, 30));
        }

        private static Button MenuButton(Transform parent, string text, UnityEngine.Events.UnityAction action, bool primary = false)
        {
            Button b;
            if (primary) b = UIFactory.PrimaryButton(parent, text, text, action, 28);
            else
            {
                // Secondary entries are bare text rows, as on the concept board; the tint shows on hover.
                b = UIFactory.Button(parent, text, text, action, 28, new Color(0.1f, 0.18f, 0.4f, 0.0f));
                var f = b.transform.Find("GlowFrame");
                if (f != null) UIFactory.DestroySafe(f.gameObject);
                var colors = b.colors;
                colors.normalColor = new Color(1, 1, 1, 0f);
                colors.highlightedColor = Color.white;
                colors.pressedColor = new Color(0.8f, 0.8f, 0.9f, 1f);
                colors.selectedColor = new Color(1, 1, 1, 0f);
                colors.colorMultiplier = 1f;
                b.colors = colors;
                b.GetComponent<Image>().color = new Color(0.15f, 0.32f, 0.75f, 0.45f);
            }
            UIFactory.Layout(b, 64);
            var t = UIFactory.ButtonText(b);
            t.alignment = TextAnchor.MiddleLeft;
            t.rectTransform.Stretch(28, 6, 2, 2);
            return b;
        }

        public override bool BlocksGameplay => true;

        public override void Refresh()
        {
            _continue.interactable = SaveManager.MostRecentSlot() != null;
        }
    }

    public sealed class LoadingScreen : UIWindow, IBuildable
    {
        private Image _fill;
        private Text _message, _tip;
        private static readonly string[] Tips =
        {
            "Tip: Campfires keep monsters away, warm you up and let you cook and smelt.",
            "Tip: Stone tools are needed to mine iron veins and aether crystals.",
            "Tip: Every spell levels up as you use it – higher levels hit harder and cost less mana.",
            "Tip: Drink from rivers and lakes with E. Deserts will make you thirsty fast.",
            "Tip: Skeletons only rise at night, and they smoulder in the sun.",
            "Tip: Teleport onto the low floating island to find rare crystals.",
            "Tip: Crouch to sneak past enemies – they notice you later."
        };

        public void Build(UIManager ui)
        {
            var bg = UIFactory.Image(transform, "Background", new Color(0.1f, 0.09f, 0.22f), UIFactory.Gradient, true);
            bg.rectTransform.Stretch();
            var sparkles = UIFactory.Rect("Sparkles", transform).Stretch();
            sparkles.gameObject.AddComponent<MenuSparkles>().Build(30);
            var title = UIFactory.Label(transform, "Title", "OVION", 96, TextAnchor.MiddleCenter, Color.white);
            title.rectTransform.Place(new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800, 140));
            title.fontStyle = FontStyle.Bold;
            var o = title.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.55f, 0.35f, 0.95f, 0.9f);
            o.effectDistance = new Vector2(3, -3);
            _fill = UIFactory.Bar(transform, "Progress", UIFactory.Accent, out _message, 34);
            _fill.transform.parent.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.42f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 34));
            _tip = UIFactory.Label(transform, "Tip", "", 22, TextAnchor.MiddleCenter, UIFactory.TextDim);
            _tip.rectTransform.Place(new Vector2(0.5f, 0.34f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 40));
        }

        public override void Open()
        {
            base.Open();
            _tip.text = Tips[UnityEngine.Random.Range(0, Tips.Length)];
        }

        public void SetProgress(float p, string msg)
        {
            _fill.fillAmount = Mathf.Clamp01(p);
            _message.text = msg;
        }
    }

    public sealed class PauseScreen : UIWindow, IBuildable
    {
        private UIManager _ui;

        public void Build(UIManager ui)
        {
            _ui = ui;
            var body = WindowFrame.Create(this, "Paused", new Vector2(460, 560), ui, false);
            UIFactory.VerticalLayout(body.gameObject, 14, new RectOffset(30, 30, 16, 16));
            var resume = UIFactory.PrimaryButton(body, "Resume", "Resume", () => _ui.ClosePause(), 26);
            UIFactory.Layout(resume, 62);
            Add(body, "Save Game", () => _ui.OpenSaveLoad(true, this));
            Add(body, "Load Game", () => _ui.OpenSaveLoad(false, this));
            Add(body, "Settings", () => _ui.OpenSettings(this));
            Add(body, "Main Menu (autosaves)", () => _ui.Boot.ReturnToMenu(true));
            Add(body, "Quit Game", () => _ui.Boot.Quit());
        }

        private static void Add(Transform parent, string text, UnityEngine.Events.UnityAction a)
        {
            var b = UIFactory.Button(parent, text, text, a, 26);
            UIFactory.Layout(b, 62);
        }
    }

    public sealed class DeathScreen : UIWindow, IBuildable
    {
        private UIManager _ui;
        private Text _stats;

        public void Build(UIManager ui)
        {
            _ui = ui;
            var bg = UIFactory.Image(transform, "Backdrop", new Color(0.25f, 0.02f, 0.08f, 0.6f), null, true);
            bg.rectTransform.Stretch();
            var title = UIFactory.Label(transform, "Title", "You have fallen…", 72, TextAnchor.MiddleCenter, new Color(1f, 0.75f, 0.8f));
            title.rectTransform.Place(new Vector2(0.5f, 0.65f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200, 110));
            _stats = UIFactory.Label(transform, "Stats", "", 24, TextAnchor.MiddleCenter, UIFactory.TextDim);
            _stats.rectTransform.Place(new Vector2(0.5f, 0.53f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000, 80));
            var respawn = UIFactory.Button(transform, "Respawn", "Respawn", () =>
            {
                GameSession.Instance?.Respawn();
                _ui.HideDeath();
            }, 30, new Color(0.4f, 0.25f, 0.6f, 0.95f));
            ((RectTransform)respawn.transform).Place(new Vector2(0.5f, 0.4f), new Vector2(0.5f, 0.5f), new Vector2(-170, 0), new Vector2(300, 70));
            var load = UIFactory.Button(transform, "Load", "Load Last Save", () =>
            {
                if (!_ui.Boot.ContinueGame()) GameEvents.Notify("No save found.", GameEvents.WarnColor);
            }, 26);
            ((RectTransform)load.transform).Place(new Vector2(0.5f, 0.4f), new Vector2(0.5f, 0.5f), new Vector2(170, 0), new Vector2(300, 70));
        }

        public override void Refresh()
        {
            var s = GameSession.Instance;
            if (s == null) return;
            _stats.text = $"Day {s.DayNight.Day}  •  Enemies defeated: {s.Progress.enemiesDefeated}  •  Deaths: {s.Progress.deaths}\nYou will respawn at your nearest campfire or the world spawn. Your items are kept.";
        }
    }

    public sealed class SettingsScreen : UIWindow, IBuildable
    {
        public UIWindow ReturnTo { get; set; }
        private UIManager _ui;
        private GameSettings _s;
        private Slider _volume, _music, _sens, _fov, _view;
        private Text _volumeV, _musicV, _sensV, _fovV, _viewV;
        private Button _quality, _style, _invert, _fullscreen, _vsync, _fps;

        public void Build(UIManager ui)
        {
            _ui = ui;
            var body = WindowFrame.Create(this, "Settings", new Vector2(760, 840), ui, false);
            UIFactory.VerticalLayout(body.gameObject, 10, new RectOffset(24, 24, 10, 10));
            _volume = SliderRow(body, "Master Volume", 0f, 1f, false, out _volumeV);
            _music = SliderRow(body, "Music Volume", 0f, 1f, false, out _musicV);
            _sens = SliderRow(body, "Mouse Sensitivity", 0.1f, 4f, false, out _sensV);
            _fov = SliderRow(body, "Field of View", 50f, 95f, true, out _fovV);
            _view = SliderRow(body, "View Distance (chunks)", 2f, 6f, true, out _viewV);
            _quality = ToggleRow(body, "Graphics Quality", () => { _s.quality = (_s.quality + 1) % GraphicsQuality.Count; RefreshLabels(); });
            _style = ToggleRow(body, "Art Style", () => { _s.artStyle = (_s.artStyle + 1) % ArtStyle.Names.Length; RefreshLabels(); });
            _invert = ToggleRow(body, "Invert Mouse Y", () => { _s.invertY = !_s.invertY; RefreshLabels(); });
            _fullscreen = ToggleRow(body, "Fullscreen", () => { _s.fullscreen = !_s.fullscreen; RefreshLabels(); });
            _vsync = ToggleRow(body, "V-Sync", () => { _s.vsync = !_s.vsync; RefreshLabels(); });
            _fps = ToggleRow(body, "Show FPS", () => { _s.showFps = !_s.showFps; RefreshLabels(); });
            var row = UIFactory.Rect("Buttons", body);
            UIFactory.Layout(row, 64);
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 16;
            h.childForceExpandWidth = true;
            h.childControlWidth = true;
            h.childControlHeight = true;
            UIFactory.Button(row, "Apply", "Apply & Save", () =>
            {
                ReadSliders();
                _ui.Boot.SaveSettings();
                GameEvents.Notify("Settings saved.", GameEvents.GoodColor);
            }, 24, new Color(0.3f, 0.45f, 0.35f, 0.95f));
            UIFactory.Button(row, "Back", "Back", () =>
            {
                ReadSliders();
                _ui.Boot.SaveSettings();
                _ui.CloseSubWindow(this, ReturnTo);
            }, 24);
        }

        private Slider SliderRow(Transform parent, string label, float min, float max, bool whole, out Text valueText)
        {
            var row = UIFactory.Rect(label, parent);
            UIFactory.Layout(row, 50);
            var l = UIFactory.Label(row, "Label", label, 22);
            l.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(280, 40));
            var s = UIFactory.Slider(row, "Slider", min, max, min, whole, null);
            ((RectTransform)s.transform).Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(290, 0), new Vector2(300, 36));
            var v = UIFactory.Label(row, "Value", "", 22, TextAnchor.MiddleRight, UIFactory.Gold);
            v.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(90, 40));
            valueText = v;
            s.onValueChanged.AddListener(_ => { ReadSliders(); RefreshLabels(); });
            return s;
        }

        private Button ToggleRow(Transform parent, string label, UnityEngine.Events.UnityAction a)
        {
            var row = UIFactory.Rect(label, parent);
            UIFactory.Layout(row, 48);
            var l = UIFactory.Label(row, "Label", label, 22);
            l.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(320, 40));
            var b = UIFactory.Button(row, "Toggle", "", a, 22);
            ((RectTransform)b.transform).Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(220, 42));
            return b;
        }

        private bool _reading;

        private void ReadSliders()
        {
            if (_s == null || _reading) return;
            _s.masterVolume = _volume.value;
            _s.musicVolume = _music.value;
            AmbientAudio.MusicVolume = _s.musicVolume; // hear the change while dragging
            _s.mouseSensitivity = _sens.value;
            _s.fieldOfView = _fov.value;
            _s.viewDistanceChunks = Mathf.RoundToInt(_view.value);
        }

        public override void Refresh()
        {
            _s = _ui.Boot.Settings;
            _reading = true;
            _volume.value = _s.masterVolume;
            _music.value = _s.musicVolume;
            _sens.value = _s.mouseSensitivity;
            _fov.value = _s.fieldOfView;
            _view.value = _s.viewDistanceChunks;
            _reading = false;
            RefreshLabels();
        }

        private void RefreshLabels()
        {
            if (_s == null) return;
            _volumeV.text = Mathf.RoundToInt(_s.masterVolume * 100f) + "%";
            _musicV.text = Mathf.RoundToInt(_s.musicVolume * 100f) + "%";
            _sensV.text = _s.mouseSensitivity.ToString("0.00");
            _fovV.text = Mathf.RoundToInt(_s.fieldOfView) + "°";
            _viewV.text = _s.viewDistanceChunks + " (" + (_s.viewDistanceChunks * 64) + " m)";
            UIFactory.ButtonText(_quality).text = GameSettings.QualityNames[Mathf.Clamp(_s.quality, 0, GameSettings.QualityNames.Length - 1)];
            UIFactory.ButtonText(_style).text = ArtStyle.Names[Mathf.Clamp(_s.artStyle, 0, ArtStyle.Names.Length - 1)];
            UIFactory.ButtonText(_invert).text = _s.invertY ? "On" : "Off";
            UIFactory.ButtonText(_fullscreen).text = _s.fullscreen ? "On" : "Off";
            UIFactory.ButtonText(_vsync).text = _s.vsync ? "On" : "Off";
            UIFactory.ButtonText(_fps).text = _s.showFps ? "On" : "Off";
        }
    }

    public sealed class SaveLoadScreen : UIWindow, IBuildable
    {
        public UIWindow ReturnTo { get; set; }
        public bool AllowSave { get; set; }
        private UIManager _ui;
        private RectTransform _list;
        private Text _title;

        public void Build(UIManager ui)
        {
            _ui = ui;
            var body = WindowFrame.Create(this, "Save / Load", new Vector2(900, 640), ui, false);
            _title = transform.Find("Panel/Header/Title").GetComponent<Text>();
            _list = UIFactory.Rect("List", body).Stretch(0, 0, 0, 80);
            UIFactory.VerticalLayout(_list.gameObject, 12, new RectOffset(8, 8, 8, 8));
            var back = UIFactory.Button(body, "Back", "Back", () => _ui.CloseSubWindow(this, ReturnTo), 24);
            ((RectTransform)back.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 6), new Vector2(240, 60));
        }

        public override void Refresh()
        {
            bool canSave = AllowSave && GameSession.Instance != null && GameSession.Instance.Ready;
            _title.text = canSave ? "Save Game" : "Load Game";
            UIFactory.Clear(_list);
            AddRow(SaveManager.AutoSlot, "Autosave", false);
            foreach (var s in SaveManager.ManualSlots) AddRow(s, "Slot " + s.Substring(4), canSave);
        }

        private void AddRow(string slot, string label, bool canSave)
        {
            var info = SaveManager.GetInfo(slot);
            var row = UIFactory.Panel(_list, slot, UIFactory.PanelLight, false);
            UIFactory.Layout(row, 104);
            var name = UIFactory.Label(row.transform, "Name", label, 28, TextAnchor.UpperLeft, UIFactory.Gold);
            name.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -10), new Vector2(300, 40));
            string detail;
            if (!info.exists) detail = "Empty slot";
            else if (info.tooNew) detail = $"Saved by a newer version of OVION ({info.gameVersion}) – cannot be loaded here.\nSaving here keeps a backup of it.";
            else if (!info.loadable) detail = "Damaged save – it cannot be read.\nSaving here keeps a backup of it.";
            else
            {
                detail = $"Day {info.day}  {Mathf.FloorToInt(info.timeOfDay):00}:{Mathf.FloorToInt((info.timeOfDay % 1f) * 60f):00}   •   Seed: {info.seedText}   •   Played {UIFactory.FormatTime(info.playTimeSeconds)}\nSaved {info.lastWrite.ToLocalTime():yyyy-MM-dd HH:mm}";
                if (info.needsMigration) detail += "   •   V1 save (original is kept as a backup)";
            }
            var d = UIFactory.Label(row.transform, "Detail", detail, 19, TextAnchor.UpperLeft, UIFactory.TextDim);
            d.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -48), new Vector2(560, 56));
            float x = -12;
            if (info.exists)
            {
                var del = UIFactory.Button(row.transform, "Delete", "Delete", () => { SaveManager.Delete(slot); Refresh(); }, 20, new Color(0.5f, 0.2f, 0.3f, 0.95f));
                ((RectTransform)del.transform).Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(x, 0), new Vector2(100, 50));
                x -= 112;
                if (info.loadable)
                {
                    var load = UIFactory.Button(row.transform, "Load", "Load", () =>
                    {
                        _ui.ClosePause();
                        _ui.Boot.LoadGame(slot);
                    }, 22, new Color(0.3f, 0.35f, 0.65f, 0.95f));
                    ((RectTransform)load.transform).Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(x, 0), new Vector2(100, 50));
                    x -= 112;
                }
            }
            if (canSave)
            {
                var save = UIFactory.Button(row.transform, "Save", "Save", () =>
                {
                    GameSession.Instance?.SaveTo(slot);
                    Refresh();
                }, 22, new Color(0.3f, 0.5f, 0.38f, 0.95f));
                ((RectTransform)save.transform).Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(x, 0), new Vector2(100, 50));
            }
        }
    }
}
