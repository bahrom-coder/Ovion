using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Tracks all active, completed and failed quests. Subscribes to GameEvents to auto-advance
    /// KillEnemy and CollectItem objectives. Location and TalkToNPC objectives are advanced by
    /// external callers (NPC, WorldStreamer).
    /// </summary>
    public sealed class QuestManager : MonoBehaviour
    {
        public static QuestManager Instance { get; private set; }

        private readonly Dictionary<string, QuestState> _states = new Dictionary<string, QuestState>();
        private List<QuestDefinition> _defs;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            GameEvents.ItemCollected -= OnItemCollected;
        }

        public void Initialize(List<QuestDefinition> defs)
        {
            _defs = defs ?? new List<QuestDefinition>();
            GameEvents.ItemCollected += OnItemCollected;
        }

        public bool HasQuest(string id) => _states.TryGetValue(id, out var s) && s.started;
        public bool IsCompleted(string id) => _states.TryGetValue(id, out var s) && s.completed;
        public bool IsFailed(string id) => _states.TryGetValue(id, out var s) && s.failed;

        public bool TryStart(string questId)
        {
            var def = GetDef(questId);
            if (def == null) return false;
            if (_states.TryGetValue(questId, out var existing) && existing.started && !def.repeatable) return false;

            var state = new QuestState(def);
            _states[questId] = state;
            state.started = true;
            GameEvents.RaiseQuestStarted(questId);
            GameEvents.Notify($"Quest started: {def.displayName}", GameEvents.GoodColor);
            return true;
        }

        public void AdvanceObjective(string questId, string objId, int amount = 1)
        {
            if (!_states.TryGetValue(questId, out var state) || state.completed || state.failed) return;
            if (!state.objectives.TryGetValue(objId, out var obj)) return;
            obj.current = Mathf.Min(obj.required, obj.current + amount);
            GameEvents.RaiseObjectiveUpdated(questId, objId);
            if (obj.current >= obj.required) obj.completed = true;
            TryComplete(questId, state);
        }

        private void TryComplete(string questId, QuestState state)
        {
            foreach (var obj in state.objectives.Values)
                if (!obj.completed) return;

            state.completed = true;
            var def = GetDef(questId);
            if (def != null)
            {
                GiveRewards(def.reward);
                GameEvents.Notify($"Quest completed: {def.displayName}!", GameEvents.GoodColor);
                if (!string.IsNullOrEmpty(def.nextQuestId)) TryStart(def.nextQuestId);
            }
            GameEvents.RaiseQuestCompleted(questId);
        }

        private void GiveRewards(QuestReward reward)
        {
            if (reward == null) return;
            if (reward.xp > 0 && ExperienceSystem.Instance != null) ExperienceSystem.Instance.AddXp(reward.xp);
            if (reward.gold > 0 && Currency.Instance != null) Currency.Instance.Add(reward.gold);
            if (!string.IsNullOrEmpty(reward.itemId))
            {
                var session = GameSession.Instance;
                session?.Player?.Inventory?.Inventory.Add(reward.itemId, reward.itemCount > 0 ? reward.itemCount : 1);
                if (reward.itemCount > 0) GameEvents.RaiseItemCollected(reward.itemId, reward.itemCount);
            }
        }

        // Auto-advance CollectItem objectives when items are picked up
        private void OnItemCollected(string itemId, int count)
        {
            foreach (var kv in _states)
            {
                if (kv.Value.completed || kv.Value.failed) continue;
                var def = GetDef(kv.Key);
                if (def == null) continue;
                foreach (var objDef in def.objectives)
                {
                    if (objDef.type != QuestObjectiveType.CollectItem) continue;
                    if (objDef.targetId != itemId) continue;
                    AdvanceObjective(kv.Key, objDef.id, count);
                }
            }
        }

        public void OnEnemyDefeated(string enemyId)
        {
            foreach (var kv in _states)
            {
                if (kv.Value.completed || kv.Value.failed) continue;
                var def = GetDef(kv.Key);
                if (def == null) continue;
                foreach (var objDef in def.objectives)
                {
                    if (objDef.type != QuestObjectiveType.KillEnemy) continue;
                    if (!string.IsNullOrEmpty(objDef.targetId) && objDef.targetId != enemyId) continue;
                    AdvanceObjective(kv.Key, objDef.id, 1);
                }
            }
        }

        private QuestDefinition GetDef(string id)
        {
            if (_defs == null) return null;
            foreach (var d in _defs) if (d != null && d.id == id) return d;
            return null;
        }

        // ---- Save / Load ----
        public List<QuestSave> ToSave()
        {
            var list = new List<QuestSave>();
            foreach (var kv in _states)
            {
                var qs = new QuestSave { id = kv.Key, started = kv.Value.started, completed = kv.Value.completed, failed = kv.Value.failed };
                foreach (var obj in kv.Value.objectives)
                    qs.objectives.Add(new QuestObjectiveSave { id = obj.Key, current = obj.Value.current, completed = obj.Value.completed });
                list.Add(qs);
            }
            return list;
        }

        public void LoadFrom(List<QuestSave> saves)
        {
            if (saves == null) return;
            foreach (var qs in saves)
            {
                var def = GetDef(qs.id);
                if (def == null) continue;
                var state = new QuestState(def) { started = qs.started, completed = qs.completed, failed = qs.failed };
                foreach (var objSave in qs.objectives)
                    if (state.objectives.TryGetValue(objSave.id, out var obj)) { obj.current = objSave.current; obj.completed = objSave.completed; }
                _states[qs.id] = state;
            }
        }

        // ---- Inner types ----
        private sealed class ObjectiveState { public int current; public int required; public bool completed; }
        private sealed class QuestState
        {
            public bool started, completed, failed;
            public readonly Dictionary<string, ObjectiveState> objectives = new Dictionary<string, ObjectiveState>();
            public QuestState(QuestDefinition def)
            {
                foreach (var o in def.objectives)
                    objectives[o.id] = new ObjectiveState { required = o.requiredCount };
            }
        }
    }
}
