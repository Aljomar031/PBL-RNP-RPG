using System;
using System.Text;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using Revitalization.Combat;
using Revitalization.Items;

public class SupabaseCloudSave : MonoBehaviour
{
    public static SupabaseCloudSave Instance { get; private set; }
    public bool IsRestoringSaveData => suppressSceneAutoSave;

    [Header("Supabase")]
    [SerializeField] private Login loginSettings;
    private string supabaseUrl;
    private string supabasePublishableKey;
    [SerializeField] private string tableName = "game_saves";

    [Header("Player")]
    [SerializeField] private string playerTag = "Player";

    [Header("Autosave")]
    [SerializeField] private float autoSaveDebounceSeconds = 1f;

    private Coroutine autoSaveCoroutine;
    private bool suppressSceneAutoSave;
    private bool busy;

    [Serializable]
    private class SaveRow
    {
        public string user_id;
        public int slot_number;
        public string saved_at;
        public string scene_name;
        public int save_version;
        public GameSaveData save_data;
    }

    [Serializable]
    private class SaveRowArray
    {
        public SaveRow[] items;
    }

    [Serializable]
    private class SlotRow
    {
        public int slot_number;
        public string saved_at;
    }

    [Serializable]
    private class SlotRowArray
    {
        public SlotRow[] items;
    }

    [Serializable]
    private class FunctionRequest
    {
        public string action;
        public int slot_number;
        public SaveRow save_row;
    }

    [Serializable]
    private class FunctionResponse
    {
        public bool ok;
        public string error;
        public string saved_at;
        public SaveRow save_row;
        public SlotRow[] slots;
    }

    private string FunctionUrl => supabaseUrl.TrimEnd('/') + "/functions/v1/protected-save";

