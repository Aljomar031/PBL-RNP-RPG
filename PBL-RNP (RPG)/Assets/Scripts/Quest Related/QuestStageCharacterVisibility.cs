using UnityEngine;

// Hides a character's sprite and movement only during the story stage where they are absent.
public class QuestStageCharacterVisibility : MonoBehaviour
{
    [Header("Hide During This Quest Stage")]
    [SerializeField] private string questID = "Final Act Mission 2";
    [SerializeField] private string[] stagesToHide =
    {
        "ReportToHeadGuard",
        "RescueBriefing"
    };

    [Header("Character Parts to Disable")]
    [SerializeField] private CharacterController movementController;
    [SerializeField] private SpriteRenderer characterRenderer;

    private bool hasAppliedState;
    private bool lastHiddenState;

    private void Update()
    {
        ApplyQuestStageVisibility();
    }

    private void ApplyQuestStageVisibility()
    {
        if (QuestManager.Instance == null)
            return;

        bool shouldHide = false;
        if (QuestManager.Instance.GetQuestStatus(questID) == QuestManager.QuestStatus.Active)
        {
            string currentStage = QuestManager.Instance.GetQuestStage(questID);
            foreach (string stage in stagesToHide)
            {
                if (currentStage == stage)
                {
                    shouldHide = true;
                    break;
                }
            }
        }

        if (hasAppliedState && shouldHide == lastHiddenState)
            return;

        if (movementController != null)
            movementController.enabled = !shouldHide;

        if (characterRenderer != null)
            characterRenderer.enabled = !shouldHide;

        hasAppliedState = true;
        lastHiddenState = shouldHide;
    }
}
