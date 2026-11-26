using UnityEngine;
using Revitalization.Combat;

namespace Revitalization.Items
{
    public enum ItemType
    {
        Weapon,
        Armor,
        Accessory,
        Consumable
    }

    public enum ItemRarity
    {
        Starter,
        Common,
        Uncommon,
        Rare,
        Epic,
        Legendary
    }

    [CreateAssetMenu(fileName = "New_Item", menuName = "Revitalization/Item Data")]
    public class ItemData : ScriptableObject
    {
        [Header("Item Metadata")]
        public string itemId;
        public string itemName;
        [TextArea(2, 5)] public string description;
        public Sprite icon;
        public ItemType type;
        public ItemRarity rarity;

        [Header("Stat Levers (Supports + / - Values)")]
        public int bonusAD;             // Physical Damage
        public int bonusAP;             // Magic Damage
        public int bonusAR;             // Armor
        public int bonusMR;             // Magic Resist
        public int bonusSpeed;          // Turn order modifier
        public int bonusMaxMana;        // Max Mana pool
        public int bonusManaRegen;      // Mana per turn

        [Header("Special Utility & Mechanics")]
        [Range(0f, 1f)] public float bonusHealPct;        // Increased Healing (Heal+)
        [Range(0f, 1f)] public float damageReflectPct;   // Thorns percentage
        
        [Header("On-Hit / On-Defense Effects")]
        public bool appliesGrievousWoundsOnHit;
        public bool appliesGrievousWoundsWhenHit;
        [Range(0f, 1f)] public float grievousWoundsCutPct = 0.40f; // Default -40% Healing
        public int statusDurationTurns = 2;
    }
}