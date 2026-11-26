using System.Collections.Generic;
using UnityEngine;

namespace Revitalization.Items
{
    public class LootDropManager : MonoBehaviour
    {
        public static LootDropManager Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        /// <summary>
        /// Evaluates a drop table and returns all dropped items for the combat reward screen.
        /// </summary>
        public List<ItemData> GenerateLoot(DropTableData dropTable)
        {
            List<ItemData> droppedItems = new List<ItemData>();
            if (dropTable == null) return droppedItems;

            // 1. Process Higher Tiers First (Legendary -> Epic -> Rare -> Uncommon)
            TryRollTier(dropTable, ItemRarity.Legendary, dropTable.legendaryChance, dropTable.legendaryBonusChance, droppedItems);
            TryRollTier(dropTable, ItemRarity.Epic, dropTable.epicChance, dropTable.epicBonusChance, droppedItems);
            TryRollTier(dropTable, ItemRarity.Rare, dropTable.rareChance, dropTable.rareBonusChance, droppedItems);
            TryRollTier(dropTable, ItemRarity.Uncommon, dropTable.uncommonChance, dropTable.uncommonBonusChance, droppedItems);

            // 2. Process Guaranteed Common Tier (1-2 guaranteed, 50% chance of 3rd)
            int commonCount = Random.value <= 0.50f ? 3 : Random.Range(1, 3);
            AddRandomItemsFromPool(dropTable, ItemRarity.Common, commonCount, droppedItems);

            return droppedItems;
        }

        private void TryRollTier(DropTableData dropTable, ItemRarity rarity, float baseChance, float bonusChance, List<ItemData> outputList)
        {
            if (Random.value <= baseChance)
            {
                // Triggered a drop for this tier. Determine count (1, or 2-3 depending on bonus chance roll)
                int count = 1;
                if (Random.value <= bonusChance)
                {
                    count = Random.Range(2, 4); // Returns 2 or 3 items
                }

                AddRandomItemsFromPool(dropTable, rarity, count, outputList);
            }
        }

        private void AddRandomItemsFromPool(DropTableData dropTable, ItemRarity rarity, int count, List<ItemData> outputList)
        {
            RarityLootPool pool = dropTable.lootPools.Find(p => p.rarity == rarity);
            if (pool == null || pool.possibleItems.Count == 0) return;

            for (int i = 0; i < count; i++)
            {
                int randomIndex = Random.Range(0, pool.possibleItems.Count);
                outputList.Add(pool.possibleItems[randomIndex]);
            }
        }
    }
}