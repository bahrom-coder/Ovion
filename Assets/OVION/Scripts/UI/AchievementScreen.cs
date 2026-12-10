using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

namespace Ovion
{
    /// <summary>Yutuqlar ekrani. [U] tugmasi.</summary>
    public sealed class AchievementScreen : UIWindow, IBuildable
    {
        private RectTransform _list;
        private readonly List<GameObject> _rows = new List<GameObject>();

        public void Build(UIManager ui)
        {
            var root = WindowFrame.Create(this, "Achievements", new Vector2(560, 520), ui);

            _list = UIFactory.ScrollList(root, "Scroll", out _);
        }

        public override void Open() { base.Open(); Refresh(); }

        public override void Refresh()
        {
            if (_list == null) return;
            foreach (var r in _rows) Destroy(r);
            _rows.Clear();

            foreach (var a in AchievementSystem.All)
            {
                var row = UIFactory.Rect($"A_{a.Id}", _list).gameObject;
                row.AddComponent<LayoutElement>().preferredHeight = 52f;

                var bg = row.AddComponent<Image>();
                bg.color = a.Unlocked ? new Color(0.1f, 0.25f, 0.1f, 0.9f)
                                      : new Color(0.08f, 0.08f, 0.12f, 0.8f);

                // Icon
                var icon = UIFactory.Label((RectTransform)row.transform, "Icon",
                    a.Unlocked ? "🏆" : "🔒", 22, TextAnchor.MiddleCenter, UIFactory.TextColor);
                icon.rectTransform.Place(new Vector2(0,0.5f), new Vector2(0,0.5f),
                    new Vector2(28,0), new Vector2(40,40));

                // Name
                var nameLabel = UIFactory.Label((RectTransform)row.transform, "Name",
                    a.Name, 20, TextAnchor.MiddleLeft,
                    a.Unlocked ? UIFactory.Good : UIFactory.TextColor);
                nameLabel.rectTransform.Place(new Vector2(0,0.5f), new Vector2(0,0.5f),
                    new Vector2(68,6), new Vector2(260,22));

                // Desc
                var desc = UIFactory.Label((RectTransform)row.transform, "Desc",
                    a.Description, 15, TextAnchor.MiddleLeft, UIFactory.TextDim);
                desc.rectTransform.Place(new Vector2(0,0.5f), new Vector2(0,0.5f),
                    new Vector2(68,-12), new Vector2(260,18));

                // Progress bar
                if (!a.Unlocked && a.Goal > 1)
                {
                    var barBg = UIFactory.Image((RectTransform)row.transform, "BarBg",
                        new Color(0.05f, 0.05f, 0.1f), null, true);
                    barBg.rectTransform.Place(new Vector2(1,0.5f), new Vector2(1,0.5f),
                        new Vector2(-8,0), new Vector2(100,8));
                    var barFg = UIFactory.Image(barBg.rectTransform, "BarFg",
                        new Color(0.3f, 0.7f, 1f), null, true);
                    var pct = a.ProgressPct;
                    barFg.rectTransform.anchorMin = Vector2.zero;
                    barFg.rectTransform.anchorMax = new Vector2(pct, 1f);
                    barFg.rectTransform.offsetMin = barFg.rectTransform.offsetMax = Vector2.zero;

                    var prog = UIFactory.Label((RectTransform)row.transform, "Prog",
                        $"{a.Progress}/{a.Goal}", 14, TextAnchor.MiddleRight, UIFactory.TextDim);
                    prog.rectTransform.Place(new Vector2(1,0.5f), new Vector2(1,0.5f),
                        new Vector2(-8, 10), new Vector2(100,16));
                }

                _rows.Add(row);
            }
        }
    }
}
