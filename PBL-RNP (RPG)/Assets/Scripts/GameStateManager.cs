using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Revitalization.Combat;
using Revitalization.Items;

// Keeps shared gameplay data available while different maps load and unload.
[DefaultExecutionOrder(-1000)]
public class GameStateManager : MonoBehaviour
{
    public static GameStateManager Instance { get; private set; }

    private readonly List<string> unlockedCharacterIds = new List<string>();
    private readonly List<CharacterProgressSaveData> characters =
        new List<CharacterProgressSaveData>();

    [Header("Currency")]
    [SerializeField, Min(0)] private int startingCoins = 1250;
    [SerializeField, Min(0)] private int coins;

    private bool hasPartySnapshot;
    private bool hasUnlockedSnapshot;

    public bool HasPartySnapshot => hasPartySnapshot;
    public int Coins => coins;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        coins = Mathf.Max(0, startingCoins);

        // QuestManager should be added in the Inspector on this persistent object.
        if (GetComponent<QuestManager>() == null)
            Debug.LogError("GameStateManager is missing QuestManager. Add QuestManager to this Game State Manager object.", this);
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // Save the characters before a test map unloads them.
    public void CapturePartyProgress()
    {
        BattleCombatant[] combatants = FindObjectsByType<BattleCombatant>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        List<string> unlocked = new List<string>();
        List<CharacterProgressSaveData> savedCharacters =
            new List<CharacterProgressSaveData>();

        foreach (BattleCombatant combatant in combatants)
        {
            if (combatant == null || combatant.Stats == null ||
                string.IsNullOrWhiteSpace(combatant.CharacterId))
            {
                continue;
            }

            if (combatant.UnlockedForParty)
                unlocked.Add(combatant.CharacterId);

            CharacterProgressSaveData saved = new CharacterProgressSaveData
            {
                characterId = combatant.CharacterId,
                level = combatant.Stats.level,
                currentXP = combatant.Stats.currentXP,
                currentHP = combatant.Stats.currentHP,
                currentMana = combatant.Stats.currentMana,
                isManaAwakened = combatant.Stats.isManaAwakened
            };

            EquipmentManager equipment =
                combatant.GetComponent<EquipmentManager>();

            if (equipment != null)
            {
                foreach (ItemData item in equipment.equippedItems)
                {
                    if (item != null && !string.IsNullOrWhiteSpace(item.itemId))
                        saved.equippedItemIds.Add(item.itemId);
                }
            }

            savedCharacters.Add(saved);
        }

        // A map without combatants must not clear the last party snapshot.
        if (savedCharacters.Count == 0)
            return;

        unlockedCharacterIds.Clear();
        unlockedCharacterIds.AddRange(unlocked);
        hasUnlockedSnapshot = unlockedCharacterIds.Count > 0;
        characters.Clear();
        characters.AddRange(savedCharacters);
        hasPartySnapshot = true;
    }

    // Keep the cloud-save party data available when the loaded map has no combatants.
    public void ImportPartyProgress(
        List<string> savedUnlockedIds,
        List<CharacterProgressSaveData> savedCharacters)
    {
        if (savedUnlockedIds == null && savedCharacters == null)
            return;

        unlockedCharacterIds.Clear();
        if (savedUnlockedIds != null)
            unlockedCharacterIds.AddRange(savedUnlockedIds);
        hasUnlockedSnapshot = unlockedCharacterIds.Count > 0;

        characters.Clear();
        if (savedCharacters != null)
            characters.AddRange(savedCharacters);

        hasPartySnapshot =
            characters.Count > 0 || unlockedCharacterIds.Count > 0;
        ApplyPartyProgress();

        InventoryPanelUI[] inventoryPanels =
            FindObjectsByType<InventoryPanelUI>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

        foreach (InventoryPanelUI panel in inventoryPanels)
        {
            if (panel != null)
                panel.RefreshFromSharedState();
        }
    }

    public List<string> GetUnlockedCharacterIds()
    {
        return new List<string>(unlockedCharacterIds);
    }

    public List<CharacterProgressSaveData> GetCharacterProgress()
    {
        return new List<CharacterProgressSaveData>(characters);
    }

    public CharacterProgressSaveData GetCharacterProgress(string characterId)
    {
        if (string.IsNullOrWhiteSpace(characterId))
            return null;

        foreach (CharacterProgressSaveData character in characters)
        {
            if (character != null && string.Equals(
                    character.characterId,
                    characterId,
                    StringComparison.OrdinalIgnoreCase))
            {
                return character;
            }
        }

        return null;
    }

