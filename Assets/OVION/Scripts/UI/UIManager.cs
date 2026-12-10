using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace Ovion
{
    /// <summary>Base class for full-screen/centered UI windows.</summary>
    public abstract class UIWindow : MonoBehaviour
    {
        public bool IsOpen => gameObject.activeSelf;
        /// <summary>Whether gameplay input is blocked (and the cursor freed) while open.</summary>
        public virtual bool BlocksGameplay => true;
        public virtual void Open() { gameObject.SetActive(true); Refresh(); }
        public virtual void Close() => gameObject.SetActive(false);
        public virtual void Refresh() { }
    }

    /// <summary>
    /// Owns the canvas and every screen, routes menu hotkeys (Esc, Tab/I, C, K), and keeps cursor
    /// lock / gameplay input in sync with which windows are open.
    /// </summary>
    public sealed class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }
        public Canvas Canvas { get; private set; }
        public RectTransform Root { get; private set; }

        private GameBootstrap _boot;
        private MainMenuScreen _mainMenu;
        private LoadingScreen _loading;
        private HUD _hud;
        private InventoryScreen _inventory;
        private CraftingScreen _crafting;
        private SpellScreen _spells;
        private PauseScreen _pause;
        private SettingsScreen _settings;
        private SaveLoadScreen _saveLoad;
        private DeathScreen _death;
        private NotificationFeed _notifications;
        private MerchantScreen _merchant;
        private ChestScreen _chest;
        private GemSocketScreen _gemSocket;
        private SkillTreeScreen   _skillTree;
        private MultiplayerScreen  _multiplayer;
        private WorldMapScreen     _worldMap;
        private StatsScreen        _stats;
        private AchievementScreen  _achievements;
        private BestiaryScreen     _bestiary;
        private EnchantingScreen   _enchanting;
        private readonly List<UIWindow> _gameWindows = new List<UIWindow>();

        public void Initialize(GameBootstrap boot)
        {
            Instance = this;
            _boot = boot;
            Canvas = gameObject.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder = 10;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            // Phones are wider than 16:9: match height so the HUD keeps its vertical layout and gains width.
            scaler.matchWidthOrHeight = TouchInput.Enabled ? 1f : 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            Root = (RectTransform)transform;
            EnsureEventSystem();

            DamageNumbers.Create(Root);
            _hud = HUD.Create(Root);
            // Behind the HUD so hotbar slots still get taps; above the world-space damage numbers.
            var touch = TouchControls.Create(Root, _hud.gameObject);
            touch.transform.SetSiblingIndex(_hud.transform.GetSiblingIndex());
            _notifications = NotificationFeed.Create(Root);
            _inventory = Window<InventoryScreen>("Inventory");
            _crafting = Window<CraftingScreen>("Crafting");
            _spells = Window<SpellScreen>("Spellbook");
            _merchant = Window<MerchantScreen>("Merchant");
            _chest = Window<ChestScreen>("Chest");
            _gemSocket  = Window<GemSocketScreen>("GemSocket");
            _skillTree   = Window<SkillTreeScreen>("SkillTree");
            _multiplayer  = Window<MultiplayerScreen>("Multiplayer");
            _worldMap     = Window<WorldMapScreen>("WorldMap");
            _stats        = Window<StatsScreen>("Stats");
            _achievements = Window<AchievementScreen>("Achievements");
            _bestiary     = Window<BestiaryScreen>("Bestiary");
            _enchanting   = Window<EnchantingScreen>("Enchanting");
            _gameWindows.AddRange(new UIWindow[] { _inventory, _crafting, _spells, _merchant, _chest,
                _gemSocket, _skillTree, _multiplayer, _worldMap, _stats, _achievements,
                _bestiary, _enchanting });
            _death = Window<DeathScreen>("Death");
            _pause = Window<PauseScreen>("Pause");
            _saveLoad = Window<SaveLoadScreen>("SaveLoad");
            _settings = Window<SettingsScreen>("Settings");
            _mainMenu = Window<MainMenuScreen>("MainMenu");
            _loading = Window<LoadingScreen>("Loading");
            foreach (var w in new UIWindow[] { _inventory, _crafting, _spells, _merchant, _chest, _gemSocket,
                _skillTree, _multiplayer, _worldMap, _stats, _achievements, _bestiary, _enchanting, _death, _pause, _saveLoad, _settings, _mainMenu, _loading })
                w.gameObject.SetActive(false);
            _hud.gameObject.SetActive(false);

            // Always-visible HUD overlays
            var minimapHud = gameObject.AddComponent<MinimapHUD>();
            minimapHud.Build(this);
            var statusHud = gameObject.AddComponent<StatusEffectsHUD>();
            statusHud.Build(this);
        }

        private T Window<T>(string name) where T : UIWindow
        {
            var rt = UIFactory.Rect(name, Root).Stretch();
            var w = rt.gameObject.AddComponent<T>();
            (w as IBuildable)?.Build(this);
            return w;
        }

        private static void EnsureEventSystem()
        {
            // The editor's design preview builds the UI in Edit mode, where no input is needed.
            if (!Application.isPlaying || EventSystem.current != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            go.AddComponent<InputSystemUIInputModule>();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
            DontDestroyOnLoad(go);
        }

        public GameBootstrap Boot => _boot;
        public PlayerCharacter Player => GameSession.Instance != null ? GameSession.Instance.Player : null;

        // ------------------------------------------------------------------ Screen routing
        public void ShowMainMenu()
        {
            CloseAll();
            _hud.gameObject.SetActive(false);
            _loading.Close();
            _mainMenu.Open();
        }

        public void ShowLoading(float progress, string message)
        {
            _mainMenu.Close();
            CloseAll();
            _hud.gameObject.SetActive(false);
            if (!_loading.IsOpen) _loading.Open();
            _loading.SetProgress(progress, message);
        }

        public void ShowGameplay(GameSession session)
        {
            _loading.Close();
            _mainMenu.Close();
            CloseAll();
            _hud.Bind(session);
            _hud.gameObject.SetActive(true);
            _inventory.Bind(session.Player);
            _crafting.Bind(session.Player);
            _spells.Bind(session.Player);
            _merchant.Bind(session.Player);
            _chest.Bind(session.Player);
            _gemSocket.Bind(session.Player);
            SyncInput();
        }

        public void ShowDeath()
        {
            CloseAll();
            _death.Open();
            SyncInput();
        }

        public void HideDeath()
        {
            _death.Close();
            SyncInput();
        }

        public void OpenCrafting() => Toggle(_crafting, true);

        public void OpenCraftingAtStation(CraftingStation station)
        {
            _crafting.SetStation(station);
            Toggle(_crafting, true);
        }

        public void OpenMerchantScreen(NPC npc)
        {
            _merchant.SetNPC(npc);
            Toggle(_merchant, true);
        }

        public void OpenChest(ChestStorage chest)
        {
            if (chest == null) return;
            _chest.SetChest(chest);
            Toggle(_chest, true);
        }

        public void OpenGemSocket() => Toggle(_gemSocket, true);

        /// <summary>Opens the merchant trade window for the given NPC.</summary>
        public void OpenMerchant(NPC npc) => OpenMerchantScreen(npc);

        /// <summary>Opens a game window by name (inventory, crafting, spells); used by the -ovion-open flag.</summary>
        public void OpenByName(string name)
        {
            switch ((name ?? "").ToLowerInvariant())
            {
                case "inventory": Toggle(_inventory, true); break;
                case "crafting": Toggle(_crafting, true); break;
                case "spells": Toggle(_spells, true); break;
                case "settings": OpenSettings(null); break;
            }
        }

        public void OpenSettings(UIWindow returnTo)
        {
            _settings.ReturnTo = returnTo;
            returnTo?.Close();
            _settings.Open();
        }

        public void OpenSaveLoad(bool allowSave, UIWindow returnTo)
        {
            _saveLoad.AllowSave = allowSave;
            _saveLoad.ReturnTo = returnTo;
            returnTo?.Close();
            _saveLoad.Open();
        }

        public void CloseSubWindow(UIWindow w, UIWindow returnTo)
        {
            w.Close();
            if (returnTo != null) returnTo.Open();
            SyncInput();
        }

        public void ClosePause()
        {
            _pause.Close();
            _settings.Close();
            _saveLoad.Close();
            _boot.SetPaused(false);
            SyncInput();
        }

        private void Toggle(UIWindow w, bool forceOpen = false)
        {
            bool open = forceOpen || !w.IsOpen;
            foreach (var g in _gameWindows) if (g != w) g.Close();
            if (open) w.Open(); else w.Close();
            AudioService.PlayUI("ui_click", 0.4f);
            SyncInput();
        }

        private void CloseAll()
        {
            foreach (var g in _gameWindows) g.Close();
            _pause.Close();
            _settings.Close();
            _saveLoad.Close();
            _death.Close();
        }

        /// <summary>Recomputes cursor lock and gameplay input from open windows.</summary>
        public void SyncInput()
        {
            if (_boot == null) return;
            bool playing = _boot.State == GameState.Playing || _boot.State == GameState.Paused;
            if (!playing) return;
            bool blocked = _pause.IsOpen || _settings.IsOpen || _saveLoad.IsOpen || _death.IsOpen;
            foreach (var g in _gameWindows) blocked |= g.IsOpen && g.BlocksGameplay;
            _boot.SetGameplayInput(!blocked);
        }

        private void Update()
        {
            if (_boot == null) return;
            var state = _boot.State;
            if (state != GameState.Playing && state != GameState.Paused) return;
            if (_death.IsOpen) return;

            if (InputReader.UIPressed(GameAction.Pause))
            {
                if (_settings.IsOpen) CloseSubWindow(_settings, _settings.ReturnTo);
                else if (_saveLoad.IsOpen) CloseSubWindow(_saveLoad, _saveLoad.ReturnTo);
                else if (_pause.IsOpen) ClosePause();
                else
                {
                    bool anyOpen = false;
                    foreach (var g in _gameWindows) anyOpen |= g.IsOpen;
                    if (anyOpen)
                    {
                        foreach (var g in _gameWindows) g.Close();
                        SyncInput();
                    }
                    else
                    {
                        _pause.Open();
                        _boot.SetPaused(true);
                        SyncInput();
                    }
                }
                return;
            }
            if (_pause.IsOpen || _settings.IsOpen || _saveLoad.IsOpen) return;
            // Don't steal keys while typing in an input field.
            var sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (sel != null && sel.GetComponent<InputField>() != null) return;
            if (InputReader.UIPressed(GameAction.Inventory))  Toggle(_inventory);
            else if (InputReader.UIPressed(GameAction.Crafting))   Toggle(_crafting);
            else if (InputReader.UIPressed(GameAction.Spellbook))  Toggle(_spells);
            else if (InputReader.UIPressed(GameAction.GemSocket))  Toggle(_gemSocket);
            else if (InputReader.UIPressed(GameAction.SkillTree))    Toggle(_skillTree);
            else if (InputReader.UIPressed(GameAction.Multiplayer))  Toggle(_multiplayer);
            else if (InputReader.UIPressed(GameAction.WorldMap))     Toggle(_worldMap);
            else if (InputReader.UIPressed(GameAction.Stats))        Toggle(_stats);
            else if (InputReader.UIPressed(GameAction.Achievements)) Toggle(_achievements);
            else if (InputReader.UIPressed(GameAction.Bestiary))     Toggle(_bestiary);
            else if (InputReader.UIPressed(GameAction.Enchanting))   Toggle(_enchanting);
            else if (InputReader.UIPressed(GameAction.Creative))     CreativeMode.Toggle();
        }
    }

    /// <summary>Windows that construct their widgets when created.</summary>
    public interface IBuildable
    {
        void Build(UIManager ui);
    }

    /// <summary>Shared frame for centred windows: dimmed backdrop, panel, title and close button.</summary>
    public static class WindowFrame
    {
        public static RectTransform Create(UIWindow w, string title, Vector2 size, UIManager ui, bool closeButton = true, bool dim = true)
        {
            if (dim)
            {
                var back = UIFactory.Image(w.transform, "Backdrop", new Color(0.02f, 0.02f, 0.08f, 0.55f), null, true);
                back.rectTransform.Stretch();
            }
            var panel = UIFactory.Panel(w.transform, "Panel");
            panel.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            // Header as on the concept board: glowing emblem + left-aligned white title, a fading
            // blue rule underneath, and a plain close cross.
            var header = UIFactory.Rect("Header", panel.transform);
            header.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -8), new Vector2(size.x - 16, 54));
            var emblemGlow = UIFactory.Image(header, "EmblemGlow", new Color(UIFactory.Glow.r, UIFactory.Glow.g, UIFactory.Glow.b, 0.55f), UIFactory.Soft);
            emblemGlow.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(34, 0), new Vector2(64, 64));
            var emblem = UIFactory.Label(header, "Emblem", "◆", 26, TextAnchor.MiddleCenter, new Color(0.75f, 0.9f, 1f));
            emblem.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(34, 0), new Vector2(40, 40));
            var t = UIFactory.Label(header, "Title", title, 30, TextAnchor.MiddleLeft, UIFactory.TextColor);
            t.rectTransform.Stretch(62, 60, 0, 0);
            t.fontStyle = FontStyle.Bold;
            var rule = UIFactory.Image(header, "Rule", new Color(UIFactory.Glow.r, UIFactory.Glow.g, UIFactory.Glow.b, 0.7f), UIFactory.HGradient);
            rule.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0.5f), new Vector2(12, -4), new Vector2(size.x - 40, 2));
            if (closeButton)
            {
                var close = UIFactory.Button(header, "Close", "✕", () =>
                {
                    w.Close();
                    ui.SyncInput();
                }, 26, new Color(0f, 0f, 0f, 0f));
                var f = close.transform.Find("GlowFrame");
                if (f != null) UIFactory.DestroySafe(f.gameObject);
                UIFactory.ButtonText(close).color = UIFactory.TextDim;
                ((RectTransform)close.transform).Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-6, 0), new Vector2(44, 44));
            }
            var body = UIFactory.Rect("Body", panel.transform).Stretch(16, 16, 72, 16);
            return body;
        }
    }
}
