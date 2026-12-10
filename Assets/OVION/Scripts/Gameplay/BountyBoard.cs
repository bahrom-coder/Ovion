using UnityEngine;
using System.Collections.Generic;

namespace Ovion
{
    public sealed class BountyContract
    {
        public string TargetId;
        public string TargetName;
        public int    Required;
        public int    Progress;
        public string RewardItemId;
        public int    RewardCount;
        public int    RewardGold;
        public bool   Complete => Progress >= Required;
    }

    /// <summary>Mukofot taxtasi — NPC o'ldirish topshiriqlari.</summary>
    public sealed class BountyBoard : MonoBehaviour, IInteractable
    {
        private static readonly List<BountyContract> _active = new List<BountyContract>();
        public static IReadOnlyList<BountyContract> Active => _active;

        public string GetPrompt(IInteractor i) => "[E] Bounty Board";

        public void Interact(IInteractor i)
        {
            if (_active.Count == 0) GenerateContracts();
            foreach (var c in _active)
            {
                string status = c.Complete ? " [COMPLETE]" : $" ({c.Progress}/{c.Required})";
                GameEvents.Notify($"● Kill {c.Required} {c.TargetName}{status} → {c.RewardGold}g + {c.RewardCount}x {c.RewardItemId}",
                    c.Complete ? GameEvents.GoodColor : GameEvents.InfoColor);
            }
        }

        private static void GenerateContracts()
        {
            _active.Clear();
            _active.Add(new BountyContract { TargetId = "wolf",     TargetName = "Wolves",    Required = 10, RewardItemId = "wolf_pelt",  RewardCount = 5, RewardGold = 50 });
            _active.Add(new BountyContract { TargetId = "skeleton", TargetName = "Skeletons", Required = 8,  RewardItemId = "soul_gem",   RewardCount = 1, RewardGold = 80 });
            _active.Add(new BountyContract { TargetId = "bandit",   TargetName = "Bandits",   Required = 5,  RewardItemId = "iron_sword", RewardCount = 1, RewardGold = 150 });
            _active.Add(new BountyContract { TargetId = "troll",    TargetName = "Trolls",    Required = 3,  RewardItemId = "legendary_gem", RewardCount = 1, RewardGold = 300 });
        }

        public static void OnKill(string targetId)
        {
            foreach (var c in _active)
            {
                if (c.TargetId != targetId || c.Complete) continue;
                c.Progress++;
                if (c.Complete)
                {
                    GameEvents.Notify($"Bounty complete: {c.TargetName}! Collect reward at board.", GameEvents.GoodColor);
                    AchievementSystem.Track("bounty_complete");
                }
                break;
            }
        }

        public static bool ClaimReward(BountyContract c, PlayerCharacter player)
        {
            if (!c.Complete) return false;
            player.Inventory.Inventory.Add(c.RewardItemId, c.RewardCount);
            player.Inventory.Inventory.Add("gold_coin", c.RewardGold);
            _active.Remove(c);
            GameEvents.Notify($"Reward claimed: {c.RewardGold}g + {c.RewardCount}x {c.RewardItemId}", GameEvents.GoodColor);
            return true;
        }

        public static BountyBoard CreateAt(Vector3 pos)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "BountyBoard";
            go.transform.position   = pos;
            go.transform.localScale = new Vector3(1.2f, 1.8f, 0.1f);
            go.GetComponent<Renderer>().material.color = new Color(0.5f, 0.3f, 0.1f);
            return go.AddComponent<BountyBoard>();
        }
    }
}
