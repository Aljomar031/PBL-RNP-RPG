using UnityEngine;

// Use this on objects that should show a short hint when the player interacts.
[RequireComponent(typeof(BoxCollider2D))]
public class InteractableHint : InteractableBase
{
    [Header("Hint")]
    [SerializeField] private string objectName = "Object";

    [TextArea(2, 4)]
    [SerializeField] private string defaultHint = "There is nothing useful here.";

    [Header("Optional Item Check")]
    [SerializeField] private string itemQuestID;
    [SerializeField] private string itemID;

    [TextArea(2, 4)]
    [SerializeField] private string hintWithoutItem = "I need to find the item first.";

    [TextArea(2, 4)]
    [SerializeField] private string hintWithItem = "I have the item now.";

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    public override void Interact()
    {
        if (DialogueManager.Instance == null)
        {
            Debug.LogWarning("DialogueManager was not found.", this);
            return;
        }

        string message = GetHintMessage();
        if (string.IsNullOrWhiteSpace(message))
            return;

        DialogueManager.Instance.StartSimpleDialogue(
            objectName,
            new[] { message });
    }

    private string GetHintMessage()
    {
        bool hasItemCheck =
            !string.IsNullOrWhiteSpace(itemQuestID) &&
            !string.IsNullOrWhiteSpace(itemID);

        if (!hasItemCheck)
            return defaultHint;

        bool hasItem = QuestManager.Instance != null &&
            QuestManager.Instance.HasCollectedQuestItem(itemQuestID, itemID);

        return hasItem ? hintWithItem : hintWithoutItem;
    }
}