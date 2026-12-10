using UnityEngine;
using UnityEngine.UI;

namespace Ovion
{
    public sealed class EnchantingScreen : UIWindow, IBuildable
    {
        public void Build(UIManager ui)
        {
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(0.3f, 0.25f);
            rt.anchorMax = new Vector2(0.7f, 0.78f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;

            var bg = UIFactory.Panel(transform, "BG");
            bg.rectTransform.anchorMin = Vector2.zero;
            bg.rectTransform.anchorMax = Vector2.one;
            bg.rectTransform.offsetMin = bg.rectTransform.offsetMax = Vector2.zero;

            UIFactory.Label(transform, "Title", "ENCHANTING", 26, TextAnchor.UpperCenter, UIFactory.Gold);
            UIFactory.Label(transform, "Info",
                "Hold a weapon. Each enchant: 1 soul_gem + 50 gold.",
                13, TextAnchor.UpperCenter, UIFactory.TextDim);

            int idx = 0;
            foreach (EnchantType et in System.Enum.GetValues(typeof(EnchantType)))
            {
                if (et == EnchantType.None) continue;
                EnchantType captured = et;
                var btn = UIFactory.Button(transform, $"Btn_{et}", et.ToString(),
                    () => DoEnchant(captured), 19, EnchantingSystem.EnchantColor(et));
                var brt = (RectTransform)btn.transform;
                brt.anchorMin = new Vector2(0.08f, 0f);
                brt.anchorMax = new Vector2(0.92f, 0f);
                brt.anchoredPosition = new Vector2(0, -90 - idx * 52);
                brt.sizeDelta = new Vector2(0, 44);
                idx++;
            }

            UIFactory.Button(transform, "Close", "Close", Close, 17);
            gameObject.SetActive(false);
        }

        private static void DoEnchant(EnchantType type)
        {
            var player = GameSession.Instance?.Player;
            if (player == null) return;
            int slot = player.Inventory.SelectedSlot;
            EnchantingSystem.Enchant(player, slot, type);
        }
    }
}
