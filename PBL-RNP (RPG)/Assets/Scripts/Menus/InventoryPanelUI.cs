using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Revitalization.Combat;
using Revitalization.Items;

// Connects the editable inventory panel in the scene to the inventory and party data.
public class InventoryPanelUI : MonoBehaviour
{
    private enum ItemFilter { All, Equipment, Consumables }

    [Header("Scene UI")]
    [SerializeField] private InventoryManager inventory;
    [SerializeField] private Button inventoryButton;
    [SerializeField] private Sprite woodFrame;
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private TMP_Text capacityText;
    [SerializeField] private Button closeButton;

    [Header("Inventory List")]
    [SerializeField] private Button allButton;
    [SerializeField] private Button equipmentButton;
    [SerializeField] private Button consumablesButton;
    [SerializeField] private RectTransform itemContent;
    [SerializeField] private GameObject itemEntryTemplate;
    [SerializeField] private TMP_Text noItemsText;
    [SerializeField] private GridLayoutGroup itemGrid;
    [SerializeField] private ScrollRect itemScroll;

    [Header("Selected Item Details")]
    [SerializeField] private Image selectedIcon;
    [SerializeField] private TMP_Text selectedNameText;
    [SerializeField] private TMP_Text selectedTypeText;
    [SerializeField] private TMP_Text selectedStatsText;
    [SerializeField] private TMP_Text selectedDescriptionText;
    [SerializeField] private Button equipButton;

    [Header("Party and Equipped Gear")]
    [SerializeField] private TMP_Text partyCountText;
    [SerializeField] private RectTransform partyContent;
    [SerializeField] private GameObject partyEntryTemplate;
    [SerializeField] private TMP_Text equippedItemsText;

    private readonly List<BattleCombatant> partyMembers = new List<BattleCombatant>();
    private readonly List<CharacterProgressSaveData> savedPartyMembers =
        new List<CharacterProgressSaveData>();
    private readonly List<GameObject> itemEntries = new List<GameObject>();
    private readonly List<GameObject> partyEntries = new List<GameObject>();

    private ItemFilter currentFilter = ItemFilter.All;
    private int selectedSlotIndex = -1;
    private BattleCombatant selectedPartyMember;
    private float previousTimeScale = 1f;
    private float lastViewportWidth = -1f;

    private void Awake()
    {
        if (inventoryButton != null)
            inventoryButton.onClick.AddListener(TogglePanel);

        if (closeButton != null)
            closeButton.onClick.AddListener(ClosePanel);

        if (allButton != null)
            allButton.onClick.AddListener(ShowAllItems);

        if (equipmentButton != null)
            equipmentButton.onClick.AddListener(ShowEquipment);

        if (consumablesButton != null)
            consumablesButton.onClick.AddListener(ShowConsumables);

        if (equipButton != null)
            equipButton.onClick.AddListener(HandleSelectedItemAction);

    }

    private void Start()
    {
        BindInventoryManager();

        if (panelRoot != null)
            panelRoot.SetActive(false);

        RefreshParty();
        RefreshItems();
    }

    public void RefreshFromSharedState()
    {
        RefreshParty();
        RefreshItems();
    }

    private void OnDestroy()
    {
        if (inventoryButton != null)
            inventoryButton.onClick.RemoveListener(TogglePanel);
        if (closeButton != null)
            closeButton.onClick.RemoveListener(ClosePanel);
        if (allButton != null)
            allButton.onClick.RemoveListener(ShowAllItems);
        if (equipmentButton != null)
            equipmentButton.onClick.RemoveListener(ShowEquipment);
        if (consumablesButton != null)
            consumablesButton.onClick.RemoveListener(ShowConsumables);
        if (equipButton != null)
            equipButton.onClick.RemoveListener(HandleSelectedItemAction);
        if (inventory != null)
            inventory.OnInventoryChanged -= RefreshItems;
    }

