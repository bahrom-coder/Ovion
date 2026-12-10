using UnityEngine;
using UnityEngine.UI;

namespace Ovion
{
    public sealed class BestiaryScreen : UIWindow, IBuildable
    {
        private RectTransform _list;

        public void Build(UIManager ui)
        {
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(0.1f, 0.08f);
            rt.anchorMax = new Vector2(0.9f, 0.92f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;

            var bg = UIFactory.Panel(transform, "BG");
            bg.rectTransform.anchorMin = Vector2.zero;
            bg.rectTransform.anchorMax = Vector2.one;
            bg.rectTransform.offsetMin = bg.rectTransform.offsetMax = Vector2.zero;

            UIFactory.Label(transform, "Title", "BESTIARY", 28, TextAnchor.UpperCenter, UIFactory.Gold);
            _list = UIFactory.ScrollList(transform, "List", out _);

            UIFactory.Button(transform, "Close", "X", Close, 20);
            gameObject.SetActive(false);
        }

        public override void Open()   { Populate(); base.Open(); }
        public override void Refresh() => Populate();

        private void Populate()
        {
            if (_list == null) return;
            foreach (Transform c in _list) Destroy(c.gameObject);
            foreach (var entry in Bestiary.All)
            {
                Color col  = entry.Discovered ? UIFactory.Good : UIFactory.TextDim;
                string name = entry.Discovered ? entry.DisplayName : "???";
                string desc = entry.Discovered
                    ? $"Weak: {entry.Weakness}  |  Drops: {entry.DropHint}  |  Kills: {entry.KillCount}"
                    : "Kill this creature to discover its secrets.";

                var row = new GameObject(entry.Id);
                row.transform.SetParent(_list, false);
                var rowRt = row.AddComponent<RectTransform>();
                rowRt.sizeDelta = new Vector2(0, 65);
                UIFactory.Label(row.transform, "Name", name, 17, TextAnchor.UpperLeft, col);
                UIFactory.Label(row.transform, "Desc", desc, 13, TextAnchor.LowerLeft, UIFactory.TextDim);
            }
        }
    }
}
