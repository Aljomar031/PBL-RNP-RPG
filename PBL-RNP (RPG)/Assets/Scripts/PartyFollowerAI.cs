using UnityEngine;
using Pathfinding;

// Makes a party member follow the player through the A* pathfinding graph.
public class PartyFollowerAI : MonoBehaviour
{
    [Header("Follow Target")]
    [SerializeField] private Transform target;
    [SerializeField] private float followSpeed = 2.5f;
    [SerializeField] private float followDistance = 1f;
    [SerializeField] private float pathUpdateInterval = 0.5f;
    [SerializeField] private float nextWaypointDistance = 0.2f;

    [Header("Components")]
    [SerializeField] private Seeker seeker;
    [SerializeField] private Rigidbody2D body;
    [SerializeField] private Transform characterSprite;
    [SerializeField] private Animator characterAnimator;
    [SerializeField] private SpriteRenderer characterRenderer;

    [Header("Party Visibility")]
    [Tooltip("Turn this off for a follower that must stay hidden in a specific scene, such as the prologue.")]
    [SerializeField] private bool syncVisibilityWithPartyUnlock = true;

    [Header("Story Party Separation")]
    [Tooltip("Hide this follower after this quest is completed.")]
    [SerializeField] private string hideAfterQuestCompletedID;
    [Tooltip("Stop hiding the follower after this quest is completed.")]
    [SerializeField] private string restoreAfterQuestCompletedID;
    [Tooltip("Optional quest stage that reveals the party before the quest is completed.")]
    [SerializeField] private string revealDuringQuestID;
    [SerializeField] private string revealDuringQuestStage;

    [Header("Animator State Names")]
    [SerializeField] private string idleStateName = "Default";
    [SerializeField] private string moveUpStateName = "Moving Up";
    [SerializeField] private string moveDownStateName = "Moving Down";
    [SerializeField] private string moveLeftStateName = "Moving Left";
    [SerializeField] private string moveRightStateName = "Moving Right";

    [Header("Animation Fix")]
    [SerializeField, Min(0f)] private float idleSpeedThreshold = 0.5f;
    [SerializeField, Min(0f)] private float idleDelay = 1f;
    [SerializeField, Min(0f)] private float directionSwitchMargin = 0.15f;

    private Path currentPath;
    private int currentWaypoint;
    private string currentAnimation = "";
    private float slowMovementTimer;
    private BattleCombatant partyCombatant;