    private void BindInventoryManager()
    {
        InventoryManager sharedInventory = InventoryManager.Instance;

        if (sharedInventory == null)
            sharedInventory = FindFirstObjectByType<InventoryManager>();

        if (inventory == sharedInventory)
            return;

        if (inventory != null)
            inventory.OnInventoryChanged -= RefreshItems;

        inventory = sharedInventory;

        if (inventory != null)
            inventory.OnInventoryChanged += RefreshItems;
    }

    private void Update()
    {
        if (panelRoot != null && panelRoot.activeSelf && Input.GetKeyDown(KeyCode.Escape))
            ClosePanel();
    }

    private void LateUpdate()
    {
        if (itemGrid == null || itemContent == null || itemContent.parent == null)
            return;

        float width = ((RectTransform)itemContent.parent).rect.width;
        if (Mathf.Abs(width - lastViewportWidth) < 1f)
            return;

        lastViewportWidth = width;
        float availableWidth = width - itemGrid.padding.horizontal - itemGrid.spacing.x * 2f;
        itemGrid.cellSize = new Vector2(Mathf.Max(150f, availableWidth / 3f), itemGrid.cellSize.y);
    }

    public void TogglePanel()
    {
        if (panelRoot == null)
            return;

        if (panelRoot.activeSelf)
        {
            ClosePanel();
            return;
        }

        previousTimeScale = Time.timeScale;
        CharacterController.SetMovementLocked(this, true);
        RefreshParty();
        RefreshItems();
        panelRoot.SetActive(true);
        panelRoot.transform.SetAsLastSibling();
        Time.timeScale = 0f;
    }

    public void ClosePanel()
    {
        if (panelRoot != null)
            panelRoot.SetActive(false);
        CharacterController.SetMovementLocked(this, false);
        Time.timeScale = previousTimeScale;
    }

    private void ShowAllItems() => SetFilter(ItemFilter.All);
    private void ShowEquipment() => SetFilter(ItemFilter.Equipment);
    private void ShowConsumables() => SetFilter(ItemFilter.Consumables);

    private void SetFilter(ItemFilter filter)
    {
        currentFilter = filter;
        selectedSlotIndex = -1;
        UpdateCategoryColors();
        RefreshItems();
    }

    private void UpdateCategoryColors()
    {
        SetCategoryColor(allButton, currentFilter == ItemFilter.All);
        SetCategoryColor(equipmentButton, currentFilter == ItemFilter.Equipment);
        SetCategoryColor(consumablesButton, currentFilter == ItemFilter.Consumables);
    }

    private void SetCategoryColor(Button button, bool selected)
    {
        if (button != null && button.targetGraphic is Image image)
            image.color = selected
                ? new Color32(151, 95, 43, 255)
                : new Color32(81, 55, 34, 255);
    }

    private void RefreshItems()
    {
        if (itemContent == null)
            return;

        ClearEntries(itemEntries);

        List<int> visibleSlots = new List<int>();
        if (inventory != null)
        {
            for (int i = 0; i < inventory.Slots.Count; i++)
            {
                InventorySlot slot = inventory.Slots[i];
                if (slot == null || slot.quantity <= 0)
                    continue;
                if (slot.slotType == InventorySlotType.Equipment && slot.equipmentItem == null)
                    continue;
                if (slot.slotType == InventorySlotType.Consumable && slot.consumableItem == null)
                    continue;
                if (currentFilter == ItemFilter.Equipment && slot.slotType != InventorySlotType.Equipment)
                    continue;
                if (currentFilter == ItemFilter.Consumables && slot.slotType != InventorySlotType.Consumable)
                    continue;

                visibleSlots.Add(i);
            }
        }

        foreach (int index in visibleSlots)
        {
            InventorySlot slot = inventory.Slots[index];
            if (itemEntryTemplate == null)
                continue;

            GameObject entryObject = Instantiate(itemEntryTemplate, itemContent, false);
            entryObject.name = "Item - " + slot.ItemName;
            entryObject.SetActive(true);

            Sprite icon = slot.slotType == InventorySlotType.Equipment
                ? slot.equipmentItem.icon
                : slot.consumableItem.icon;
            int entryIndex = index;
            InventoryItemEntryUI entry = entryObject.GetComponent<InventoryItemEntryUI>();
            if (entry != null)
                entry.Bind(icon, slot.ItemName, slot.quantity, index == selectedSlotIndex,
                    () => SelectItem(entryIndex));

            itemEntries.Add(entryObject);
        }

        if (noItemsText != null)
            noItemsText.gameObject.SetActive(visibleSlots.Count == 0);

        if (capacityText != null)
            capacityText.text = inventory != null
                ? inventory.UsedSlots + " / " + InventoryManager.MAX_SLOTS
                : "0 / " + InventoryManager.MAX_SLOTS;

        if (selectedSlotIndex >= 0 && inventory != null && selectedSlotIndex < inventory.Slots.Count)
            ShowSelectedItem(inventory.Slots[selectedSlotIndex]);
        else
        {
            selectedSlotIndex = -1;
            ShowNoSelection();
        }
    }

