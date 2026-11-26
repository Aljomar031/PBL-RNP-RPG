using UnityEngine;

// Shows or hides character parts and referenced objects based on quest status.
public class QuestObjectVisibility : MonoBehaviour
{
    [Header("Quest Condition")]
    [SerializeField] private string questID = "Act 2 Mission 2";
    [SerializeField] private QuestManager.QuestStatus requiredStatus = QuestManager.QuestStatus.Active;

    [Header("Optional Referenced Objects")]
    [Tooltip("This object is activated when the quest condition matches.")]
    [SerializeField] private GameObject objectToActivateWhenMatched;

    [Tooltip("This object is deactivated when the quest condition matches.")]
    [SerializeField] private GameObject objectToDeactivateWhenMatched;

    [Header("Character Visibility")]
    [Tooltip("Turn this off when using only the referenced object fields.")]
    [SerializeField] private bool toggleCharacterComponents = true;

    private SpriteRenderer[] spriteRenderers;
    private Collider2D[] characterColliders;
    private Animator[] animators;
    private bool? lastVisibleState;

    private void Awake()
    {
        spriteRenderers = GetComponentsInChildren<SpriteRenderer>(true);
        characterColliders = GetComponentsInChildren<Collider2D>(true);
        animators = GetComponentsInChildren<Animator>(true);

        // Start hidden until the quest manager confirms the saved quest status.
        ApplyVisibility(false);
    }

    private void Update()
    {
        if (QuestManager.Instance == null || string.IsNullOrWhiteSpace(questID))
        {
            ApplyVisibility(false);
            return;
        }

        bool conditionMatches =
            QuestManager.Instance.GetQuestStatus(questID) == requiredStatus;

        ApplyVisibility(conditionMatches);
    }

    private void ApplyVisibility(bool visible)
    {
        if (lastVisibleState == visible)
            return;

        lastVisibleState = visible;

        if (toggleCharacterComponents)
        {
            SetRenderersEnabled(visible);
            SetCollidersEnabled(visible);
            SetAnimatorsEnabled(visible);
        }

        SetReferencedObjectActive(objectToActivateWhenMatched, visible);
        SetReferencedObjectActive(objectToDeactivateWhenMatched, !visible);
    }

    private void SetRenderersEnabled(bool enabledState)
    {
        foreach (SpriteRenderer spriteRenderer in spriteRenderers)
        {
            if (spriteRenderer != null)
                spriteRenderer.enabled = enabledState;
        }
    }

    private void SetCollidersEnabled(bool enabledState)
    {
        foreach (Collider2D characterCollider in characterColliders)
        {
            if (characterCollider != null)
                characterCollider.enabled = enabledState;
        }
    }

    private void SetAnimatorsEnabled(bool enabledState)
    {
        foreach (Animator animator in animators)
        {
            if (animator != null)
                animator.enabled = enabledState;
        }
    }

    private void SetReferencedObjectActive(GameObject target, bool activeState)
    {
        if (target == null)
            return;

        // The checker must stay active so it can notice later quest changes.
        if (target == gameObject || transform.IsChildOf(target.transform))
        {
            Debug.LogWarning(
                "QuestObjectVisibility cannot toggle itself or one of its parents. " +
                "Put the checker on a separate active object.", this);
            return;
        }

        if (target.activeSelf != activeState)
            target.SetActive(activeState);
    }
}
