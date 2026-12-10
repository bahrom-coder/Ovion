using UnityEngine;
using UnityEngine.UI;

namespace Ovion
{
    public sealed class SkillTreeScreen : UIWindow, IBuildable
    {
        private UIManager _ui;
        private RectTransform _list;
        private Text _pointsLabel;

        public void Build(UIManager ui)
        {
            _ui = ui;
            var body = WindowFrame.Create(this, "Skill Tree", new Vector2(900, 680), ui);
            _pointsLabel = UIFactory.Label(body, "pts", "Skill Points: 0", 22, TextAnchor.UpperRight, UIFactory.Gold);
            _pointsLabel.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -4), new Vector2(260, 32));
            _list = UIFactory.ScrollList(body, "SkillList", out _);
            ((RectTransform)_list.parent.parent).Stretch(0, 0, 40, 0);
        }

        public override void Refresh()
        {
            var tree = SkillTree.Instance;
            if (tree == null) return;
            UIFactory.Clear(_list);
            _pointsLabel.text = $"Skill Points: {tree.SkillPoints}";

            string currentCategory = "";
            foreach (var def in SkillTree.AllSkills)
            {
                // Category header
                string cat = def.id <= SkillId.CriticalStrike ? "⚔ Combat"
                           : def.id <= SkillId.FishingLuck    ? "🌿 Survival"
                           : def.id <= SkillId.QuickCast       ? "✨ Magic"
                           : "💪 Vitality";
                if (cat != currentCategory)
                {
                    currentCategory = cat;
                    var hdr = UIFactory.Label(_list, $"hdr_{cat}", cat, 20, TextAnchor.MiddleLeft, UIFactory.Gold);
                    hdr.fontStyle = FontStyle.Bold;
                    UIFactory.Layout(hdr, 36);
                }

                int level   = tree.GetLevel(def.id);
                bool canUnlock = tree.CanUnlock(def.id);
                bool maxed  = level >= def.maxLevel;

                Color bg = maxed  ? new Color(0.08f, 0.3f, 0.08f)
                         : canUnlock ? UIFactory.PanelLight
                         : new Color(0.12f, 0.12f, 0.14f);

                var row = UIFactory.Panel(_list, $"row_{def.id}", bg, false);
                UIFactory.Layout(row, 72);

                // Name + stars
                string stars = "";
                for (int i = 0; i < def.maxLevel; i++) stars += i < level ? "★" : "☆";
                var nameL = UIFactory.Label(row.transform, "name", $"{def.name}  <color=#ffd966>{stars}</color>", 20, TextAnchor.MiddleLeft, UIFactory.TextColor);
                nameL.rectTransform.Stretch(10, 10, 36, 180);

                var descL = UIFactory.Label(row.transform, "desc", def.description, 16, TextAnchor.LowerLeft, UIFactory.TextDim);
                descL.rectTransform.Stretch(10, 10, 4, 180);

                if (!maxed)
                {
                    SkillId sid = def.id;
                    var btn = UIFactory.Button(row.transform, $"btn_{def.id}", canUnlock ? "Unlock" : "Locked",
                        () => { tree.TryUnlock(sid); Refresh(); }, 18,
                        canUnlock ? new Color(0.1f, 0.4f, 0.1f) : new Color(0.2f, 0.2f, 0.22f));
                    ((RectTransform)btn.transform).Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-8, 0), new Vector2(100, 48));
                    if (!canUnlock) UIFactory.ButtonText(btn).color = UIFactory.TextDim;
                }
            }
        }
    }
}
