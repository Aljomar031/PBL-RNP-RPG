using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

using Stopwatch = System.Diagnostics.Stopwatch;

public class QuestDijkstraHint : MonoBehaviour
{
    [Header("Quest panel")]
    [SerializeField] private Button questPanelButton;
    [SerializeField] private TMP_Text questPanelText;
    [SerializeField] private TMP_Text currentSceneText;

    [Header("Shared quest hint data")]
    [SerializeField] private QuestHintDatabase questHintData;

    // These keep track of what the panel is showing right now.
    private QuestHintDatabase.QuestObjective currentObjective;
    private string currentScene;
    private bool showingRoute;
    private float refreshTimer;
    private int lastTrackedItemCount = -1;

    // Connect the button and check which quest should be shown.
    private void OnEnable()
    {
        if (questPanelButton != null)
        {
            questPanelButton.onClick.AddListener(TogglePanel);
        }

        CheckForQuestOrSceneChange();
    }

    // Remove the button listener when this manager is disabled.
    private void OnDisable()
    {
        if (questPanelButton != null)
        {
            questPanelButton.onClick.RemoveListener(TogglePanel);
        }
    }

    // Check regularly in case the quest, stage, or scene has changed.
    private void Update()
    {
        refreshTimer += Time.unscaledDeltaTime;

        if (refreshTimer >= 0.25f)
        {
            refreshTimer = 0f;
            CheckForQuestOrSceneChange();
        }
    }

    // Refresh the panel if a different quest objective or scene is active.
    private void CheckForQuestOrSceneChange()
    {
        QuestHintDatabase.QuestObjective foundObjective = FindActiveObjective();
        string sceneName = SceneManager.GetActiveScene().name;
        UpdateCurrentSceneText(sceneName);

        if (foundObjective != currentObjective ||
            sceneName != currentScene)
        {
            currentObjective = foundObjective;
            currentScene = sceneName;
            lastTrackedItemCount = GetCurrentTrackedItemCount();

            // Show the objective first whenever the quest or scene changes.
            showingRoute = false;
            UpdatePanelText();
            return;
        }

        // Refresh collection progress without recalculating a route every update.
        int trackedItemCount = GetCurrentTrackedItemCount();
        if (trackedItemCount != lastTrackedItemCount)
        {
            lastTrackedItemCount = trackedItemCount;

            if (!showingRoute)
            {
                UpdatePanelText();
            }
        }
    }

    // Find the scene label if its Inspector field has not been assigned yet.
    private void UpdateCurrentSceneText(string sceneName)
    {
        if (currentSceneText == null)
            currentSceneText = FindCurrentSceneText();

        if (currentSceneText != null)
            currentSceneText.text = GetLocationName(sceneName);
    }

    private TMP_Text FindCurrentSceneText()
    {
        TMP_Text[] textObjects = FindObjectsByType<TMP_Text>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (TMP_Text textObject in textObjects)
        {
            if (textObject == null ||
                textObject.gameObject.scene != SceneManager.GetActiveScene())
            {
                continue;
            }

            string objectName = textObject.gameObject.name
                .Replace(" ", "")
                .Replace("_", "")
                .Replace("-", "")
                .ToLowerInvariant();

            if (objectName.Contains("currentscene"))
                return textObject;
        }

        return null;
    }
    // Find the first configured objective that matches an active quest and stage.
    private QuestHintDatabase.QuestObjective FindActiveObjective()
    {
        if (QuestManager.Instance == null ||
            questHintData == null ||
            questHintData.questObjectives == null)
        {
            return null;
        }

        foreach (QuestHintDatabase.QuestObjective objective in questHintData.questObjectives)
        {
            if (objective == null ||
                string.IsNullOrWhiteSpace(objective.questID))
            {
                continue;
            }

            if (QuestManager.Instance.GetQuestStatus(objective.questID) !=
                QuestManager.QuestStatus.Active)
            {
                continue;
            }

            // If a stage is specified, only show this entry on that stage.
            if (!string.IsNullOrWhiteSpace(objective.stageID) &&
                QuestManager.Instance.GetQuestStage(objective.questID) !=
                objective.stageID)
            {
                continue;
            }

            return objective;
        }

        return null;
    }

