using System;
using UnityEngine;

// Shared route and quest hint information used by every scene's hint panel.
[CreateAssetMenu(fileName = "Quest Hint Data", menuName = "Quest/Quest Hint Data")]
public class QuestHintDatabase : ScriptableObject
{
    [Serializable]
    public class Location
    {
        public string sceneName;
        public string displayName;
    }

    [Serializable]
    public class Connection
    {
        public string fromScene;
        public string toScene;
        public int cost = 1;
        public bool twoWay = true;
    }

    [Serializable]
    public class QuestObjective
    {
        public string questID;
        public string stageID;
        public string questTitle;

        [TextArea]
        public string objective;

        [Header("Optional Collection Counter")]
        public string trackedItemQuestID;
        public string trackedItemID;
        [Min(0)]
        public int trackedItemTarget;

        public string destinationScene;
    }

    [Header("Locations and scene connections")]
    public Location[] locations;
    public Connection[] connections;

    [Header("Quest destinations, in priority order")]
    public QuestObjective[] questObjectives;
}
