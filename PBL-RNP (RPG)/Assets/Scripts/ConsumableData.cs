using UnityEngine;
using Revitalization.Combat;

namespace Revitalization.Items
{
    public enum ConsumableCategory
    {
        Healing,
        Mana,
        HybridRecovery,
        StatusCleanse,
        CombatBuff,
        Throwable
    }

    [CreateAssetMenu(fileName = "NewConsumable", menuName = "Revitalization/Items/Consumable Data")]
    public class ConsumableData : ScriptableObject
    {
        [Header("Identity & Inventory Rules")]
        public string consumableName;
        [TextArea(2, 4)] public string description;
        public Sprite icon;
        public ItemRarity rarity = ItemRarity.Common;
        public ConsumableCategory category = ConsumableCategory.Healing;
        
        [Tooltip("Default 5 for standard consumables, 1-3 for powerful elixirs")]
        [Range(1, 10)] public int maxStackSize = 5;
        public bool usableOutsideCombat = true;

        [Header("Direct Recovery")]
        public int flatHealAmount = 0;
        [Range(0f, 1f)] public float percentMaxHPHeal = 0f;
        public int flatManaRestore = 0;
        [Range(0f, 1f)] public float percentMaxManaRestore = 0f;

        [Header("Status Cleanse")]
        public bool cleanseAllNegativeEffects = false;
        [Tooltip("Specific status names to remove (e.g. Poison, Burn, Grievous Wounds)")]
        public string[] statusesToCleanse;

        [Header("Temporary Buffs (Turns)")]
        public int buffDurationTurns = 0;
        public int tempBonusAD = 0;
        public int tempBonusAP = 0;
        public int tempBonusAR = 0;
        public int tempBonusMR = 0;
        public int tempBonusSpeed = 0;
        public int tempBonusManaRegen = 0;

        [Header("Offensive / Utility")]
        public int throwableDamage = 0;
        public DamageType throwableDamageType = DamageType.Magical;
        [Range(0f, 1f)] public float applyAntiHealPct = 0f;
        public int antiHealDuration = 0;
        public bool guaranteesFlee = false;
    }
}