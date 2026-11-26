using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Revitalization.Items;

// Controls the shared shop panel. Each counter opens it with a different shop asset.
public class MerchantShopUI : MonoBehaviour
{
    private enum ShopFilter { All, Equipment, Consumables }
    private enum ShopMode { Buy, Sell }

    private class DisplayItem
    {
        public ItemData equipment;
        public ConsumableData consumable;
        public MerchantStockEntry stockEntry;
        public int inventorySlotIndex = -1;

        public string Name => equipment != null
            ? equipment.itemName
            : consumable != null ? consumable.consumableName : "Missing Item";

        public Sprite Icon => equipment != null
            ? equipment.icon
            : consumable != null ? consumable.icon : null;

        public ItemRarity Rarity => equipment != null
            ? equipment.rarity
            : consumable != null ? consumable.rarity : ItemRarity.Common;

        public bool IsConsumable => consumable != null;
    }

    [Header("Panel")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private TMP_Text merchantNameText;
    [SerializeField] private TMP_Text coinText;
    [SerializeField] private TMP_Text restockText;
    [SerializeField] private TMP_Text capacityText;
    [SerializeField] private Button closeButton;

    [Header("Filters and Buy/Sell")]
    [SerializeField] private Button allButton;
    [SerializeField] private Button equipmentButton;
    [SerializeField] private Button consumablesButton;
    [SerializeField] private Button buyButton;
    [SerializeField] private Button sellButton;

    [Header("Item List")]
    [SerializeField] private RectTransform itemContent;
    [SerializeField] private GameObject itemEntryTemplate;

    [Header("Selected Item Details")]
    [SerializeField] private Image selectedIcon;
    [SerializeField] private TMP_Text selectedNameText;
    [SerializeField] private TMP_Text selectedTypeText;
    [SerializeField] private TMP_Text selectedStatsText;
    [SerializeField] private TMP_Text selectedDescriptionText;
    [SerializeField] private TMP_Text selectedPriceText;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private Button actionButton;

    private readonly List<GameObject> itemEntries = new List<GameObject>();
    private readonly List<DisplayItem> visibleItems = new List<DisplayItem>();
    private MerchantShopData currentShop;
    private InventoryManager inventory;
    private ShopFilter currentFilter = ShopFilter.All;
    private ShopMode currentMode = ShopMode.Buy;
    private int selectedIndex;
    private int lastStockRevision = -1;
    private int lastDisplayedSecond = -1;
    private float previousTimeScale = 1f;

    private void Awake()
    {
        if (closeButton != null) closeButton.onClick.AddListener(Close);
        if (allButton != null) allButton.onClick.AddListener(() => SetFilter(ShopFilter.All));
        if (equipmentButton != null) equipmentButton.onClick.AddListener(() => SetFilter(ShopFilter.Equipment));
        if (consumablesButton != null) consumablesButton.onClick.AddListener(() => SetFilter(ShopFilter.Consumables));
        if (buyButton != null) buyButton.onClick.AddListener(() => SetMode(ShopMode.Buy));
        if (sellButton != null) sellButton.onClick.AddListener(() => SetMode(ShopMode.Sell));
        if (actionButton != null) actionButton.onClick.AddListener(UseSelectedItem);

        if (panelRoot != null)
            panelRoot.SetActive(false);
    }

    private void OnDestroy()
    {
        if (closeButton != null) closeButton.onClick.RemoveListener(Close);
        if (actionButton != null) actionButton.onClick.RemoveListener(UseSelectedItem);
        if (inventory != null) inventory.OnInventoryChanged -= RefreshItems;
    }

    private void Update()
    {
        if (panelRoot == null || !panelRoot.activeSelf || currentShop == null)
            return;

        int revision = MerchantShopSession.GetRevision(currentShop);
        if (revision != lastStockRevision)
        {
            lastStockRevision = revision;
            RefreshItems();
        }

        int seconds = MerchantShopSession.GetSecondsUntilRestock(currentShop);
        if (seconds != lastDisplayedSecond)
        {
            lastDisplayedSecond = seconds;
            if (restockText != null)
                restockText.text = "RESTOCK: " + FormatTime(seconds);
        }

        RefreshCoinText();
    }

    // Called by a separate wares/counter trigger, not by the NPC dialogue object.
    public void Open(MerchantShopData shop)
    {
        if (shop == null || panelRoot == null)
        {
            Debug.LogWarning("MerchantShopUI needs a shop asset and panel root.", this);
            return;
        }

        BindInventory();
        currentShop = shop;
        currentMode = ShopMode.Buy;
        currentFilter = ShopFilter.All;
        selectedIndex = 0;
        lastDisplayedSecond = -1;
        messageText?.SetText("");

        previousTimeScale = Time.timeScale;
        CharacterController.SetMovementLocked(this, true);
        panelRoot.SetActive(true);
        panelRoot.transform.SetAsLastSibling();
        Time.timeScale = 0f;

        if (merchantNameText != null)
            merchantNameText.text = shop.merchantName;

        if (sellButton != null)
            sellButton.gameObject.SetActive(shop.canSellItems);

        if (consumablesButton != null)
            consumablesButton.gameObject.SetActive(shop.consumablePool.Count > 0);

        if (equipmentButton != null)
            equipmentButton.gameObject.SetActive(shop.equipmentPool.Count > 0);

        lastStockRevision = MerchantShopSession.GetRevision(shop);
        UpdateTabColors();
        RefreshCoinText();
        RefreshItems();
        UpdateRestockLabel();
    }

    public void Close()
    {
        if (panelRoot != null)
            panelRoot.SetActive(false);

        CharacterController.SetMovementLocked(this, false);
        Time.timeScale = previousTimeScale;
    }

    private void BindInventory()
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

    private void SetFilter(ShopFilter filter)
    {
        currentFilter = filter;
        selectedIndex = 0;
        UpdateTabColors();
        RefreshItems();
    }

    private void SetMode(ShopMode mode)
    {
        if (mode == ShopMode.Sell && (currentShop == null || !currentShop.canSellItems))
            return;

        currentMode = mode;
        selectedIndex = 0;
        if (messageText != null) messageText.text = "";
        UpdateTabColors();
        RefreshItems();
    }

    private void UpdateTabColors()
    {
        SetTabColor(allButton, currentFilter == ShopFilter.All);
        SetTabColor(equipmentButton, currentFilter == ShopFilter.Equipment);
        SetTabColor(consumablesButton, currentFilter == ShopFilter.Consumables);
        SetTabColor(buyButton, currentMode == ShopMode.Buy);
        SetTabColor(sellButton, currentMode == ShopMode.Sell);
    }

    private void SetTabColor(Button button, bool selected)
    {
        if (button != null && button.targetGraphic is Image image)
        {
            image.color = selected
                ? new Color32(151, 95, 43, 255)
                : new Color32(81, 55, 34, 255);
        }
    }

    private void RefreshItems()
    {
        if (itemContent == null)
            return;

        ClearItemEntries();
        visibleItems.Clear();

        if (currentMode == ShopMode.Buy)
            AddMerchantStock();
        else
            AddPlayerInventory();

        if (capacityText != null)
        {
            if (currentMode == ShopMode.Buy)
                capacityText.text = visibleItems.Count + " GOODS";
            else
                capacityText.text = (inventory != null ? inventory.UsedSlots : 0) +
                                    " / " + InventoryManager.MAX_SLOTS;
        }

        for (int i = 0; i < visibleItems.Count; i++)
        {
            if (itemEntryTemplate == null)
                break;

            int entryIndex = i;
            DisplayItem item = visibleItems[i];
            GameObject entryObject = Instantiate(itemEntryTemplate, itemContent, false);
            entryObject.name = "Shop Item - " + item.Name;
            entryObject.SetActive(true);

            MerchantShopItemEntryUI entry = entryObject.GetComponent<MerchantShopItemEntryUI>();
            if (entry != null)
            {
                int price = currentMode == ShopMode.Buy
                    ? GetBuyPrice(item)
                    : GetSellPrice(item);
                entry.Bind(item.Icon, item.Name, item.Rarity + " · " + GetTypeName(item),
                    GetQuantity(item), price, i == selectedIndex,
                    () => SelectItem(entryIndex), currentMode == ShopMode.Sell);
            }

            itemEntries.Add(entryObject);
        }

        if (visibleItems.Count == 0)
        {
            selectedIndex = -1;
            ShowNoSelection();
            return;
        }

        selectedIndex = Mathf.Clamp(selectedIndex, 0, visibleItems.Count - 1);
        ShowSelectedItem(visibleItems[selectedIndex]);
    }

    private void AddMerchantStock()
    {
        if (currentShop == null)
            return;

        IReadOnlyList<MerchantStockEntry> stock = MerchantShopSession.GetStock(currentShop);
        foreach (MerchantStockEntry stockEntry in stock)
        {
            if (stockEntry == null || stockEntry.quantity <= 0)
                continue;
            if (!MatchesFilter(stockEntry.IsConsumable))
                continue;

            visibleItems.Add(new DisplayItem
            {
                equipment = stockEntry.equipment,
                consumable = stockEntry.consumable,
                stockEntry = stockEntry
            });
        }
    }

    private void AddPlayerInventory()
    {
        if (inventory == null)
            BindInventory();
        if (inventory == null)
            return;

        for (int i = 0; i < inventory.Slots.Count; i++)
        {
            InventorySlot slot = inventory.Slots[i];
            if (slot == null || slot.quantity <= 0)
                continue;

            bool isConsumable = slot.slotType == InventorySlotType.Consumable;
            if (!MatchesFilter(isConsumable))
                continue;
            if (slot.equipmentItem == null && slot.consumableItem == null)
                continue;

            visibleItems.Add(new DisplayItem
            {
                equipment = slot.equipmentItem,
                consumable = slot.consumableItem,
                inventorySlotIndex = i
            });
        }
    }

    private bool MatchesFilter(bool isConsumable)
    {
        if (currentFilter == ShopFilter.All)
            return true;
        if (currentFilter == ShopFilter.Consumables)
            return isConsumable;
        return !isConsumable;
    }

    private void SelectItem(int index)
    {
        selectedIndex = index;
        if (messageText != null) messageText.text = "";
        RefreshItems();
    }

    private void ShowSelectedItem(DisplayItem item)
    {
        bool selling = currentMode == ShopMode.Sell;
        if (selectedIcon != null)
        {
            selectedIcon.sprite = item.Icon;
            selectedIcon.enabled = item.Icon != null;
        }
        if (selectedNameText != null) selectedNameText.text = item.Name;
        if (selectedTypeText != null)
            selectedTypeText.text = item.Rarity + " · " + GetTypeName(item);
        if (selectedStatsText != null) selectedStatsText.text = BuildStats(item);
        if (selectedDescriptionText != null)
            selectedDescriptionText.text = GetDescription(item);
        if (selectedPriceText != null)
        {
            int price = selling ? GetSellPrice(item) : GetBuyPrice(item);
            selectedPriceText.text = price + " COINS";
        }
        if (actionButton != null)
        {
            TMP_Text buttonText = actionButton.GetComponentInChildren<TMP_Text>();
            if (buttonText != null) buttonText.text = selling ? "SELL" : "BUY";
            actionButton.interactable = !selling || GetQuantity(item) > 0;
        }

        RefreshCoinText();
    }

    private void ShowNoSelection()
    {
        if (selectedIcon != null)
        {
            selectedIcon.sprite = null;
            selectedIcon.enabled = false;
        }
        if (selectedNameText != null) selectedNameText.text = "No items available";
        if (selectedTypeText != null) selectedTypeText.text = "";
        if (selectedStatsText != null) selectedStatsText.text = "";
        if (selectedDescriptionText != null) selectedDescriptionText.text = "";
        if (selectedPriceText != null) selectedPriceText.text = "";
        if (actionButton != null) actionButton.interactable = false;
    }

    private void UseSelectedItem()
    {
        if (selectedIndex < 0 || selectedIndex >= visibleItems.Count)
            return;

        DisplayItem item = visibleItems[selectedIndex];
        if (currentMode == ShopMode.Buy)
            BuyItem(item);
        else
            SellItem(item);
    }

    private void BuyItem(DisplayItem item)
    {
        if (GameStateManager.Instance == null || inventory == null)
        {
            ShowMessage("Player inventory or game state is missing.");
            return;
        }

        int price = GetBuyPrice(item);
        if (GameStateManager.Instance.Coins < price)
        {
            ShowMessage("Not enough coins.");
            return;
        }

        bool added;
        if (item.equipment != null)
        {
            added = inventory.AddEquipment(item.equipment);
        }
        else
        {
            added = item.consumable != null && inventory.AddConsumable(item.consumable, 1) == 0;
        }

        if (!added)
        {
            ShowMessage("Inventory is full.");
            return;
        }

        if (!GameStateManager.Instance.TrySpendCoins(price))
        {
            // Refund the just-added item if the wallet changed before payment.
            inventory.RemoveFromSlot(inventory.Slots.Count - 1, 1);
            ShowMessage("Not enough coins.");
            return;
        }

        MerchantShopSession.RemoveOne(currentShop, item.stockEntry);
        ShowMessage("Bought " + item.Name + ".");
        RefreshItems();
    }

    private void SellItem(DisplayItem item)
    {
        if (inventory == null || GameStateManager.Instance == null)
        {
            ShowMessage("Player inventory or game state is missing.");
            return;
        }

        int price = GetSellPrice(item);
        if (!inventory.RemoveFromSlot(item.inventorySlotIndex, 1))
        {
            ShowMessage("Could not remove that item from the bag.");
            return;
        }

        GameStateManager.Instance.AddCoins(price);
        ShowMessage("Sold " + item.Name + ".");
        RefreshItems();
    }

    private int GetBuyPrice(DisplayItem item)
    {
        return item.equipment != null
            ? MerchantPricing.GetBuyPrice(item.equipment)
            : MerchantPricing.GetBuyPrice(item.consumable);
    }

    private int GetSellPrice(DisplayItem item)
    {
        return item.equipment != null
            ? MerchantPricing.GetSellPrice(item.equipment)
            : MerchantPricing.GetSellPrice(item.consumable);
    }

    private int GetQuantity(DisplayItem item)
    {
        if (item.stockEntry != null)
            return item.stockEntry.quantity;
        if (inventory != null && item.inventorySlotIndex >= 0 &&
            item.inventorySlotIndex < inventory.Slots.Count)
            return inventory.Slots[item.inventorySlotIndex].quantity;
        return 0;
    }

    private string GetTypeName(DisplayItem item)
    {
        return item.IsConsumable ? "Consumable" : item.equipment.type.ToString();
    }

    private string GetTypeName(MerchantStockEntry item)
    {
        return item.IsConsumable ? "Consumable" : item.equipment.type.ToString();
    }

    private string GetDescription(DisplayItem item)
    {
        string description = item.equipment != null
            ? item.equipment.description
            : item.consumable.description;
        return string.IsNullOrWhiteSpace(description) ? "No description available." : description;
    }

    private string BuildStats(DisplayItem item)
    {
        if (item.equipment != null)
        {
            List<string> stats = new List<string>();
            AddStat(stats, "AD", item.equipment.bonusAD);
            AddStat(stats, "AP", item.equipment.bonusAP);
            AddStat(stats, "AR", item.equipment.bonusAR);
            AddStat(stats, "MR", item.equipment.bonusMR);
            AddStat(stats, "Speed", item.equipment.bonusSpeed);
            AddStat(stats, "Mana", item.equipment.bonusMaxMana);
            AddStat(stats, "Mana Regen", item.equipment.bonusManaRegen);
            if (item.equipment.bonusHealPct != 0f)
                stats.Add("Heal+ " + (item.equipment.bonusHealPct * 100f).ToString("0") + "%");
            if (item.equipment.damageReflectPct != 0f)
                stats.Add("Thorns " + (item.equipment.damageReflectPct * 100f).ToString("0") + "%");
            if (item.equipment.appliesGrievousWoundsOnHit)
                stats.Add("Grievous Wounds on hit");
            if (item.equipment.appliesGrievousWoundsWhenHit)
                stats.Add("Grievous Wounds when hit");
            return stats.Count > 0 ? string.Join(" · ", stats) : "No stat bonuses";
        }

        List<string> effects = new List<string>();
        if (item.consumable.flatHealAmount > 0) effects.Add("Heal " + item.consumable.flatHealAmount + " HP");
        if (item.consumable.percentMaxHPHeal > 0f) effects.Add("Heal " + (item.consumable.percentMaxHPHeal * 100f).ToString("0") + "% Max HP");
        if (item.consumable.flatManaRestore > 0) effects.Add("Restore " + item.consumable.flatManaRestore + " Mana");
        if (item.consumable.percentMaxManaRestore > 0f) effects.Add("Restore " + (item.consumable.percentMaxManaRestore * 100f).ToString("0") + "% Max Mana");
        if (item.consumable.buffDurationTurns > 0) effects.Add("Buff " + item.consumable.buffDurationTurns + " turns");
        if (item.consumable.throwableDamage > 0) effects.Add("Damage " + item.consumable.throwableDamage);
        if (item.consumable.guaranteesFlee) effects.Add("Escape item");
        return effects.Count > 0 ? string.Join(" · ", effects) : item.consumable.category.ToString();
    }

    private void AddStat(List<string> stats, string label, int value)
    {
        if (value != 0)
            stats.Add(label + " " + (value > 0 ? "+" : "") + value);
    }

    private void RefreshCoinText()
    {
        if (coinText != null)
        {
            int coins = GameStateManager.Instance != null ? GameStateManager.Instance.Coins : 0;
            coinText.text = coins.ToString("N0") + " COINS";
        }
    }

    private void UpdateRestockLabel()
    {
        if (currentShop != null && restockText != null)
            restockText.text = "RESTOCK: " + FormatTime(
                MerchantShopSession.GetSecondsUntilRestock(currentShop));
    }

    private string FormatTime(int seconds)
    {
        return (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
    }

    private void ShowMessage(string message)
    {
        if (messageText != null) messageText.text = message;
    }

    private void ClearItemEntries()
    {
        foreach (GameObject entry in itemEntries)
            if (entry != null) Destroy(entry);
        itemEntries.Clear();
    }
}