    private void Awake()
    {
        if (loginSettings == null)
        {
            Debug.LogError("Assign the Login component to Login Settings.");
            return;
        }

        supabaseUrl = loginSettings.supabaseUrl;
        supabasePublishableKey = loginSettings.supabasePublishableKey;
        loginSettings = null; // The manager no longer needs the scene's Login object.

        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    public void RefreshSlots()
    {
        if (!busy)
            StartCoroutine(RefreshSlotsRoutine());
    }

    public void SaveSlot(int slotNumber)
    {
        if (!busy)
            StartCoroutine(SaveSlotRoutine(slotNumber));
    }

    public void LoadSlot(int slotNumber)
    {
        if (!busy)
            StartCoroutine(LoadSlotRoutine(slotNumber));
    }

    private bool HasSession()
    {
        if (string.IsNullOrWhiteSpace(supabaseUrl) ||
            string.IsNullOrWhiteSpace(supabasePublishableKey))
        {
            Debug.LogError("Supabase URL or publishable key is missing.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(AuthSession.UserId) ||
            string.IsNullOrWhiteSpace(AuthSession.AccessToken))
        {
            Debug.LogError("There is no logged-in Supabase session.");
            return false;
        }

        return true;
    }

    private string TableUrl =>
        supabaseUrl.TrimEnd('/') + "/rest/v1/" + tableName;

    private void AddHeaders(UnityWebRequest request)
    {
        request.SetRequestHeader("apikey", supabasePublishableKey);
        request.SetRequestHeader(
            "Authorization",
            "Bearer " + AuthSession.AccessToken);
        request.SetRequestHeader("Content-Type", "application/json");
    }

    private IEnumerator RefreshSlotsRoutine()
    {
        if (!HasSession())
            yield break;

        busy = true;

        FunctionRequest bodyData = new FunctionRequest
        {
            action = "list"
        };

        byte[] body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(bodyData));

        using (UnityWebRequest request =
               new UnityWebRequest(FunctionUrl, "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(body);
            request.downloadHandler = new DownloadHandlerBuffer();
            AddHeaders(request);

            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError(
                    "Could not get save slots. HTTP " +
                    request.responseCode + ": " +
                    request.downloadHandler.text);

                busy = false;
                yield break;
            }

            FunctionResponse response =
                JsonUtility.FromJson<FunctionResponse>(
                    request.downloadHandler.text);

            SaveSlotMenu menu = FindFirstObjectByType<SaveSlotMenu>();

            if (menu != null)
            {
                for (int slot = 1; slot <= 6; slot++)
                    menu.SetSlotData(slot, false, null);

                if (response != null && response.slots != null)
                {
                    foreach (SlotRow row in response.slots)
                    {
                        if (row != null)
                            menu.SetSlotData(
                                row.slot_number,
                                true,
                                row.saved_at);
                    }
                }
            }
            else
            {
                Debug.LogWarning(
                    "No active SaveSlotMenu was found to display the slots.");
            }
        }

        busy = false;
    }

    private IEnumerator SaveSlotRoutine(int slotNumber)
    {
        if (BattleManager.IsBattleActive)
        {
            Debug.Log("Autosave skipped while a battle is active.");
            yield break;
        }

        if (slotNumber < 1 || slotNumber > 6)
        {
            Debug.LogError("Slot number must be from 1 to 6.");
            yield break;
        }

        if (!HasSession())
            yield break;

        if (QuestManager.Instance == null)
        {
            Debug.LogError("QuestManager was not found.");
            yield break;
        }

        GameObject player;

        try
        {
            player = GameObject.FindGameObjectWithTag(playerTag);
        }
        catch (UnityException)
        {
            Debug.LogError(
                "The Player tag does not exist. Add it in Unity's Tags settings.");
            yield break;
        }

        if (player == null)
        {
            Debug.LogError(
                "Could not find a GameObject with tag: " + playerTag);
            yield break;
        }

        // Capture party data before a test map unloads its character objects.
        if (GameStateManager.Instance != null)
            GameStateManager.Instance.CapturePartyProgress();

        busy = true;
        bool saveSucceeded = false;

        Vector3 position = player.transform.position;

        GameSaveData data = new GameSaveData
        {
            version = 3,
            sceneName = SceneManager.GetActiveScene().name,
            coins = GameStateManager.Instance != null
                ? GameStateManager.Instance.Coins
                : 0,
            playerPosition = new PlayerPositionSaveData
            {
                x = position.x,
                y = position.y,
                z = position.z
            },
            quests = QuestManager.Instance.ExportSaveData(),
            unlockedCharacterIds = ExportUnlockedCharacterIds(),
            characters = ExportCharacterProgress(),
            inventory = ExportInventoryItems()
        };

        SaveRow row = new SaveRow
        {
            user_id = AuthSession.UserId,
            slot_number = slotNumber,
            saved_at = DateTimeOffset.UtcNow.ToString("o"),
            scene_name = data.sceneName,
            save_version = data.version,
            save_data = data
        };

        FunctionRequest functionRequest = new FunctionRequest
        {
            action = "save",
            slot_number = slotNumber,
            save_row = row
        };

        byte[] body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(functionRequest));

        using (UnityWebRequest request = new UnityWebRequest(FunctionUrl, "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(body);
            request.downloadHandler = new DownloadHandlerBuffer();
            AddHeaders(request);

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                Debug.Log("Saved securely to slot " + slotNumber + ".");
                saveSucceeded = true;
            }
            else
            {
                Debug.LogError(
                    "Save failed. HTTP " + request.responseCode +
                    ": " + request.downloadHandler.text);
            }
        }

        busy = false;

        // Fetch the saved timestamp and update the currently visible menu.
        if (saveSucceeded)
            yield return RefreshSlotsRoutine();
    }

