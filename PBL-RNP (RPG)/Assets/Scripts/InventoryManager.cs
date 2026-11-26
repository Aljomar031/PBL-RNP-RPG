using System;
using System.Collections.Generic;
using UnityEngine;
using Revitalization.Combat;

namespace Revitalization.Items
{
    public enum InventorySlotType
    {
        Equipment,
        Consumable
    }

    [Serializable]
    public class InventorySlot
    {
        public InventorySlotType slotType;
        public ItemData equipmentItem;
        public ConsumableData consumableItem;
        public int quantity;

        public InventorySlot(ItemData equipment)
        {
            slotType = InventorySlotType.Equipment;
            equipmentItem = equipment;
            consumableItem = null;
            quantity = 1;
        }

        public InventorySlot(ConsumableData consumable, int amount)
        {
            slotType = InventorySlotType.Consumable;
            equipmentItem = null;
            consumableItem = consumable;
            quantity = amount;
        }

        public string ItemName => slotType == InventorySlotType.Equipment 
            ? (equipmentItem != null ? equipmentItem.itemName : "Empty") 
            : (consumableItem != null ? consumableItem.consumableName : "Empty");
    }

    public class InventoryManager : MonoBehaviour
    {
        public const int MAX_SLOTS = 50;

        public static InventoryManager Instance { get; private set; }

        [Header("Party Bag (50-Slot Cap)")]
        [SerializeField] private List<InventorySlot> slots = new List<InventorySlot>();

        [Header("Assets used to restore saved inventory")]
        [SerializeField] private ItemData[] equipmentCatalog = new ItemData[0];
        [SerializeField] private ConsumableData[] consumableCatalog = new ConsumableData[0];

        public event Action OnInventoryChanged;

        public IReadOnlyList<InventorySlot> Slots => slots;
        public int UsedSlots => slots.Count;
        public int FreeSlots => Mathf.Max(0, MAX_SLOTS - slots.Count);
        public bool IsFull => slots.Count >= MAX_SLOTS;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                enabled = false;
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        // =========================================================================
        // 1. ADDING ITEMS (LOOT & SHOP PICKUPS)
        // =========================================================================

        public bool AddEquipment(ItemData item)
        {
            if (item == null) return false;

            if (IsFull)
            {
                Debug.LogWarning($"[Inventory] Bag is full ({MAX_SLOTS}/{MAX_SLOTS})! Cannot pick up {item.itemName}.");
                return false;
            }

            slots.Add(new InventorySlot(item));
            NotifyInventoryChanged();
            return true;
        }

        public int AddConsumable(ConsumableData consumable, int amount = 1)
        {
            if (consumable == null || amount <= 0) return amount;

            int remaining = amount;

            // Step 1: Fill existing stacks of the same consumable first
            for (int i = 0; i < slots.Count && remaining > 0; i++)
            {
                InventorySlot slot = slots[i];
                if (slot.slotType == InventorySlotType.Consumable && slot.consumableItem == consumable)
                {
                    int spaceInStack = consumable.maxStackSize - slot.quantity;
                    if (spaceInStack > 0)
                    {
                        int toAdd = Mathf.Min(remaining, spaceInStack);
                        slot.quantity += toAdd;
                        remaining -= toAdd;
                    }
                }
            }

            // Step 2: Open new slots for any remaining quantity while bag space permits
            while (remaining > 0 && !IsFull)
            {
                int toAdd = Mathf.Min(remaining, consumable.maxStackSize);
                slots.Add(new InventorySlot(consumable, toAdd));
                remaining -= toAdd;
            }

            if (remaining > 0)
            {
                Debug.LogWarning($"[Inventory] Bag full! Left behind {remaining}x {consumable.consumableName}.");
            }

            NotifyInventoryChanged();
            return remaining;
        }

        // =========================================================================
        // 2. EQUIPPING & UNEQUIPPING GEAR
        // =========================================================================

        public bool EquipFromSlot(int slotIndex, EquipmentManager targetEquipmentManager)
        {
            if (targetEquipmentManager == null || !IsValidSlot(slotIndex)) return false;

            InventorySlot slot = slots[slotIndex];
            if (slot.slotType != InventorySlotType.Equipment || slot.equipmentItem == null) return false;

            ItemData itemToEquip = slot.equipmentItem;
            slots.RemoveAt(slotIndex);

            ItemData replacedItem = targetEquipmentManager.EquipItem(itemToEquip);
            if (replacedItem != null)
            {
                slots.Insert(Mathf.Min(slotIndex, slots.Count), new InventorySlot(replacedItem));
            }

            NotifyInventoryChanged();
            return true;
        }

