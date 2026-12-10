using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    public enum QuestObjectiveType { KillEnemy, CollectItem, ReachLocation, TalkToNPC, CraftItem, SurviveDays }

    [Serializable]
    public sealed class QuestObjectiveDefinition
    {
        public string id = "obj";
        public string description = "";
        public QuestObjectiveType type;
        public string targetId = "";   // enemy id, item id, npc id or location name
        public int requiredCount = 1;
        public Vector3 targetPosition;
        public float locationRadius = 10f;
    }

    [Serializable]
    public sealed class QuestReward
    {
        public int xp;
        public int gold;
        public string itemId = "";
        public int itemCount;
    }

    /// <summary>Data-driven quest. Create assets via OVION/Quest Definition.</summary>
    [CreateAssetMenu(menuName = "OVION/Quest Definition", fileName = "Quest_")]
    public sealed class QuestDefinition : ScriptableObject
    {
        public string id = "quest";
        public string displayName = "Quest";
        [TextArea] public string description = "";
        public string giverNpcId = "";
        public List<QuestObjectiveDefinition> objectives = new List<QuestObjectiveDefinition>();
        public QuestReward reward = new QuestReward();
        public string nextQuestId = "";    // chain quest after completion
        public bool repeatable;
    }
}
