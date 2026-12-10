using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

namespace Ovion
{
    /// <summary>
    /// Screen to socket/unsocket gems into equipment slots and the weapon slot.
    /// Opened from inventory or via [G] hotkey.
    /// </summary>
    public sealed class GemSocketScreen : UIWindow, IBuildable
    {
        private static readonly string[] SlotKeys = { "Head", "Body", "Legs", "Accessory", "Weapon" };

        private UIManager _ui;
        private PlayerCharacter _player;
        private RectTransform _slotList;
        private RectTransform _gemList;
        private string _selectedSlot;
        private Text _hintLabel, _statLabel;

        public void Build(UIManager ui)
        {
            _ui = ui;
            var body = WindowFrame.Create(this, "Gem Socketing", new Vector2(1100, 680), ui);

            // Left: equipment slot list
            var leftPanel = UIFactory.Panel(body, "Slots", UIFactory.PanelLight, false);
            leftPanel.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0), new Vector2(360, 0));
            UIFactory.Label(leftPanel.transform, "L1", "Equipment Slots", 22, TextAnchor.UpperCenter, UIFactory.Gold)
                .rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(320, 30));
            _slotList = UIFactory.ScrollList(leftPanel.transform, "SlotList", out _);
            ((RectTransform)_slotList.parent.parent).Stretch(8, 8, 46, 8);

            // Right: gem inventory list
            var rightPanel = UIFactory.Panel(body, "Gems", UIFactory.PanelLight, false);
            rightPanel.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 0), new Vector2(360, 0));
            UIFactory.Label(rightPanel.transform, "L2", "Your Gems", 22, TextAnchor.UpperCenter, UIFactory.Gold)
                .rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(320, 30));
            _gemList = UIFactory.ScrollList(rightPanel.transform, "GemList", out _);
            ((RectTransform)_gemList.parent.parent).Stretch(8, 8, 46, 8);

            // Centre: stat summary
            _statLabel = UIFactory.Label(body, "Stats", "", 20, TextAnchor.UpperCenter, UIFactory.TextColor);
            _statLabel.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(320, 180));

            _hintLabel = UIFactory.Label(body, "Hint",
                "Select a slot → then click a gem to socket it\nRight-click socketed slot to remove gem",
                18, TextAnchor.LowerCenter, UIFactory.TextDim);
            _hintLabel.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(700, 36));
        }

        public void Bind(PlayerCharacter player) => _player = player;

        public override void Open() { base.Open(); _selectedSlot = null; Refresh(); }

        public override void Refresh()
        {
            if (_player == null) return;
            var sockets = GemSocketSystem.Instance;
            var db = ContentDatabase.Active;
            UIFactory.Clear(_slotList);

            // Equipment slots
            foreach (var key in SlotKeys)
            {
                string k = key;
                string gemId = sockets?.GetGem(k);
                string gemName = gemId != null ? (db?.ItemName(gemId) ?? gemId) : "(empty)";
                bool selected = k == _selectedSlot;
                var row = UIFactory.Button(_slotList, k, "",
                    () => { _selectedSlot = k; Refresh(); }, 20,
                    selected ? new Color(0.16f, 0.38f, 0.8f, 0.97f) : UIFactory.PanelLight);
                UIFactory.Layout(row, 62);
                var t = UIFactory.ButtonText(row);
                t.alignment = TextAnchor.MiddleLeft;
                t.rectTransform.Stretch(10, 10, 2, 2);
                string gemColor = gemId != null ? "#ffd966" : "#606070";
                t.text = $"<b>{k}</b>  <color={gemColor}>{gemName}</color>";

                // Unsocket button if gem present
                if (gemId != null)
                {
                    var unsocketBtn = UIFactory.Button(row.transform, $"rm_{k}", "✕",
                        () => { sockets?.Unsocket(k); Refresh(); }, 18, new Color(0.5f, 0.1f, 0.1f));
                    ((RectTransform)unsocketBtn.transform).Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f),
                        new Vector2(-6, 0), new Vector2(44, 44));
                }
            }

            // Gem list from inventory
            UIFactory.Clear(_gemList);
            if (_player != null)
            {
                var inv = _player.Inventory.Inventory;
                bool anyGem = false;
                for (int i = 0; i < inv.Size; i++)
                {
                    var stack = inv[i];
                    if (stack.IsEmpty || !GemBonusTable.IsGem(stack.itemId)) continue;
                    anyGem = true;
                    int idx = i;
                    string gid = stack.itemId;
                    var row = UIFactory.Button(_gemList, $"gem_{i}", "", () => SocketGem(gid, idx), 20,
                        _selectedSlot != null ? UIFactory.PanelLight : new Color(0.2f, 0.2f, 0.25f, 0.9f));
                    UIFactory.Layout(row, 60);
                    var t = UIFactory.ButtonText(row);
                    t.alignment = TextAnchor.MiddleLeft;
                    t.rectTransform.Stretch(10, 10, 2, 2);
                    var b = GemBonusTable.Get(gid);
                    var bonuses = new System.Text.StringBuilder();
                    if (b.bonusHp     > 0) bonuses.Append($" +{b.bonusHp:0}HP");
                    if (b.bonusMana   > 0) bonuses.Append($" +{b.bonusMana:0}MP");
                    if (b.bonusArmor  > 0) bonuses.Append($" +{b.bonusArmor:0}Arm");
                    if (b.bonusDamage > 0) bonuses.Append($" +{b.bonusDamage:0}Dmg");
                    if (b.elementDamage > 0) bonuses.Append($" +{b.elementDamage:0}{b.elementType}");
                    t.text = $"<b>{db?.ItemName(gid) ?? gid}</b> x{stack.count} <color=#9aa0c8>{bonuses}</color>";
                }
                if (!anyGem)
                {
                    var empty = UIFactory.Label(_gemList, "none", "No gems in inventory", 20, TextAnchor.MiddleCenter, UIFactory.TextDim);
                    UIFactory.Layout(empty, 50);
                }
            }

            // Stat summary
            if (sockets != null)
            {
                float hp   = sockets.TotalBonusHp()     + (GemBuff.Instance != null ? GemBuff.Instance.BonusHp : 0f);
                float mp   = sockets.TotalBonusMana()   + (GemBuff.Instance != null ? GemBuff.Instance.BonusMana : 0f);
                float arm  = sockets.TotalBonusArmor()  + (GemBuff.Instance != null ? GemBuff.Instance.BonusArmor : 0f);
                float dmg  = sockets.TotalBonusDamage() + (GemBuff.Instance != null ? GemBuff.Instance.BonusDamage : 0f);
                string buff = GemBuff.Instance != null && GemBuff.Instance.IsActive
                    ? $"\n<color=#ffd966>Shrine Buff: {GemBuff.Instance.Remaining:0}s</color>" : "";
                _statLabel.text = $"<b>Gem Bonuses</b>\n+{hp:0} HP  +{mp:0} Mana\n+{arm:0} Armor  +{dmg:0} Damage{buff}";
            }
        }

        private void SocketGem(string gemId, int invSlot)
        {
            if (_selectedSlot == null)
            {
                GameEvents.Notify("Select an equipment slot first.", GameEvents.WarnColor);
                return;
            }
            var sockets = GemSocketSystem.Instance;
            if (sockets == null || _player == null) return;

            // Remove old gem if any → return to inventory
            string old = sockets.GetGem(_selectedSlot);
            if (old != null) _player.Inventory.Inventory.Add(old, 1);

            // Consume gem from inventory
            _player.Inventory.Inventory.RemoveAt(invSlot, 1);
            sockets.Socket(_selectedSlot, gemId);
            Refresh();
        }
    }
}
