using UnityEngine;

// Interact with this door to check a quest key, open it, or travel to another scene.
[RequireComponent(typeof(BoxCollider2D))]
public class InteractableQuestDoor : InteractableBase
{
    [Header("Door")]
    [SerializeField] private string doorName = "Door";
    [SerializeField] private Collider2D blockingCollider;
    [SerializeField] private SpriteRenderer doorSprite;
    [SerializeField] private Sprite openedSprite;
    [SerializeField] private GameObject openedVisual;

    [Header("Optional Quest Key")]
    [SerializeField] private bool requireQuestKey = true;
    [SerializeField] private string requiredQuestID;
    [SerializeField] private string requiredKeyItemID;

    [Header("Optional Quest Progress")]
    [Tooltip("If set, opening this door can advance an active quest.")]
    [SerializeField] private string questIDToAdvance;
    [Tooltip("Optional. The quest must be at this stage before the door advances it.")]
    [SerializeField] private string requiredQuestStage;
    [SerializeField] private string nextQuestStage;

    [Header("Dialogue")]
    [TextArea(2, 4)]
    [SerializeField] private string lockedMessage = "It's locked. I need the key.";
    [TextArea(2, 4)]
    [SerializeField] private string openedMessage;

    [Header("Optional Scene Transition")]
    [SerializeField] private string destinationScene;
    [SerializeField] private string destinationSpawnPoint;

    private bool isOpen;

    private void Awake()
    {
        if (doorSprite == null)
            doorSprite = GetComponentInParent<SpriteRenderer>();
    }

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    public override void Interact()
    {
        if (isOpen)
            return;

        if (requireQuestKey && !HasRequiredKey())
        {
            ShowMessage(lockedMessage);
            return;
        }

        OpenDoor();
    }

    private bool HasRequiredKey()
    {
        if (string.IsNullOrWhiteSpace(requiredQuestID) ||
            string.IsNullOrWhiteSpace(requiredKeyItemID))
        {
            Debug.LogWarning("Door needs both a Quest ID and Key Item ID.", this);
            return false;
        }

        if (QuestManager.Instance == null)
        {
            Debug.LogWarning("Door could not find QuestManager.", this);
            return false;
        }

        return QuestManager.Instance.HasCollectedQuestItem(
            requiredQuestID,
            requiredKeyItemID);
    }

    private void OpenDoor()
    {
        isOpen = true;
        AdvanceQuestStage();

        if (blockingCollider != null)
            blockingCollider.enabled = false;

        // Use the open sprite if assigned; otherwise hide the closed door art.
        if (doorSprite != null)
        {
            if (openedSprite != null)
                doorSprite.sprite = openedSprite;
            else
                doorSprite.enabled = false;
        }

        if (openedVisual != null)
            openedVisual.SetActive(true);

        if (!string.IsNullOrWhiteSpace(openedMessage) &&
            DialogueManager.Instance != null)
        {
            DialogueManager.Instance.StartSimpleDialogue(
                doorName,
                new[] { openedMessage },
                TravelIfConfigured);
        }
        else
        {
            TravelIfConfigured();
        }
    }

    // Move the quest forward only after the player successfully opens this door.
    private void AdvanceQuestStage()
    {
        if (string.IsNullOrWhiteSpace(questIDToAdvance) ||
            string.IsNullOrWhiteSpace(nextQuestStage))
            return;

        if (QuestManager.Instance == null ||
            !QuestManager.Instance.IsQuestActive(questIDToAdvance))
        {
            Debug.LogWarning("Door could not advance the quest because it is not active.", this);
            return;
        }

        if (!string.IsNullOrWhiteSpace(requiredQuestStage) &&
            QuestManager.Instance.GetQuestStage(questIDToAdvance) != requiredQuestStage)
            return;

        QuestManager.Instance.SetQuestStage(questIDToAdvance, nextQuestStage);
    }

    private void TravelIfConfigured()
    {
        if (!string.IsNullOrWhiteSpace(destinationScene))
        {
            Redirector.LoadSceneAtSpawnPoint(
                destinationScene,
                destinationSpawnPoint);
        }
    }

    private void ShowMessage(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        if (DialogueManager.Instance == null)
        {
            Debug.LogWarning("Door message could not show because DialogueManager was not found.", this);
            return;
        }

        DialogueManager.Instance.StartSimpleDialogue(doorName, new[] { message });
    }
}
