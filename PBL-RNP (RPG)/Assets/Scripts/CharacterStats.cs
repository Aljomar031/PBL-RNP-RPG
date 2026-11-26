using System.Collections.Generic;
using UnityEngine;
using Revitalization.Items;

namespace Revitalization.Combat
{
    [System.Serializable]
    public class ActiveStatBuff
    {
        public string buffName;
        public int bonusAD;
        public int bonusAP;
        public int bonusAR;
        public int bonusMR;
        public int bonusSpeed;
        public int bonusManaRegen;
        public int remainingTurns;

        public ActiveStatBuff(string name, int ad, int ap, int ar, int mr, int speed, int manaRegen, int duration)
        {
            buffName = name;
            bonusAD = ad;
            bonusAP = ap;
            bonusAR = ar;
            bonusMR = mr;
            bonusSpeed = speed;
            bonusManaRegen = manaRegen;
            remainingTurns = duration;
        }
    }

    public class CharacterStats : MonoBehaviour
    {
        public const int MAX_LEVEL = 50;

        [Header("Identity & Progression")]
        public string characterName;
        [Range(1, MAX_LEVEL)] public int level = 1;
        public int currentXP = 0;
        public int xpToNextLevel = 50;

        [Header("XP Grind Tuning")]
        public int baseLevelOneXP = 50;
        [Tooltip("Higher values = steeper late-game grind (1.35 is classic RPG pacing)")]
        public float xpExponent = 1.35f;

        [Header("Story Milestone: Act 3 Mana Awakening")]
        public bool isManaAwakened = false;
        public int awakenedBonusMaxMana = 25;
        public int awakenedBonusManaRegen = 5;
        public float awakenedBonusAP = 6f;
        public int awakenedBonusMR = 4;

        [Header("Level 1 Base Vitals")]
        public int baseMaxHP = 120;
        public int currentHP = 120;
        public int baseMaxMana = 50;
        public int currentMana = 50;
        public int baseManaRegen = 10;

        [Header("Level 1 Base Combat Stats")]
        public float baseAttack = 15f;       // AD
        public float baseMagicPower = 12f;   // AP
        public float baseDefense = 15f;      // AR
        public float baseMagicResist = 12f;  // MR
        public int baseSpeed = 12;

        [Header("Per-Level Stat Growth")]
        public int hpPerLevel = 8;
        public int manaPerLevel = 1;
        public float adPerLevel = 0.75f;
        public float apPerLevel = 0.40f;
        public float arPerLevel = 0.60f;
        public float mrPerLevel = 0.40f;
        public float speedPerLevel = 0.10f;

        [Header("Act 3 Awakened Per-Level Growth")]
        public int awakenedManaPerLevel = 2;
        public float awakenedApPerLevel = 0.85f;

        [Header("Active Status Effects & Buffs")]
        public List<StatusEffect> activeEffects = new List<StatusEffect>();
        public List<ActiveStatBuff> activeStatBuffs = new List<ActiveStatBuff>();

        private EquipmentManager equipmentManager;

        private void Awake()
        {
            equipmentManager = GetComponent<EquipmentManager>();
            xpToNextLevel = CalculateXPForLevel(level);
            InitializeVitals();
        }

        public void InitializeVitals()
        {
            currentHP = GetMaxHP();
            currentMana = GetMaxMana();
        }

        // =========================================================================
        // 1. STORY MILESTONE & LEVEL PROGRESSION (CAP: 50)
        // =========================================================================

        public void TriggerAct3Awakening()
        {
            if (isManaAwakened) return;

            isManaAwakened = true;
            currentMana = GetMaxMana();
            Debug.Log($"[{characterName}] awakened natural mana attunement! AP, Max Mana, and Mana Regen surged.");
        }

        public int CalculateXPForLevel(int currentLvl)
        {
            if (currentLvl >= MAX_LEVEL) return 0;
            return Mathf.RoundToInt(baseLevelOneXP * Mathf.Pow(currentLvl, xpExponent));
        }

        public void GainXP(int amount)
        {
            if (level >= MAX_LEVEL) return;

            currentXP += amount;
            while (currentXP >= xpToNextLevel && level < MAX_LEVEL)
            {
                currentXP -= xpToNextLevel;
                LevelUp();
            }

            if (level >= MAX_LEVEL)
            {
                currentXP = 0;
                xpToNextLevel = 0;
            }
        }

        public void LevelUp()
        {
            if (level >= MAX_LEVEL) return;

            level++;
            xpToNextLevel = CalculateXPForLevel(level);

            currentHP = GetMaxHP();
            currentMana = GetMaxMana();

            Debug.Log($"[{characterName}] leveled up to Level {level}! (Next level: {xpToNextLevel} XP)");
        }

        // =========================================================================
        // 2. TOTAL STAT CALCULATIONS (BASE + LEVEL + AWAKENING + GEAR + BUFFS)
        // =========================================================================

        private int LevelsGained => Mathf.Max(0, level - 1);

        public int GetMaxHP()
        {
            return baseMaxHP + (hpPerLevel * LevelsGained);
        }

        public int GetMaxMana()
        {
            int activeManaGrowth = isManaAwakened ? awakenedManaPerLevel : manaPerLevel;
            int awakeningFlat = isManaAwakened ? awakenedBonusMaxMana : 0;
            int itemMana = equipmentManager != null ? equipmentManager.GetTotalBonusMaxMana() : 0;

            return Mathf.Max(0, baseMaxMana + (activeManaGrowth * LevelsGained) + awakeningFlat + itemMana);
        }

