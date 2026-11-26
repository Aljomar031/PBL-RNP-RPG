using System.Collections.Generic;
using UnityEngine;
using Revitalization.Combat;
using Revitalization.Items;

public class EquipmentManager : MonoBehaviour
{
    public List<ItemData> equippedItems = new List<ItemData>();

    // --- Core Stat Accumulators ---

    public int GetTotalBonusAD()
    {
        int total = 0;
        foreach (var item in equippedItems) if (item != null) total += item.bonusAD;
        return total;
    }

    public int GetTotalBonusAP()
    {
        int total = 0;
        foreach (var item in equippedItems) if (item != null) total += item.bonusAP;
        return total;
    }

    public int GetTotalBonusAR()
    {
        int total = 0;
        foreach (var item in equippedItems) if (item != null) total += item.bonusAR;
        return total;
    }

    public int GetTotalBonusMR()
    {
        int total = 0;
        foreach (var item in equippedItems) if (item != null) total += item.bonusMR;
        return total;
    }

    public int GetTotalBonusSpeed()
    {
        int total = 0;
        foreach (var item in equippedItems) if (item != null) total += item.bonusSpeed;
        return total;
    }

    public int GetTotalBonusMaxMana()
    {
        int total = 0;
        foreach (var item in equippedItems) if (item != null) total += item.bonusMaxMana;
        return total;
    }

    public int GetTotalBonusManaRegen()
    {
        int total = 0;
        foreach (var item in equippedItems) if (item != null) total += item.bonusManaRegen;
        return total;
    }

    public float GetTotalBonusHealPct()
    {
        float total = 0f;
        foreach (var item in equippedItems) if (item != null) total += item.bonusHealPct;
        return total;
    }

    public float GetTotalDamageReflectPct()
    {
        float total = 0f;
        foreach (var item in equippedItems) if (item != null) total += item.damageReflectPct;
        return total;
    }

    public float GetTotalGrievousWoundsOnHitPct()
    {
        float maxAntiHeal = 0f;
        foreach (var item in equippedItems)
        {
            if (item != null && item.appliesGrievousWoundsOnHit && item.grievousWoundsCutPct > maxAntiHeal)
            {
                maxAntiHeal = item.grievousWoundsCutPct;
            }
        }
        return maxAntiHeal;
    }

    public float GetTotalGrievousWoundsWhenHitPct()
    {
        float maxAntiHeal = 0f;
        foreach (var item in equippedItems)
        {
            if (item != null && item.appliesGrievousWoundsWhenHit && item.grievousWoundsCutPct > maxAntiHeal)
                maxAntiHeal = item.grievousWoundsCutPct;
        }
        return maxAntiHeal;
    }

    public int GetGrievousWoundsDuration(bool whenHit)
    {
        int duration = 0;
        foreach (var item in equippedItems)
        {
            if (item == null) continue;
            bool applies = whenHit ? item.appliesGrievousWoundsWhenHit : item.appliesGrievousWoundsOnHit;
            if (applies) duration = Mathf.Max(duration, item.statusDurationTurns);
        }
        return duration;
    }

    // --- Payload Construction ---

    /// <summary>
    /// Constructs a DamagePayload applying item penetration modifiers (AD/AP are already included in CharacterStats totals).
    /// </summary>
    public DamagePayload CreateItemModifiedPayload(int calculatedSkillDamage, DamageType skillDamageType, bool isCrit, float extraPercentPen = 0f)
    {
        return new DamagePayload(
            amount: calculatedSkillDamage,
            type: skillDamageType,
            percentPen: Mathf.Clamp01(extraPercentPen),
            isCrit: isCrit,
            attacker: gameObject
        );
    }

    // --- Equip / Unequip Swapping ---

    /// <summary>
    /// Equips an item into its matching ItemType slot (Weapon, Armor, Accessory).
    /// If occupied, swaps and returns the old ItemData so InventoryManager can put it back in the bag.
    /// </summary>
    public ItemData EquipItem(ItemData newItem)
    {
        if (newItem == null) return null;

        for (int i = 0; i < equippedItems.Count; i++)
        {
            if (equippedItems[i] != null && equippedItems[i].type == newItem.type)
            {
                ItemData previousItem = equippedItems[i];
                equippedItems[i] = newItem;
                return previousItem;
            }
        }

        equippedItems.Add(newItem);
        return null;
    }

    /// <summary>
    /// Removes and returns the equipped item of the specified ItemType.
    /// </summary>
    public ItemData UnequipSlot(ItemType typeToRemove)
    {
        for (int i = 0; i < equippedItems.Count; i++)
        {
            if (equippedItems[i] != null && equippedItems[i].type == typeToRemove)
            {
                ItemData removed = equippedItems[i];
                equippedItems.RemoveAt(i);
                return removed;
            }
        }

        return null;
    }
}
