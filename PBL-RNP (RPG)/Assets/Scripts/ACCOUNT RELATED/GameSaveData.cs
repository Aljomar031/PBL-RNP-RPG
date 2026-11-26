using System;
using System.Collections.Generic;

[Serializable]
public class GameSaveData
{
    public int version = 3;
    public string sceneName;
    public int coins;
    public PlayerPositionSaveData playerPosition;
    public QuestProgressSaveData quests;
    // Stable character IDs that have joined the party.
    public List<string> unlockedCharacterIds = new List<string>();
    public List<CharacterProgressSaveData> characters = new List<CharacterProgressSaveData>();
    public List<InventoryItemSaveData> inventory = new List<InventoryItemSaveData>();
}

[Serializable]
public class CharacterProgressSaveData
{
    public string characterId;
    public int level;
    public int currentXP;
    public int currentHP;
    public int currentMana;
    public bool isManaAwakened;
    public List<string> equippedItemIds = new List<string>();
}

[Serializable]
public class InventoryItemSaveData
{
    // 0 = Equipment, 1 = Consumable (matches InventorySlotType).
    public int slotType;
    public string itemId;
    public int quantity;
}

[Serializable]
public class PlayerPositionSaveData
{
    public float x;
    public float y;
    public float z;
}

[Serializable]
public class QuestProgressSaveData
{
    public List<string> activeQuestIds = new List<string>();
    public List<string> completedQuestIds = new List<string>();
    public List<QuestStageSaveData> stages =
        new List<QuestStageSaveData>();
    public List<CollectedQuestItemSaveData> collectedItems =
        new List<CollectedQuestItemSaveData>();

    public List<string> knownNpcQuestIds = new List<string>();
}

[Serializable]
public class QuestStageSaveData
{
    public string questId;
    public string stageId;
}

[Serializable]
public class CollectedQuestItemSaveData
{
    public string questId;
    public string itemId;
    // Identifies one specific pickup object when several share the same item ID.
    public string collectionId;
    public int quantity = 1;
}
