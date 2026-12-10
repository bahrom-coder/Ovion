using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Ovion
{
    /// <summary>Buy/sell window shown when interacting with a Merchant NPC.</summary>
    public sealed class MerchantScreen : UIWindow, IBuildable
    {
        private UIManager _ui;
        private PlayerCharacter _player;
        private NPC _npc;
        private bool _isSellTab;

        private Text _titleLabel, _goldLabel, _detailsLabel;
        private RectTransform _buyList, _sellList;
        private RectTransform _buyPanel, _sellPanel;

        public void Build(UIManager ui)
        {
            _ui = ui;
            var body = WindowFrame.Create(this, "Merchant", new Vector2(1100, 700), ui);

            _titleLabel = UIFactory.Label(body, "NpcName", "Merchant", 28, TextAnchor.UpperCenter, UIFactory.Gold);
            _titleLabel.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(900, 36));

            _goldLabel = UIFactory.Label(body, "Gold", "Gold: 0", 24, TextAnchor.UpperRight, new Color(1f, 0.85f, 0.3f));
            _goldLabel.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -60), new Vector2(260, 36));

            // Tabs
            var buyTab = UIFactory.PrimaryButton(body, "BuyTab", "Buy", () => { _isSellTab = false; Refresh(); }, 24);
            ((RectTransform)buyTab.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -104), new Vector2(200, 46));
            var sellTab = UIFactory.Button(body, "SellTab", "Sell", () => { _isSellTab = true; Refresh(); }, 24);
            ((RectTransform)sellTab.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(228, -104), new Vector2(200, 46));

            // Buy panel
            _buyPanel = UIFactory.Rect("BuyPanel", body).Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 540));
            _buyList = UIFactory.ScrollList(_buyPanel, "BuyList", out _);
            ((RectTransform)_buyList.parent.parent).Stretch(0, 0, 0, 0);

            // Sell panel
            _sellPanel = UIFactory.Rect("SellPanel", body).Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 540));
            _sellList = UIFactory.ScrollList(_sellPanel, "SellList", out _);
            ((RectTransform)_sellList.parent.parent).Stretch(0, 0, 0, 0);

            _detailsLabel = UIFactory.Label(body, "Details", "", 20, TextAnchor.LowerLeft, UIFactory.TextDim);
            _detailsLabel.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(10, 10), new Vector2(-20, 32));
        }

        public void Bind(PlayerCharacter player) => _player = player;

        public void SetNPC(NPC npc)
        {
            _npc = npc;
            _isSellTab = false;
        }

        public override void Open()
        {
            base.Open();
            Refresh();
        }

        public override void Refresh()
        {
            if (_npc?.Definition == null) return;
            _titleLabel.text = _npc.Definition.displayName;
            _goldLabel.text = $"Gold: {(Currency.Instance != null ? Currency.Instance.Gold : 0)}";

            _buyPanel.gameObject.SetActive(!_isSellTab);
            _sellPanel.gameObject.SetActive(_isSellTab);

            var db = ContentDatabase.Active;
            if (!_isSellTab)
                PopulateBuy(db);
            else
                PopulateSell(db);
        }

        private void PopulateBuy(ContentDatabase db)
        {
            UIFactory.Clear(_buyList);
            if (_npc?.Definition == null) return;
            foreach (var ware in _npc.Definition.wares)
            {
                var w = ware;
                var item = db?.GetItem(w.itemId);
                if (item == null) continue;
                bool canAfford = Currency.Instance != null && Currency.Instance.CanAfford(w.price);
                var row = UIFactory.Button(_buyList, w.itemId, "", () => TryBuy(w), 20, canAfford ? UIFactory.PanelLight : new Color(0.3f, 0.15f, 0.15f, 0.95f));
                UIFactory.Layout(row, 60);
                var t = UIFactory.ButtonText(row);
                t.alignment = TextAnchor.MiddleLeft;
                t.rectTransform.Stretch(10, 10, 2, 2);
                int stock = w.stock < 0 ? 99 : w.stock;
                t.text = $"<b>{item.displayName}</b>  <color=#ffd966>{w.price}g</color>  <color=#9aa0c8>[Stock: {(w.stock < 0 ? "∞" : stock.ToString())}]</color>";
            }
        }

        private void PopulateSell(ContentDatabase db)
        {
            UIFactory.Clear(_sellList);
            if (_player == null) return;
            var inv = _player.Inventory.Inventory;
            for (int i = 0; i < inv.Size; i++)
            {
                var stack = inv[i];
                if (stack.IsEmpty) continue;
                int idx = i;
                var item = db?.GetItem(stack.itemId);
                if (item == null) continue;
                int sellPrice = GetSellPrice(stack.itemId);
                var row = UIFactory.Button(_sellList, $"sell_{i}", "", () => TrySell(idx, sellPrice), 20);
                UIFactory.Layout(row, 60);
                var t = UIFactory.ButtonText(row);
                t.alignment = TextAnchor.MiddleLeft;
                t.rectTransform.Stretch(10, 10, 2, 2);
                t.text = $"<b>{item.displayName}</b> x{stack.count}  <color=#ffd966>+{sellPrice}g each</color>";
            }
        }

        private int GetSellPrice(string itemId)
        {
            if (_npc?.Definition != null)
                foreach (var w in _npc.Definition.wares)
                    if (w.itemId == itemId) return w.sellPrice;
            var item = ContentDatabase.Active?.GetItem(itemId);
            if (item == null) return 1;
            return Mathf.Max(1, Mathf.RoundToInt(item.maxStack > 10 ? 1 : 5));
        }

        private void TryBuy(TradeEntry ware)
        {
            if (_player == null || Currency.Instance == null) return;
            if (!Currency.Instance.TrySpend(ware.price))
            {
                GameEvents.Notify("Not enough gold!", GameEvents.BadColor);
                return;
            }
            int added = _player.Inventory.Inventory.Add(ware.itemId, 1);
            if (added < 1)
            {
                Currency.Instance.Add(ware.price); // refund
                GameEvents.Notify("Inventory full!", GameEvents.WarnColor);
                return;
            }
            AudioService.Play("pickup", transform.position, 0.7f, 1.1f);
            GameEvents.Notify($"Bought {ContentDatabase.Active?.ItemName(ware.itemId)} for {ware.price}g", GameEvents.GoodColor);
            Refresh();
        }

        private void TrySell(int slot, int price)
        {
            if (_player == null || Currency.Instance == null) return;
            var stack = _player.Inventory.Inventory[slot];
            if (stack.IsEmpty) return;
            _player.Inventory.Inventory.RemoveAt(slot, 1);
            Currency.Instance.Add(price);
            AudioService.Play("pickup", transform.position, 0.6f, 0.9f);
            GameEvents.Notify($"Sold for {price}g", GameEvents.GoodColor);
            Refresh();
        }
    }
}
