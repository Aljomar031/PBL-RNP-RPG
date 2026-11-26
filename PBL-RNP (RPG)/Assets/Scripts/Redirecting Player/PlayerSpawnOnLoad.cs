using UnityEngine;
using System;

public class PlayerSpawnOnLoad : MonoBehaviour
{
    // Move the Player to the arrival marker after the scene loads.
    private void Start()
    {
        string spawnPointName = Redirector.TakeSpawnPointName();

        // No saved destination means this wasn't a doorway transition.
        if (string.IsNullOrWhiteSpace(spawnPointName))
            return;

        GameObject spawnPoint = GameObject.Find(spawnPointName);

        if (spawnPoint == null)
        {
            Debug.LogError("Spawn point not found: " + spawnPointName);
            return;
        }

        Vector2 destination = spawnPoint.transform.position;

        transform.position = destination;

        Rigidbody2D body = GetComponent<Rigidbody2D>();

        if (body != null)
        {
            body.position = destination;
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
        }

        // Put every follower beside the player's arrival point. Do not use
        // their scene-start positions because they may be far from the map entry.
        PartyFollowerAI[] followers = FindObjectsByType<PartyFollowerAI>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        Array.Sort(followers, (a, b) =>
            string.Compare(a != null ? a.name : "", b != null ? b.name : "", StringComparison.Ordinal));

        for (int i = 0; i < followers.Length; i++)
        {
            PartyFollowerAI follower = followers[i];
            if (follower == null)
                continue;

            follower.TeleportTo(destination + GetFollowerArrivalOffset(i));
        }
    }

    // Places up to two followers beside the player, with extra rows for larger parties.
    private static Vector2 GetFollowerArrivalOffset(int index)
    {
        const float horizontalSpacing = 0.35f;
        const float firstRowDistance = 0.6f;
        const float rowSpacing = 0.5f;

        int row = index / 2;
        float x = index % 2 == 0 ? -horizontalSpacing : horizontalSpacing;
        float y = -firstRowDistance - (row * rowSpacing);

        return new Vector2(x, y);
    }
}
