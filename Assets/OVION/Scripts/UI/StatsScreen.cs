using UnityEngine;
using UnityEngine.UI;

namespace Ovion
{
    /// <summary>O'yinchi profil va statistika ekrani. [O] tugmasi.</summary>
    public sealed class StatsScreen : UIWindow, IBuildable
    {
        private Text _body;

        public void Build(UIManager ui)
        {
            var root = WindowFrame.Create(this, "Profile & Stats", new Vector2(500, 540), ui);

            _body = UIFactory.Label(root, "Body", "", 19, TextAnchor.UpperLeft, UIFactory.TextColor);
            _body.rectTransform.Stretch(0, 0, 0, 0);
        }

        public override void Open() { base.Open(); Refresh(); }

        public override void Refresh()
        {
            if (_body == null) return;

            var exp   = ExperienceSystem.Instance;
            var stats = PlayerStats.Instance;
            var guild = GuildSystem.PlayerGuild;

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"<b>Level:</b> {exp?.Level ?? 1} / {exp?.MaxLevel ?? 50}");
            sb.AppendLine($"<b>XP:</b> {exp?.Xp ?? 0} / {exp?.XpForNextLevel ?? 100}");
            sb.AppendLine();

            if (guild != null)
                sb.AppendLine($"<b>Guild:</b> [{guild.Tag}] {guild.Name}");
            else
                sb.AppendLine("<b>Guild:</b> None");
            sb.AppendLine();

            if (stats != null)
            {
                sb.AppendLine("── Stats ──");
                sb.AppendLine($"Kills: {stats.TotalKills}");
                sb.AppendLine($"Boss Kills: {stats.BossKills}");
                sb.AppendLine($"Deaths: {stats.DeathCount}");
                sb.AppendLine($"Fish Caught: {stats.FishCaught}");
                sb.AppendLine($"Ores Mined: {stats.OresMined}");
                sb.AppendLine($"Items Crafted: {stats.ItemsCrafted}");
                sb.AppendLine($"Distance: {stats.DistanceTraveled:0} m");
                sb.AppendLine($"Time Played: {stats.TimePlayed / 3600f:0.0} h");
            }

            sb.AppendLine();
            sb.AppendLine("── Faction Reputation ──");
            foreach (FactionId f in System.Enum.GetValues(typeof(FactionId)))
            {
                int rep  = FactionReputation.GetRep(f);
                string rank = FactionReputation.GetRank(f);
                sb.AppendLine($"{f}: {rank} ({rep})");
            }

            _body.text = sb.ToString();
        }
    }
}
