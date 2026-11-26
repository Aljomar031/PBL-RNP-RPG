using UnityEngine;

public class CombatSystem : MonoBehaviour
{
    public float CalculateSkillRawDamage(float casterAtk, float skillScalingPct, float flatBonus)
    {
        return (casterAtk * (skillScalingPct / 100f)) + flatBonus;
    }

    public float CalculateMitigatedDamage(float rawDamage, float defenderDef, float percentPen)
    {
        float effectiveDef = Mathf.Max(0f, defenderDef * (1f - Mathf.Clamp01(percentPen)));
        float defenseFactor = 100f / (100f + effectiveDef);
        return Mathf.Max(1f, Mathf.Round(rawDamage * defenseFactor));
    }
}