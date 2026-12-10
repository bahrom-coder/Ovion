using System;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Global gameplay event hub. Subscribers must unsubscribe in OnDestroy; ClearAll is called
    /// whenever a session ends so stale listeners never leak between sessions.
    /// </summary>
    public static class GameEvents
    {
        public static event Action<string, Color> Notification;
        public static event Action<string, int> ItemCollected;
        public static event Action<string> ItemCrafted;
        public static event Action<float> PlayerDamaged;
        public static event Action PlayerDied;
        public static event Action PlayerRespawned;
        public static event Action<string, int> SpellLevelUp;
        public static event Action<string> GameSaved;

        // Progression
        public static event Action<int, int> XpGained;          // (amount, total)
        public static event Action<int> PlayerLevelUp;          // (new level)

        // Quests
        public static event Action<string> QuestStarted;
        public static event Action<string> QuestCompleted;
        public static event Action<string> QuestFailed;
        public static event Action<string, string> ObjectiveUpdated; // (questId, objectiveId)

        // Seasons
        public static event Action<Season> SeasonChanged;

        // NPCs
        public static event Action<string> NPCInteracted;       // (npcId)
        public static event Action<string, float> FactionChanged; // (factionId, newReputation)

        // Mounts
        public static event Action<string> MountRidden;         // (mountId)
        public static event Action MountDismounted;

        // Economy
        public static event Action<int> GoldChanged;            // (new total)

        public static readonly Color InfoColor = new Color(0.98f, 0.96f, 0.9f);
        public static readonly Color GoodColor = new Color(0.55f, 1f, 0.6f);
        public static readonly Color WarnColor = new Color(1f, 0.75f, 0.35f);
        public static readonly Color BadColor = new Color(1f, 0.42f, 0.45f);
        public static readonly Color MagicColor = new Color(0.6f, 0.8f, 1f);

        public static void Notify(string message) => Notify(message, InfoColor);
        public static void Notify(string message, Color color)
        {
            if (string.IsNullOrEmpty(message)) return;
            Notification?.Invoke(message, color);
        }

        public static void RaiseItemCollected(string itemId, int count) => ItemCollected?.Invoke(itemId, count);
        public static void RaiseItemCrafted(string itemId) => ItemCrafted?.Invoke(itemId);
        public static void RaisePlayerDamaged(float amount) => PlayerDamaged?.Invoke(amount);
        public static void RaisePlayerDied() => PlayerDied?.Invoke();
        public static void RaisePlayerRespawned() => PlayerRespawned?.Invoke();
        public static void RaiseSpellLevelUp(string spellId, int level) => SpellLevelUp?.Invoke(spellId, level);
        public static void RaiseGameSaved(string slotName) => GameSaved?.Invoke(slotName);

        public static void RaiseXpGained(int amount, int total) => XpGained?.Invoke(amount, total);
        public static void RaisePlayerLevelUp(int level) => PlayerLevelUp?.Invoke(level);
        public static void RaiseQuestStarted(string id) => QuestStarted?.Invoke(id);
        public static void RaiseQuestCompleted(string id) => QuestCompleted?.Invoke(id);
        public static void RaiseQuestFailed(string id) => QuestFailed?.Invoke(id);
        public static void RaiseObjectiveUpdated(string questId, string objId) => ObjectiveUpdated?.Invoke(questId, objId);
        public static void RaiseSeasonChanged(Season s) => SeasonChanged?.Invoke(s);
        public static void RaiseNPCInteracted(string npcId) => NPCInteracted?.Invoke(npcId);
        public static void RaiseFactionChanged(string factionId, float rep) => FactionChanged?.Invoke(factionId, rep);
        public static void RaiseMountRidden(string mountId) => MountRidden?.Invoke(mountId);
        public static void RaiseMountDismounted() => MountDismounted?.Invoke();
        public static void RaiseGoldChanged(int total) => GoldChanged?.Invoke(total);

        public static void ClearAll()
        {
            Notification = null;
            ItemCollected = null;
            ItemCrafted = null;
            PlayerDamaged = null;
            PlayerDied = null;
            PlayerRespawned = null;
            SpellLevelUp = null;
            GameSaved = null;
            XpGained = null;
            PlayerLevelUp = null;
            QuestStarted = null;
            QuestCompleted = null;
            QuestFailed = null;
            ObjectiveUpdated = null;
            SeasonChanged = null;
            NPCInteracted = null;
            FactionChanged = null;
            MountRidden = null;
            MountDismounted = null;
            GoldChanged = null;
        }
    }
}