        public bool UnequipToInventory(EquipmentManager targetEquipmentManager, ItemType gearSlot)
        {
            if (targetEquipmentManager == null || IsFull)
            {
                if (IsFull) Debug.LogWarning("[Inventory] Cannot unequip: Bag is full (50/50).");
                return false;
            }

            ItemData unequipped = targetEquipmentManager.UnequipSlot(gearSlot);
            if (unequipped == null) return false;

            slots.Add(new InventorySlot(unequipped));
            NotifyInventoryChanged();
            return true;
        }

        // =========================================================================
        // 3. USING CONSUMABLES (IN OR OUT OF COMBAT)
        // =========================================================================

        public bool UseConsumable(
            int slotIndex,
            CharacterStats user,
            CharacterStats target,
            bool isInCombat,
            bool isBossBattle,
            out bool triggeredFlee)
        {
            triggeredFlee = false;

            if (!IsValidSlot(slotIndex) || target == null) return false;

            InventorySlot slot = slots[slotIndex];
            if (slot.slotType != InventorySlotType.Consumable || slot.consumableItem == null) return false;

            ConsumableData item = slot.consumableItem;

            if (!isInCombat && !item.usableOutsideCombat)
            {
                Debug.Log($"[Inventory] {item.consumableName} can only be used in combat!");
                return false;
            }

            // These effects only make sense when an encounter is active.
            if (!isInCombat &&
                (item.guaranteesFlee || item.throwableDamage > 0 || item.applyAntiHealPct > 0f))
            {
                Debug.Log($"[Inventory] {item.consumableName} can only be used in combat.");
                return false;
            }

            // 1. Vitals Recovery (HP & Mana)
            int totalHeal = item.flatHealAmount + Mathf.RoundToInt(target.GetMaxHP() * item.percentMaxHPHeal);
            if (totalHeal > 0)
            {
                target.Heal(totalHeal);
            }

            int totalMana = item.flatManaRestore + Mathf.RoundToInt(target.GetMaxMana() * item.percentMaxManaRestore);
            if (totalMana > 0)
            {
                target.currentMana = Mathf.Min(target.GetMaxMana(), target.currentMana + totalMana);
            }

            // 2. Status Cleansing
            if (item.cleanseAllNegativeEffects)
            {
                target.activeEffects.Clear();
            }
            else if (item.statusesToCleanse != null && item.statusesToCleanse.Length > 0)
            {
                for (int i = target.activeEffects.Count - 1; i >= 0; i--)
                {
                    foreach (string cleanseName in item.statusesToCleanse)
                    {
                        if (string.Equals(target.activeEffects[i].Name, cleanseName, StringComparison.OrdinalIgnoreCase))
                        {
                            target.activeEffects.RemoveAt(i);
                            break;
                        }
                    }
                }
            }

            // 3. Temporary Stat Buffs (Combat Tonics) and Flee Mechanics
            if (item.guaranteesFlee)
            {
                if (isInCombat && isBossBattle)
                {
                    if (item.buffDurationTurns > 0 && item.tempBonusSpeed != 0)
                    {
                        target.ApplyStatBuff(new ActiveStatBuff(
                            name: item.consumableName,
                            ad: 0,
                            ap: 0,
                            ar: 0,
                            mr: 0,
                            speed: item.tempBonusSpeed,
                            manaRegen: 0,
                            duration: item.buffDurationTurns
                        ));
                    }
                }
                else if (isInCombat)
                {
                    triggeredFlee = true;
                }
            }

            else if (item.buffDurationTurns > 0)
            {
                target.ApplyStatBuff(new ActiveStatBuff(
                    name: item.consumableName,
                    ad: item.tempBonusAD,
                    ap: item.tempBonusAP,
                    ar: item.tempBonusAR,
                    mr: item.tempBonusMR,
                    speed: item.tempBonusSpeed,
                    manaRegen: item.tempBonusManaRegen,
                    duration: item.buffDurationTurns
                ));
            }

            // 4. Offensive Throwables (e.g., Blight Flask)
            if (item.throwableDamage > 0)
            {
                DamagePayload payload = new DamagePayload(
                    amount: item.throwableDamage,
                    type: item.throwableDamageType,
                    percentPen: 0f,
                    isCrit: false,
                    attacker: user != null ? user.gameObject : null
                );

                int targetRes = item.throwableDamageType == DamageType.Physical ? target.GetTotalAR() : target.GetTotalMR();
                int finalDamage = CombatCalculator.CalculateDamage(payload, targetRes);
                target.TakeDamage(finalDamage);
            }

            if (item.applyAntiHealPct > 0f && item.antiHealDuration > 0)
            {
                DamagePayload zeroTick = new DamagePayload(0, DamageType.Pure, 0f, false, user != null ? user.gameObject : null);
                target.ApplyStatusEffect(new StatusEffect("Grievous Wounds", zeroTick, item.applyAntiHealPct, item.antiHealDuration));
            }

            // Deduct 1 from stack and clean up empty slot
            slot.quantity--;
            if (slot.quantity <= 0)
            {
                slots.RemoveAt(slotIndex);
            }

            string userName = user != null ? user.characterName : "Party";
            Debug.Log($"[{userName}] used {item.consumableName} on [{target.characterName}].");
            NotifyInventoryChanged();
            return true;
        }

