using UnityEngine;

public class QuestItem : InteractableBase
{
    [Header("Quest Item Information")]
    [SerializeField] private string questID;
    [SerializeField] private string itemID;
    [Tooltip("Give each pickup object a different ID when several objects grant the same item.")]
    [SerializeField] private string collectionID;
    [Min(1)]
    [SerializeField] private int quantity = 1;

    private void Start()
    {
        RefreshCollectedState();
    }

    public override void Interact()
    {
        if (QuestManager.Instance == null)
        {
            Debug.LogWarning("QuestManager was not found.");
            return;
        }

        bool collected = QuestManager.Instance.CollectQuestItem(
            questID,
            itemID,
            collectionID,
            quantity
        );

        if (collected) // If the item was successfully collected, deactivate it
        {
            gameObject.SetActive(false);
        }
    }

    public void RefreshCollectedState() // Check if the item has already been collected and deactivate it if so
    {
        if (QuestManager.Instance == null)
            return;

        if (QuestManager.Instance.HasCollectedQuestItemSource(
            questID,
            itemID,
            collectionID))
            gameObject.SetActive(false);
    }
}