        public int GetManaRegen()
        {
            int levelBonus = isManaAwakened ? (LevelsGained / 5) : (LevelsGained / 10);
            int awakeningFlat = isManaAwakened ? awakenedBonusManaRegen : 0;
            int itemRegen = equipmentManager != null ? equipmentManager.GetTotalBonusManaRegen() : 0;
            int buffRegen = 0;
            foreach (var b in activeStatBuffs) buffRegen += b.bonusManaRegen;

            return Mathf.Max(0, baseManaRegen + levelBonus + awakeningFlat + itemRegen + buffRegen);
        }

        public float GetTotalAD()
        {
            float scaledAD = baseAttack + (adPerLevel * LevelsGained);
            int itemAD = equipmentManager != null ? equipmentManager.GetTotalBonusAD() : 0;
            int buffAD = 0;
            foreach (var b in activeStatBuffs) buffAD += b.bonusAD;

            return Mathf.Max(1f, scaledAD + itemAD + buffAD);
        }

        public float GetTotalAP()
        {
            float activeApGrowth = isManaAwakened ? awakenedApPerLevel : apPerLevel;
            float awakeningFlat = isManaAwakened ? awakenedBonusAP : 0f;
            float scaledAP = baseMagicPower + (activeApGrowth * LevelsGained) + awakeningFlat;
            int itemAP = equipmentManager != null ? equipmentManager.GetTotalBonusAP() : 0;
            int buffAP = 0;
            foreach (var b in activeStatBuffs) buffAP += b.bonusAP;

            return Mathf.Max(0f, scaledAP + itemAP + buffAP);
        }

        public int GetTotalAR()
        {
            int scaledAR = Mathf.RoundToInt(baseDefense + (arPerLevel * LevelsGained));
            int itemAR = equipmentManager != null ? equipmentManager.GetTotalBonusAR() : 0;
            int buffAR = 0;
            foreach (var b in activeStatBuffs) buffAR += b.bonusAR;

            return Mathf.Max(0, scaledAR + itemAR + buffAR);
        }

        public int GetTotalMR()
        {
            int awakeningFlat = isManaAwakened ? awakenedBonusMR : 0;
            int scaledMR = Mathf.RoundToInt(baseMagicResist + (mrPerLevel * LevelsGained)) + awakeningFlat;
            int itemMR = equipmentManager != null ? equipmentManager.GetTotalBonusMR() : 0;
            int buffMR = 0;
            foreach (var b in activeStatBuffs) buffMR += b.bonusMR;

            return Mathf.Max(0, scaledMR + itemMR + buffMR);
        }

        public int GetTotalSpeed()
        {
            int scaledSpeed = Mathf.RoundToInt(baseSpeed + (speedPerLevel * LevelsGained));
            int itemSpeed = equipmentManager != null ? equipmentManager.GetTotalBonusSpeed() : 0;
            int buffSpeed = 0;
            foreach (var b in activeStatBuffs) buffSpeed += b.bonusSpeed;

            return Mathf.Max(1, scaledSpeed + itemSpeed + buffSpeed);
        }

        // =========================================================================
        // 3. COMBAT VITALS, STATUS & TURN PROCESSING
        // =========================================================================

        public void TakeDamage(int damageAmount)
        {
            currentHP = Mathf.Max(0, currentHP - damageAmount);
            if (currentHP == 0)
            {
                Debug.Log($"[{characterName}] has been defeated!");
            }
        }

        // Spends mana only when the character has enough for the selected skill.
        public bool TrySpendMana(int amount)
        {
            if (amount < 0 || currentMana < amount)
                return false;

            currentMana -= amount;
            return true;
        }

        public void Heal(int rawHealAmount)
        {
            float bonusHeal = equipmentManager != null ? equipmentManager.GetTotalBonusHealPct() : 0f;
            int boostedHeal = Mathf.RoundToInt(rawHealAmount * (1f + bonusHeal));

            float maxAntiHeal = 0f;
            foreach (var effect in activeEffects)
            {
                if (effect.AntiHealFactor > maxAntiHeal) maxAntiHeal = effect.AntiHealFactor;
            }

            int finalHeal = CombatCalculator.CalculateHeal(boostedHeal, maxAntiHeal);
            currentHP = Mathf.Min(GetMaxHP(), currentHP + finalHeal);
        }

        public void ApplyStatusEffect(StatusEffect newEffect)
        {
            activeEffects.Add(newEffect);
        }

        public void ApplyStatBuff(ActiveStatBuff buff)
        {
            if (buff != null && buff.remainingTurns > 0)
            {
                activeStatBuffs.Add(buff);
            }
        }

        public void ProcessTurnEnd()
        {
            // 1. Natural Mana Regeneration
            currentMana = Mathf.Min(GetMaxMana(), currentMana + GetManaRegen());

            // 2. Tick down temporary stat buffs (Tonics)
            for (int i = activeStatBuffs.Count - 1; i >= 0; i--)
            {
                activeStatBuffs[i].remainingTurns--;
                if (activeStatBuffs[i].remainingTurns <= 0)
                {
                    Debug.Log($"[{characterName}] {activeStatBuffs[i].buffName} wore off.");
                    activeStatBuffs.RemoveAt(i);
                }
            }

            // 3. Tick down active StatusEffects (DoTs / Grievous Wounds)
            for (int i = activeEffects.Count - 1; i >= 0; i--)
            {
                StatusEffect effect = activeEffects[i];
                if (effect.DotPayload.BaseAmount > 0)
                {
                    int res = effect.DotPayload.Type == DamageType.Physical ? GetTotalAR() : GetTotalMR();
                    int dotDamage = CombatCalculator.CalculateDamage(effect.DotPayload, res);
                    TakeDamage(dotDamage);
                }

                effect.RemainingTurns--;
                if (effect.RemainingTurns <= 0)
                {
                    activeEffects.RemoveAt(i);
                }
            }
        }
    }
}