        // =========================================================================
        // 4. UTILITIES & SORTING
        // =========================================================================

        public bool RemoveFromSlot(int slotIndex, int amount = 1)
        {
            if (!IsValidSlot(slotIndex) || amount <= 0) return false;

            slots[slotIndex].quantity -= amount;
            if (slots[slotIndex].quantity <= 0)
            {
                slots.RemoveAt(slotIndex);
            }

            NotifyInventoryChanged();
            return true;
        }

        public int GetConsumableCount(ConsumableData consumable)
        {
            if (consumable == null) return 0;
            int total = 0;
            foreach (var slot in slots)
            {
                if (slot.slotType == InventorySlotType.Consumable && slot.consumableItem == consumable)
                {
                    total += slot.quantity;
                }
            }
            return total;
        }

        public List<InventoryItemSaveData> ExportSaveData()
        {
            List<InventoryItemSaveData> savedItems = new List<InventoryItemSaveData>();
            foreach (InventorySlot slot in slots)
            {
                if (slot == null) continue;

                if (slot.slotType == InventorySlotType.Equipment && slot.equipmentItem != null)
                {
                    savedItems.Add(new InventoryItemSaveData
                    {
                        slotType = (int)InventorySlotType.Equipment,
                        itemId = slot.equipmentItem.itemId,
                        quantity = 1
                    });
                }
                else if (slot.slotType == InventorySlotType.Consumable && slot.consumableItem != null)
                {
                    savedItems.Add(new InventoryItemSaveData
                    {
                        slotType = (int)InventorySlotType.Consumable,
                        itemId = slot.consumableItem.consumableName,
                        quantity = slot.quantity
                    });
                }
            }
            return savedItems;
        }

        public void ImportSaveData(List<InventoryItemSaveData> savedItems)
        {
            if (savedItems == null) return;

            slots.Clear();
            foreach (InventoryItemSaveData saved in savedItems)
            {
                if (saved == null || string.IsNullOrWhiteSpace(saved.itemId)) continue;

                if (saved.slotType == (int)InventorySlotType.Equipment)
                {
                    ItemData item = FindEquipmentById(saved.itemId);
                    if (item != null) slots.Add(new InventorySlot(item));
                    else Debug.LogWarning("[Inventory] Saved equipment ID not found: " + saved.itemId);
                }
                else if (saved.slotType == (int)InventorySlotType.Consumable)
                {
                    ConsumableData item = FindConsumableByName(saved.itemId);
                    if (item != null && saved.quantity > 0)
                        AddConsumable(item, saved.quantity);
                    else if (item == null)
                        Debug.LogWarning("[Inventory] Saved consumable not found: " + saved.itemId);
                }
            }
            NotifyInventoryChanged();
        }

        public ItemData FindEquipmentById(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId) || equipmentCatalog == null) return null;
            foreach (ItemData item in equipmentCatalog)
                if (item != null && string.Equals(item.itemId, itemId, StringComparison.OrdinalIgnoreCase))
                    return item;
            return null;
        }

        public ConsumableData FindConsumableByName(string itemName)
        {
            if (string.IsNullOrWhiteSpace(itemName) || consumableCatalog == null) return null;
            foreach (ConsumableData item in consumableCatalog)
                if (item != null && string.Equals(item.consumableName, itemName, StringComparison.OrdinalIgnoreCase))
                    return item;
            return null;
        }

        public void SortInventory()
        {
            slots.Sort((a, b) =>
            {
                if (a.slotType != b.slotType)
                    return a.slotType == InventorySlotType.Consumable ? -1 : 1;

                return string.Compare(a.ItemName, b.ItemName, StringComparison.OrdinalIgnoreCase);
            });

            NotifyInventoryChanged();
        }

        private void NotifyInventoryChanged()
        {
            OnInventoryChanged?.Invoke();

            // Test-map inventory changes should reach the existing cloud autosave.
            if (GameStateManager.Instance != null &&
                SupabaseCloudSave.Instance != null)
            {
                SupabaseCloudSave.Instance.RequestAutoSave();
            }
        }

        private bool IsValidSlot(int index) => index >= 0 && index < slots.Count;
    }
}