    private IEnumerator LoadSlotRoutine(int slotNumber)
    {
        if (slotNumber < 1 || slotNumber > 6)
        {
            Debug.LogError("Slot number must be from 1 to 6.");
            yield break;
        }

        if (!HasSession())
            yield break;

        busy = true;

        FunctionRequest functionRequest = new FunctionRequest
        {
            action = "load",
            slot_number = slotNumber
        };

        byte[] body =
            Encoding.UTF8.GetBytes(JsonUtility.ToJson(functionRequest));

        SaveRow loadedRow;

        using (UnityWebRequest request =
               new UnityWebRequest(FunctionUrl, "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(body);
            request.downloadHandler = new DownloadHandlerBuffer();
            AddHeaders(request);

            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError(
                    "Load failed. HTTP " + request.responseCode +
                    ": " + request.downloadHandler.text);

                busy = false;
                yield break;
            }

            FunctionResponse response =
                JsonUtility.FromJson<FunctionResponse>(
                    request.downloadHandler.text);

            loadedRow = response != null ? response.save_row : null;
        }

        if (loadedRow == null || loadedRow.save_data == null)
        {
            Debug.LogWarning("That slot has no save data.");
            busy = false;
            yield break;
        }

        int saveVersion = loadedRow.save_data.version;
        if ((saveVersion != 1 && saveVersion != 2 && saveVersion != 3) ||
            loadedRow.save_version != saveVersion)
            {
                Debug.LogError("This save uses an unsupported version.");
                busy = false;
                yield break;
            }

            if (string.IsNullOrWhiteSpace(loadedRow.scene_name))
            {
                Debug.LogError("The save does not contain a scene name.");
                busy = false;
                yield break;
            }

            suppressSceneAutoSave = true;

            AsyncOperation operation =
                SceneManager.LoadSceneAsync(loadedRow.scene_name);

            if (operation == null)
            {
                Debug.LogError(
                    "Could not load scene: " + loadedRow.scene_name);

                suppressSceneAutoSave = false;
                busy = false;
                yield break;
            }

            yield return operation;
            yield return null;

            if (QuestManager.Instance != null)
            {
                QuestManager.Instance.ImportSaveData(
                    loadedRow.save_data.quests);
            }

            if (GameStateManager.Instance != null)
            {
                GameStateManager.Instance.ImportPartyProgress(
                    loadedRow.save_data.unlockedCharacterIds,
                    loadedRow.save_data.characters);

                if (saveVersion >= 3)
                    GameStateManager.Instance.SetCoinsFromSave(
                        loadedRow.save_data.coins);
            }

            ImportUnlockedCharacterIds(
                loadedRow.save_data.unlockedCharacterIds);

            if (saveVersion >= 2)
            {
                InventoryManager inventory = InventoryManager.Instance;
                if (inventory == null)
                    inventory = FindFirstObjectByType<InventoryManager>();
                if (inventory != null && loadedRow.save_data.inventory != null)
                    inventory.ImportSaveData(loadedRow.save_data.inventory);
                ImportCharacterProgress(
                    loadedRow.save_data.characters,
                    inventory);
            }

            if (loadedRow.save_data.playerPosition != null)
            {
                GameObject loadedPlayer =
                    GameObject.FindGameObjectWithTag(playerTag);

                if (loadedPlayer != null)
                {
                    PlayerPositionSaveData savedPosition =
                        loadedRow.save_data.playerPosition;

                    loadedPlayer.transform.position = new Vector3(
                        savedPosition.x,
                        savedPosition.y,
                        savedPosition.z);

                    Physics2D.SyncTransforms();
                }
                else
                {
                    Debug.LogError(
                        "Loaded the scene but couldn't find the Player-tagged object.");
                }
            }

            QuestItem[] questItems =
                FindObjectsByType<QuestItem>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);

            foreach (QuestItem item in questItems)
            {
                if (item != null && item.gameObject.scene.IsValid())
                    item.RefreshCollectedState();
            }

            suppressSceneAutoSave = false;

