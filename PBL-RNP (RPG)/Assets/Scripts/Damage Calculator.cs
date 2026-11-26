using UnityEngine;

namespace Revitalization.Combat
{
    /// <summary>
    /// Pure, stateless math engine for damage, mitigation, healing, and turn-based status ticks.
    /// </summary>
    public static class CombatCalculator
    {
        // =========================================================================
        // 1. DAMAGE & MITIGATION CALCULATIONS
        // =========================================================================

        /// <summary>
        /// Calculates final mitigation damage using percentage armor penetration and League-style 100/(100+DEF) math.
        /// </summary>
        /// <param name="payload">The incoming damage payload from the attacker.</param>
        /// <param name="defenderResistance">Defender's Armor (for Physical) or Magic Resist (for Magical).</param>
        /// <returns>Final calculated integer damage to deduct from HP (minimum 1).</returns>
        public static int CalculateDamage(DamagePayload payload, int defenderResistance)
        {
            // Pure damage bypasses defense and penetration math entirely
            if (payload.Type == DamageType.Pure)
            {
                int pureDamage = payload.IsCritical ? payload.BaseAmount * 2 : payload.BaseAmount;
                return Mathf.Max(1, pureDamage);
            }

            // Step 1: Apply Percentage Armor/MR Penetration
            // Example: 100 armor with 25% Pen -> 100 * (1 - 0.25) = 75 Effective Armor
            float effectiveArmor = defenderResistance * (1f - payload.PercentPenetration);
            effectiveArmor = Mathf.Max(0f, effectiveArmor);

            // Step 2: Diminishing returns mitigation ratio: 100 / (100 + Effective Armor)
            float damageMultiplier = 100f / (100f + effectiveArmor);
            float finalDamage = payload.BaseAmount * damageMultiplier;

            // Step 3: Apply Critical Strike multiplier
            if (payload.IsCritical)
            {
                finalDamage *= 2.0f;
            }

            // Guarantee a minimum of 1 damage on non-zero attacks
            return Mathf.Max(1, Mathf.RoundToInt(finalDamage));
        }

        // =========================================================================
        // 2. HEALING & ANTI-HEAL CALCULATIONS
        // =========================================================================

        /// <summary>
        /// Calculates effective healing received after applying the highest active Anti-Heal factor.
        /// </summary>
        /// <param name="rawHealAmount">Base incoming heal power.</param>
        /// <param name="maxAntiHealFactor">Highest active heal cut on target (e.g., 0.40f = 40% reduction).</param>
        /// <returns>Final calculated integer healing to add to HP.</returns>
        public static int CalculateHeal(int rawHealAmount, float maxAntiHealFactor)
        {
            float effectiveAntiHeal = Mathf.Clamp01(maxAntiHealFactor);
            float healMultiplier = 1f - effectiveAntiHeal;

            int finalHeal = Mathf.RoundToInt(rawHealAmount * healMultiplier);
            return Mathf.Max(0, finalHeal);
        }

        // =========================================================================
        // 3. TURN-BASED DOT & TICK CALCULATIONS
        // =========================================================================

        /// <summary>
        /// Computes a single turn-start tick damage for active status effects (e.g., Poison, Burn, Bleed).
        /// </summary>
        /// <param name="effect">Active status effect triggering its turn tick.</param>
        /// <param name="defenderResistance">Defender's corresponding resistance stat.</param>
        /// <returns>Final damage value for this turn tick.</returns>
        public static int CalculateTurnTickDamage(StatusEffect effect, int defenderResistance)
        {
            if (effect.DotPayload.BaseAmount <= 0) 
                return 0;

            return CalculateDamage(effect.DotPayload, defenderResistance);
        }
    }
}
namespace Revitalization.Combat
{
    public enum DamageType { Physical, Magical, Pure }

    [System.Serializable]
    public struct DamagePayload
    {
        public int BaseAmount;
        public DamageType Type;
        public bool IsCritical;
        [Range(0f, 1f)] public float PercentPenetration; // e.g., 0.30f = 30% Pen
        public GameObject Attacker;

        public DamagePayload(int amount, DamageType type, float percentPen = 0f, bool isCrit = false, GameObject attacker = null)
        {
            BaseAmount = amount;
            Type = type;
            PercentPenetration = Mathf.Clamp01(percentPen);
            IsCritical = isCrit;
            Attacker = attacker;
        }
    }

    public class StatusEffect
    {
        public string Name;
        public DamagePayload DotPayload;
        public float AntiHealFactor; // e.g., 0.40f = 40% heal cut
        public int RemainingTurns;

        public StatusEffect(string name, DamagePayload dotPayload, float antiHealFactor, int durationTurns)
        {
            Name = name;
            DotPayload = dotPayload;
            AntiHealFactor = Mathf.Clamp01(antiHealFactor);
            RemainingTurns = durationTurns;
        }
    }
}