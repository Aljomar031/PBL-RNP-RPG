
using UnityEngine;
using System.Collections.Generic;
using System.Collections;

public enum RequiredQuestStatus
{
    Any,
    NotStarted,
    Active,
    Completed
}

public enum RequiredItemStatus
{
    Any,
    NotCollected,
    Collected
}

public enum DialogueQuestAction
{
    None,
    StartQuest,
    SetQuestStage,
    CompleteQuest
}

public enum DialogueSpeaker
{
    NPC,
    Player,
    OtherNPC
}

public class InteractableNPC : InteractableBase
{
    [System.Serializable]
    public class DialogueLine
    {
        public DialogueSpeaker speaker = DialogueSpeaker.NPC;

        [Tooltip("Used when Speaker is Other NPC, for example Oclarius or Jomaral.")]
        public string otherSpeakerName;

        [TextArea(2, 5)]
        public string text;
    }

    [System.Serializable]
    public class DialogueSection
    {
        [Header("Section Information")]
        public string sectionID = "001";
        public string sectionTitle = "First Meeting";

        [Header("Conversation Lines")]
        [Tooltip("Use these to choose who is speaking on each line.")]
        public DialogueLine[] conversationLines;

        [Header("Older NPC-only Lines")]
        [Tooltip("Kept so existing dialogue in scenes still works. New dialogue should use Conversation Lines above.")]
        [TextArea(2, 5)]
        public string[] dialogueLines;

        [Header("Quest Conditions")]
        public string conditionQuestID;

        public RequiredQuestStatus requiredStatus =
            RequiredQuestStatus.Any;

        public string conditionQuestStage;

        [Header("Item Conditions")]
        public string conditionItemQuestID;
        public string conditionItemID;

        public RequiredItemStatus requiredItemStatus =
            RequiredItemStatus.Any;

        [Min(1)]
        [Tooltip("Minimum quantity required when Required Item Status is Collected.")]
        public int requiredItemQuantity = 1;

        [Header("Action After Dialogue Finishes")]
        public DialogueQuestAction questAction =
            DialogueQuestAction.None;

        public string actionQuestID;
        public string actionQuestStage;

        [Tooltip("Optional quest to start after this dialogue action finishes.")]
        public string startQuestAfterDialogueID;
        [Tooltip("Optional initial stage for the quest started above.")]
        public string initialStageForStartedQuest;
        [Tooltip("Optional dialogue section to continue with after this section closes.")]
        public string nextDialogueSectionAfterDialogue;

        [Header("Optional Scripted Loss Battle")]
        [Tooltip("Start a scripted-loss battle after this dialogue closes.")]
        public bool startScriptedLossBattleAfterDialogue;
        [Tooltip("Enemy combatants used for this scripted-loss battle. Leave empty to use this NPC's BattleCombatant.")]
        public BattleCombatant[] scriptedLossEnemies;
        [Tooltip("Dialogue section to automatically start after the party loses.")]
        public string dialogueSectionAfterScriptedLoss;

        [Header("Optional Scene Transition After Dialogue")]
        public string sceneToLoadAfterDialogue;
        public string spawnPointAfterDialogue;

        [Header("Optional Party Member Unlock")]
        [Tooltip("Set a Character ID here to unlock that party member when this dialogue section ends.")]
        public string characterIDToUnlock;

        [Tooltip("Optional. This object is activated after the character is unlocked.")]
        public GameObject objectToActivateOnUnlock;

        [Tooltip("Optional. This object is hidden after the character is unlocked.")]
        public GameObject objectToHideOnUnlock;
    }

    [Header("NPC Information")]
    [SerializeField] private string npcName = "Villager";

    [Header("Dialogue Sections")]
    [SerializeField] private DialogueSection[] dialogueSections;

    private bool[] hasAppliedUnlockState;
    private bool[] lastAppliedUnlockState;

    public string NPCName => npcName;

    private void Awake()
    {
        hasAppliedUnlockState = new bool[dialogueSections != null ? dialogueSections.Length : 0];
        lastAppliedUnlockState = new bool[hasAppliedUnlockState.Length];
    }

    private void Update()
    {
        UpdateUnlockVisibility();
    }

    // Keeps these objects correct when a scene loads or saved party data arrives.
    private void UpdateUnlockVisibility()
    {
        if (GameStateManager.Instance == null || dialogueSections == null)
            return;

        for (int i = 0; i < dialogueSections.Length; i++)
        {
            DialogueSection section = dialogueSections[i];
            if (section == null || string.IsNullOrWhiteSpace(section.characterIDToUnlock))
                continue;

            if (section.objectToActivateOnUnlock == null &&
                section.objectToHideOnUnlock == null)
                continue;

            bool isUnlocked =
                GameStateManager.Instance.IsCharacterUnlocked(section.characterIDToUnlock);

            if (hasAppliedUnlockState[i] && lastAppliedUnlockState[i] == isUnlocked)
                continue;

            ApplyUnlockVisibility(section, isUnlocked);
            hasAppliedUnlockState[i] = true;
            lastAppliedUnlockState[i] = isUnlocked;
        }
    }

