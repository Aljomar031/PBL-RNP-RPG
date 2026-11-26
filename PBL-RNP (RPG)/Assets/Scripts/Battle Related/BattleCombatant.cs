using UnityEngine;
using System;
using System.Collections.Generic;
using Revitalization.Combat;

public class BattleCombatant : MonoBehaviour
{
    public enum MoveEffect { Damage, Heal, HealAndCleanse, ApplyStatus, Reload }

    [Serializable]
    public class DamagePart
    {
        public DamageType damageType = DamageType.Physical;
        public float scalingPercent = 100f;
    }

    [Serializable]
    public class MoveData
    {
        public string moveId;
        public string moveName;
        [TextArea] public string description;
        public BattleUIFlow.TargetType targetType = BattleUIFlow.TargetType.SingleEnemy;
        public MoveEffect effect = MoveEffect.Damage;
        [Min(0), Tooltip("MP paid to use this move. Skills default to 15 MP; set free moves to 0.")]
        public int manaCost = 15;
        [Min(0.1f)] public float recoveryMultiplier = 1f;
        public List<DamagePart> damageParts = new List<DamagePart>();
        [Min(1)] public int hitCount = 1;
        [Range(0f, 1f)] public float statusChance;
        public string statusName;
        [Min(1)] public int statusDurationTurns = 1;
        public float statusDamageScalingPercent;
        public DamageType statusDamageType = DamageType.Magical;
        [Range(0f, 1f)] public float healMaxHpPercent;
    }

    [SerializeField] private string characterId;
    [SerializeField] private bool unlockedForParty;
    [SerializeField] private CharacterStats characterStats;
    [SerializeField] private CharacterCombatActions combatActions;
    [SerializeField] private Sprite battlePortrait;
    [SerializeField] private List<MoveData> basicAttacks = new List<MoveData>();
    [SerializeField] private List<MoveData> skills = new List<MoveData>();

    public string CharacterId => characterId;
    public bool UnlockedForParty => unlockedForParty;
    public CharacterStats Stats
    {
        get
        {
            if (characterStats == null)
                characterStats = GetComponent<CharacterStats>();
            return characterStats;
        }
    }

    public CharacterCombatActions Actions
    {
        get
        {
            if (combatActions == null)
                combatActions = GetComponent<CharacterCombatActions>();
            return combatActions;
        }
    }

    public Sprite Portrait
    {
        get
        {
            if (battlePortrait == null)
            {
                SpriteRenderer spriteRenderer = GetComponent<SpriteRenderer>();
                if (spriteRenderer != null)
                    battlePortrait = spriteRenderer.sprite;
            }
            return battlePortrait;
        }
    }
    public IReadOnlyList<MoveData> BasicAttacks => basicAttacks;
    public IReadOnlyList<MoveData> Skills => skills;

    public void SetUnlockedForParty(bool unlocked)
    {
        unlockedForParty = unlocked;
    }

    private void Awake()
    {
        if (characterStats == null)
            characterStats = GetComponent<CharacterStats>();

        if (combatActions == null)
            combatActions = GetComponent<CharacterCombatActions>();

        if (battlePortrait == null)
        {
            SpriteRenderer spriteRenderer = GetComponent<SpriteRenderer>();

            if (spriteRenderer != null)
                battlePortrait = spriteRenderer.sprite;
        }
    }
}
