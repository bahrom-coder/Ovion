using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

namespace Ovion
{
    /// <summary>Chest inventory window. Left side: chest contents. Right side: player inventory.</summary>
    public sealed class ChestScreen : UIWindow, IBuildable
    {
        private UIManager _ui;
        private PlayerCharacter _player;
        private ChestStorage _chest;
        private RectTransform _chestList, _playerList;
        private Text _titleLabel;
        private int _selectedChest = -1, _selectedPlayer = -1;

        public void Build(UIManager ui)
        {
            _ui = ui;
            var body = WindowFrame.Create(this, "Chest", new Vector2(1200, 700), ui);

            _titleLabel = UIFactory.Label(body, "Title", "Chest", 28, TextAnchor.UpperCenter, UIFactory.Gold);
            _titleLabel.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(900, 36));

            // Chest panel (left)
            var chestPanel = UIFactory.Panel(body, "ChestPanel", UIFactory.PanelLight, false);
            chestPanel.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(575, 570));
            UIFactory.Label(chestPanel.transform, "ChestLabel", "Chest", 22, TextAnchor.UpperCenter, UIFactory.TextDim)
                .rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(500, 30));
            _chestList = UIFactory.ScrollList(chestPanel.transform, "ChestList", out _);
            ((RectTransform)_chestList.parent.parent).Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(6, 6), new Vector2(-6, 510));

            // Player panel (right)
            var playerPanel = UIFactory.Panel(body, "PlayerPanel", UIFactory.PanelLight, false);
            playerPanel.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(575, 570));
            UIFactory.Label(playerPanel.transform, "PlayerLabel", "Inventory", 22, TextAnchor.UpperCenter, UIFactory.TextDim)
                .rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(500, 30));
            _playerList = UIFactory.ScrollList(playerPanel.transform, "PlayerList", out _);
            ((RectTransform)_playerList.parent.parent).Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(6, 6), new Vector2(-6, 510));

            // Hint
            UIFactory.Label(body, "Hint", "Click item in chest → take  |  Click item in inventory → store", 18, TextAnchor.MiddleCenter, UIFactory.TextDim)
                .rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(900, 28));
        }

        public void Bind(PlayerCharacter player) => _player = player;

        public void SetChest(ChestStorage chest)
        {
            _chest = chest;
            _chest?.Open();
        }

        public override void Open() { base.Open(); Refresh(); }

        public override void Refresh()
        {
            if (_chest == null || _player == null) return;
            var db = ContentDatabase.Active;
            PopulateChest(db);
            PopulatePlayer(db);
        }

        private void PopulateChest(ContentDatabase db)
        {
            UIFactory.Clear(_chestList);
            for (int i = 0; i < _chest.Contents.Size; i++)
            {
                int idx = i;
                var stack = _chest.Contents[i];
                var row = UIFactory.Button(_chestList, $"c{i}", "", () => TakeFromChest(idx), 20, stack.IsEmpty ? new Color(0.1f, 0.12f, 0.18f, 0.8f) : UIFactory.PanelLight);
                UIFactory.Layout(row, 52);
                var t = UIFactory.ButtonText(row);
                t.alignment = TextAnchor.MiddleLeft;
                t.rectTransform.Stretch(10, 10, 2, 2);
                if (!stack.IsEmpty)
                    t.text = $"{db?.ItemName(stack.itemId) ?? stack.itemId} x{stack.count}";
            }
        }

        private void PopulatePlayer(ContentDatabase db)
        {
            UIFactory.Clear(_playerList);
            var inv = _player.Inventory.Inventory;
            for (int i = 0; i < inv.Size; i++)
            {
                int idx = i;
                var stack = inv[i];
                var row = UIFactory.Button(_playerList, $"p{i}", "", () => StoreInChest(idx), 20, stack.IsEmpty ? new Color(0.1f, 0.12f, 0.18f, 0.8f) : UIFactory.PanelLight);
                UIFactory.Layout(row, 52);
                var t = UIFactory.ButtonText(row);
                t.alignment = TextAnchor.MiddleLeft;
                t.rectTransform.Stretch(10, 10, 2, 2);
                if (!stack.IsEmpty)
                    t.text = $"{db?.ItemName(stack.itemId) ?? stack.itemId} x{stack.count}";
            }
        }

        private void TakeFromChest(int slot)
        {
            var stack = _chest.Contents[slot];
            if (stack.IsEmpty) return;
            int added = _player.Inventory.Inventory.Add(stack.itemId, stack.count);
            if (added > 0) _chest.Contents.RemoveAt(slot, added); // RemoveAt returns ItemStack, discard it
            AudioService.Play("pickup", transform.position, 0.5f, 1.1f);
            Refresh();
        }

        private void StoreInChest(int slot)
        {
            var stack = _player.Inventory.Inventory[slot];
            if (stack.IsEmpty) return;
            int added = _chest.Contents.Add(stack.itemId, stack.count);
            if (added > 0) _player.Inventory.Inventory.RemoveAt(slot, added);
            AudioService.Play("pickup", transform.position, 0.5f, 0.9f);
            Refresh();
        }
    }
}
