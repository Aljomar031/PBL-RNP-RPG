using UnityEngine;
using Revitalization.Combat;
using Revitalization.Items;

namespace Revitalization.Combat
{
    /// <summary>
    /// Handles character action execution by pulling live total stats and equipment modifiers,
    /// constructing DamagePayload structs, and passing them to CombatCalculator.
    /// </summary>
    public class CharacterCombatActions : MonoBehaviour
    {
        [Header("System References")]
        [SerializeField] private CharacterStats characterStats;
        [SerializeField] private EquipmentManager equipmentManager;

        private void Awake()
        {
            if (characterStats == null) characterStats = GetComponent<CharacterStats>();
            if (equipmentManager == null) equipmentManager = GetComponent<EquipmentManager>();
        }

        /// <summary>
        /// Executes a skill attack by factoring in level scaling, Act 3 awakening, tonics, and equipped item bonuses,
        /// constructing a DamagePayload, and calculating final mitigated damage against a target.
        /// </summary>
        public void ExecuteSkillAttack(
            CharacterStats target, 
            float skillScalingPct, 
            DamageType skillDamageType, 
            float flatSkillBonus = 0f, 
            float critChance = 0.15f)
        {
            if (target == null || characterStats == null) return;

            // 1. Pull live offensive stat (Total AD for Physical, Total AP for Magic/True)
            float offensiveStat = (skillDamageType == DamageType.Physical)
                ? characterStats.GetTotalAD()
                : characterStats.GetTotalAP();

            float rawBaseDamage = (offensiveStat * (skillScalingPct / 100f)) + flatSkillBonus;
            int calculatedBaseAmount = Mathf.RoundToInt(rawBaseDamage);

            // 2. Roll for critical hit
            bool isCrit = Random.value <= critChance;

            // 3. Construct DamagePayload using EquipmentManager if available
            DamagePayload payload;
            if (equipmentManager != null)
            {
                payload = equipmentManager.CreateItemModifiedPayload(calculatedBaseAmount, skillDamageType, isCrit);
            }
            else
            {
                payload = new DamagePayload(
                    amount: calculatedBaseAmount,
                    type: skillDamageType,
                    percentPen: 0f,
                    isCrit: isCrit,
                    attacker: gameObject
                );
            }

            // 4. Delegate math to stateless backend engine using live Total AR or Total MR
            int targetResistance = (skillDamageType == DamageType.Physical)
                ? target.GetTotalAR()
                : target.GetTotalMR();

            int finalDamage = CombatCalculator.CalculateDamage(payload, targetResistance);

            // 5. Apply calculated damage to defender
            target.TakeDamage(finalDamage);

            // Apply the equipped attacker's anti-heal effect after a successful hit.
            if (equipmentManager != null)
            {
                ApplyGrievousWounds(
                    target,
                    equipmentManager.GetTotalGrievousWoundsOnHitPct(),
                    equipmentManager.GetGrievousWoundsDuration(false),
                    gameObject);
            }

            // Armor with Thorns reflects part of the hit and can wound the attacker.
            EquipmentManager targetEquipment = target.GetComponent<EquipmentManager>();
            if (targetEquipment != null)
            {
                float thorns = targetEquipment.GetTotalDamageReflectPct();
                int reflectedDamage = Mathf.RoundToInt(finalDamage * thorns);
                if (reflectedDamage > 0)
                    characterStats.TakeDamage(reflectedDamage);

                ApplyGrievousWounds(
                    characterStats,
                    targetEquipment.GetTotalGrievousWoundsWhenHitPct(),
                    targetEquipment.GetGrievousWoundsDuration(true),
                    target.gameObject);
            }

            Debug.Log($"[{characterStats.characterName}] executed skill against [{target.characterName}] for {finalDamage} final damage! (Crit: {isCrit})");
        }

        private void ApplyGrievousWounds(CharacterStats target, float antiHealPct, int duration, GameObject source)
        {
            if (target == null || antiHealPct <= 0f || duration <= 0) return;

            StatusEffect existingEffect = target.activeEffects.Find(
                effect => effect.Name == "Grievous Wounds");
            if (existingEffect != null)
            {
                existingEffect.AntiHealFactor = Mathf.Max(existingEffect.AntiHealFactor, antiHealPct);
                existingEffect.RemainingTurns = Mathf.Max(existingEffect.RemainingTurns, duration);
                return;
            }

            DamagePayload noTickDamage = new DamagePayload(
                amount: 0,
                type: DamageType.Pure,
                attacker: source);

            target.ApplyStatusEffect(new StatusEffect(
                "Grievous Wounds",
                noTickDamage,
                antiHealPct,
                duration));
        }

        /// <summary>
        /// Applies an active status effect (e.g., Burn, Bleed, Poison) to a target using live AD/AP scaling.
        /// </summary>
        public void ExecuteStatusEffectApplication(
            CharacterStats target, 
            string statusName, 
            float tickScalingPct, 
            DamageType tickDamageType, 
            int durationTurns, 
            float antiHealCut = 0f)
        {
            if (target == null || characterStats == null) return;

            float offensiveStat = (tickDamageType == DamageType.Physical)
                ? characterStats.GetTotalAD()
                : characterStats.GetTotalAP();

            int rawTickAmount = Mathf.RoundToInt(offensiveStat * (tickScalingPct / 100f));
            
            // Build DotPayload for turn ticks
            DamagePayload dotPayload = new DamagePayload(
                amount: rawTickAmount,
                type: tickDamageType,
                percentPen: 0f,
                isCrit: false,
                attacker: gameObject
            );

            StatusEffect effect = new StatusEffect(statusName, dotPayload, antiHealCut, durationTurns);
            target.ApplyStatusEffect(effect);
        }
    }
}