    private void SelectItem(int index)
    {
        selectedSlotIndex = index;
        RefreshItems();
    }

    private void ShowSelectedItem(InventorySlot slot)
    {
        bool isEquipment = slot.slotType == InventorySlotType.Equipment;

        if (isEquipment && slot.equipmentItem != null)
        {
            ItemData item = slot.equipmentItem;
            if (selectedIcon != null) selectedIcon.sprite = item.icon;
            if (selectedNameText != null) selectedNameText.text = item.itemName;
            if (selectedTypeText != null) selectedTypeText.text = item.rarity + " · " + item.type;
            if (selectedStatsText != null) selectedStatsText.text = BuildEquipmentStats(item);
            if (selectedDescriptionText != null)
                selectedDescriptionText.text = string.IsNullOrWhiteSpace(item.description)
                    ? "No description available."
                    : item.description;

            if (equipButton != null)
            {
                equipButton.gameObject.SetActive(true);
                equipButton.interactable = selectedPartyMember != null &&
                    selectedPartyMember.GetComponent<EquipmentManager>() != null;
                TMP_Text label = equipButton.GetComponentInChildren<TMP_Text>();
                if (label != null)
                    label.text = selectedPartyMember != null
                        ? "EQUIP TO " + GetMemberName(selectedPartyMember).ToUpperInvariant()
                        : savedPartyMembers.Count > 0
                            ? "EQUIP IN CHARACTER SCENE"
                            : "NO PARTY MEMBER";
            }
        }
        else if (!isEquipment && slot.consumableItem != null)
        {
            ConsumableData item = slot.consumableItem;
            if (selectedIcon != null) selectedIcon.sprite = item.icon;
            if (selectedNameText != null) selectedNameText.text = item.consumableName;
            if (selectedTypeText != null)
                selectedTypeText.text = item.rarity + " · " + item.category + " · STACK ×" + slot.quantity;
            if (selectedStatsText != null) selectedStatsText.text = "";
            if (selectedDescriptionText != null)
                selectedDescriptionText.text = string.IsNullOrWhiteSpace(item.description)
                    ? "No description available."
                    : item.description;
            UpdateConsumableActionButton(item);
        }

        RefreshEquippedItems();
    }

    private void ShowNoSelection()
    {
        if (selectedIcon != null) selectedIcon.sprite = null;
        if (selectedNameText != null) selectedNameText.text = "Select an item";
        if (selectedTypeText != null) selectedTypeText.text = "";
        if (selectedStatsText != null) selectedStatsText.text = "";
        if (selectedDescriptionText != null) selectedDescriptionText.text = "";
        if (equipButton != null) equipButton.gameObject.SetActive(false);
        RefreshEquippedItems();
    }