    // One entry in the queue: the scene and its current known cost.
    private class QueueItem
    {
        public readonly string scene;
        public readonly long distance;
        public readonly long order;

        public QueueItem(string scene, long distance, long order)
        {
            this.scene = scene;
            this.distance = distance;
            this.order = order;
        }
    }

    // A small min heap that always removes the entry with the lowest distance.
    private class MinPriorityQueue
    {
        private readonly List<QueueItem> heap = new List<QueueItem>();
        private long nextOrder;

        public int Count
        {
            get { return heap.Count; }
        }

        public void Enqueue(string scene, long distance)
        {
            QueueItem item = new QueueItem(scene, distance, nextOrder++);
            heap.Add(item);

            int index = heap.Count - 1;

            // Move the new entry upward until the heap order is restored.
            while (index > 0)
            {
                int parentIndex = (index - 1) / 2;

                if (HasHigherPriority(heap[parentIndex], item))
                {
                    break;
                }

                heap[index] = heap[parentIndex];
                index = parentIndex;
            }

            heap[index] = item;
        }

        public QueueItem Dequeue()
        {
            QueueItem firstItem = heap[0];
            int lastIndex = heap.Count - 1;
            QueueItem lastItem = heap[lastIndex];
            heap.RemoveAt(lastIndex);

            if (heap.Count > 0)
            {
                int parentIndex = 0;

                // Move the last entry downward until the heap order is restored.
                while (true)
                {
                    int leftIndex = parentIndex * 2 + 1;

                    if (leftIndex >= heap.Count)
                    {
                        break;
                    }

                    int rightIndex = leftIndex + 1;
                    int smallerChildIndex = leftIndex;

                    if (rightIndex < heap.Count &&
                        HasHigherPriority(heap[rightIndex], heap[leftIndex]))
                    {
                        smallerChildIndex = rightIndex;
                    }

                    if (HasHigherPriority(lastItem, heap[smallerChildIndex]))
                    {
                        break;
                    }

                    heap[parentIndex] = heap[smallerChildIndex];
                    parentIndex = smallerChildIndex;
                }

                heap[parentIndex] = lastItem;
            }

            return firstItem;
        }

        // Use insertion order to keep equal-cost entries predictable.
        private bool HasHigherPriority(QueueItem first, QueueItem second)
        {
            if (first.distance != second.distance)
            {
                return first.distance < second.distance;
            }

            return first.order < second.order;
        }
    }

    // The button switches between the objective text and the route hint.
    private void TogglePanel()
    {
        CheckForQuestOrSceneChange();

        if (currentObjective == null)
        {
            return;
        }

        showingRoute = !showingRoute;
        UpdatePanelText();
    }

    // Show the right text, or hide the whole panel when there is no active quest.
    private void UpdatePanelText()
    {
        bool hasActiveObjective = currentObjective != null;

        // The Button is on the Quest Panel root, so this hides the panel and its text.
        if (questPanelButton != null)
        {
            GameObject panelObject = questPanelButton.gameObject;

            if (panelObject.activeSelf != hasActiveObjective)
            {
                panelObject.SetActive(hasActiveObjective);
            }
        }

        // No objective means there is nothing to display.
        if (!hasActiveObjective || questPanelText == null)
        {
            return;
        }

        questPanelButton.interactable = true;

        // Show the quest title and objective before showing navigation.
        if (!showingRoute)
        {
            questPanelText.text =
                currentObjective.questTitle +
                "\nObjective: " + GetObjectiveDisplayText() +
                "\n(Tap for route)";

            return;
        }

        // If we're already in the destination scene, show that instead of a route.
        if (currentScene == currentObjective.destinationScene)
        {
            questPanelText.text =
                "You're at " + GetLocationName(currentScene) +
                ". Follow the objective here." +
                "\n(Tap to return)";

            return;
        }

        // Calculate and display the lowest-cost route between the scenes.
        if (FindRoute(
                currentScene,
                currentObjective.destinationScene,
                out List<string> route))
        {
            questPanelText.text =
                "Route: " + string.Join(" → ", route.ToArray()) +
                "\n(Tap to return)";
        }
        else
        {
            // Tell the player if no connections have been configured for this route.
            questPanelText.text =
                "No route is set from " +
                GetLocationName(currentScene) +
                " to " +
                GetLocationName(currentObjective.destinationScene) +
                "\n(Tap to return)";
        }
    }

