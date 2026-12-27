using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Ovion
{
    /// <summary>
    /// In-game HUD: vital bars (health, stamina, mana, hunger, thirst), temperature, clock/biome/weather,
    /// hotbar, active spell with cooldown, crosshair, interaction prompts, target health and damage flash.
    /// Bars update every frame (cheap fill changes); texts refresh at 5 Hz to avoid string garbage.
    /// </summary>
    public sealed class HUD : MonoBehaviour
    {
        private GameSession _session;
        private PlayerCharacter _player;

        private Image _hp, _st, _mp, _food, _water;
        private Text _hpT, _stT, _mpT, _foodT, _waterT, _temp, _status, _heroLv;
        private Text _clock, _biome, _prompt, _prompt2, _fps, _hint;
        private GameObject _promptBg, _heldBg, _fpsBg;
        private readonly List<ItemSlotView> _hotbar = new List<ItemSlotView>();
        private Text _hotbarName;
        private Image _spellIcon, _spellCooldown, _spellArt, _spellRing;
        private SpellDefinition _shownSpell;
        private Text _spellGlyph, _spellName, _spellInfo;
        private GameObject _targetRoot;
        private Image _targetFill;
        private Text _targetName;
        private Image _damageFlash, _crosshair, _crosshairRing;
        private float _textTimer;
        private float _flash;
        private int _fpsFrames;
        private float _fpsTime;
        private readonly StringBuilder _sb = new StringBuilder(64);

        public static HUD Create(RectTransform root)
        {
            var rt = UIFactory.Rect("HUD", root).Stretch();
            var hud = rt.gameObject.AddComponent<HUD>();
            hud.Build();
            return hud;
        }

        private void Build()
        {
            _damageFlash = UIFactory.Image(transform, "DamageFlash", new Color(1f, 0.1f, 0.2f, 0f), UIFactory.Soft);
            _damageFlash.rectTransform.Stretch(-400, -400, -300, -300);
            _damageFlash.type = Image.Type.Simple;

            // Hero portrait medallion (top-left) + magic/hero level badge.
            var portraitBack = UIFactory.Image(transform, "Portrait", new Color(0.03f, 0.048f, 0.105f, 0.96f), UIFactory.Circle);
            portraitBack.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -22), new Vector2(110, 110));
            var portraitMask = UIFactory.Image(portraitBack.transform, "Mask", Color.white, UIFactory.Circle);
            portraitMask.rectTransform.Stretch(4, 4, 4, 4);
            portraitMask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var portrait = UIFactory.Image(portraitMask.transform, "Face", Color.white, ItemIcons.Portrait());
            portrait.rectTransform.Stretch(-5, -5, -8, -2);
            var portraitRing = UIFactory.Image(transform, "PortraitRing", new Color(UIFactory.Glow.r, UIFactory.Glow.g, UIFactory.Glow.b, 0.65f), UIFactory.Soft);
            portraitRing.rectTransform.Place(new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(75, -77), new Vector2(138, 138));
            portraitRing.transform.SetSiblingIndex(portraitBack.transform.GetSiblingIndex());
            var lvBadge = UIFactory.Pill(transform, "HeroLevel", new Color(0.04f, 0.07f, 0.16f, 0.94f));
            lvBadge.rectTransform.Place(new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(75, -132), new Vector2(74, 24));
            _heroLv = UIFactory.Label(lvBadge.transform, "Text", "Hero", 13, TextAnchor.MiddleCenter, UIFactory.Gold);
            _heroLv.rectTransform.Stretch();
            _heroLv.fontStyle = FontStyle.Bold;

            var vit = UIFactory.Panel(transform, "Vitals");
            vit.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(142, -20), new Vector2(380, 218));
            _hp = Row(vit.transform, 0, "HP", new Color(0.96f, 0.30f, 0.42f), out _hpT);
            _st = Row(vit.transform, 1, "ST", new Color(0.42f, 0.92f, 0.52f), out _stT);
            _mp = Row(vit.transform, 2, "MP", new Color(0.34f, 0.68f, 1f), out _mpT);
            _food = Row(vit.transform, 3, "Food", new Color(0.98f, 0.68f, 0.32f), out _foodT);
            _water = Row(vit.transform, 4, "Water", new Color(0.36f, 0.88f, 1f), out _waterT);
            _temp = UIFactory.Label(vit.transform, "Temp", "", 17, TextAnchor.MiddleLeft, UIFactory.TextDim);
            _temp.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -184), new Vector2(356, 26));
            _status = UIFactory.Label(transform, "Status", "", 19, TextAnchor.UpperLeft, UIFactory.Gold);
            _status.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(144, -244), new Vector2(500, 56));

            // Clock / biome (top-right).
            var info = UIFactory.Panel(transform, "Info");
            info.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-20, -20), new Vector2(330, 86));
            _clock = UIFactory.Label(info.transform, "Clock", "", 26, TextAnchor.MiddleRight, UIFactory.Gold);
            _clock.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -8), new Vector2(300, 36));
            _biome = UIFactory.Label(info.transform, "Biome", "", 18, TextAnchor.MiddleRight, UIFactory.TextDim);
            _biome.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -46), new Vector2(300, 30));

            // Minimap with compass bezel, main quest tracker and compact FPS badge below it.
            var mm = MiniMap.Create(transform, 194f);
            ((RectTransform)mm.transform).Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-88, -124), new Vector2(194, 194));
            var quest = QuestTracker.Create(transform);
            ((RectTransform)quest.transform).Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-20, -358), new Vector2(330, 102));
            var fpsPill = UIFactory.Pill(transform, "FPSPill");
            fpsPill.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-20, -470), new Vector2(106, 28));
            _fpsBg = fpsPill.gameObject;
            _fps = UIFactory.Label(fpsPill.transform, "FPS", "", 16, TextAnchor.MiddleCenter, UIFactory.Good);
            _fps.rectTransform.Stretch();
            _fps.fontStyle = FontStyle.Bold;
            _fpsBg.SetActive(false);

            // Crisp dark-halo reticle crosshair + readable pill prompts.
            var crossBg = UIFactory.Image(transform, "CrosshairHalo", new Color(0f, 0f, 0.04f, 0.65f), UIFactory.Circle);
            crossBg.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(11, 11));
            _crosshair = UIFactory.Image(transform, "Crosshair", new Color(1f, 1f, 1f, 0.92f), UIFactory.Circle);
            _crosshair.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6, 6));
            _crosshairRing = UIFactory.Image(_crosshair.transform, "Ring", new Color(1f, 1f, 1f, 0.28f), UIFactory.Soft);
            _crosshairRing.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(20, 20));
            var pPill = UIFactory.Pill(transform, "PromptPill");
            pPill.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0, -34), new Vector2(440, 38));
            _promptBg = pPill.gameObject;
            _prompt = UIFactory.Label(pPill.transform, "Prompt", "", 22, TextAnchor.MiddleCenter, Color.white);
            _prompt.rectTransform.Stretch(16, 16, 2, 2);
            _prompt.fontStyle = FontStyle.Bold;
            _promptBg.SetActive(false);
            _prompt2 = UIFactory.Label(transform, "Prompt2", "", 19, TextAnchor.MiddleCenter, UIFactory.TextDim);
            _prompt2.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0, -78), new Vector2(960, 28));

            // Target health (top-centre).
            var target = UIFactory.Panel(transform, "Target");
            target.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(420, 64));
            _targetRoot = target.gameObject;
            _targetName = UIFactory.Label(target.transform, "Name", "", 20, TextAnchor.MiddleCenter, UIFactory.Gold);
            _targetName.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -4), new Vector2(400, 28));
            _targetFill = UIFactory.Bar(target.transform, "Bar", new Color(1f, 0.35f, 0.45f), out _, 14);
            _targetFill.transform.parent.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(380, 16));
            _targetRoot.SetActive(false);

            // Hotbar (bottom-centre).
            var hb = UIFactory.Panel(transform, "Hotbar");
            float slot = 78f;
            hb.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(PlayerInventory.HotbarSize * (slot + 8) + 16, slot + 20));
            for (int i = 0; i < PlayerInventory.HotbarSize; i++)
            {
                int index = i;
                var v = ItemSlotView.Create(hb.transform, "Slot" + i, slot, s => _player?.Inventory.Select(index));
                ((RectTransform)v.transform).Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12 + i * (slot + 8), 0), new Vector2(slot, slot));
                v.KeyHint.text = (i + 1).ToString();
                v.Index = i;
                _hotbar.Add(v);
            }
            var heldPill = UIFactory.Pill(transform, "HeldPill");
            heldPill.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 124), new Vector2(320, 30));
            _heldBg = heldPill.gameObject;
            _hotbarName = UIFactory.Label(heldPill.transform, "HeldName", "", 19, TextAnchor.MiddleCenter, UIFactory.Gold);
            _hotbarName.rectTransform.Stretch(12, 12, 2, 2);
            _hotbarName.fontStyle = FontStyle.Bold;
            _heldBg.SetActive(false);

            // Active spell (bottom-right).
            var sp = UIFactory.Panel(transform, "Spell");
            sp.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-20, 18), new Vector2(340, 110));
            _spellIcon = UIFactory.Image(sp.transform, "Icon", new Color(0.04f, 0.07f, 0.18f, 1f), UIFactory.Circle);
            _spellIcon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(82, 82));
            _spellArt = UIFactory.Image(_spellIcon.transform, "Art", Color.white);
            _spellArt.rectTransform.Stretch(6, 6, 6, 6);
            _spellArt.preserveAspect = true;
            _spellRing = UIFactory.Image(_spellIcon.transform, "Ring", Color.white, UIFactory.Soft);
            _spellRing.rectTransform.Stretch(-14, -14, -14, -14);
            _spellRing.transform.SetAsFirstSibling();
            _spellGlyph = UIFactory.Label(_spellIcon.transform, "Glyph", "", 30, TextAnchor.MiddleCenter, Color.white);
            _spellGlyph.rectTransform.Stretch();
            _spellGlyph.fontStyle = FontStyle.Bold;
            _spellCooldown = UIFactory.Image(_spellIcon.transform, "Cooldown", new Color(0.02f, 0.02f, 0.1f, 0.72f), UIFactory.Circle);
            _spellCooldown.rectTransform.Stretch();
            _spellCooldown.type = Image.Type.Filled;
            _spellCooldown.fillMethod = Image.FillMethod.Radial360;
            _spellCooldown.fillOrigin = (int)Image.Origin360.Top;
            _spellCooldown.fillClockwise = false;
            _spellName = UIFactory.Label(sp.transform, "Name", "", 22, TextAnchor.UpperLeft, UIFactory.Gold);
            _spellName.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(110, -10), new Vector2(220, 30));
            _spellInfo = UIFactory.Label(sp.transform, "Info", "", 16, TextAnchor.UpperLeft, UIFactory.TextDim);
            _spellInfo.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(110, -40), new Vector2(225, 70));

            var hintPill = UIFactory.Pill(transform, "HintPill");
            hintPill.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(20, 18), new Vector2(560, 32));
            _hint = UIFactory.Label(hintPill.transform, "Hint", "Tab Inv  •  C Craft  •  K Spells  •  M Map  •  F Use  •  Esc Menu", 15, TextAnchor.MiddleCenter, new Color(0.92f, 0.94f, 1f, 0.92f));
            _hint.rectTransform.Stretch(12, 12, 2, 2);
            if (TouchInput.Enabled) hintPill.gameObject.SetActive(false); // keyboard hints; the touch buttons are labelled

            GameEvents.PlayerDamaged += OnDamaged;
        }

        private void OnDestroy() => GameEvents.PlayerDamaged -= OnDamaged;

        private Image Row(Transform parent, int index, string label, Color color, out Text value)
        {
            float y = -14 - index * 34;
            var l = UIFactory.Label(parent, label, label, 18, TextAnchor.MiddleLeft, color);
            l.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, y), new Vector2(70, 26));
            l.fontStyle = FontStyle.Bold;
            var fill = UIFactory.Bar(parent, label + "Bar", color, out value, 22);
            fill.transform.parent.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(84, y), new Vector2(280, 24));
            return fill;
        }

        public void Bind(GameSession session)
        {
            _session = session;
            _player = session != null ? session.Player : null;
            for (int i = 0; i < _hotbar.Count; i++) _hotbar[i].Set(ItemStack.Empty, null);
        }

        private void OnDamaged(float amount)
        {
            _flash = Mathf.Clamp01(_flash + amount / 25f + 0.25f);
        }

        private void Update()
        {
            if (_player == null || _session == null || !_session.Ready) return;
            var st = _player.Vitals.Stats;
            _hp.fillAmount = st.Health.Normalized;
            _st.fillAmount = st.Stamina.Normalized;
            _mp.fillAmount = st.Mana.Normalized;
            _food.fillAmount = st.Hunger.Normalized;
            _water.fillAmount = st.Thirst.Normalized;

            if (_flash > 0f)
            {
                _flash = Mathf.Max(0f, _flash - Time.unscaledDeltaTime * 1.5f);
            }
            float lowHp = st.Health.Normalized < 0.25f ? 0.25f + Mathf.Sin(Time.time * 5f) * 0.1f : 0f;
            _damageFlash.color = new Color(1f, 0.1f, 0.2f, Mathf.Max(_flash * 0.6f, lowHp));

            // Hotbar
            var inv = _player.Inventory;
            for (int i = 0; i < _hotbar.Count; i++)
            {
                var stack = inv.Inventory[i];
                _hotbar[i].Set(stack, inv.Resolve(stack.itemId));
                _hotbar[i].SetHighlight(i == inv.SelectedSlot);
            }

            // Spell cooldown radial.
            var spell = _player.Magic.ActiveSpell;
            if (spell != null)
            {
                if (spell != _shownSpell)
                {
                    _shownSpell = spell;
                    _spellArt.sprite = ItemIcons.GetSpell(spell);
                    var g = spell.primaryColor;
                    _spellRing.color = new Color(g.r, g.g, g.b, 0.6f);
                }
                _spellCooldown.fillAmount = _player.Magic.Caster.CooldownNormalized(spell);
            }

            // Target.
            var target = _player.Interaction.TargetCreature as Creature;
            bool showTarget = target != null && target.IsAlive;
            if (_targetRoot.activeSelf != showTarget) _targetRoot.SetActive(showTarget);
            if (showTarget) _targetFill.fillAmount = target.Health / target.MaxHealth;

            bool activeReticle = (BuildingSystem.Instance != null && BuildingSystem.Instance.IsPlacing)
                || _player.Interaction.TargetCreature != null
                || !string.IsNullOrEmpty(_player.Interaction.Prompt);
            var rc = activeReticle ? UIFactory.Gold : new Color(1f, 1f, 1f, 0.92f);
            _crosshair.color = rc;
            if (_crosshairRing != null) _crosshairRing.color = new Color(rc.r, rc.g, rc.b, activeReticle ? 0.55f : 0.25f);

            _fpsFrames++;
            _fpsTime += Time.unscaledDeltaTime;
            _textTimer -= Time.unscaledDeltaTime;
            if (_textTimer <= 0f)
            {
                _textTimer = 0.2f;
                RefreshTexts(st, spell, showTarget ? target : null);
            }
        }

        private void RefreshTexts(SurvivalStats st, SpellDefinition spell, Creature target)
        {
            _hpT.text = $"{Mathf.CeilToInt(st.Health.Current)} / {Mathf.CeilToInt(st.Health.Max)}";
            _stT.text = $"{Mathf.CeilToInt(st.Stamina.Current)} / {Mathf.CeilToInt(st.Stamina.Max)}";
            _mpT.text = $"{Mathf.FloorToInt(st.Mana.Current)} / {Mathf.CeilToInt(st.Mana.Max)}";
            _foodT.text = $"{Mathf.CeilToInt(st.Hunger.Current)}%";
            _waterT.text = $"{Mathf.CeilToInt(st.Thirst.Current)}%";
            var v = _player.Vitals;
            string tempColor = st.IsCold ? "#8fd0ff" : (st.IsHot ? "#ffb070" : "#c8cce8");
            _temp.text = $"<color={tempColor}>Air {v.AirTemperature:0}°C  (felt {st.FeltTemperature:0}°C)  •  Body {st.BodyTemperature:0.0}°C</color>";

            _sb.Clear();
            if (v.Status.HasShield) _sb.Append($"<color=#9fd4ff>Shield {v.Status.ShieldAmount:0}</color>   ");
            if (v.Status.IsBurning) _sb.Append("<color=#ff9a50>Burning!</color>   ");
            if (v.Status.SpeedMultiplier < 0.99f) _sb.Append("<color=#a0e8ff>Slowed</color>   ");
            if (st.IsCold) _sb.Append("<color=#8fd0ff>Freezing – find warmth!</color>   ");
            if (st.IsHot) _sb.Append("<color=#ffb070>Overheating</color>   ");
            if (st.Hunger.IsEmpty) _sb.Append("<color=#ff6070>Starving!</color>   ");
            if (st.Thirst.IsEmpty) _sb.Append("<color=#ff6070>Dehydrated!</color>   ");
            if (_player.Controller.IsSwimming) _sb.Append("<color=#7fd8ff>Swimming</color>   ");
            _status.text = _sb.ToString();

            var dn = _session.DayNight;
            _clock.text = dn != null ? dn.ClockText : "";
            string weather = _session.Weather != null ? _session.Weather.Current.ToString() : "";
            _biome.text = $"{WorldGenerator.BiomeName(_session.CurrentBiome)}  •  {weather}";

            string pr = _player.Interaction.Prompt;
            _prompt.text = pr;
            if (_promptBg != null) _promptBg.SetActive(!string.IsNullOrEmpty(pr));
            _prompt2.text = _player.Interaction.SecondaryPrompt;

            var held = _player.Inventory.SelectedItem;
            string heldTxt = held != null ? held.displayName + (held.IsConsumable ? "  [F] use" : (held.IsEquippable ? "  [F] equip" : "")) : "";
            _hotbarName.text = heldTxt;
            if (_heldBg != null) _heldBg.SetActive(!string.IsNullOrEmpty(heldTxt));

            if (spell != null)
            {
                int lvl = _player.Magic.Book.GetLevel(spell.id);
                _spellGlyph.text = string.Empty;
                _spellName.text = $"{spell.displayName}  Lv {lvl}";
                float cd = _player.Magic.Caster.CooldownRemaining(spell.id);
                _spellInfo.text = $"{spell.GetManaCost(lvl):0} MP" + (cd > 0f ? $"  •  {cd:0.0}s" : "  •  ready") + "\n[RMB] cast   [Q] next spell";
                if (_heroLv != null) _heroLv.text = $"Lv {Mathf.Max(1, lvl)}";
            }
            if (target != null) _targetName.text = $"{target.Definition.displayName}  {Mathf.CeilToInt(target.Health)}/{Mathf.CeilToInt(target.MaxHealth)}";

            bool showFps = GameBootstrap.Instance != null && GameBootstrap.Instance.Settings.showFps;
            if (_fpsBg != null && _fpsBg.activeSelf != showFps) _fpsBg.SetActive(showFps);
            if (showFps && _fpsTime > 0.5f)
            {
                _fps.text = $"{_fpsFrames / _fpsTime:0} FPS";
                _fpsFrames = 0;
                _fpsTime = 0f;
            }
            else if (!showFps) { _fps.text = ""; _fpsFrames = 0; _fpsTime = 0f; }
        }
    }

    /// <summary>Stacked, fading toast pills (left side of the screen) with a crisp accent stripe.</summary>
    public sealed class NotificationFeed : MonoBehaviour
    {
        private struct Entry
        {
            public RectTransform root;
            public CanvasGroup group;
            public Image accent;
            public Text text;
            public float age;
        }

        private readonly List<Entry> _entries = new List<Entry>();
        private readonly Queue<Entry> _pool = new Queue<Entry>();
        private const int Max = 6;
        private const float Lifetime = 4.5f;

        public static NotificationFeed Create(RectTransform root)
        {
            var rt = UIFactory.Rect("Notifications", root).Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(20, 40), new Vector2(540, 280));
            var f = rt.gameObject.AddComponent<NotificationFeed>();
            GameEvents.Notification += f.Push;
            return f;
        }

        private void OnDestroy() => GameEvents.Notification -= Push;

        private void Push(string message, Color color)
        {
            Entry e;
            if (_entries.Count >= Max)
            {
                e = _entries[0];
                _entries.RemoveAt(0);
            }
            else if (_pool.Count > 0) e = _pool.Dequeue();
            else
            {
                var bg = UIFactory.Pill(transform, "Note", new Color(0.025f, 0.045f, 0.105f, 0.86f));
                bg.rectTransform.anchorMin = bg.rectTransform.anchorMax = new Vector2(0, 0);
                bg.rectTransform.pivot = new Vector2(0, 0);
                bg.rectTransform.sizeDelta = new Vector2(380, 36);
                var cg = bg.gameObject.AddComponent<CanvasGroup>();
                var bar = UIFactory.Image(bg.transform, "Accent", UIFactory.Gold, UIFactory.RoundedSmall);
                bar.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(6, 0), new Vector2(5, 22));
                var t = UIFactory.Label(bg.transform, "Text", "", 19, TextAnchor.MiddleLeft, Color.white);
                t.rectTransform.Stretch(18, 12, 2, 2);
                t.fontStyle = FontStyle.Bold;
                e = new Entry { root = bg.rectTransform, group = cg, accent = bar, text = t };
            }
            e.root.gameObject.SetActive(true);
            e.text.text = message;
            e.text.color = Color.Lerp(Color.white, color, 0.35f);
            e.accent.color = color;
            e.group.alpha = 1f;
            e.age = 0f;
            _entries.Add(e);
            Layout();
        }

        private void Layout()
        {
            for (int i = 0; i < _entries.Count; i++)
                _entries[i].root.anchoredPosition = new Vector2(0, (_entries.Count - 1 - i) * 42);
        }

        private void Update()
        {
            bool changed = false;
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                var e = _entries[i];
                e.age += Time.unscaledDeltaTime;
                e.group.alpha = Mathf.Clamp01((Lifetime - e.age) / 0.8f);
                _entries[i] = e;
                if (e.age > Lifetime)
                {
                    e.root.gameObject.SetActive(false);
                    _pool.Enqueue(e);
                    _entries.RemoveAt(i);
                    changed = true;
                }
            }
            if (changed) Layout();
        }
    }

    /// <summary>Pooled floating damage numbers projected from world space.</summary>
    public sealed class DamageNumbers : MonoBehaviour
    {
        private static DamageNumbers _instance;
        private struct Number
        {
            public Text text;
            public Vector3 world;
            public float age;
        }

        private readonly List<Number> _live = new List<Number>();
        private readonly Stack<Text> _pool = new Stack<Text>();
        private RectTransform _rt;

        public static void Create(RectTransform root)
        {
            var rt = UIFactory.Rect("DamageNumbers", root).Stretch();
            _instance = rt.gameObject.AddComponent<DamageNumbers>();
            _instance._rt = rt;
        }

        public static void Show(Vector3 world, float amount, DamageType type)
        {
            if (_instance == null || amount < 0.5f) return;
            _instance.Spawn(world, amount, type);
        }

        private static Color ColorFor(DamageType t)
        {
            switch (t)
            {
                case DamageType.Fire: return new Color(1f, 0.6f, 0.25f);
                case DamageType.Ice: case DamageType.Water: return new Color(0.6f, 0.9f, 1f);
                case DamageType.Lightning: return new Color(1f, 1f, 0.55f);
                case DamageType.Dark: return new Color(0.85f, 0.5f, 1f);
                case DamageType.Earth: return new Color(0.95f, 0.8f, 0.5f);
                case DamageType.Wind: return new Color(0.7f, 1f, 0.8f);
                default: return Color.white;
            }
        }

        private void Spawn(Vector3 world, float amount, DamageType type)
        {
            Text t = _pool.Count > 0 ? _pool.Pop() : UIFactory.Label(transform, "Dmg", "", 30, TextAnchor.MiddleCenter);
            t.rectTransform.sizeDelta = new Vector2(160, 40);
            t.gameObject.SetActive(true);
            t.text = Mathf.CeilToInt(amount).ToString();
            t.color = ColorFor(type);
            t.fontStyle = FontStyle.Bold;
            _live.Add(new Number { text = t, world = world + Random.insideUnitSphere * 0.3f, age = 0f });
        }

        private void LateUpdate()
        {
            var cam = GameBootstrap.Instance != null ? GameBootstrap.Instance.MainCamera : Camera.main;
            for (int i = _live.Count - 1; i >= 0; i--)
            {
                var n = _live[i];
                n.age += Time.deltaTime;
                if (n.age > 1f || cam == null)
                {
                    n.text.gameObject.SetActive(false);
                    _pool.Push(n.text);
                    _live.RemoveAt(i);
                    continue;
                }
                Vector3 sp = cam.WorldToScreenPoint(n.world + Vector3.up * n.age * 1.2f);
                if (sp.z < 0f) n.text.enabled = false;
                else
                {
                    n.text.enabled = true;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(_rt, sp, null, out var local);
                    n.text.rectTransform.anchoredPosition = local;
                    n.text.rectTransform.anchorMin = n.text.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                    var c = n.text.color;
                    c.a = 1f - n.age;
                    n.text.color = c;
                    n.text.rectTransform.localScale = Vector3.one * (1f + (1f - n.age) * 0.3f);
                }
                _live[i] = n;
            }
        }
    }
}
