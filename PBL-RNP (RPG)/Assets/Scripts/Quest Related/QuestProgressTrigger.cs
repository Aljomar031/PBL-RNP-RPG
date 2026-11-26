using UnityEngine;

// Put this on a trigger area to start, advance, or complete a quest when the Player enters.
[RequireComponent(typeof(BoxCollider2D))]
public class QuestProgressTrigger : MonoBehaviour
{
    public enum TriggerAction
    {
        StartQuest,
        SetQuestStage,
        CompleteQuest
    }

    [Header("Quest")]
    [SerializeField] private string questID;
    [SerializeField] private TriggerAction triggerAction = TriggerAction.SetQuestStage;

    [Tooltip("Optional. Leave blank to allow any current stage.")]
    [SerializeField] private string requiredCurrentStage;

    [Tooltip("Used when Trigger Action is Set Quest Stage.")]
    [SerializeField] private string nextStage;

    [Tooltip("Used when Trigger Action is Start Quest.")]
    [SerializeField] private string initialStage;

    [Header("Prerequisite Quest")]
    [Tooltip("Choose the required status of another quest. Set to Any and leave the stage blank to skip this check.")]
    [SerializeField] private string conditionQuestID;
    [SerializeField] private RequiredQuestStatus requiredStatus = RequiredQuestStatus.Any;
    [Tooltip("Optional. If set, the prerequisite quest must also be at this exact stage.")]
    [SerializeField] private string conditionQuestStage;

    [Header("Required Quest Item")]
    [Tooltip("If enabled, the player must have collected this quest item before this trigger can progress the quest.")]
    [SerializeField] private bool requireCollectedQuestItem;
    [Tooltip("Quest ID used when the item was collected. This can be the same as the Quest ID above.")]
    [SerializeField] private string requiredItemQuestID;
    [Tooltip("Item ID from the QuestItem component.")]
    [SerializeField] private string requiredItemID;
    [Min(1)]
    [Tooltip("Minimum total quantity required for this quest item.")]
    [SerializeField] private int requiredItemQuantity = 1;

    [Header("Optional Party Member Unlock")]
    [Tooltip("Set a Character ID to unlock that party member when this trigger succeeds.")]
    [SerializeField] private string characterIDToUnlock;

    [Tooltip("Optional. Activated after this character is unlocked. Assign the follower object here.")]
    [SerializeField] private GameObject objectToActivateOnUnlock;

    [Tooltip("Optional. Hidden after this character is unlocked. Assign the old NPC object here.")]
    [SerializeField] private GameObject objectToHideOnUnlock;

    [Header("Optional Dialogue After Progress")]
    [Tooltip("If assigned, start this NPC's available dialogue after the trigger succeeds.")]
    [SerializeField] private InteractableNPC dialogueToStartAfterProgress;

    [Header("Trigger")]
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private bool triggerOnlyOnce = true;

    private bool hasTriggered;
    private bool hasTriggeredDuringCurrentStay;
    private bool warnedAboutItemSetup;
    private bool hasAppliedUnlockVisibility;
    private bool lastAppliedUnlockedState;

    private void Update()
    {
        UpdateUnlockVisibility();
    }

    // Applies the saved unlock state when this map loads, and when cloud data arrives later.
    private void UpdateUnlockVisibility()
    {
        if (string.IsNullOrWhiteSpace(characterIDToUnlock) ||
            (objectToActivateOnUnlock == null && objectToHideOnUnlock == null) ||
            GameStateManager.Instance == null)
        {
            return;
        }

        bool isUnlocked = GameStateManager.Instance.IsCharacterUnlocked(characterIDToUnlock);
        if (hasAppliedUnlockVisibility && lastAppliedUnlockedState == isUnlocked)
            return;

        ApplyUnlockVisibility(isUnlocked);
        hasAppliedUnlockVisibility = true;
        lastAppliedUnlockedState = isUnlocked;
    }

    private void ApplyUnlockVisibility(bool isUnlocked)
    {
        if (objectToActivateOnUnlock != null)
            objectToActivateOnUnlock.SetActive(isUnlocked);

        if (objectToHideOnUnlock != null)
            objectToHideOnUnlock.SetActive(!isUnlocked);
    }

