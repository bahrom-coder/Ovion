using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Ovion
{
    /// <summary>
    /// Inventory + equipment screen. Click a slot to select it, click another to move/merge/swap.
    /// Buttons act on the selected item (use, equip, drop). Equipment slots unequip on click.
    /// </summary>
    public sealed class InventoryScreen : UIWindow, IBuildable
    {
        private UIManager _ui;
        private PlayerCharacter _player;
        private readonly List<ItemSlotView> _slots = new List<ItemSlotView>();
        private readonly Dictionary<EquipSlot, ItemSlotView> _equip = new Dictionary<EquipSlot, ItemSlotView>();
        private int _selected = -1;
        private Text _details, _stats;
        private Button _use, _equipBtn, _drop1, _dropAll;

        public void Build(UIManager ui)
        {
            _ui = ui;
            var body = WindowFrame.Create(this, "Inventory & Equipment", new Vector2(1240, 760), ui);
            float s = 82f, gap = 8f;
            var grid = UIFactory.Rect("Grid", body).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -10), new Vector2(8 * (s + gap), 4 * (s + gap) + 40));
            var hbLabel = UIFactory.Label(grid, "HotbarLabel", "Hotbar (1-8)", 18, TextAnchor.MiddleLeft, UIFactory.Gold);
            hbLabel.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(300, 24));
            for (int i = 0; i < PlayerInventory.InventorySize; i++)
            {
                int row = i / 8, col = i % 8;
                var v = ItemSlotView.Create(grid, "Slot" + i, s, OnSlotClicked);
                float y = -28 - row * (s + gap) - (row > 0 ? 14 : 0);
                ((RectTransform)v.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(col * (s + gap), y), new Vector2(s, s));
                v.Index = i;
                if (i < PlayerInventory.HotbarSize) v.KeyHint.text = (i + 1).ToString();
                _slots.Add(v);
            }

            // Equipment column.
            var eq = UIFactory.Panel(body, "Equipment", UIFactory.PanelLight, false);
            eq.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-10, -10), new Vector2(480, 400));
            var eqTitle = UIFactory.Label(eq.transform, "Title", "Equipment", 24, TextAnchor.MiddleCenter, UIFactory.Gold);
            eqTitle.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(400, 34));
            int k = 0;
            foreach (var slot in Equipment.AllSlots)
            {
                var es = slot;
                var v = ItemSlotView.Create(eq.transform, slot.ToString(), 80, _ => OnEquipClicked(es));
                ((RectTransform)v.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -52 - k * 86), new Vector2(80, 80));
                var l = UIFactory.Label(eq.transform, slot + "Label", slot.ToString(), 20, TextAnchor.MiddleLeft, UIFactory.TextDim);
                l.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(114, -72 - k * 86), new Vector2(120, 40));
                _equip[slot] = v;
                k++;
            }
            _stats = UIFactory.Label(eq.transform, "Stats", "", 20, TextAnchor.UpperLeft);
            _stats.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(240, -60), new Vector2(230, 320));

            // Details + actions.
            var det = UIFactory.Panel(body, "Details", UIFactory.PanelLight, false);
            det.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(10, 10), new Vector2(1190, 170));
            _details = UIFactory.Label(det.transform, "Text", "", 21, TextAnchor.UpperLeft);
            _details.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -12), new Vector2(720, 150));
            _use = Action(det.transform, "Use / Eat", 0, () => { if (_selected >= 0) _player.Inventory.Consume(_selected, _player.Vitals); });
            _equipBtn = Action(det.transform, "Equip", 1, () => { if (_selected >= 0) _player.Inventory.EquipFromSlot(_selected); });
            _drop1 = Action(det.transform, "Drop 1", 2, () => { if (_selected >= 0) _player.Inventory.Drop(_selected, false); });
            _dropAll = Action(det.transform, "Drop All", 3, () => { if (_selected >= 0) _player.Inventory.Drop(_selected, true); });
            var hint = UIFactory.Label(body, "Hint", "Click an item, then click another slot to move / stack / swap it.", 18, TextAnchor.MiddleRight, UIFactory.TextDim);
            hint.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-20, 186), new Vector2(640, 30));
        }

        private Button Action(Transform parent, string text, int index, UnityEngine.Events.UnityAction a)
        {
            var b = UIFactory.Button(parent, text, text, () => { a(); Refresh(); }, 21);
            ((RectTransform)b.transform).Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-20 - (index % 2) * 210, -18 - (index / 2) * 70), new Vector2(196, 58));
            return b;
        }

        public void Bind(PlayerCharacter player)
        {
            if (_player != null && _player.Inventory != null)
            {
                _player.Inventory.Inventory.Changed -= OnChanged;
                _player.Inventory.Equipment.Changed -= OnChanged;
            }
            _player = player;
            _selected = -1;
            if (_player == null) return;
            _player.Inventory.Inventory.Changed += OnChanged;
            _player.Inventory.Equipment.Changed += OnChanged;
        }

        private void OnChanged()
        {
            if (IsOpen) Refresh();
        }

        private void OnSlotClicked(ItemSlotView v)
        {
            if (_player == null) return;
            var inv = _player.Inventory.Inventory;
            if (_selected < 0)
            {
                if (!inv[v.Index].IsEmpty) _selected = v.Index;
            }
            else if (_selected == v.Index) _selected = -1;
            else
            {
                inv.MoveOrMerge(_selected, v.Index);
                _selected = inv[v.Index].IsEmpty ? -1 : v.Index;
                AudioService.PlayUI("pickup", 0.3f);
            }
            Refresh();
        }

        private void OnEquipClicked(EquipSlot slot)
        {
            if (_player == null) return;
            // If an equippable item is selected for this slot, equip it; otherwise unequip.
            if (_selected >= 0)
            {
                var def = _player.Inventory.Resolve(_player.Inventory.Inventory[_selected].itemId);
                if (def != null && def.equipSlot == slot)
                {
                    _player.Inventory.EquipFromSlot(_selected);
                    _selected = -1;
                    Refresh();
                    return;
                }
            }
            _player.Inventory.Unequip(slot);
            Refresh();
        }

        public override void Refresh()
        {
            if (_player == null) return;
            var pi = _player.Inventory;
            int filledSlots = 0;
            for (int i = 0; i < _slots.Count; i++)
            {
                var stack = pi.Inventory[i];
                if (!stack.IsEmpty) filledSlots++;
                _slots[i].Set(stack, pi.Resolve(stack.itemId));
                _slots[i].SetHighlight(i == _selected);
            }
            foreach (var kv in _equip)
            {
                var stack = pi.Equipment.Get(kv.Key);
                kv.Value.Set(stack, pi.Resolve(stack.itemId));
            }
            var st = _player.Vitals.Stats;
            _stats.text = $"<color=#ffd773>Bag Space</color>  {filledSlots} / {_slots.Count}\n" +
                          $"<color=#ffd773>Armor</color>  {pi.Equipment.TotalArmor:0}\n" +
                          $"<color=#ffd773>Mitigation</color>  {100f - DamageMath.Mitigate(100f, DamageType.Physical, pi.Equipment.TotalArmor):0}%\n" +
                          $"<color=#ffd773>Max Mana</color>  {st.Mana.Max:0}\n" +
                          $"<color=#ffd773>Warmth</color>  +{_player.Vitals.Warmth:0}°C\n\n" +
                          $"<color=#b8c2e0>Click a slot to select.\nClick another to swap/stack.</color>";

            ItemDefinition def = null;
            ItemStack sel = ItemStack.Empty;
            if (_selected >= 0)
            {
                sel = pi.Inventory[_selected];
                def = pi.Resolve(sel.itemId);
                if (def == null) _selected = -1;
            }
            _use.interactable = def != null && def.IsConsumable;
            _equipBtn.interactable = def != null && def.IsEquippable;
            _drop1.interactable = _dropAll.interactable = def != null;
            if (def == null)
            {
                _details.text = "<color=#c8cce8>Select an item to see its details.</color>";
                return;
            }
            var sb = new System.Text.StringBuilder();
            sb.Append($"<size=26><color=#ffd773>{def.displayName}</color></size>   <color=#c8cce8>{def.category}  x{sel.count}</color>\n");
            sb.Append(def.description).Append('\n');
            if (def.HasDurability) sb.Append($"Durability {sel.durability}/{def.maxDurability}   ");
            if (def.toolType != ToolType.None) sb.Append($"{def.toolType} tier {def.toolTier}   Damage {def.weaponDamage:0}   ");
            if (def.armor > 0) sb.Append($"Armor {def.armor:0}   ");
            if (def.warmth > 0) sb.Append($"Warmth +{def.warmth:0}   ");
            if (def.restoreHealth != 0) sb.Append($"Health {def.restoreHealth:+0;-0}   ");
            if (def.restoreHunger != 0) sb.Append($"Hunger +{def.restoreHunger:0}   ");
            if (def.restoreThirst != 0) sb.Append($"Thirst +{def.restoreThirst:0}   ");
            if (def.restoreMana != 0) sb.Append($"Mana +{def.restoreMana:0}   ");
            if (def.bonusMaxMana != 0) sb.Append($"Max Mana +{def.bonusMaxMana:0}   ");
            if (def.IsPlaceable) sb.Append("Select it on the hotbar to build.");
            _details.text = sb.ToString();
        }

        public override void Close()
        {
            _selected = -1;
            base.Close();
        }
    }

    /// <summary>Recipe browser with categories, ingredient availability and station requirements.</summary>
    public sealed class CraftingScreen : UIWindow, IBuildable
    {
        private UIManager _ui;
        private PlayerCharacter _player;
        private RectTransform _list;
        private RecipeCategory? _category;
        private RecipeDefinition _selected;
        private Text _title, _desc, _ingredients, _status;
        private ItemSlotView _preview;
        private Button _craft, _craft5;
        private readonly List<Button> _tabs = new List<Button>();

        public void Build(UIManager ui)
        {
            _ui = ui;
            var body = WindowFrame.Create(this, "Crafting", new Vector2(1140, 720), ui);
            var tabs = UIFactory.Rect("Tabs", body).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0), new Vector2(1100, 50));
            var h = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 8;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = true;
            AddTab(tabs, "All", null);
            foreach (RecipeCategory c in System.Enum.GetValues(typeof(RecipeCategory))) AddTab(tabs, c.ToString(), c);

            _list = UIFactory.ScrollList(body, "Recipes", out _);
            ((RectTransform)_list.parent.parent).Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(470, 570));

            var det = UIFactory.Panel(body, "Details", UIFactory.PanelLight, false);
            det.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(610, 570));
            _preview = ItemSlotView.Create(det.transform, "Preview", 110, null);
            ((RectTransform)_preview.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -24), new Vector2(110, 110));
            _title = UIFactory.Label(det.transform, "Title", "", 30, TextAnchor.UpperLeft, UIFactory.Gold);
            _title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(156, -26), new Vector2(430, 40));
            _desc = UIFactory.Label(det.transform, "Desc", "", 20, TextAnchor.UpperLeft, UIFactory.TextDim);
            _desc.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(156, -70), new Vector2(430, 80));
            _ingredients = UIFactory.Label(det.transform, "Ingredients", "", 23, TextAnchor.UpperLeft);
            _ingredients.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -160), new Vector2(560, 220));
            _status = UIFactory.Label(det.transform, "Status", "", 22, TextAnchor.MiddleCenter, UIFactory.Gold);
            _status.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 100), new Vector2(560, 34));
            _craft = UIFactory.PrimaryButton(det.transform, "Craft", "Craft", () => DoCraft(1), 28);
            ((RectTransform)_craft.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-110, 24), new Vector2(240, 66));
            _craft5 = UIFactory.Button(det.transform, "Craft5", "Craft x5", () => DoCraft(5), 24);
            ((RectTransform)_craft5.transform).Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(150, 24), new Vector2(200, 66));
        }

        private void AddTab(Transform parent, string label, RecipeCategory? cat)
        {
            Button b = null;
            b = UIFactory.Button(parent, label, label, () =>
            {
                _category = cat;
                Refresh();
            }, 20);
            _tabs.Add(b);
        }

        // When opened from a station, only show that station's recipes
        private CraftingStation? _stationFilter;

        public void SetStation(CraftingStation station)
        {
            _stationFilter = station == CraftingStation.None ? (CraftingStation?)null : station;
        }

        public void Bind(PlayerCharacter player)
        {
            if (_player != null) _player.Inventory.Inventory.Changed -= OnChanged;
            _player = player;
            if (_player != null) _player.Inventory.Inventory.Changed += OnChanged;
        }

        private void OnChanged()
        {
            if (IsOpen) RefreshDetails();
        }

        private bool StationOk(RecipeDefinition r) => _player != null && CraftingSystem.StationAvailable(r.station, _player.transform.position);

        private void DoCraft(int times)
        {
            if (_selected == null || _player == null) return;
            var db = ContentDatabase.Active;
            CraftStatus last = CraftStatus.Success;
            int made = 0;
            for (int i = 0; i < times; i++)
            {
                last = CraftingSystem.TryCraft(_player.Inventory.Inventory, _selected, db.GetItem, StationOk(_selected));
                if (last != CraftStatus.Success) break;
                made++;
                NetworkSession.Record(PlayerCommandType.Craft, _selected.id, _player.transform.position);
            }
            if (made > 0)
            {
                AudioService.PlayUI("craft", 0.6f);
                GameEvents.Notify($"Crafted {db.ItemName(_selected.outputItemId)} x{made * _selected.outputCount}", GameEvents.GoodColor);
            }
            else
            {
                AudioService.PlayUI("cast_fail", 0.5f);
                GameEvents.Notify(CraftingSystem.Describe(last, _selected), GameEvents.WarnColor);
            }
            Refresh();
        }

        public override void Refresh()
        {
            var db = ContentDatabase.Active;
            if (db == null || _player == null) return;
            for (int i = 0; i < _tabs.Count; i++)
            {
                bool active = (i == 0 && _category == null) || (i > 0 && _category.HasValue && (int)_category.Value == i - 1);
                _tabs[i].GetComponent<Image>().color = active ? UIFactory.Primary : UIFactory.PanelLight;
                var gf = _tabs[i].transform.Find("GlowFrame");
                if (gf != null) gf.GetComponent<Image>().color = active ? new Color(UIFactory.Gold.r, UIFactory.Gold.g, UIFactory.Gold.b, 0.9f) : new Color(UIFactory.Glow.r, UIFactory.Glow.g, UIFactory.Glow.b, 0.3f);
                var tabTxt = UIFactory.ButtonText(_tabs[i]);
                if (tabTxt != null)
                {
                    tabTxt.color = active ? Color.white : UIFactory.TextDim;
                    tabTxt.fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
                }
            }
            UIFactory.Clear(_list);
            RecipeDefinition first = null;
            bool selectedVisible = false;
            foreach (var r in db.recipes)
            {
                if (r == null || (_category.HasValue && r.category != _category.Value)) continue;
                if (_stationFilter.HasValue && r.station != _stationFilter.Value) continue;
                var item = db.GetItem(r.outputItemId);
                if (item == null) continue;
                if (first == null) first = r;
                if (r == _selected) selectedVisible = true;
                var recipe = r;
                bool can = CraftingSystem.HasIngredients(_player.Inventory.Inventory, r) && StationOk(r);
                bool sel = r == _selected;
                var row = UIFactory.Button(_list, r.id, "", () =>
                {
                    _selected = recipe;
                    Refresh();
                }, 20, sel ? UIFactory.SlotSelected : UIFactory.PanelLight);
                var rgf = row.transform.Find("GlowFrame");
                if (rgf != null) rgf.GetComponent<Image>().color = sel ? new Color(UIFactory.Gold.r, UIFactory.Gold.g, UIFactory.Gold.b, 0.85f) : new Color(UIFactory.Glow.r, UIFactory.Glow.g, UIFactory.Glow.b, 0.25f);
                UIFactory.Layout(row, 68);
                var t = UIFactory.ButtonText(row);
                t.alignment = TextAnchor.MiddleLeft;
                t.rectTransform.Stretch(84, 10, 2, 2);
                string station = r.station != CraftingStation.None ? $"  <size=16><color=#ffb070>[{r.station}]</color></size>" : "";
                t.text = $"{item.displayName}{(r.outputCount > 1 ? " x" + r.outputCount : "")}{station}\n<size=16><color={(can ? "#8dffa6" : "#9aa0c8")}>{(can ? "Ready to craft" : "Missing materials")}</color></size>";
                var icon = ItemSlotView.Create(row.transform, "Icon", 56, null);
                ((RectTransform)icon.transform).Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(56, 56));
                icon.Set(new ItemStack(item.id, 1), item);
                icon.Button.interactable = false;
                icon.Frame.raycastTarget = false;
            }
            if (!selectedVisible) _selected = first;
            RefreshDetails();
        }

        private void RefreshDetails()
        {
            var db = ContentDatabase.Active;
            if (_selected == null || db == null)
            {
                _title.text = "Nothing to craft";
                _desc.text = _ingredients.text = _status.text = "";
                _craft.interactable = _craft5.interactable = false;
                _preview.Set(ItemStack.Empty, null);
                return;
            }
            var item = db.GetItem(_selected.outputItemId);
            if (item == null) { _selected = null; RefreshDetails(); return; }
            _preview.Set(new ItemStack(item.id, _selected.outputCount), item);
            _title.text = item.displayName + (_selected.outputCount > 1 ? $" x{_selected.outputCount}" : "");
            _desc.text = item.description;
            var sb = new System.Text.StringBuilder("<color=#ffd773>Requires:</color>\n");
            foreach (var ing in _selected.ingredients)
            {
                int have = _player.Inventory.Inventory.CountOf(ing.itemId);
                string color = have >= ing.count ? "#8dffa6" : "#ff7b8a";
                sb.Append($"  <color={color}>{db.ItemName(ing.itemId)}   {have} / {ing.count}</color>\n");
            }
            if (_selected.station != CraftingStation.None)
                sb.Append($"\n<color={(StationOk(_selected) ? "#8dffa6" : "#ffb070")}>Station: {_selected.station} {(StationOk(_selected) ? "(nearby)" : "(stand close to one)")}</color>");
            _ingredients.text = sb.ToString();
            var status = CraftingSystem.Check(_player.Inventory.Inventory, _selected, db.GetItem, StationOk(_selected));
            _craft.interactable = status == CraftStatus.Success;
            _craft5.interactable = status == CraftStatus.Success && CraftingSystem.MaxCraftable(_player.Inventory.Inventory, _selected) >= 2;
            _status.text = status == CraftStatus.Success ? $"Can craft {CraftingSystem.MaxCraftable(_player.Inventory.Inventory, _selected)}" : CraftingSystem.Describe(status, _selected);
        }
    }

    /// <summary>Spellbook: every learned spell with level, XP, costs and a button to make it active.</summary>
    public sealed class SpellScreen : UIWindow, IBuildable
    {
        private UIManager _ui;
        private PlayerCharacter _player;
        private RectTransform _grid;

        public void Build(UIManager ui)
        {
            _ui = ui;
            var body = WindowFrame.Create(this, "Spellbook", new Vector2(1280, 820), ui);
            _grid = UIFactory.Rect("Grid", body).Stretch(0, 0, 0, 30);
            var g = _grid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(612, 128);
            g.spacing = new Vector2(12, 10);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 2;
            var hint = UIFactory.Label(body, "Hint", "Spells gain XP when cast and when they deal damage. [Q] cycles spells in the field, [RMB] casts.", 18, TextAnchor.LowerCenter, UIFactory.TextDim);
            hint.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(1200, 26));
        }

        public void Bind(PlayerCharacter player)
        {
            if (_player != null) _player.Magic.Book.Changed -= OnChanged;
            _player = player;
            if (_player != null) _player.Magic.Book.Changed += OnChanged;
        }

        private void OnChanged()
        {
            if (IsOpen) Refresh();
        }

        public override void Refresh()
        {
            var db = ContentDatabase.Active;
            if (db == null || _player == null) return;
            UIFactory.Clear(_grid);
            var magic = _player.Magic;
            foreach (var id in magic.Book.LearnedIds)
            {
                var s = db.GetSpell(id);
                if (s == null) continue;
                bool active = magic.ActiveSpellId == id;
                var card = UIFactory.Panel(_grid, id, active ? UIFactory.SlotSelected : UIFactory.PanelLight, true);
                var cgf = card.transform.Find("GlowFrame");
                if (cgf != null) cgf.GetComponent<Image>().color = active ? new Color(UIFactory.Gold.r, UIFactory.Gold.g, UIFactory.Gold.b, 0.88f) : new Color(UIFactory.Glow.r, UIFactory.Glow.g, UIFactory.Glow.b, 0.26f);
                var icon = UIFactory.Image(card.transform, "Icon", new Color(0.03f, 0.055f, 0.14f, 1f), UIFactory.Circle);
                icon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(92, 92));
                var ringGlow = UIFactory.Image(icon.transform, "Glow", new Color(s.primaryColor.r, s.primaryColor.g, s.primaryColor.b, active ? 0.55f : 0.28f), UIFactory.Soft);
                ringGlow.rectTransform.Stretch(-10, -10, -10, -10);
                ringGlow.transform.SetAsFirstSibling();
                var art = UIFactory.Image(icon.transform, "Art", Color.white, ItemIcons.GetSpell(s));
                art.rectTransform.Stretch(6, 6, 6, 6);
                art.preserveAspect = true;
                int lvl = magic.Book.GetLevel(id);
                var title = UIFactory.Label(card.transform, "Name", $"{s.displayName}   <size=18><color=#c8cce8>{s.category} • Lv {lvl}/{s.maxLevel}</color></size>", 25, TextAnchor.UpperLeft, UIFactory.Gold);
                title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(120, -8), new Vector2(470, 34));
                var desc = UIFactory.Label(card.transform, "Desc", s.description, 16, TextAnchor.UpperLeft, UIFactory.TextDim);
                desc.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(120, -40), new Vector2(330, 44));
                string dmg = s.baseDamage > 0 ? $"Dmg {s.GetDamage(lvl):0}  •  " : "";
                var stats = UIFactory.Label(card.transform, "Stats", $"{dmg}{s.GetManaCost(lvl):0} MP  •  CD {s.GetCooldown(lvl):0.0}s  •  {s.delivery}", 16, TextAnchor.UpperLeft);
                stats.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(120, 30), new Vector2(360, 24));
                var xp = UIFactory.Bar(card.transform, "XP", UIFactory.Sakura, out var xpText, 14);
                xp.transform.parent.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(120, 8), new Vector2(330, 16));
                float need = SpellBook.XpForNextLevel(lvl);
                bool max = lvl >= s.maxLevel;
                xp.fillAmount = max ? 1f : Mathf.Clamp01(magic.Book.GetXp(id) / need);
                xpText.text = max ? "MAX" : $"{magic.Book.GetXp(id):0} / {need:0} XP";
                var sel = UIFactory.Button(card.transform, "Select", active ? "Active" : "Select", () =>
                {
                    _player.Magic.SetActiveSpell(id);
                    Refresh();
                }, 20, active ? new Color(0.55f, 0.45f, 0.2f, 0.95f) : UIFactory.Primary);
                ((RectTransform)sel.transform).Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-14, -12), new Vector2(120, 52));
            }
        }
    }
}
