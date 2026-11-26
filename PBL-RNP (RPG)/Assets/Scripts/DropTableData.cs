using System;
using System.Collections.Generic;
using UnityEngine;

namespace Revitalization.Items
{
    [Serializable]
    public class RarityLootPool
    {
        public ItemRarity rarity;
        public List<ItemData> possibleItems = new List<ItemData>();
    }

    [CreateAssetMenu(fileName = "New_DropTable", menuName = "Revitalization/Drop Table Data")]
    public class DropTableData : ScriptableObject
    {
        public string dropTableName = "Standard Stage Loot Table";

        [Header("Rarity Item Pools")]
        public List<RarityLootPool> lootPools = new List<RarityLootPool>();

        [Header("Tier Drop Probabilities (0.0 to 1.0)")]
        [Tooltip("Chance to drop an Uncommon item (1 in 3 = ~0.333)")]
        [Range(0f, 1f)] public float uncommonChance = 0.333f;
        [Range(0f, 1f)] public float uncommonBonusChance = 0.40f; // 40% for 2 or 3

        [Tooltip("Chance to drop a Rare item (1 in 5 = 0.20)")]
        [Range(0f, 1f)] public float rareChance = 0.20f;
        [Range(0f, 1f)] public float rareBonusChance = 0.30f;     // 30% for 2 or 3

        [Tooltip("Chance to drop an Epic item (1 in 10 = 0.10)")]
        [Range(0f, 1f)] public float epicChance = 0.10f;
        [Range(0f, 1f)] public float epicBonusChance = 0.20f;     // 20% for 2 or 3

        [Tooltip("Chance to drop a Legendary item (1 in 20 = 0.05)")]
        [Range(0f, 1f)] public float legendaryChance = 0.05f;
        [Range(0f, 1f)] public float legendaryBonusChance = 0.10f; // 10% for 2 or 3
    }
}