    private string BuildEquipmentStats(ItemData item)
    {
        List<string> values = new List<string>();
        AddStat(values, "AD", item.bonusAD);
        AddStat(values, "AP", item.bonusAP);
        AddStat(values, "AR", item.bonusAR);
        AddStat(values, "MR", item.bonusMR);
        AddStat(values, "Speed", item.bonusSpeed);
        AddStat(values, "Mana", item.bonusMaxMana);
        AddStat(values, "Mana Regen", item.bonusManaRegen);
        if (item.bonusHealPct != 0f) values.Add("Heal+ " + (item.bonusHealPct * 100f).ToString("0") + "%");
        if (item.damageReflectPct != 0f) values.Add("Thorns " + (item.damageReflectPct * 100f).ToString("0") + "%");
        if (item.appliesGrievousWoundsOnHit) values.Add("Grievous Wounds on hit");
        if (item.appliesGrievousWoundsWhenHit) values.Add("Grievous Wounds when hit");
        return values.Count > 0 ? string.Join(" · ", values) : "No stat bonuses";
    }

    private void AddStat(List<string> values, string label, int value)
    {
        if (value != 0)
            values.Add(label + " " + (value > 0 ? "+" : "") + value);
    }

    private void RefreshParty()
    {
        if (partyContent == null)
            return;

        // Let each unlocked character share the row width instead of keeping
        // the template's fixed width and spilling past the details panel.
        HorizontalLayoutGroup partyLayout = partyContent.GetComponent<HorizontalLayoutGroup>();
        if (partyLayout != null)
        {
            partyLayout.spacing = 4f;
            partyLayout.childControlWidth = true;
            partyLayout.childForceExpandWidth = true;
        }

        ClearEntries(partyEntries);
        partyMembers.Clear();
        savedPartyMembers.Clear();

        BattleCombatant[] all = FindObjectsByType<BattleCombatant>(FindObjectsSortMode.None);
        foreach (BattleCombatant member in all)
        {
            if (partyMembers.Count >= 4)
                break;

            if (member != null && member.UnlockedForParty &&
                member.Stats != null && member.GetComponent<EquipmentManager>() != null)
                partyMembers.Add(member);
        }

        // Map scenes without combat objects can still display the saved party data.
        if (partyMembers.Count == 0 && GameStateManager.Instance != null)
        {
            foreach (CharacterProgressSaveData saved in
                     GameStateManager.Instance.GetCharacterProgress())
            {
                if (saved != null &&
                    GameStateManager.Instance.IsCharacterUnlocked(saved.characterId))
                {
                    savedPartyMembers.Add(saved);
                }

                if (savedPartyMembers.Count >= 4)
                    break;
            }
        }

        partyMembers.Sort((a, b) => PartyOrder(a).CompareTo(PartyOrder(b)));
        if (selectedPartyMember == null || !partyMembers.Contains(selectedPartyMember))
            selectedPartyMember = partyMembers.Count > 0 ? partyMembers[0] : null;

        if (partyCountText != null)
        {
            int partyCount = partyMembers.Count > 0
                ? partyMembers.Count
                : savedPartyMembers.Count;
            partyCountText.text = "PARTY " + partyCount + " / 4";
        }

        if (partyEntryTemplate != null)
        {
            foreach (BattleCombatant member in partyMembers)
            {
                GameObject entryObject = Instantiate(partyEntryTemplate, partyContent, false);
                entryObject.name = "Party Member - " + GetMemberName(member);
                entryObject.SetActive(true);

                LayoutElement layout = entryObject.GetComponent<LayoutElement>();
                if (layout != null)
                {
                    layout.minWidth = 0f;
                    layout.preferredWidth = -1f;
                    layout.flexibleWidth = 1f;
                }

                InventoryPartyEntryUI entry = entryObject.GetComponent<InventoryPartyEntryUI>();
                if (entry != null)
                    entry.Bind(GetMemberName(member), member.Portrait, member == selectedPartyMember,
                        () => SelectPartyMember(member),
                        "HP " + member.Stats.currentHP + "/" + member.Stats.GetMaxHP() +
                        "\nMP " + member.Stats.currentMana + "/" + member.Stats.GetMaxMana());

                partyEntries.Add(entryObject);
            }

            if (partyMembers.Count == 0)
            {
                foreach (CharacterProgressSaveData saved in savedPartyMembers)
                {
                    GameObject entryObject = Instantiate(
                        partyEntryTemplate,
                        partyContent,
                        false);
                    entryObject.name = "Saved Party Member - " + saved.characterId;
                    entryObject.SetActive(true);

                    LayoutElement layout = entryObject.GetComponent<LayoutElement>();
                    if (layout != null)
                    {
                        layout.minWidth = 0f;
                        layout.preferredWidth = -1f;
                        layout.flexibleWidth = 1f;
                    }

                    InventoryPartyEntryUI entry =
                        entryObject.GetComponent<InventoryPartyEntryUI>();
                    if (entry != null)
                    {
                        entry.Bind(
                            saved.characterId,
                            null,
                            false,
                            null,
                            "Lv " + saved.level +
                            "  HP " + saved.currentHP +
                            "  MP " + saved.currentMana);
                    }

                    partyEntries.Add(entryObject);
                }
            }
        }

        RefreshEquippedItems();
    }