    private void ApplyUnlockVisibility(DialogueSection section, bool isUnlocked)
    {
        if (section.objectToActivateOnUnlock != null)
            section.objectToActivateOnUnlock.SetActive(isUnlocked);

        if (section.objectToHideOnUnlock != null)
            section.objectToHideOnUnlock.SetActive(!isUnlocked);
    }

    public override void Interact()
    {
        DialogueSection section = GetAvailableDialogueSection();

        if (section == null)
        {
            Debug.Log("No available dialogue section for " + npcName);
            return;
        }

        if (GetDialogueLines(section).Length == 0)
        {
            Debug.LogWarning("Dialogue section has no lines.");
            return;
        }

        if (DialogueManager.Instance == null)
        {
            Debug.LogWarning("DialogueManager was not found.");
            return;
        }

        DialogueManager.Instance.StartDialogue(this, section);
    }

    public DialogueSection GetAvailableDialogueSection()
    {
        if (dialogueSections == null) return null;

        foreach (DialogueSection section in dialogueSections)
        {
            if (section == null) continue;

            if (IsSectionAvailable(section))
                return section;
        }

        return null;
    }

    // Starts a named dialogue section from a scripted event, such as a battle loss.
    public void StartDialogueSectionByID(string sectionID)
    {
        if (string.IsNullOrWhiteSpace(sectionID) || dialogueSections == null)
            return;

        foreach (DialogueSection section in dialogueSections)
        {
            if (section == null || section.sectionID != sectionID)
                continue;

            if (DialogueManager.Instance == null)
            {
                Debug.LogWarning("DialogueManager was not found.", this);
                return;
            }

            DialogueManager.Instance.StartDialogue(this, section);
            return;
        }

        Debug.LogWarning("Dialogue section was not found: " + sectionID, this);
    }

    private bool IsSectionAvailable(DialogueSection section)
    {
        if (section.requiredStatus != RequiredQuestStatus.Any)
        {
            if (string.IsNullOrWhiteSpace(section.conditionQuestID))
                return false;

            if (QuestManager.Instance == null)
                return false;

            QuestManager.QuestStatus status =
                QuestManager.Instance.GetQuestStatus(
                    section.conditionQuestID
                );

            switch (section.requiredStatus)
            {
                case RequiredQuestStatus.NotStarted:
                    if (status != QuestManager.QuestStatus.NotStarted)
                        return false;
                    break;

                case RequiredQuestStatus.Active:
                    if (status != QuestManager.QuestStatus.Active)
                        return false;
                    break;

                case RequiredQuestStatus.Completed:
                    if (status != QuestManager.QuestStatus.Completed)
                        return false;
                    break;
            }
        }

        // If a quest stage is specified, it must match.
        if (!string.IsNullOrWhiteSpace(section.conditionQuestStage))
        {
            if (QuestManager.Instance == null ||
                string.IsNullOrWhiteSpace(section.conditionQuestID))
            {
                return false;
            }

            string currentStage =
                QuestManager.Instance.GetQuestStage(
                    section.conditionQuestID
                );

            if (currentStage != section.conditionQuestStage)
                return false;
        }

        if (section.requiredItemStatus != RequiredItemStatus.Any)
        {
            if (string.IsNullOrWhiteSpace(section.conditionItemQuestID) ||
                string.IsNullOrWhiteSpace(section.conditionItemID))
            {
                return false;
            }

            if (QuestManager.Instance == null)
                return false;

            bool hasAny = QuestManager.Instance.HasCollectedQuestItem(
                section.conditionItemQuestID,
                section.conditionItemID
            );

            bool collected = QuestManager.Instance.HasCollectedQuestItem(
                section.conditionItemQuestID,
                section.conditionItemID,
                Mathf.Max(1, section.requiredItemQuantity)
            );

            if (section.requiredItemStatus == RequiredItemStatus.Collected
                && !collected)
            {
                return false;
            }

            if (section.requiredItemStatus == RequiredItemStatus.NotCollected &&
                hasAny)
            {
                return false;
            }
        }

        return true;
    }

    public string[] GetDialogueLines(DialogueSection section)
    {
        if (section == null)
            return new string[0];

        if (section.conversationLines != null && section.conversationLines.Length > 0)
        {
            List<string> lines = new List<string>();
            foreach (DialogueLine line in section.conversationLines)
                if (line != null) lines.Add(line.text ?? "");
            return lines.ToArray();
        }

        return section.dialogueLines ?? new string[0];
    }