        busy = false;
    }

    private List<string> ExportUnlockedCharacterIds()
    {
        List<string> ids = new List<string>();
        BattleCombatant[] combatants = FindObjectsByType<BattleCombatant>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (BattleCombatant combatant in combatants)
        {
            if (combatant != null && combatant.UnlockedForParty &&
                !string.IsNullOrWhiteSpace(combatant.CharacterId))
            {
                ids.Add(combatant.CharacterId);
            }
        }

        if (combatants.Length == 0 &&
            GameStateManager.Instance != null &&
            GameStateManager.Instance.HasPartySnapshot)
        {
            return GameStateManager.Instance.GetUnlockedCharacterIds();
        }

        return ids;
    }

    private List<InventoryItemSaveData> ExportInventoryItems()
    {
        InventoryManager inventory = InventoryManager.Instance;
        if (inventory == null)
            inventory = FindFirstObjectByType<InventoryManager>();

        return inventory != null
            ? inventory.ExportSaveData()
            : null;
    }

    private List<CharacterProgressSaveData> ExportCharacterProgress()
    {
        List<CharacterProgressSaveData> savedCharacters = new List<CharacterProgressSaveData>();
        BattleCombatant[] combatants = FindObjectsByType<BattleCombatant>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (BattleCombatant combatant in combatants)
        {
            // Enemies also use BattleCombatant, but only stable party IDs are saved here.
            if (combatant == null || combatant.Stats == null ||
                string.IsNullOrWhiteSpace(combatant.CharacterId)) continue;
            CharacterStats stats = combatant.Stats;
            CharacterProgressSaveData saved = new CharacterProgressSaveData
            {
                characterId = combatant.CharacterId,
                level = stats.level,
                currentXP = stats.currentXP,
                currentHP = stats.currentHP,
                currentMana = stats.currentMana,
                isManaAwakened = stats.isManaAwakened
            };

            EquipmentManager equipment = combatant.GetComponent<EquipmentManager>();
            if (equipment != null)
            {
                foreach (ItemData item in equipment.equippedItems)
                    if (item != null && !string.IsNullOrWhiteSpace(item.itemId))
                        saved.equippedItemIds.Add(item.itemId);
            }
            savedCharacters.Add(saved);
        }

        if (savedCharacters.Count == 0 &&
            GameStateManager.Instance != null &&
            GameStateManager.Instance.HasPartySnapshot)
        {
            return GameStateManager.Instance.GetCharacterProgress();
        }

        return savedCharacters;
    }

    private void ImportCharacterProgress(
        List<CharacterProgressSaveData> savedCharacters,
        InventoryManager inventory)
    {
        if (savedCharacters == null) return;

        BattleCombatant[] combatants = FindObjectsByType<BattleCombatant>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (CharacterProgressSaveData saved in savedCharacters)
        {
            if (saved == null || string.IsNullOrWhiteSpace(saved.characterId)) continue;
            foreach (BattleCombatant combatant in combatants)
            {
                if (combatant == null || combatant.Stats == null) continue;
                bool matchesId = string.Equals(
                    combatant.CharacterId,
                    saved.characterId,
                    StringComparison.OrdinalIgnoreCase);
                bool matchesName = string.Equals(
                    combatant.Stats.characterName,
                    saved.characterId,
                    StringComparison.OrdinalIgnoreCase);
                if (!matchesId && !matchesName) continue;

                EquipmentManager equipment = combatant.GetComponent<EquipmentManager>();
                if (equipment != null && saved.equippedItemIds != null && inventory != null)
                {
                    equipment.equippedItems.Clear();
                    foreach (string itemId in saved.equippedItemIds)
                    {
                        ItemData item = inventory.FindEquipmentById(itemId);
                        if (item != null) equipment.equippedItems.Add(item);
                        else Debug.LogWarning("Could not restore equipped item ID: " + itemId);
                    }
                }

                CharacterStats stats = combatant.Stats;
                stats.level = Mathf.Clamp(saved.level, 1, CharacterStats.MAX_LEVEL);
                stats.isManaAwakened = saved.isManaAwakened;
                stats.xpToNextLevel = stats.CalculateXPForLevel(stats.level);
                stats.currentXP = stats.level >= CharacterStats.MAX_LEVEL
                    ? 0
                    : Mathf.Clamp(saved.currentXP, 0, Mathf.Max(0, stats.xpToNextLevel - 1));
                stats.currentHP = Mathf.Clamp(saved.currentHP, 0, stats.GetMaxHP());
                stats.currentMana = Mathf.Clamp(saved.currentMana, 0, stats.GetMaxMana());
                break;
            }
        }
    }

    private void ImportUnlockedCharacterIds(List<string> savedIds)
    {
        // Older saves did not contain this field, so keep Inspector defaults.
        if (savedIds == null || savedIds.Count == 0)
            return;

        HashSet<string> unlocked = new HashSet<string>(
            savedIds,
            StringComparer.OrdinalIgnoreCase);

        BattleCombatant[] combatants = FindObjectsByType<BattleCombatant>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (BattleCombatant combatant in combatants)
        {
            if (combatant != null)
                combatant.SetUnlockedForParty(
                    unlocked.Contains(combatant.CharacterId));
        }
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (suppressSceneAutoSave)
            return;

        // If the scene is a menu or login/register/settings, we don't want to auto-save.
        if (scene.name == "Main_Menu" ||
            scene.name == "Login" ||
            scene.name == "Register" ||
            scene.name == "Settings")
            
        {
            if (autoSaveCoroutine != null)
            {
                StopCoroutine(autoSaveCoroutine);
                autoSaveCoroutine = null;
            }

            return;
        }

        if (string.IsNullOrWhiteSpace(AuthSession.UserId) ||
            string.IsNullOrWhiteSpace(AuthSession.AccessToken))
        {
            return;
        }

        RequestAutoSave();
    }

    public void RequestAutoSave()
    {
        if (suppressSceneAutoSave || BattleManager.IsBattleActive)
            return;

        if (autoSaveCoroutine != null)
            StopCoroutine(autoSaveCoroutine);

        autoSaveCoroutine = StartCoroutine(AutoSaveAfterDelay());
    }

    private IEnumerator AutoSaveAfterDelay()
    {
        yield return new WaitForSecondsRealtime(
            Mathf.Max(0f, autoSaveDebounceSeconds));

        while (busy)
            yield return null;

        autoSaveCoroutine = null;
        yield return SaveSlotRoutine(1);
    }
}
