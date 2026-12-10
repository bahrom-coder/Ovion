using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Player XP and level system. Each level raises base damage, max health and max mana.
    /// XP is earned by defeating enemies, completing quests, crafting, and parrying.
    /// Formula: xpForLevel(n) = 100 * n^1.4
    /// </summary>
    public sealed class ExperienceSystem : MonoBehaviour
    {
        public static ExperienceSystem Instance { get; private set; }

        public int Level { get; private set; } = 1;
        public int Xp { get; private set; }
        public int MaxLevel { get; } = 50;

        public int XpForNextLevel => XpRequired(Level + 1);

        private PlayerVitals _vitals;

        private void Awake()
        {
            Instance = this;
            _vitals = GetComponent<PlayerVitals>();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void AddXp(int amount)
        {
            if (Level >= MaxLevel) return;
            if (amount <= 0) return;
            Xp += amount;
            int total = Xp;
            GameEvents.RaiseXpGained(amount, total);

            while (Level < MaxLevel && Xp >= XpRequired(Level + 1))
            {
                Level++;
                ApplyLevelBonus();
                GameEvents.RaisePlayerLevelUp(Level);
                GameEvents.Notify($"Level Up! You are now level {Level}.", GameEvents.MagicColor);
                AudioService.PlayUI("levelup", 0.7f);
                VfxSystem.Burst(transform.position + Vector3.up, new Color(1f, 0.85f, 0.3f), 30, 4f, 0.25f);
                // Grant a skill point every level
                var skillTree = GetComponent<SkillTree>();
                skillTree?.AddSkillPoint(1);
            }
        }

        private void ApplyLevelBonus()
        {
            if (_vitals == null) return;
            var st = _vitals.Stats;
            // +5 max health, +3 max mana per level
            st.Health.SetMax(st.Health.Max + 5f);
            st.Mana.SetMax(st.Mana.Max + 3f);
            st.Health.Set(st.Health.Max);
            st.Mana.Set(st.Mana.Max);
        }

        private static int XpRequired(int level)
        {
            return Mathf.RoundToInt(100f * Mathf.Pow(level, 1.4f));
        }

        public void LoadFrom(int xp, int level)
        {
            Level = Mathf.Clamp(level, 1, MaxLevel);
            Xp = xp;
        }
    }
}