    private int PartyOrder(BattleCombatant member)
    {
        string id = (member.CharacterId ?? "").ToLowerInvariant();
        if (id.Contains("helios")) return 0;
        if (id.Contains("yunalia")) return 1;
        if (id.Contains("oclarius")) return 2;
        if (id.Contains("erebos")) return 3;
        return 4;
    }

    private void SelectPartyMember(BattleCombatant member)
    {
        selectedPartyMember = member;
        RefreshParty();

        if (selectedSlotIndex >= 0 && inventory != null && selectedSlotIndex < inventory.Slots.Count)
            ShowSelectedItem(inventory.Slots[selectedSlotIndex]);
    }

    private void RefreshEquippedItems()
    {
        if (equippedItemsText == null)
            return;

        if (selectedPartyMember == null)
        {
            if (savedPartyMembers.Count == 0)
            {
                equippedItemsText.text = "No unlocked party member found.";
                return;
            }

            CharacterProgressSaveData saved = savedPartyMembers[0];
            List<string> savedGear = new List<string>();

            if (inventory != null && saved.equippedItemIds != null)
            {
                foreach (string itemId in saved.equippedItemIds)
                {
                    ItemData item = inventory.FindEquipmentById(itemId);
                    if (item != null)
                        savedGear.Add(item.type + ": " + item.itemName);
                }
            }

            equippedItemsText.text = savedGear.Count > 0
                ? string.Join("  ·  ", savedGear)
                : "Nothing equipped yet.";
            return;
        }

        EquipmentManager manager = selectedPartyMember.GetComponent<EquipmentManager>();
        if (manager == null || manager.equippedItems.Count == 0)
        {
            equippedItemsText.text = "Nothing equipped yet.";
            return;
        }

        List<string> lines = new List<string>();
        foreach (ItemData item in manager.equippedItems)
            if (item != null)
                lines.Add(item.type + ": " + item.itemName);

        equippedItemsText.text = lines.Count > 0
            ? string.Join("  ·  ", lines)
            : "Nothing equipped yet.";
    }

    private void EquipSelectedItem()
    {
        if (inventory == null || selectedPartyMember == null || selectedSlotIndex < 0 ||
            selectedSlotIndex >= inventory.Slots.Count)
            return;

        EquipmentManager manager = selectedPartyMember.GetComponent<EquipmentManager>();
        if (manager != null && inventory.EquipFromSlot(selectedSlotIndex, manager))
        {
            selectedSlotIndex = selectedSlotIndex < inventory.Slots.Count ? selectedSlotIndex : -1;
            RefreshItems();
            RefreshParty();
            RefreshEquippedItems();
        }
    }

    // The same panel button equips gear or uses a consumable on the selected member.
    private void HandleSelectedItemAction()
    {
        if (inventory == null || selectedSlotIndex < 0 || selectedSlotIndex >= inventory.Slots.Count)
            return;

        InventorySlot slot = inventory.Slots[selectedSlotIndex];
        if (slot.slotType == InventorySlotType.Equipment)
        {
            EquipSelectedItem();
            return;
        }

        UseSelectedConsumable(slot);
    }

