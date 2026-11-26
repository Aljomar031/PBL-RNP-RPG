using System;
using System.Collections.Generic;
using UnityEngine;
using Revitalization.Combat;

namespace Revitalization.Items
{
    [Serializable]
    public class ConsumableDropEntry
    {
        public ConsumableData consumable;
        [Range(0f, 1f)] public float dropChance = 0.5f;
        [Min(1)] public int minQuantity = 1;
        [Min(1)] public int maxQuantity = 2;
    }

    [Serializable]
    public class EncounterLootBundle
    {
        [Header("Experience Reward")]
        public int xpReward = 25;

        [Header("Equipment Drop Table")]
        public DropTableData equipmentDropTable;

        [Header("Consumable Drops")]
        public List<ConsumableDropEntry> consumableDrops = new List<ConsumableDropEntry>();
    }

    public class LootDropCollector : MonoBehaviour
    {
        [Header("Party References")]
        [SerializeField] private InventoryManager partyInventory;
        [SerializeField] private LootDropManager lootDropManager;
        [SerializeField] private List<CharacterStats> partyMembers = new List<CharacterStats>();

        public event Action<ItemData> OnEquipmentLooted;
        public event Action<ConsumableData, int> OnConsumableLooted;
        public event Action<string> OnBagFullWarning;

        private void Awake()
        {
            ResolvePartyInventory();

            if (lootDropManager == null)
                lootDropManager = LootDropManager.Instance != null
                    ? LootDropManager.Instance
                    : FindFirstObjectByType<LootDropManager>();
        }

        // BattleManager supplies the shared inventory that belongs to the persistent game state.
        public void SetPartyInventory(InventoryManager inventory)
        {
            if (inventory != null)
                partyInventory = inventory;
        }

        private InventoryManager ResolvePartyInventory()
        {
            if (InventoryManager.Instance != null)
                partyInventory = InventoryManager.Instance;
            else if (partyInventory == null)
                partyInventory = FindFirstObjectByType<InventoryManager>();

            return partyInventory;
        }

        /// <summary>
        /// Processes a full post-battle or chest loot bundle: grants XP, rolls equipment,
        /// rolls consumables, and deposits everything safely into the 50-slot InventoryManager.
        /// </summary>
        public void CollectEncounterLoot(EncounterLootBundle bundle)
        {
            CollectEncounterLoot(bundle, partyMembers);
        }

        // BattleManager passes the party members who actually took part in this encounter.
        public void CollectEncounterLoot(
            EncounterLootBundle bundle,
            IReadOnlyList<CharacterStats> receivingParty)
        {
            if (bundle == null) return;

            // 1. Distribute XP to all active party members (Level 1 to 50 curve)
            if (bundle.xpReward > 0 && receivingParty != null)
            {
                foreach (CharacterStats member in receivingParty)
                {
                    if (member != null)
                    {
                        member.GainXP(bundle.xpReward);
                    }
                }
            }

            // 2. Roll and collect Equipment drops
            if (bundle.equipmentDropTable != null)
            {
                CollectEquipmentFromTable(bundle.equipmentDropTable);
            }

            // 3. Roll and collect Consumable drops
            if (bundle.consumableDrops != null)
            {
                foreach (var entry in bundle.consumableDrops)
                {
                    if (entry == null || entry.consumable == null) continue;

                    if (UnityEngine.Random.value <= entry.dropChance)
                    {
                        int qty = UnityEngine.Random.Range(entry.minQuantity, entry.maxQuantity + 1);
                        CollectConsumable(entry.consumable, qty);
                    }
                }
            }
        }

        /// <summary>
        /// Generates all equipment drops from a DropTableData via LootDropManager and adds them to the 50-slot bag.
        /// </summary>
        public int CollectEquipmentFromTable(DropTableData dropTable)
        {
            if (dropTable == null) return 0;

            InventoryManager inventory = ResolvePartyInventory();
            if (inventory == null)
            {
                Debug.LogError("[Loot] No shared InventoryManager is available for equipment rewards.");
                return 0;
            }

            LootDropManager manager = lootDropManager != null ? lootDropManager : LootDropManager.Instance;
            if (manager == null)
            {
                Debug.LogWarning("[Loot] No LootDropManager found in scene!");
                return 0;
            }

            List<ItemData> droppedGearList = manager.GenerateLoot(dropTable);
            int collectedCount = 0;

            foreach (var gear in droppedGearList)
            {
                if (gear == null) continue;

                bool added = inventory.AddEquipment(gear);
                if (added)
                {
                    collectedCount++;
                    Debug.Log($"[Loot] Collected gear: {gear.itemName}!");
                    OnEquipmentLooted?.Invoke(gear);
                }
                else
                {
                    string msg = $"Bag full (50/50)! Could not pick up {gear.itemName}.";
                    Debug.LogWarning($"[Loot] {msg}");
                    OnBagFullWarning?.Invoke(msg);
                }
            }

            return collectedCount;
        }

        /// <summary>
        /// Adds stackable consumables to the 50-slot bag and reports any overflow if full.
        /// </summary>
        public int CollectConsumable(ConsumableData consumable, int amount)
        {
            if (consumable == null || amount <= 0) return amount;

            InventoryManager inventory = ResolvePartyInventory();
            if (inventory == null)
            {
                Debug.LogError("[Loot] No shared InventoryManager is available for consumable rewards.");
                return amount;
            }

            int leftover = inventory.AddConsumable(consumable, amount);
            int collected = amount - leftover;

            if (collected > 0)
            {
                Debug.Log($"[Loot] Collected {collected}x {consumable.consumableName}!");
                OnConsumableLooted?.Invoke(consumable, collected);
            }

            if (leftover > 0)
            {
                string msg = $"Bag full (50/50)! Left behind {leftover}x {consumable.consumableName}.";
                Debug.LogWarning($"[Loot] {msg}");
                OnBagFullWarning?.Invoke(msg);
            }

            return leftover;
        }
    }
}