    // Adds the current amount when this objective tracks a quest item collection.
    private string GetObjectiveDisplayText()
    {
        string objective = currentObjective.objective;

        if (currentObjective.trackedItemTarget <= 0 ||
            string.IsNullOrWhiteSpace(currentObjective.trackedItemQuestID) ||
            string.IsNullOrWhiteSpace(currentObjective.trackedItemID) ||
            QuestManager.Instance == null)
        {
            return objective;
        }

        int collected = GetCurrentTrackedItemCount();

        return objective + " (" + collected + "/" +
            currentObjective.trackedItemTarget + ")";
    }

    // Reads the current quest-item amount for the displayed objective.
    private int GetCurrentTrackedItemCount()
    {
        if (currentObjective == null ||
            currentObjective.trackedItemTarget <= 0 ||
            string.IsNullOrWhiteSpace(currentObjective.trackedItemQuestID) ||
            string.IsNullOrWhiteSpace(currentObjective.trackedItemID) ||
            QuestManager.Instance == null)
        {
            return 0;
        }

        int collected = QuestManager.Instance.GetCollectedQuestItemCount(
            currentObjective.trackedItemQuestID,
            currentObjective.trackedItemID);

        return Mathf.Min(collected, currentObjective.trackedItemTarget);
    }

    // Dijkstra's algorithm: find the lowest-cost route from the current scene
    // to the quest destination.
    // Finds the lowest-cost route using a min-heap priority queue.
    private bool FindRoute(
        string start,
        string destination,
        out List<string> route)
    {
        Stopwatch timer = Stopwatch.StartNew();

        try
        {
            route = new List<string>();

            if (string.IsNullOrWhiteSpace(start) ||
                string.IsNullOrWhiteSpace(destination))
            {
                return false;
            }

            List<string> allScenes = GetAllSceneNames();
            HashSet<string> sceneSet = new HashSet<string>(allScenes);

            // Both ends of the route must exist in the configured graph.
            if (!sceneSet.Contains(start) ||
                !sceneSet.Contains(destination))
            {
                return false;
            }

            if (start == destination)
            {
                route.Add(GetLocationName(start));
                return true;
            }

            if (questHintData == null ||
                questHintData.connections == null ||
                questHintData.connections.Length == 0)
            {
                return false;
            }

            // Store only the connections leaving each scene.
            Dictionary<string, List<KeyValuePair<string, int>>> graph =
                new Dictionary<string, List<KeyValuePair<string, int>>>();

            foreach (string scene in allScenes)
            {
                graph[scene] = new List<KeyValuePair<string, int>>();
            }

            // Build the adjacency list once, including reverse links for two-way paths.
            foreach (QuestHintDatabase.Connection connection in questHintData.connections)
            {
                if (connection == null ||
                    connection.cost < 0 ||
                    string.IsNullOrWhiteSpace(connection.fromScene) ||
                    string.IsNullOrWhiteSpace(connection.toScene))
                {
                    continue;
                }

                if (!graph.ContainsKey(connection.fromScene) ||
                    !graph.ContainsKey(connection.toScene))
                {
                    continue;
                }

                graph[connection.fromScene].Add(
                    new KeyValuePair<string, int>(
                        connection.toScene,
                        connection.cost));

                if (connection.twoWay)
                {
                    graph[connection.toScene].Add(
                        new KeyValuePair<string, int>(
                            connection.fromScene,
                            connection.cost));
                }
            }

            // Store the best cost found so far and how each scene was reached.
            Dictionary<string, long> distance =
                new Dictionary<string, long>();

            Dictionary<string, string> previousScene =
                new Dictionary<string, string>();

            foreach (string scene in allScenes)
            {
                distance[scene] = long.MaxValue;
            }

            distance[start] = 0;

            MinPriorityQueue queue = new MinPriorityQueue();
            queue.Enqueue(start, 0);

            while (queue.Count > 0)
            {
                QueueItem current = queue.Dequeue();

                // Ignore an older queue entry if a cheaper route was found later.
                if (current.distance != distance[current.scene])
                {
                    continue;
                }

                if (current.scene == destination)
                {
                    break;
                }

                // Only check connections attached to the current scene.
                foreach (KeyValuePair<string, int> edge in graph[current.scene])
                {
                    if (current.distance > long.MaxValue - edge.Value)
                    {
                        continue;
                    }

                    long newDistance = current.distance + edge.Value;

                    if (newDistance < distance[edge.Key])
                    {
                        distance[edge.Key] = newDistance;
                        previousScene[edge.Key] = current.scene;
                        queue.Enqueue(edge.Key, newDistance);
                    }
                }
            }

            if (distance[destination] == long.MaxValue)
            {
                return false;
            }

            // Follow the previous-scene links back to the starting scene.
            string sceneToAdd = destination;
            route.Add(GetLocationName(sceneToAdd));

            while (sceneToAdd != start)
            {
                if (!previousScene.TryGetValue(
                        sceneToAdd,
                        out string previous))
                {
                    route.Clear();
                    return false;
                }

                sceneToAdd = previous;
                route.Add(GetLocationName(sceneToAdd));
            }

            route.Reverse();
            return true;
        }
        finally
        {
            timer.Stop();

            Debug.Log(
                "Route calc took " +
                timer.Elapsed.TotalMilliseconds.ToString("F4") +
                " ms.");
        }
    }