    private bool IsPrerequisiteMet()
    {
        bool checksStatus = requiredStatus != RequiredQuestStatus.Any;
        bool checksStage = !string.IsNullOrWhiteSpace(conditionQuestStage);

        if (!checksStatus && !checksStage)
            return true;

        if (string.IsNullOrWhiteSpace(conditionQuestID) || QuestManager.Instance == null)
            return false;

        if (checksStatus)
        {
            QuestManager.QuestStatus status =
                QuestManager.Instance.GetQuestStatus(conditionQuestID);

            if (requiredStatus == RequiredQuestStatus.NotStarted &&
                status != QuestManager.QuestStatus.NotStarted)
                return false;

            if (requiredStatus == RequiredQuestStatus.Active &&
                status != QuestManager.QuestStatus.Active)
                return false;

            if (requiredStatus == RequiredQuestStatus.Completed &&
                status != QuestManager.QuestStatus.Completed)
                return false;
        }

        if (checksStage &&
            QuestManager.Instance.GetQuestStage(conditionQuestID) != conditionQuestStage)
            return false;

        return true;
    }
    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryProgressQuest(other);
    }

    // Retry while the player stays inside. This also catches arrivals where the Player was teleported
    // into the trigger during scene startup and Unity did not send a fresh OnTriggerEnter2D event.
    private void OnTriggerStay2D(Collider2D other)
    {
        if (hasTriggered || hasTriggeredDuringCurrentStay ||
            other == null || !other.CompareTag(playerTag) ||
            QuestManager.Instance == null || string.IsNullOrWhiteSpace(questID))
        {
            return;
        }

        TryProgressQuest(other);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other != null && other.CompareTag(playerTag))
            hasTriggeredDuringCurrentStay = false;
    }

    private void TryProgressQuest(Collider2D other)
    {
        if (hasTriggered || hasTriggeredDuringCurrentStay ||
            other == null || !other.CompareTag(playerTag))
            return;

        if (QuestManager.Instance == null)
        {
            Debug.LogWarning("QuestProgressTrigger could not find QuestManager.", this);
            return;
        }

        if (string.IsNullOrWhiteSpace(questID))
        {
            Debug.LogWarning("QuestProgressTrigger needs a Quest ID.", this);
            return;
        }

        if (!HasRequiredQuestItem())
            return;

        // Use the same quest status and stage rules as the NPC dialogue.
        if (!IsPrerequisiteMet())
            return;

        if (triggerAction == TriggerAction.StartQuest)
        {
            if (QuestManager.Instance.GetQuestStatus(questID) !=
                QuestManager.QuestStatus.NotStarted)
                return;

            QuestManager.Instance.StartQuest(questID, initialStage);
        }
        else
        {
            if (!QuestManager.Instance.IsQuestActive(questID))
                return;

            // This prevents a door or area from skipping a quest step accidentally.
            if (!string.IsNullOrWhiteSpace(requiredCurrentStage) &&
                QuestManager.Instance.GetQuestStage(questID) != requiredCurrentStage)
            {
                return;
            }

            if (triggerAction == TriggerAction.SetQuestStage)
            {
                if (string.IsNullOrWhiteSpace(nextStage))
                {
                    Debug.LogWarning("QuestProgressTrigger needs a Next Stage.", this);
                    return;
                }

                QuestManager.Instance.SetQuestStage(questID, nextStage);
            }
            else
            {
                QuestManager.Instance.CompleteQuest(questID);
            }
        }

        if (!string.IsNullOrWhiteSpace(characterIDToUnlock))
        {
            if (GameStateManager.Instance != null)
            {
                GameStateManager.Instance.UnlockCharacter(characterIDToUnlock);
                ApplyUnlockVisibility(true);
                hasAppliedUnlockVisibility = true;
                lastAppliedUnlockedState = true;
            }
            else
                Debug.LogWarning("Could not unlock party member because GameStateManager was not found.", this);
        }

        hasTriggered = triggerOnlyOnce;
        hasTriggeredDuringCurrentStay = true;

        if (dialogueToStartAfterProgress != null)
        {
            if (DialogueManager.Instance == null)
            {
                Debug.LogWarning("QuestProgressTrigger could not find DialogueManager.", this);
                return;
            }

            InteractableNPC.DialogueSection section =
                dialogueToStartAfterProgress.GetAvailableDialogueSection();

            if (section != null)
                DialogueManager.Instance.StartDialogue(dialogueToStartAfterProgress, section);
            else
                Debug.LogWarning("No available dialogue section was found for the assigned NPC.", this);
        }
    }

    private bool HasRequiredQuestItem()
    {
        if (!requireCollectedQuestItem)
            return true;

        if (string.IsNullOrWhiteSpace(requiredItemQuestID) ||
            string.IsNullOrWhiteSpace(requiredItemID))
        {
            if (!warnedAboutItemSetup)
            {
                Debug.LogWarning(
                    "QuestProgressTrigger requires both an Item Quest ID and Item ID.", this);
                warnedAboutItemSetup = true;
            }

            return false;
        }

        return QuestManager.Instance.HasCollectedQuestItem(
            requiredItemQuestID,
            requiredItemID,
            requiredItemQuantity);
    }
}
