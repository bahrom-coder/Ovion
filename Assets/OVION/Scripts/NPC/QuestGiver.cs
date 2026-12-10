using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    public sealed class QuestData
    {
        public string id, title, description;
        public string collectItemId;
        public int    collectCount;
        public string rewardItemId;
        public int    rewardCount;
        public int    rewardXp;
        public bool   completed, accepted;
    }

    /// <summary>NPC that offers a simple collect-and-return quest.</summary>
    public sealed class QuestGiver : MonoBehaviour, IInteractable
    {
        private NPC      _npc;
        private QuestData _quest;
        private bool _questGiven;

        public void Initialize(NPC npc, QuestData quest)
        {
            _npc   = npc;
            _quest = quest;
        }

        public string GetPrompt(IInteractor interactor)
        {
            if (_quest == null) return "";
            if (_quest.completed) return "Quest complete!";
            if (!_quest.accepted) return $"[E] Quest: {_quest.title}";
            // Check if player has items
            var player = interactor.Root?.GetComponent<PlayerCharacter>();
            if (player != null && HasRequired(player))
                return $"[E] Turn in: {_quest.title}";
            return $"[E] Quest: {_quest.collectItemId.Replace('_',' ')} {CountInInventory(player)}/{_quest.collectCount}";
        }

        public void Interact(IInteractor interactor)
        {
            if (_quest == null || _quest.completed) return;
            var player = interactor.Root?.GetComponent<PlayerCharacter>();
            if (player == null) return;

            if (!_quest.accepted)
            {
                _quest.accepted = true;
                GameEvents.Notify($"Quest accepted: {_quest.title}", new Color(0.3f, 1f, 0.5f));
                return;
            }

            if (!HasRequired(player))
            {
                GameEvents.Notify($"Need {_quest.collectCount}x {_quest.collectItemId.Replace('_',' ')}.", GameEvents.WarnColor);
                return;
            }

            // Consume items
            var inv = player.Inventory.Inventory;
            int remaining = _quest.collectCount;
            for (int i = 0; i < inv.Size && remaining > 0; i++)
            {
                var s = inv[i];
                if (s.IsEmpty || s.itemId != _quest.collectItemId) continue;
                int take = Mathf.Min(s.count, remaining);
                inv.RemoveAt(i, take);
                remaining -= take;
            }

            // Give reward
            if (!string.IsNullOrEmpty(_quest.rewardItemId))
                inv.Add(_quest.rewardItemId, _quest.rewardCount);
            if (_quest.rewardXp > 0 && ExperienceSystem.Instance != null)
                ExperienceSystem.Instance.AddXp(_quest.rewardXp);

            _quest.completed = true;
            GameEvents.Notify($"Quest complete: {_quest.title}! Reward: {_quest.rewardCount}x {_quest.rewardItemId?.Replace('_',' ')}", new Color(1f, 0.85f, 0.1f));
        }

        private bool HasRequired(PlayerCharacter player) => CountInInventory(player) >= _quest.collectCount;

        private int CountInInventory(PlayerCharacter player)
        {
            if (player == null) return 0;
            var inv = player.Inventory.Inventory;
            int count = 0;
            for (int i = 0; i < inv.Size; i++)
            {
                var s = inv[i];
                if (!s.IsEmpty && s.itemId == _quest.collectItemId) count += s.count;
            }
            return count;
        }

        public static readonly QuestData[] QuestPool = {
            new QuestData { id="q_wood",   title="Gather Firewood",    description="Collect 10 wood logs.",       collectItemId="log",        collectCount=10, rewardItemId="health_potion",   rewardCount=3, rewardXp=50 },
            new QuestData { id="q_stone",  title="Stone Supply",       description="Bring 15 stone.",             collectItemId="stone",       collectCount=15, rewardItemId="iron_ingot",      rewardCount=5, rewardXp=60 },
            new QuestData { id="q_herb",   title="Healing Herbs",      description="Gather 8 healing herbs.",     collectItemId="herb",        collectCount=8,  rewardItemId="mana_potion",     rewardCount=4, rewardXp=70 },
            new QuestData { id="q_fish",   title="Fresh Fish",         description="Catch 5 fish.",               collectItemId="fish_common", collectCount=5,  rewardItemId="health_potion",   rewardCount=2, rewardXp=80 },
            new QuestData { id="q_iron",   title="Iron Delivery",      description="Bring 10 iron ore.",          collectItemId="iron_ore",    collectCount=10, rewardItemId="steel_sword",     rewardCount=1, rewardXp=100 },
            new QuestData { id="q_gem",    title="Precious Gems",      description="Find a ruby from the dungeon.",collectItemId="ruby",       collectCount=1,  rewardItemId="crystal_amulet",  rewardCount=1, rewardXp=150 },
        };
    }
}
