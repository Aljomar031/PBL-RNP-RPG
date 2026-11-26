using UnityEngine;

// Shows the assigned scene objects only during the quest stages that need them.
public class QuestStageObjectVisibility : MonoBehaviour
{
    [Header("Quest stages that show these objects")]
    [SerializeField] private string questID = "Act 2 Final Mission";
    [SerializeField] private string[] visibleStages =
    {
        "FindLaos",
        "BattleLaos"
    };

    [Header("Objects to show during those stages")]
    [SerializeField] private GameObject[] objectsToShow;

    private bool hasAppliedVisibility;
    private bool lastVisibleState;

    private void Update()
    {
        bool shouldShow = false;

        if (QuestManager.Instance != null &&
            QuestManager.Instance.GetQuestStatus(questID) == QuestManager.QuestStatus.Active)
        {
            string currentStage = QuestManager.Instance.GetQuestStage(questID);

            foreach (string stage in visibleStages)
            {
                if (currentStage == stage)
                {
                    shouldShow = true;
                    break;
                }
            }
        }

        if (hasAppliedVisibility && shouldShow == lastVisibleState)
            return;

        if (objectsToShow != null)
        {
            foreach (GameObject sceneObject in objectsToShow)
            {
                if (sceneObject != null && sceneObject.activeSelf != shouldShow)
                    sceneObject.SetActive(shouldShow);
            }
        }

        hasAppliedVisibility = true;
        lastVisibleState = shouldShow;
    }
}
