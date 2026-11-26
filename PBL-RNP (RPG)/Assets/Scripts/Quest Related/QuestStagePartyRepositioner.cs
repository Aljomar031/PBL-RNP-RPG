using UnityEngine;

// Repositions this scene's followers when its reunion quest stage is reached.
public class QuestStagePartyRepositioner : MonoBehaviour
{
    [Header("Quest Stage")]
    [SerializeField] private string questID = "Breaking Free";
    [SerializeField] private string requiredStage = "PartyReunion";

    [Header("Reunion Placement")]
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private PartyFollowerAI[] followers;
    [SerializeField] private Vector2[] offsetsFromSpawnPoint;

    private bool hasRepositioned;

    private void LateUpdate()
    {
        if (hasRepositioned || QuestManager.Instance == null || spawnPoint == null)
            return;

        if (QuestManager.Instance.GetQuestStatus(questID) != QuestManager.QuestStatus.Active ||
            QuestManager.Instance.GetQuestStage(questID) != requiredStage)
            return;

        if (followers == null || offsetsFromSpawnPoint == null ||
            followers.Length != offsetsFromSpawnPoint.Length)
        {
            Debug.LogWarning("QuestStagePartyRepositioner needs one placement offset for each follower.", this);
            return;
        }

        for (int i = 0; i < followers.Length; i++)
        {
            if (followers[i] == null)
                continue;

            Vector2 position = (Vector2)spawnPoint.position + offsetsFromSpawnPoint[i];
            followers[i].TeleportTo(position);
        }

        hasRepositioned = true;
    }
}