    private void UpdateConsumableActionButton(ConsumableData item)
    {
        if (equipButton == null)
            return;

        equipButton.gameObject.SetActive(true);
        bool hasTarget = selectedPartyMember != null && selectedPartyMember.Stats != null;
        bool canUse = hasTarget && CanUseOutsideBattle(item) &&
                      WouldConsumableHelp(item, selectedPartyMember.Stats);
        equipButton.interactable = canUse;

        TMP_Text label = equipButton.GetComponentInChildren<TMP_Text>();
        if (label == null)
            return;

        if (!hasTarget)
            label.text = savedPartyMembers.Count > 0
                ? "USE IN CHARACTER SCENE"
                : "NO PARTY MEMBER";
        else if (!CanUseOutsideBattle(item))
            label.text = "BATTLE ONLY";
        else if (!WouldConsumableHelp(item, selectedPartyMember.Stats))
            label.text = "NO EFFECT NEEDED";
        else
            label.text = "USE ON " + GetMemberName(selectedPartyMember).ToUpperInvariant();
    }

    private bool CanUseOutsideBattle(ConsumableData item)
    {
        return item != null && item.usableOutsideCombat && !item.guaranteesFlee &&
               item.throwableDamage <= 0 && item.applyAntiHealPct <= 0f;
    }

    // Prevents wasting recovery or cleanse items when they would change nothing.
    private bool WouldConsumableHelp(ConsumableData item, CharacterStats target)
    {
        if (item == null || target == null)
            return false;

        int hpRestore = item.flatHealAmount +
            Mathf.RoundToInt(target.GetMaxHP() * item.percentMaxHPHeal);
        if (hpRestore > 0 && target.currentHP < target.GetMaxHP())
            return true;

        int mpRestore = item.flatManaRestore +
            Mathf.RoundToInt(target.GetMaxMana() * item.percentMaxManaRestore);
        if (mpRestore > 0 && target.currentMana < target.GetMaxMana())
            return true;

        if (item.cleanseAllNegativeEffects && target.activeEffects.Count > 0)
            return true;

        if (item.statusesToCleanse != null)
        {
            foreach (StatusEffect effect in target.activeEffects)
            foreach (string statusName in item.statusesToCleanse)
                if (effect != null && string.Equals(effect.Name, statusName,
                    System.StringComparison.OrdinalIgnoreCase))
                    return true;
        }

        return item.buffDurationTurns > 0 &&
               (item.tempBonusAD != 0 || item.tempBonusAP != 0 || item.tempBonusAR != 0 ||
                item.tempBonusMR != 0 || item.tempBonusSpeed != 0 || item.tempBonusManaRegen != 0);
    }

    private void UseSelectedConsumable(InventorySlot slot)
    {
        if (slot == null || slot.consumableItem == null || selectedPartyMember == null ||
            selectedPartyMember.Stats == null || !CanUseOutsideBattle(slot.consumableItem) ||
            !WouldConsumableHelp(slot.consumableItem, selectedPartyMember.Stats))
            return;

        CharacterStats target = selectedPartyMember.Stats;
        bool used = inventory.UseConsumable(
            selectedSlotIndex,
            target,
            target,
            isInCombat: false,
            isBossBattle: false,
            out _);

        if (!used)
            return;

        selectedSlotIndex = -1;
        RefreshParty();
        RefreshItems();

        if (SupabaseCloudSave.Instance != null &&
            !string.IsNullOrWhiteSpace(AuthSession.UserId) &&
            !string.IsNullOrWhiteSpace(AuthSession.AccessToken))
            SupabaseCloudSave.Instance.RequestAutoSave();
    }

    private string GetMemberName(BattleCombatant member)
    {
        if (member == null)
            return "Unknown";

        if (member.Stats != null && !string.IsNullOrWhiteSpace(member.Stats.characterName))
            return member.Stats.characterName;

        return member.CharacterId;
    }

    private void ClearEntries(List<GameObject> entries)
    {
        foreach (GameObject entry in entries)
            if (entry != null)
                Destroy(entry);
        entries.Clear();
    }
}
