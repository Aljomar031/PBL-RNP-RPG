using UnityEngine;
using Revitalization.Items;

public class FixedBattleTrigger : MonoBehaviour
{
    [SerializeField] private BattleManager battleManager;
    [SerializeField] private BattleCombatant[] enemies;
    [SerializeField] private bool isBossBattle;
    [SerializeField] private bool overrideXPReward;
    [SerializeField, Min(0)] private int xpReward = 25;

    [Header("Optional Encounter-Specific Rewards")]
    [SerializeField] private bool overrideVictoryRewards;
    [SerializeField] private EncounterLootBundle victoryRewards = new EncounterLootBundle();

    [Header("Quest Requirement")]
    [SerializeField] private string requiredQuestID;
    [SerializeField] private RequiredQuestStatus requiredQuestStatus = RequiredQuestStatus.Any;
    [SerializeField] private string requiredQuestStage;
    [SerializeField] private bool triggerOnlyOnce = true;
    [Tooltip("Optional roster for this encounter only. Leave empty to use the BattleManager party list.")]
    [SerializeField] private BattleCombatant[] partyMembersForThisBattle;

    [Header("Quest Progress After Victory")]
    [SerializeField] private BattleQuestProgression questProgressionOnVictory = new BattleQuestProgression();

    private bool hasTriggered;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasTriggered ||
            !other.CompareTag("Player") ||
            battleManager == null ||
            BattleManager.IsBattleActive ||
            !IsQuestRequirementMet())
        {
            return;
        }

        if (enemies == null || enemies.Length == 0)
        {
            Debug.LogWarning("Add at least one enemy to FixedBattleTrigger.", this);
            return;
        }

        battleManager.StartTriggeredBattleWithRewards(
            isBossBattle,
            overrideXPReward,
            xpReward,
            questProgressionOnVictory,
            overrideVictoryRewards ? victoryRewards : null,
            partyMembersForThisBattle,
            enemies);

        if (BattleManager.IsBattleActive)
            hasTriggered = triggerOnlyOnce;
    }

    private bool IsQuestRequirementMet()
    {
        bool checksStatus = requiredQuestStatus != RequiredQuestStatus.Any;
        bool checksStage = !string.IsNullOrWhiteSpace(requiredQuestStage);

        if (!checksStatus && !checksStage)
            return true;

        if (QuestManager.Instance == null || string.IsNullOrWhiteSpace(requiredQuestID))
            return false;

        if (checksStatus)
        {
            QuestManager.QuestStatus status =
                QuestManager.Instance.GetQuestStatus(requiredQuestID);

            if (requiredQuestStatus == RequiredQuestStatus.NotStarted &&
                status != QuestManager.QuestStatus.NotStarted)
                return false;

            if (requiredQuestStatus == RequiredQuestStatus.Active &&
                status != QuestManager.QuestStatus.Active)
                return false;

            if (requiredQuestStatus == RequiredQuestStatus.Completed &&
                status != QuestManager.QuestStatus.Completed)
                return false;
        }

        if (checksStage &&
            QuestManager.Instance.GetQuestStage(requiredQuestID) != requiredQuestStage)
        {
            return false;
        }

        return true;
    }
}