    public bool IsCharacterUnlocked(string characterId)
    {
        if (string.IsNullOrWhiteSpace(characterId))
            return false;

        foreach (string unlockedId in unlockedCharacterIds)
        {
            if (string.Equals(
                    unlockedId,
                    characterId,
                    StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    // Unlock a party member and keep the ID available for later map copies.
    public bool UnlockCharacter(string characterId)
    {
        if (string.IsNullOrWhiteSpace(characterId))
            return false;

        characterId = characterId.Trim();

        // Capture the current party first so adding one member does not erase the others.
        CapturePartyProgress();

        if (!IsCharacterUnlocked(characterId))
            unlockedCharacterIds.Add(characterId);

        hasUnlockedSnapshot = true;

        BattleCombatant[] combatants = FindObjectsByType<BattleCombatant>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        bool foundInScene = false;
        foreach (BattleCombatant combatant in combatants)
        {
            if (combatant == null || !string.Equals(
                    combatant.CharacterId,
                    characterId,
                    StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            combatant.SetUnlockedForParty(true);
            foundInScene = true;
        }

        ApplyPartyFollowerVisibility();

        // Update the saved snapshot with the newly unlocked scene object, if it is present.
        if (foundInScene)
            CapturePartyProgress();

        if (SupabaseCloudSave.Instance != null)
            SupabaseCloudSave.Instance.RequestAutoSave();

        Debug.Log("Party member unlocked: " + characterId);
        return true;
    }

    // Spend coins only when the player has enough for the purchase.
    public bool TrySpendCoins(int amount)
    {
        if (amount < 0 || coins < amount)
            return false;

        coins -= amount;
        RequestCurrencySave();
        return true;
    }

    // Add coins from shop sales or other rewards.
    public void AddCoins(int amount)
    {
        if (amount <= 0)
            return;

        coins = (int)Math.Min(int.MaxValue, (long)coins + amount);
        RequestCurrencySave();
    }

    // Restore the saved wallet without firing an autosave during loading.
    public void SetCoinsFromSave(int savedCoins)
    {
        coins = Mathf.Max(0, savedCoins);
    }

    private void RequestCurrencySave()
    {
        if (SupabaseCloudSave.Instance != null)
            SupabaseCloudSave.Instance.RequestAutoSave();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyPartyProgress();
    }

    // Apply the restored party unlocks to the follower objects in this map.
    private void ApplyPartyFollowerVisibility()
    {
        PartyFollowerAI[] followers = FindObjectsByType<PartyFollowerAI>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (PartyFollowerAI follower in followers)
        {
            if (follower != null)
                follower.ApplyPartyUnlockVisibility();
        }
    }

    private void ApplyPartyProgress()
    {
        if (!hasPartySnapshot)
        {
            ApplyPartyFollowerVisibility();
            return;
        }

        BattleCombatant[] combatants = FindObjectsByType<BattleCombatant>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        if (combatants.Length == 0)
        {
            ApplyPartyFollowerVisibility();
            return;
        }

        if (hasUnlockedSnapshot)
        {
            HashSet<string> unlocked = new HashSet<string>(
                unlockedCharacterIds,
                StringComparer.OrdinalIgnoreCase);

            foreach (BattleCombatant combatant in combatants)
            {
                if (combatant != null)
                    combatant.SetUnlockedForParty(
                        unlocked.Contains(combatant.CharacterId));
            }
        }

        foreach (CharacterProgressSaveData saved in characters)
        {
            if (saved == null || string.IsNullOrWhiteSpace(saved.characterId))
                continue;

            foreach (BattleCombatant combatant in combatants)
            {
                if (combatant == null || combatant.Stats == null ||
                    !string.Equals(
                        combatant.CharacterId,
                        saved.characterId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                EquipmentManager equipment =
                    combatant.GetComponent<EquipmentManager>();

                if (equipment != null && saved.equippedItemIds != null &&
                    InventoryManager.Instance != null)
                {
                    equipment.equippedItems.Clear();
                    foreach (string itemId in saved.equippedItemIds)
                    {
                        ItemData item =
                            InventoryManager.Instance.FindEquipmentById(itemId);

                        if (item != null)
                            equipment.equippedItems.Add(item);
                    }
                }

                CharacterStats stats = combatant.Stats;
                stats.level = Mathf.Clamp(
                    saved.level,
                    1,
                    CharacterStats.MAX_LEVEL);
                stats.isManaAwakened = saved.isManaAwakened;
                stats.xpToNextLevel = stats.CalculateXPForLevel(stats.level);
                stats.currentXP = stats.level >= CharacterStats.MAX_LEVEL
                    ? 0
                    : Mathf.Clamp(
                        saved.currentXP,
                        0,
                        Mathf.Max(0, stats.xpToNextLevel - 1));
                stats.currentHP = Mathf.Clamp(
                    saved.currentHP,
                    0,
                    stats.GetMaxHP());
                stats.currentMana = Mathf.Clamp(
                    saved.currentMana,
                    0,
                    stats.GetMaxMana());
                break;
            }
        }

        ApplyPartyFollowerVisibility();
    }

}
