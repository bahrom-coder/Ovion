using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    public enum NPCRole { Villager, Merchant, QuestGiver, Guard, Innkeeper }

    [Serializable]
    public sealed class DialogueLine
    {
        public string text = "";
        public string questToStart = "";    // start quest after this line
    }

    [Serializable]
    public sealed class TradeEntry
    {
        public string itemId = "";
        public int price;       // gold cost to buy
        public int sellPrice;   // gold player gets when selling
        public int stock = -1;  // -1 = unlimited
    }

    /// <summary>Data-driven NPC definition.</summary>
    [CreateAssetMenu(menuName = "OVION/NPC Definition", fileName = "NPC_")]
    public sealed class NPCDefinition : ScriptableObject
    {
        public string id = "npc";
        public string displayName = "Villager";
        public NPCRole role = NPCRole.Villager;
        public string factionId = "villagers";
        public Color skinColor = new Color(0.9f, 0.75f, 0.6f);
        public Color clothColor = new Color(0.4f, 0.5f, 0.7f);

        [Header("Dialogue")]
        public List<DialogueLine> defaultLines = new List<DialogueLine>();
        public List<DialogueLine> questLines = new List<DialogueLine>();

        [Header("Trade (Merchant only)")]
        public List<TradeEntry> wares = new List<TradeEntry>();

        [Header("Quest")]
        public string offeredQuestId = "";

        [Header("World")]
        public Biome preferredBiome = Biome.Grassland;
        public float wanderRadius = 8f;
    }
}