    private void Awake()
    {
        if (seeker == null) seeker = GetComponent<Seeker>();
        if (body == null) body = GetComponent<Rigidbody2D>();

        if (characterSprite != null)
        {
            if (characterAnimator == null)
                characterAnimator = characterSprite.GetComponent<Animator>();
            if (characterRenderer == null)
                characterRenderer = characterSprite.GetComponent<SpriteRenderer>();
        }
        else
        {
            if (characterAnimator == null)
                characterAnimator = GetComponentInChildren<Animator>();
            if (characterRenderer == null)
                characterRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        // The party character is a child of this follower object in the maps.
        partyCombatant = GetComponentInChildren<BattleCombatant>(true);

        PlayAnimation(idleStateName);
    }

    private void Update()
    {
        ApplyPartyUnlockVisibility();
    }

    private void OnEnable()
    {
        if (pathUpdateInterval > 0f)
            InvokeRepeating(nameof(UpdatePath), 0f, pathUpdateInterval);
    }

    private void OnDisable()
    {
        CancelInvoke(nameof(UpdatePath));
        StopFollowing();
    }

    private void UpdatePath()
    {
        if (seeker == null || body == null || target == null || !seeker.IsDone())
            return;

        seeker.StartPath(body.position, target.position, OnPathComplete);
    }

    private void OnPathComplete(Path completedPath)
    {
        if (completedPath == null || completedPath.error || completedPath.vectorPath.Count == 0)
        {
            currentPath = null;
            currentWaypoint = 0;
            return;
        }

        currentPath = completedPath;
        currentWaypoint = 0;
        SkipReachedWaypoints();
    }

    private void FixedUpdate()
    {
        ApplyPartyUnlockVisibility();

        // Keep the party from following Helios while the story has separated them.
        if (IsPartySeparatedForStory())
        {
            StopFollowing();
            return;
        }

        // The GameStateManager restores this flag when each map loads.
        if (partyCombatant != null && !partyCombatant.UnlockedForParty)
        {
            StopFollowing();
            return;
        }

        if (body == null || target == null || currentPath == null)
        {
            StopFollowing();
            return;
        }

        // Read the Rigidbody's actual speed before applying this frame's movement command.
        Vector2 actualVelocity = body.linearVelocity;
        float actualSpeed = actualVelocity.magnitude;

        if (Vector2.Distance(body.position, target.position) <= followDistance)
        {
            StopFollowing();
            return;
        }

        SkipReachedWaypoints();
        if (currentWaypoint >= currentPath.vectorPath.Count)
        {
            StopFollowing();
            return;
        }

        Vector2 direction =
            ((Vector2)currentPath.vectorPath[currentWaypoint] - body.position).normalized;

        if (direction.sqrMagnitude < 0.001f)
        {
            StopFollowing();
            return;
        }

        // Setting velocity directly stops the follower from building up momentum.
        body.linearVelocity = direction * followSpeed;

        // If collisions or path jitter leave the follower nearly still, show idle.
        if (actualSpeed < idleSpeedThreshold)
        {
            slowMovementTimer += Time.fixedDeltaTime;

            // Keep the last direction animation during brief slowdowns or collisions.
            if (slowMovementTimer >= idleDelay)
                PlayAnimation(idleStateName);

            return;
        }

        slowMovementTimer = 0f;
        UpdateMovementAnimation(actualVelocity);
    }

    // Show or hide the character model using its saved party unlock state.
    public void ApplyPartyUnlockVisibility()
    {
        if (!syncVisibilityWithPartyUnlock)
            return;

        if (partyCombatant == null)
            partyCombatant = GetComponentInChildren<BattleCombatant>(true);

        if (partyCombatant == null)
            return;

        GameObject characterObject = partyCombatant.gameObject;
        bool isUnlocked = partyCombatant.UnlockedForParty;
        bool shouldHideForStory = IsPartyHiddenForStory();
        bool shouldShowCharacter = isUnlocked && !shouldHideForStory;

        if (characterObject.activeSelf != shouldShowCharacter)
            characterObject.SetActive(shouldShowCharacter);

        // Keep the follower root alive while unlocked so it can notice quest-stage changes.
        if (gameObject.activeSelf != isUnlocked)
            gameObject.SetActive(isUnlocked);
    }

    private bool IsPartySeparatedForStory()
    {
        return !string.IsNullOrWhiteSpace(hideAfterQuestCompletedID) &&
               !string.IsNullOrWhiteSpace(restoreAfterQuestCompletedID) &&
               QuestManager.Instance != null &&
               QuestManager.Instance.IsQuestCompleted(hideAfterQuestCompletedID) &&
               !QuestManager.Instance.IsQuestCompleted(restoreAfterQuestCompletedID);
    }

    private bool IsPartyHiddenForStory()
    {
        if (!IsPartySeparatedForStory())
            return false;

        bool isReunionStage =
            !string.IsNullOrWhiteSpace(revealDuringQuestID) &&
            !string.IsNullOrWhiteSpace(revealDuringQuestStage) &&
            QuestManager.Instance.GetQuestStatus(revealDuringQuestID) ==
                QuestManager.QuestStatus.Active &&
            QuestManager.Instance.GetQuestStage(revealDuringQuestID) ==
                revealDuringQuestStage;

        return !isReunionStage;
    }

    private void SkipReachedWaypoints()
    {
        while (currentPath != null &&
               currentWaypoint < currentPath.vectorPath.Count - 1 &&
               Vector2.Distance(body.position, currentPath.vectorPath[currentWaypoint]) <= nextWaypointDistance)
        {
            currentWaypoint++;
        }
    }

    // Teleport this follower when the player arrives in another scene.
    public void TeleportTo(Vector2 worldPosition)
    {
        if (seeker == null)
            seeker = GetComponent<Seeker>();

        if (body == null)
            body = GetComponent<Rigidbody2D>() ?? GetComponentInChildren<Rigidbody2D>(true);

        if (seeker != null)
            seeker.CancelCurrentPathRequest();

        currentPath = null;
        currentWaypoint = 0;
        slowMovementTimer = 0f;

        if (body != null)
        {
            Vector2 moveAmount = worldPosition - body.position;
            transform.position += (Vector3)moveAmount;
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
            body.position = worldPosition;
        }
        else
        {
            transform.position = worldPosition;
        }

        PlayAnimation(idleStateName);
    }

    private void StopFollowing()
    {
        slowMovementTimer = 0f;

        if (body != null)
            body.linearVelocity = Vector2.zero;

        PlayAnimation(idleStateName);
    }

    private void UpdateMovementAnimation(Vector2 velocity)
    {
        float horizontal = Mathf.Abs(velocity.x);
        float vertical = Mathf.Abs(velocity.y);
        bool wasHorizontal = currentAnimation == moveLeftStateName ||
                             currentAnimation == moveRightStateName;
        bool wasVertical = currentAnimation == moveUpStateName ||
                           currentAnimation == moveDownStateName;

        // Keep the current axis when directions are close, to avoid rapid state flipping.
        bool useHorizontal = wasHorizontal
            ? horizontal >= vertical - directionSwitchMargin
            : wasVertical
                ? horizontal > vertical + directionSwitchMargin
                : horizontal >= vertical;

        if (useHorizontal)
        {
            if (characterRenderer != null)
                characterRenderer.flipX = false;

            PlayAnimation(velocity.x >= 0f ? moveRightStateName : moveLeftStateName);
        }
        else
        {
            PlayAnimation(velocity.y >= 0f ? moveUpStateName : moveDownStateName);
        }
    }

    private void PlayAnimation(string stateName)
    {
        if (characterAnimator == null || string.IsNullOrWhiteSpace(stateName) ||
            currentAnimation == stateName)
        {
            return;
        }

        characterAnimator.Play(stateName);
        currentAnimation = stateName;
    }
}