    // Builds the name shown above each line, using NPC for old dialogue entries.
    public string[] GetDialogueSpeakers(
        DialogueSection section,
        string playerSpeakerName)
    {
        if (section == null)
            return new string[0];

        if (section.conversationLines == null || section.conversationLines.Length == 0)
        {
            string[] oldLines = section.dialogueLines ?? new string[0];
            string[] oldSpeakers = new string[oldLines.Length];
            for (int i = 0; i < oldSpeakers.Length; i++)
                oldSpeakers[i] = npcName;
            return oldSpeakers;
        }

        List<string> speakers = new List<string>();
        foreach (DialogueLine line in section.conversationLines)
        {
            if (line == null) continue;

            if (line.speaker == DialogueSpeaker.Player)
                speakers.Add(playerSpeakerName);
            else if (line.speaker == DialogueSpeaker.OtherNPC &&
                     !string.IsNullOrWhiteSpace(line.otherSpeakerName))
                speakers.Add(line.otherSpeakerName);
            else
                speakers.Add(npcName);
        }

        return speakers.ToArray();
    }

    public void ApplyDialogueAction(DialogueSection section)
    {
        if (section == null) return;

        if (QuestManager.Instance != null)
        {
            switch (section.questAction)
            {
                case DialogueQuestAction.StartQuest:
                    QuestManager.Instance.StartQuest(
                        section.actionQuestID,
                        section.actionQuestStage
                    );
                    break;

                case DialogueQuestAction.SetQuestStage:
                    QuestManager.Instance.SetQuestStage(
                        section.actionQuestID,
                        section.actionQuestStage
                    );
                    break;

                case DialogueQuestAction.CompleteQuest:
                    QuestManager.Instance.CompleteQuest(
                        section.actionQuestID
                    );
                    break;
            }

            if (!string.IsNullOrWhiteSpace(section.startQuestAfterDialogueID))
            {
                QuestManager.Instance.StartQuest(
                    section.startQuestAfterDialogueID,
                    section.initialStageForStartedQuest);
            }
        }
        else if (section.questAction != DialogueQuestAction.None ||
                 !string.IsNullOrWhiteSpace(section.startQuestAfterDialogueID))
            Debug.LogWarning("Quest action could not run because QuestManager was not found.", this);

        if (!string.IsNullOrWhiteSpace(section.characterIDToUnlock))
        {
            if (GameStateManager.Instance != null)
            {
                GameStateManager.Instance.UnlockCharacter(section.characterIDToUnlock);
                ApplyUnlockVisibility(section, true);
            }
            else
                Debug.LogWarning("Could not unlock party member because GameStateManager was not found.");
        }

        if (section.startScriptedLossBattleAfterDialogue)
            StartCoroutine(StartScriptedLossBattleAfterDialogue(section));

        if (!string.IsNullOrWhiteSpace(section.sceneToLoadAfterDialogue))
        {
            if (DialogueManager.Instance != null)
            {
                DialogueManager.Instance.LoadSceneAfterDialogue(
                    section.sceneToLoadAfterDialogue,
                    section.spawnPointAfterDialogue);
            }
            else
            {
                Debug.LogWarning("Could not load the next scene because DialogueManager was not found.", this);
            }
        }
    }

    // Wait one frame so DialogueManager closes its panel before the battle UI opens.
    private IEnumerator StartScriptedLossBattleAfterDialogue(DialogueSection section)
    {
        yield return null;

        BattleManager manager = FindFirstObjectByType<BattleManager>();
        if (manager == null)
        {
            Debug.LogWarning("Scripted-loss battle could not start because BattleManager was not found.", this);
            yield break;
        }

        BattleCombatant[] enemies = section.scriptedLossEnemies;
        if ((enemies == null || enemies.Length == 0) && GetComponent<BattleCombatant>() != null)
            enemies = new[] { GetComponent<BattleCombatant>() };

        if (enemies == null || enemies.Length == 0)
        {
            Debug.LogWarning("Assign at least one enemy for the scripted-loss battle.", this);
            yield break;
        }

        manager.StartScriptedLossBattle(enemies, () =>
        {
            if (!string.IsNullOrWhiteSpace(section.dialogueSectionAfterScriptedLoss))
                StartDialogueSectionByID(section.dialogueSectionAfterScriptedLoss);
        });
    }

    // Adds quest IDs referenced by this NPC's dialogue sections.
    public void AddReferencedQuestIdsTo(HashSet<string> questIds)
    {
        if (questIds == null || dialogueSections == null)
            return;

        foreach (DialogueSection section in dialogueSections)
        {
            if (section == null)
                continue;

            AddQuestId(questIds, section.conditionQuestID);
            AddQuestId(questIds, section.conditionItemQuestID);
            AddQuestId(questIds, section.actionQuestID);
            AddQuestId(questIds, section.startQuestAfterDialogueID);
        }
    }

    // Adds an ID only if it has a value.
    private void AddQuestId(HashSet<string> questIds, string questId)
    {
        if (!string.IsNullOrWhiteSpace(questId))
            questIds.Add(questId.Trim());
    }
}
