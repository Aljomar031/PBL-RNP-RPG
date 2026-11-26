using UnityEngine;
using Pathfinding;

public class EnemyAI : MonoBehaviour
{
    public Transform target;
    public Transform enemySprite;

    [Header("Movement")]
    public float speed = 2.5f;
    public float nextWaypointDistance = 0.2f;
    public float stopDistance = 0.5f;

    public Seeker seeker;

    private Rigidbody2D rb;
    private Animator enemyAnimator;
    private SpriteRenderer enemyRenderer;

    private Path path;
    private int currentWaypoint;
    private string currentAnimation = "";

    void Start()
    {
        seeker = GetComponent<Seeker>();
        rb = GetComponent<Rigidbody2D>();

        // Get the Animator and SpriteRenderer from the Devil Npc child.
        if (enemySprite != null)
        {
            enemyAnimator = enemySprite.GetComponent<Animator>();
            enemyRenderer = enemySprite.GetComponent<SpriteRenderer>();
        }

        // Request a fresh path twice per second.
        InvokeRepeating(nameof(UpdatePath), 0f, 0.5f);
    }

    void UpdatePath()
    {
        if (seeker != null && rb != null && target != null && seeker.IsDone())
        {
            seeker.StartPath(rb.position, target.position, OnPathComplete);
        }
    }

    void OnPathComplete(Path completedPath)
    {
        if (completedPath.error)
        {
            // Clear a previous route if this request failed.
            path = null;
            currentWaypoint = 0;
            return;
        }

        path = completedPath;
        currentWaypoint = 0;

        // Skip path points the enemy is already standing on.
        while (currentWaypoint < path.vectorPath.Count - 1 &&
               Vector2.Distance(rb.position, path.vectorPath[currentWaypoint]) <= nextWaypointDistance)
        {
            currentWaypoint++;
        }
    }

    void FixedUpdate()
    {
        if (rb == null || target == null || path == null)
        {
            StopEnemy();
            return;
        }

        // Stop close to the player and clear all movement momentum.
        float distanceToTarget = Vector2.Distance(rb.position, target.position);

        if (distanceToTarget <= stopDistance)
        {
            StopEnemy();
            return;
        }

        if (currentWaypoint >= path.vectorPath.Count)
        {
            StopEnemy();
            return;
        }

        // Skip points the enemy has already reached.
        while (currentWaypoint < path.vectorPath.Count - 1 &&
               Vector2.Distance(rb.position, path.vectorPath[currentWaypoint]) <= nextWaypointDistance)
        {
            currentWaypoint++;
        }

        Vector2 direction =
            ((Vector2)path.vectorPath[currentWaypoint] - rb.position).normalized;

        if (direction.sqrMagnitude < 0.001f)
        {
            StopEnemy();
            return;
        }

        // Set velocity directly so the Rigidbody does not build up momentum.
        rb.linearVelocity = direction * speed;

        UpdateMovementAnimation(direction);
    }

    void StopEnemy()
    {
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
        }

        PlayAnimation("Default");
    }

    void UpdateMovementAnimation(Vector2 direction)
    {
        if (enemyRenderer != null)
        {
            enemyRenderer.flipX = false;
        }

        if (Mathf.Abs(direction.x) >= Mathf.Abs(direction.y))
        {
            PlayAnimation(direction.x > 0f ? "Moving Right" : "Moving Left");
        }
        else if (direction.y > 0f)
        {
            PlayAnimation("Moving Up");
        }
        else
        {
            PlayAnimation("Moving Down");
        }
    }

    void PlayAnimation(string animationName)
    {
        if (enemyAnimator == null || currentAnimation == animationName)
        {
            return;
        }

        enemyAnimator.Play(animationName);
        currentAnimation = animationName;
    }
}