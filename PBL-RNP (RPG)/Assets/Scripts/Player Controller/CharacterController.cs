using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class CharacterController : MonoBehaviour
{
    private static readonly HashSet<UnityEngine.Object> movementLockOwners =
        new HashSet<UnityEngine.Object>();

    [Header("Movement Settings")]
    // Movement speeds
    public float movespeed = 5f;
    public float runspeed = 8f;

    public static bool isFacingRight;

    // Keeps track of whether the player is allowed to move.
    public bool isMovable = true;

    // Checks if the Run button is being held
    public bool isRunning = false;

    [Header("Components")]
    // Components used by the character
    public Rigidbody2D myRigidbody;
    public Collider2D myCollider;
    public Animator myAnimator;
    public SpriteRenderer mySpriteRenderer;

    [Header("Animator State Names")]
    [SerializeField] private string idleStateName = "";
    [SerializeField] private string walkUpStateName = "";
    [SerializeField] private string walkDownStateName = "";
    [SerializeField] private string walkLeftStateName = "";
    [SerializeField] private string walkRightStateName = "";


    // Turns player movement on or off for battle overlay opens.
    public void SetMovable(bool movable)
    {
        isMovable = movable;

        if (!CanMove())
            StopMovement();
    }

    // An overlay adds itself as a lock owner; it only removes its own lock when closed.
    public static void SetMovementLocked(UnityEngine.Object lockOwner, bool locked)
    {
        if (lockOwner == null)
            return;

        if (locked)
            movementLockOwners.Add(lockOwner);
        else
            movementLockOwners.Remove(lockOwner);

        RefreshPlayerMovement();
    }

    // Scene changes should not carry paused time or UI locks into the next map.
    public static void ResetMovementLocksForSceneChange()
    {
        movementLockOwners.Clear();
    }

    private static void RefreshPlayerMovement()
    {
        CharacterController[] players = FindObjectsByType<CharacterController>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (CharacterController player in players)
        {
            if (player != null && !player.CanMove())
                player.StopMovement();
        }
    }

    private bool CanMove()
    {
        movementLockOwners.RemoveWhere(owner => owner == null);
        return isMovable && movementLockOwners.Count == 0;
    }

    private void StopMovement()
    {
        // Clear held keys/buttons so closing an overlay never resumes old movement.
        heldDirections.Clear();
        isRunning = false;

        if (myRigidbody != null)
            myRigidbody.linearVelocity = Vector2.zero;

        if (myAnimator != null)
            PlayAnimation(idleStateName);
    }

    // Available movement directions
    public enum Direction
    {
        Up,
        Down,
        Left,
        Right
    }

    // Stores the directions currently being held
    private List<Direction> heldDirections = new List<Direction>();

    // Stores the current animation to prevent restarting it
    private string currentAnimation = "";

    void Start()
    {
        // Gets the components attached to the player
        myRigidbody = GetComponent<Rigidbody2D>();
        myCollider = GetComponent<Collider2D>();
        myAnimator = GetComponent<Animator>();
        mySpriteRenderer = GetComponent<SpriteRenderer>();
    }

    void Update()
    {
        // Stop movement and return to idle while the overlay is open.
        if (!CanMove())
        {
            StopMovement();
            return;
        }

        // Keep the existing keyboard checks and movement code below this.
        CheckKeyboard(KeyCode.W, Direction.Up);
        CheckKeyboard(KeyCode.S, Direction.Down);
        CheckKeyboard(KeyCode.A, Direction.Left);
        CheckKeyboard(KeyCode.D, Direction.Right);

        if (heldDirections.Count > 0)
        {
            Direction direction = heldDirections[heldDirections.Count - 1];
            MoveCharacter(direction);
        }
        else
        {
            myRigidbody.linearVelocity = Vector2.zero;
            PlayAnimation(idleStateName);
        }
    }

    void CheckKeyboard(KeyCode key, Direction direction)
    {
        // Adds the direction when the key is pressed
        if (Input.GetKeyDown(key))
        {
            PressDirection(direction);
        }

        // Removes the direction when the key is released
        if (Input.GetKeyUp(key))
        {
            ReleaseDirection(direction);
        }
    }

    public void PressDirection(Direction direction)
    {
        // Dont accept movement button input while movement is disabled.
        if (!CanMove())
            return;

        // Moves the direction to the end of the list
        heldDirections.Remove(direction);
        heldDirections.Add(direction);
    }

    public void ReleaseDirection(Direction direction)
    {
        // Removes the released direction
        heldDirections.Remove(direction);
    }

    public void StartRunning()
    {
        // Enables running while the Run button is held
        isRunning = CanMove();
    }

    public void StopRunning()
    {
        // Returns to walking speed after releasing the button
        isRunning = false;
    }

    void MoveCharacter(Direction direction)
    {
        // Stores the movement direction
        Vector2 velocity = Vector2.zero;

        switch (direction)
        {
            case Direction.Up:
                velocity.y = 1f;
                PlayAnimation(walkUpStateName);
                break;

            case Direction.Down:
                velocity.y = -1f;
                PlayAnimation(walkDownStateName);
                break;

            case Direction.Left:
                velocity.x = -1f;
                //mySpriteRenderer.flipX = false;
                //isFacingRight = false;
                PlayAnimation(walkLeftStateName);
                break;

            case Direction.Right:
                velocity.x = 1f;
                //mySpriteRenderer.flipX = true;
                //isFacingRight = true; 
                PlayAnimation(walkRightStateName);
                break;
        }

        // Chooses walking or running speed
        float speed = isRunning ? runspeed : movespeed;

        // Applies movement using the selected speed
        myRigidbody.linearVelocity = velocity * speed;
    }

    void PlayAnimation(string animationName)
    {
        // Plays the animation only when it changes
        if (currentAnimation != animationName)
        {
            myAnimator.Play(animationName);
            currentAnimation = animationName;
        }
    }
}
