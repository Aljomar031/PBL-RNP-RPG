using System;
using System.Collections.Generic;
using UnityEngine;

namespace Revitalization.Items
{
    // This asset holds one merchant's pool and restock settings.
    [CreateAssetMenu(fileName = "New_Merchant_Shop", menuName = "Revitalization/Shops/Merchant Shop")]
    public class MerchantShopData : ScriptableObject
    {
        public string merchantId;
        public string merchantName;
        public bool canSellItems = true;
        [Min(1f)] public float restockSeconds = 300f;

        [Header("Items this merchant is allowed to stock")]
        public List<ItemData> equipmentPool = new List<ItemData>();
        public List<ConsumableData> consumablePool = new List<ConsumableData>();

        [Header("Stock rules, rolled when this shop first opens and after restocking")]
        public List<MerchantStockRule> stockRules = new List<MerchantStockRule>();
    }

    [Serializable]
    public class MerchantStockRule
    {
        public ItemRarity rarity;
        [Min(0)] public int itemCount = 1;
        [Min(1)] public int startingQuantity = 1;
        [Range(0f, 1f)] public float itemAppearanceChance = 1f;
        [Range(0f, 1f)] public float bonusQuantityChance;
        [Min(1)] public int bonusQuantityMin = 1;
        [Min(1)] public int bonusQuantityMax = 1;
    }

    // One rolled stock entry. Exactly one of equipment or consumable is set.
    [Serializable]
    public class MerchantStockEntry
    {
        public ItemData equipment;
        public ConsumableData consumable;
        public int quantity;

        public string DisplayName => equipment != null
            ? equipment.itemName
            : consumable != null ? consumable.consumableName : "Missing Item";

        public Sprite Icon => equipment != null
            ? equipment.icon
            : consumable != null ? consumable.icon : null;

        public ItemRarity Rarity => equipment != null
            ? equipment.rarity
            : consumable != null ? consumable.rarity : ItemRarity.Common;

        public bool IsConsumable => consumable != null;
    }

    // Shop prices use the agreed rarity base, then add the item's net stat/effect modifier.
    public static class MerchantPricing
    {
        public static int GetSellPrice(ItemData item)
        {
            if (item == null) return 0;

            float modifier = (item.bonusAD + item.bonusAP + item.bonusAR + item.bonusMR +
                              item.bonusSpeed + item.bonusMaxMana + item.bonusManaRegen) * 0.01f;

            modifier += item.bonusHealPct * 0.20f;
            modifier += item.damageReflectPct * 0.20f;

            if (item.appliesGrievousWoundsOnHit || item.appliesGrievousWoundsWhenHit)
                modifier += item.grievousWoundsCutPct * 0.20f;

            return ApplyModifier(GetBasePrice(item.rarity), modifier);
        }

        public static int GetSellPrice(ConsumableData item)
        {
            if (item == null) return 0;

            // Temporary stat tonics and percentage-based effects use the same simple modifiers.
            float modifier = (item.tempBonusAD + item.tempBonusAP + item.tempBonusAR +
                              item.tempBonusMR + item.tempBonusSpeed + item.tempBonusManaRegen) * 0.01f;
            modifier += item.percentMaxHPHeal * 0.20f;
            modifier += item.percentMaxManaRestore * 0.20f;
            modifier += item.applyAntiHealPct * 0.20f;

            return ApplyModifier(GetBasePrice(item.rarity), modifier);
        }

        public static int GetBuyPrice(ItemData item) => GetSellPrice(item) * 2;
        public static int GetBuyPrice(ConsumableData item) => GetSellPrice(item) * 2;

        public static int GetBasePrice(ItemRarity rarity)
        {
            switch (rarity)
            {
                case ItemRarity.Common: return 35;
                case ItemRarity.Uncommon: return 75;
                case ItemRarity.Rare: return 150;
                case ItemRarity.Epic: return 350;
                case ItemRarity.Legendary: return 1000;
                default: return 35;
            }
        }

        private static int ApplyModifier(int basePrice, float modifier)
        {
            return Mathf.Max(0, Mathf.RoundToInt(basePrice * Mathf.Max(0f, 1f + modifier)));
        }
    }
}
