
using UnityEngine;
using System.Collections.Generic;
using System;
using UnityEngine.SceneManagement;

public class QuestManager : MonoBehaviour
{

    public static QuestManager Instance { get; private set; }

    public enum QuestStatus
    {
        NotStarted,
        Active,
        Completed
    }

    private HashSet<string> activeQuests = new HashSet<string>();
    private HashSet<string> completedQuests = new HashSet<string>();
    private Dictionary<string, CollectedQuestItemSaveData> collectedQuestItems =
        new Dictionary<string, CollectedQuestItemSaveData>();
    private HashSet<string> knownNpcQuestIds = new HashSet<string>();

    private Dictionary<string, string> questStages =
        new Dictionary<string, string>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public QuestStatus GetQuestStatus(string questID)
    {
        if (completedQuests.Contains(questID))
            return QuestStatus.Completed;

        if (activeQuests.Contains(questID))
            return QuestStatus.Active;

        return QuestStatus.NotStarted;
    }

    public void StartQuest(string questID, string initialStage = "")
    {
        if (string.IsNullOrWhiteSpace(questID))
            return;

        if (GetQuestStatus(questID) != QuestStatus.NotStarted)
            return;

        activeQuests.Add(questID);

        if (!string.IsNullOrWhiteSpace(initialStage))
            questStages[questID] = initialStage;

        Debug.Log("Quest started: " + questID);
        RequestAutoSave();
    }

    public void SetQuestStage(string questID, string newStage)
    {
        if (!IsQuestActive(questID))
            return;

        if (string.IsNullOrWhiteSpace(newStage))
            return;

        questStages[questID] = newStage;

        Debug.Log("Quest " + questID + " stage: " + newStage);
        RequestAutoSave();
    }

    public string GetQuestStage(string questID)
    {
        if (questStages.TryGetValue(questID, out string stage))
            return stage;

        return "";
    }

    public void CompleteQuest(string questID)
    {
        if (string.IsNullOrWhiteSpace(questID))
            return;

        if (!activeQuests.Contains(questID))
        {
            Debug.LogWarning("Quest is not active: " + questID);
            return;
        }

        activeQuests.Remove(questID);
        completedQuests.Add(questID);
        questStages.Remove(questID);

        Debug.Log("Quest completed: " + questID);
        RequestAutoSave();
    }

    public bool CollectQuestItem(string questID, string itemID)
    {
        return CollectQuestItem(questID, itemID, itemID, 1);
    }

