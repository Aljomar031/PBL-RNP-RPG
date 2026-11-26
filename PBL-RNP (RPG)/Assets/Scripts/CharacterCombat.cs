using UnityEngine;

public class CharacterCombat : MonoBehaviour
{
    public string characterName;
    public float baseAttack = 100f;
    public float baseDefense = 50f;
    public float currentHealth = 500f;
    public float maxHealth = 500f;

    [Header("Oclarius Reload State")]
    public int reloadCount = 0; // Tracks Oclarius gun degradation (25% reduction per reload, max 5)

    private StatusEffectManager statusManager;
    private CombatSystem combatSystem;

    private void Awake()
    {
        statusManager = GetComponent<StatusEffectManager>();
        combatSystem = FindFirstObjectByType<CombatSystem>();
    }

    // =========================================================================
    // 1. HELIOS MOVESET
    // =========================================================================
    public void Helios_SwordSlash(CharacterCombat target)
    {
        // Deals 100% physical damage
        ExecuteAttack(target, scalingPct: 100f, flatBonus: 0f, armorPen: 0f);
    }

    public void Helios_Entangle(CharacterCombat[] allEnemies)
    {
        // Deals 75% magic damage to all enemies with a 15% stun chance
        foreach (var enemy in allEnemies)
        {
            ExecuteAttack(enemy, scalingPct: 75f, flatBonus: 0f, armorPen: 0f);
            if (Random.value <= 0.15f)
            {
                enemy.statusManager.ApplyStatus(StatusType.Stun, turns: 1);
            }
        }
    }

    public void Helios_HeavySlash(CharacterCombat target)
    {
        // Deals 125% physical damage to a single enemy
        ExecuteAttack(target, scalingPct: 125f, flatBonus: 0f, armorPen: 0f);
    }

    // =========================================================================
    // 2. YUNALIA MOVESET
    // =========================================================================
    public void Yunalia_Punch(CharacterCombat target)
    {
        // Deals 50% physical and 50% magical damage
        ExecuteAttack(target, scalingPct: 50f, flatBonus: 0f, armorPen: 0f);
        ExecuteAttack(target, scalingPct: 50f, flatBonus: 0f, armorPen: 0f);
    }

    public void Yunalia_Purify(CharacterCombat target)
    {
        // Heals 25% and cleanses one status effect
        float healAmount = target.maxHealth * 0.25f;
        target.currentHealth = Mathf.Min(target.maxHealth, target.currentHealth + healAmount);
        target.statusManager.CleanseOneStatus();
    }

    public void Yunalia_RapidPunches(CharacterCombat target)
    {
        // Deals 50% damage to a single enemy three times
        for (int i = 0; i < 3; i++)
        {
            ExecuteAttack(target, scalingPct: 50f, flatBonus: 0f, armorPen: 0f);
        }
    }

    // =========================================================================
    // 3. OCLARIUS MOVESET
    // =========================================================================
    public void Oclarius_WizardShank(CharacterCombat target)
    {
        // Deals 25% physical damage and 75% magical damage
        ExecuteAttack(target, scalingPct: 25f, flatBonus: 0f, armorPen: 0f);
        ExecuteAttack(target, scalingPct: 75f, flatBonus: 0f, armorPen: 0f);
    }

    public void Oclarius_Gun(CharacterCombat target)
    {
        // Base 250% physical damage, reduced by 25% per reload count (max 5)
        float penaltyPct = Mathf.Min(reloadCount, 5) * 25f;
        float effectiveScaling = Mathf.Max(0f, 250f - penaltyPct);
        ExecuteAttack(target, scalingPct: effectiveScaling, flatBonus: 0f, armorPen: 0f);
    }

    public void Oclarius_Fireball(CharacterCombat target)
    {
        // Deals 125% magic damage to single enemy with 15% chance to apply burning
        ExecuteAttack(target, scalingPct: 125f, flatBonus: 0f, armorPen: 0f);
        if (Random.value <= 0.15f)
        {
            target.statusManager.ApplyStatus(StatusType.Burning, turns: 3, value: baseAttack * 0.3f);
        }
    }

    public void Oclarius_Reload()
    {
        // Reloads the Gun action; each reload causes gun attack to deal 25% less damage (max 5)
        if (reloadCount < 5)
        {
            reloadCount++;
            Debug.Log($"Oclarius reloaded. Current reload stacks: {reloadCount} (Damage reduction: {reloadCount * 25}%)");
        }
    }

    // =========================================================================
    // 4. EREBOS MOVESET
    // =========================================================================
    public void Erebos_AxeSlash(CharacterCombat target)
    {
        // Deals 100% physical damage
        ExecuteAttack(target, scalingPct: 100f, flatBonus: 0f, armorPen: 0f);
    }

    public void Erebos_Taunt()
    {
        // Allows the enemy to target the user much more easily, by 75%
        statusManager.ApplyStatus(StatusType.Taunt, turns: 2, value: 0.75f);
    }

    public void Erebos_WideBlow(CharacterCombat[] allEnemies)
    {
        // Deals 90% damage to all enemies with a 15% chance of bleeding
        foreach (var enemy in allEnemies)
        {
            ExecuteAttack(enemy, scalingPct: 90f, flatBonus: 0f, armorPen: 0f);
            if (Random.value <= 0.15f)
            {
                enemy.statusManager.ApplyStatus(StatusType.Bleeding, turns: 3, value: baseAttack * 0.25f);
            }
        }
    }

    // Helper method connecting combat math directly to target state
    private void ExecuteAttack(CharacterCombat target, float scalingPct, float flatBonus, float armorPen)
    {
        float raw = combatSystem.CalculateSkillRawDamage(baseAttack, scalingPct, flatBonus);
        float finalDamage = combatSystem.CalculateMitigatedDamage(raw, target.baseDefense, armorPen);
        
        target.currentHealth = Mathf.Max(0f, target.currentHealth - finalDamage);
        Debug.Log($"{characterName} dealt {finalDamage} damage to {target.characterName}.");
    }
}