    // Collect unique scene names while preserving their configured order.
    private List<string> GetAllSceneNames()
    {
        List<string> sceneNames = new List<string>();
        HashSet<string> addedScenes = new HashSet<string>();

        if (questHintData != null && questHintData.locations != null)
        {
            foreach (QuestHintDatabase.Location location in questHintData.locations)
            {
                if (location == null)
                {
                    continue;
                }

                AddSceneName(location.sceneName, sceneNames, addedScenes);
            }
        }

        if (questHintData != null && questHintData.connections != null)
        {
            foreach (QuestHintDatabase.Connection connection in questHintData.connections)
            {
                if (connection == null)
                {
                    continue;
                }

                AddSceneName(connection.fromScene, sceneNames, addedScenes);
                AddSceneName(connection.toScene, sceneNames, addedScenes);
            }
        }

        return sceneNames;
    }

    // Add a scene only once and ignore blank names.
    private void AddSceneName(
        string sceneName,
        List<string> sceneNames,
        HashSet<string> addedScenes)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            return;
        }

        if (addedScenes.Add(sceneName))
        {
            sceneNames.Add(sceneName);
        }
    }

    // Return the unvisited scene with the lowest known cost
    private string FindClosestScene(
        List<string> unvisited,
        Dictionary<string, int> distance)
    {
        string closestScene = null;
        int shortestDistance = int.MaxValue;

        foreach (string scene in unvisited)
        {
            if (distance[scene] < shortestDistance)
            {
                shortestDistance = distance[scene];
                closestScene = scene;
            }
        }

        return closestScene;
    }

    // Update a scene's route if travelling through fromScene is cheaper.
    private void UpdateDistance(
        string fromScene,
        string toScene,
        int cost,
        Dictionary<string, int> distance,
        Dictionary<string, string> previousScene)
    {
        if (!distance.ContainsKey(toScene) ||
            distance[fromScene] == int.MaxValue)
        {
            return;
        }

        int newDistance = distance[fromScene] + cost;

        if (newDistance < distance[toScene])
        {
            distance[toScene] = newDistance;
            previousScene[toScene] = fromScene;
        }
    }

    // Use the player friendly location label if one was configured.
    private string GetLocationName(string sceneName)
    {
        if (questHintData != null && questHintData.locations != null)
        {
            foreach (QuestHintDatabase.Location location in questHintData.locations)
            {
                if (location != null &&
                    location.sceneName == sceneName &&
                    !string.IsNullOrWhiteSpace(location.displayName))
                {
                    return location.displayName;
                }
            }
        }

        // If there's no display label, use the Unity scene name.
        return sceneName;
    }
}