    public bool CollectQuestItem(
        string questID,
        string itemID,
        string collectionID,
        int quantity)
    {
        if (string.IsNullOrWhiteSpace(questID) ||
            string.IsNullOrWhiteSpace(itemID) ||
            quantity <= 0)
        {
            return false;
        }

        if (!IsQuestActive(questID))
        {
            Debug.Log("Start quest " + questID +
                      " before collecting this item.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(collectionID))
            collectionID = itemID;

        string key = GetItemKey(questID, itemID, collectionID);

        if (collectedQuestItems.ContainsKey(key))
            return false;

        collectedQuestItems[key] = new CollectedQuestItemSaveData
        {
            questId = questID,
            itemId = itemID,
            collectionId = collectionID,
            quantity = quantity
        };

        Debug.Log("Collected quest item: " + itemID + " x" + quantity);
        RequestAutoSave();

        return true;
    }

    public bool HasCollectedQuestItem(string questID, string itemID)
    {
        return GetCollectedQuestItemCount(questID, itemID) > 0;
    }

    public bool HasCollectedQuestItem(
        string questID,
        string itemID,
        int requiredQuantity)
    {
        return requiredQuantity > 0 &&
            GetCollectedQuestItemCount(questID, itemID) >= requiredQuantity;
    }

    public int GetCollectedQuestItemCount(string questID, string itemID)
    {
        if (string.IsNullOrWhiteSpace(questID) ||
            string.IsNullOrWhiteSpace(itemID))
            return 0;

        int total = 0;
        foreach (CollectedQuestItemSaveData item in collectedQuestItems.Values)
        {
            if (item.questId == questID && item.itemId == itemID)
                total += item.quantity;
        }

        return total;
    }

    public bool HasCollectedQuestItemSource(
        string questID,
        string itemID,
        string collectionID)
    {
        if (string.IsNullOrWhiteSpace(collectionID))
            collectionID = itemID;

        return !string.IsNullOrWhiteSpace(questID) &&
            !string.IsNullOrWhiteSpace(itemID) &&
            collectedQuestItems.ContainsKey(
                GetItemKey(questID, itemID, collectionID));
    }

    private string GetItemKey(string questID, string itemID, string collectionID)
    {
        return questID + "::" + itemID + "::" + collectionID;
    }

    public bool IsQuestActive(string questID)
    {
        return GetQuestStatus(questID) == QuestStatus.Active;
    }

    public bool IsQuestCompleted(string questID)
    {
        return GetQuestStatus(questID) == QuestStatus.Completed;
    }



    // Save and Load Methods
    public QuestProgressSaveData ExportSaveData()
    {
        QuestProgressSaveData data = new QuestProgressSaveData();

        data.activeQuestIds.AddRange(activeQuests);
        data.completedQuestIds.AddRange(completedQuests);

        foreach (KeyValuePair<string, string> stage in questStages)
        {
            data.stages.Add(new QuestStageSaveData
            {
                questId = stage.Key,
                stageId = stage.Value
            });
        }

        foreach (CollectedQuestItemSaveData item in collectedQuestItems.Values)
        {
            data.collectedItems.Add(new CollectedQuestItemSaveData
            {
                questId = item.questId,
                itemId = item.itemId,
                collectionId = item.collectionId,
                quantity = item.quantity
            });
        }

        RefreshKnownNpcQuestIds();

        data.knownNpcQuestIds.Clear();
        data.knownNpcQuestIds.AddRange(knownNpcQuestIds);

        return data;
    }

    public void ImportSaveData(QuestProgressSaveData data)
    {
        if (data == null)
            return;

        knownNpcQuestIds.Clear();

        if (data.knownNpcQuestIds != null)
        {
            foreach (string questId in data.knownNpcQuestIds)
            {
                if (!string.IsNullOrWhiteSpace(questId))
                    knownNpcQuestIds.Add(questId.Trim());
            }
        }

        activeQuests.Clear();
        completedQuests.Clear();
        questStages.Clear();
        collectedQuestItems.Clear();

        if (data.activeQuestIds != null)
        {
            foreach (string questId in data.activeQuestIds)
            {
                if (!string.IsNullOrWhiteSpace(questId))
                    activeQuests.Add(questId);
            }
        }

        if (data.completedQuestIds != null)
        {
            foreach (string questId in data.completedQuestIds)
            {
                if (!string.IsNullOrWhiteSpace(questId))
                    completedQuests.Add(questId);
            }
        }

        if (data.stages != null)
        {
            foreach (QuestStageSaveData stage in data.stages)
            {
                if (stage != null &&
                    !string.IsNullOrWhiteSpace(stage.questId) &&
                    !string.IsNullOrWhiteSpace(stage.stageId))
                {
                    questStages[stage.questId] = stage.stageId;
                }
            }
        }
        
        if (data.collectedItems != null)
        {
            foreach (CollectedQuestItemSaveData item in data.collectedItems)
            {
                if (item != null &&
                    !string.IsNullOrWhiteSpace(item.questId) &&
                    !string.IsNullOrWhiteSpace(item.itemId))
                {
                    string collectionID = string.IsNullOrWhiteSpace(item.collectionId)
                        ? item.itemId
                        : item.collectionId;
                    string key = GetItemKey(
                        item.questId,
                        item.itemId,
                        collectionID);

                    if (!collectedQuestItems.ContainsKey(key))
                    {
                        collectedQuestItems[key] = new CollectedQuestItemSaveData
                        {
                            questId = item.questId,
                            itemId = item.itemId,
                            collectionId = collectionID,
                            // Older saves don't have quantity, so treat them as one item.
                            quantity = item.quantity > 0 ? item.quantity : 1
                        };
                    }
                }
            }
        }
    }

    private void RequestAutoSave()
    {
        if (SupabaseCloudSave.Instance != null)
            SupabaseCloudSave.Instance.RequestAutoSave();
    }

    public void ResetProgress()
    {
        activeQuests.Clear();
        completedQuests.Clear();
        questStages.Clear();
        collectedQuestItems.Clear();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        // Collect NPC quest IDs in the starting scene.
        RefreshKnownNpcQuestIds();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Add IDs from the newly loaded scene.
        RefreshKnownNpcQuestIds();
    }

    private void RefreshKnownNpcQuestIds()
    {
        InteractableNPC[] npcs = FindObjectsByType<InteractableNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (InteractableNPC npc in npcs)
        {
            if (npc != null)
                npc.AddReferencedQuestIdsTo(knownNpcQuestIds);
        }
    }
}
