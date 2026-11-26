using System.Collections.Generic;
using UnityEngine;

public enum StatusType { None, Stun, Burning, Bleeding, Taunt }

[System.Serializable]
public class ActiveStatusEffect
{
    public StatusType type;
    public int remainingTurns;
    public float effectValue; // Represents DoT tick base amount or Taunt modifier
}

public class StatusEffectManager : MonoBehaviour
{
    public List<ActiveStatusEffect> activeEffects = new List<ActiveStatusEffect>();

    public bool IsStunned => activeEffects.Exists(e => e.type == StatusType.Stun);
    public float TauntModifier => activeEffects.Exists(e => e.type == StatusType.Taunt) ? 0.75f : 0f;

    public void ApplyStatus(StatusType type, int turns, float value = 0f)
    {
        ActiveStatusEffect existing = activeEffects.Find(e => e.type == type);
        if (existing != null)
        {
            existing.remainingTurns = Mathf.Max(existing.remainingTurns, turns);
        }
        else
        {
            activeEffects.Add(new ActiveStatusEffect { type = type, remainingTurns = turns, effectValue = value });
        }
    }

    public void CleanseOneStatus()
    {
        if (activeEffects.Count > 0)
        {
            activeEffects.RemoveAt(0);
        }
    }

    // Called at turn start—mirrors calculate_turn_tick_damage from your Python math
    public void ProcessTurnStartDoTs(float unitDefense, CombatSystem combatSystem)
    {
        for (int i = activeEffects.Count - 1; i >= 0; i--)
        {
            var effect = activeEffects[i];
            
            if (effect.type == StatusType.Burning || effect.type == StatusType.Bleeding)
            {
                // Calculates DoT tick damage against unit resistance
                float tickDamage = combatSystem.CalculateMitigatedDamage(effect.effectValue, unitDefense, 0f);
                Debug.Log($"{gameObject.name} took {tickDamage} {effect.type} tick damage.");
            }

            effect.remainingTurns--;
            if (effect.remainingTurns <= 0)
            {
                activeEffects.RemoveAt(i);
            }
        }
    }
}