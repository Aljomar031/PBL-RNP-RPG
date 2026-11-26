using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Revitalization.Items;

// One-time editor tool: builds regular, editable Unity UI objects in SampleScene.
[InitializeOnLoad]
public static class MerchantShopOverlayBuilder
{
    private const string SampleScenePath = "Assets/Scenes/Testing/SampleScene.unity";
    private const string ShopFolder = "Assets/2D/Game Items/Merchant Shops";
    private const string FramePath = "Assets/2D/Sprites/UI/Inventory/InventoryPanelFrame.png";
    private static readonly Color32 TextColor = new Color32(246, 232, 202, 255);
    private const string AutoBuildKey = "Revitalization.MerchantShopOverlayBuilt";

    // Build once automatically if the project is open on SampleScene; the menu item stays available too.
    static MerchantShopOverlayBuilder()
    {
        if (!EditorPrefs.GetBool(AutoBuildKey, false))
            EditorApplication.delayCall += BuildOnceWhenSampleSceneIsOpen;
    }

    private static void BuildOnceWhenSampleSceneIsOpen()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (EditorSceneManager.GetActiveScene().path != SampleScenePath)
            return;

        BuildSampleSceneShopUI();
        if (FindObject(EditorSceneManager.GetActiveScene(), "Shop Overlay") != null)
            EditorPrefs.SetBool(AutoBuildKey, true);
    }

    [MenuItem("Tools/Merchant Shops/Build SampleScene Shop UI")]
    private static void BuildSampleSceneShopUI()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Stop Play mode before building the shop UI.");
            return;
        }

        Scene scene = EditorSceneManager.GetActiveScene();
        if (scene.path != SampleScenePath)
        {
            Debug.LogWarning("Open Assets/Scenes/Testing/SampleScene.unity before building the shop UI.");
            return;
        }

        GameObject existing = FindObject(scene, "Shop Overlay");
        if (existing != null)
        {
            EditorPrefs.SetBool(AutoBuildKey, true);
            Debug.Log("Shop Overlay already exists in SampleScene; no duplicate was created.");
            return;
        }

        MerchantShopData jomaral = GetOrCreateShop("Jomaral General Stock", "jomaral_general",
            "JOMARAL'S GOODS", true, true);
        MerchantShopData leo = GetOrCreateShop("Leo Smithy Stock", "leo_smithy",
            "LEO REIGNHEART'S SMITHY", false, false);
        if (jomaral == null || leo == null)
        {
            Debug.LogError("Could not create merchant stock assets.");
            return;
        }

        GameObject inventoryButtonObject = GameObject.Find("Btn - Inventory");
        Canvas canvas = inventoryButtonObject != null
            ? inventoryButtonObject.GetComponentInParent<Canvas>()
            : null;
        GameObject managerObject = GameObject.Find("UI Manager");
        Sprite woodFrame = AssetDatabase.LoadAssetAtPath<Sprite>(FramePath);

        if (canvas == null || managerObject == null || woodFrame == null)
        {
            Debug.LogError("Shop builder could not find the inventory Canvas, UI Manager, or wood frame.");
            return;
        }

        int layer = canvas.gameObject.layer;
        GameObject overlay = CreateOverlay(canvas.transform, woodFrame, layer);
        MerchantShopUI controller = managerObject.GetComponent<MerchantShopUI>();
        if (controller == null)
            controller = managerObject.AddComponent<MerchantShopUI>();

        WireController(controller, overlay);
        overlay.SetActive(false);
        Selection.activeGameObject = overlay;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log("Created the editable Shop Overlay and Jomaral/Leo merchant stock assets.");
    }

    private static MerchantShopData GetOrCreateShop(string assetName, string merchantId,
        string displayName, bool canSell, bool generalMerchant)
    {
        if (!AssetDatabase.IsValidFolder(ShopFolder))
        {
            string parent = "Assets/2D/Game Items";
            if (!AssetDatabase.IsValidFolder(parent))
                AssetDatabase.CreateFolder("Assets/2D", "Game Items");
            AssetDatabase.CreateFolder(parent, "Merchant Shops");
        }

        string assetPath = ShopFolder + "/" + assetName + ".asset";
        MerchantShopData data = AssetDatabase.LoadAssetAtPath<MerchantShopData>(assetPath);
        bool isNew = data == null;
        if (isNew)
        {
            data = ScriptableObject.CreateInstance<MerchantShopData>();
            AssetDatabase.CreateAsset(data, assetPath);
        }

        data.merchantId = merchantId;
        data.merchantName = displayName;
        data.canSellItems = canSell;
        data.restockSeconds = 300f;

        if (isNew || data.equipmentPool == null || data.equipmentPool.Count == 0)
            data.equipmentPool = FindEquipment(generalMerchant);
        if (isNew || data.consumablePool == null || data.consumablePool.Count == 0)
            data.consumablePool = generalMerchant ? FindConsumables() : new List<ConsumableData>();
        if (isNew || data.stockRules == null || data.stockRules.Count == 0)
            data.stockRules = CreateDefaultRules();

        EditorUtility.SetDirty(data);
        return data;
    }

    private static List<ItemData> FindEquipment(bool generalMerchant)
    {
        List<ItemData> items = new List<ItemData>();
        foreach (string guid in AssetDatabase.FindAssets("t:ItemData", new[] { "Assets/2D/Game Items/Items" }))
        {
            ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid));
            if (item == null || item.rarity == ItemRarity.Starter) continue;

            bool belongsHere = generalMerchant
                ? item.type == ItemType.Accessory
                : item.type == ItemType.Weapon || item.type == ItemType.Armor;
            if (belongsHere) items.Add(item);
        }
        return items;
    }

    private static List<ConsumableData> FindConsumables()
    {
        List<ConsumableData> items = new List<ConsumableData>();
        foreach (string guid in AssetDatabase.FindAssets("t:ConsumableData", new[] { "Assets/2D/Game Items/Consumable" }))
        {
            ConsumableData item = AssetDatabase.LoadAssetAtPath<ConsumableData>(AssetDatabase.GUIDToAssetPath(guid));
            if (item != null) items.Add(item);
        }
        return items;
    }

    private static List<MerchantStockRule> CreateDefaultRules()
    {
        return new List<MerchantStockRule>
        {
            new MerchantStockRule { rarity = ItemRarity.Common, itemCount = 5, startingQuantity = 5, itemAppearanceChance = 1f, bonusQuantityChance = .20f, bonusQuantityMin = 6, bonusQuantityMax = 10 },
            new MerchantStockRule { rarity = ItemRarity.Uncommon, itemCount = 3, startingQuantity = 3, itemAppearanceChance = 1f, bonusQuantityChance = .15f, bonusQuantityMin = 4, bonusQuantityMax = 6 },
            new MerchantStockRule { rarity = ItemRarity.Rare, itemCount = 1, startingQuantity = 1, itemAppearanceChance = 1f, bonusQuantityChance = .10f, bonusQuantityMin = 2, bonusQuantityMax = 4 },
            new MerchantStockRule { rarity = ItemRarity.Epic, itemCount = 1, startingQuantity = 1, itemAppearanceChance = .10f, bonusQuantityChance = 0f, bonusQuantityMin = 1, bonusQuantityMax = 1 },
            new MerchantStockRule { rarity = ItemRarity.Legendary, itemCount = 1, startingQuantity = 1, itemAppearanceChance = .05f, bonusQuantityChance = 0f, bonusQuantityMin = 1, bonusQuantityMax = 1 }
        };
    }

    private static GameObject CreateOverlay(Transform canvas, Sprite woodFrame, int layer)
    {
        GameObject root = new GameObject("Shop Overlay", typeof(RectTransform), typeof(Image));
        root.layer = layer;
        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.SetParent(canvas, false);
        Stretch(rootRect, Vector2.zero, Vector2.one);
        Image dim = root.GetComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, .76f);
        dim.raycastTarget = true;

        RectTransform frame = Panel(root.transform, "Wood Frame", .035f, .055f, .965f, .945f, layer);
        Image frameImage = frame.GetComponent<Image>();
        frameImage.sprite = woodFrame;
        frameImage.type = Image.Type.Sliced;
        frameImage.raycastTarget = true;

        RectTransform board = Panel(frame, "Board", .045f, .045f, .955f, .955f, layer);
        board.GetComponent<Image>().color = new Color32(30, 40, 33, 255);

        BuildHeader(board, layer, woodFrame);
        BuildToolbar(board, layer);
        BuildItemList(board, layer);
        BuildDetails(board, layer);
        return root;
    }

    private static void BuildHeader(Transform board, int layer, Sprite woodFrame)
    {
        RectTransform header = Panel(board, "Header", .025f, .875f, .975f, .965f, layer);
        Image headerImage = header.GetComponent<Image>();
        headerImage.sprite = woodFrame;
        headerImage.type = Image.Type.Sliced;
        headerImage.color = new Color32(111, 70, 35, 255);

        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        TMP_Text name = Text(header, "Merchant Name", "MERCHANT", 25,
            TextAlignmentOptions.MidlineLeft, font, layer);
        Stretch(name.rectTransform, new Vector2(.025f, .45f), new Vector2(.57f, .95f));
        name.fontStyle = FontStyles.Bold;

        TMP_Text subtitle = Text(header, "Merchant Type", "GOODS", 13,
            TextAlignmentOptions.MidlineLeft, font, layer);
        Stretch(subtitle.rectTransform, new Vector2(.03f, .08f), new Vector2(.55f, .48f));

        TMP_Text coins = Text(header, "Coin Count", "0 COINS", 17,
            TextAlignmentOptions.MidlineRight, font, layer);
        Stretch(coins.rectTransform, new Vector2(.59f, .52f), new Vector2(.83f, .95f));

        TMP_Text restock = Text(header, "Restock Timer", "RESTOCK: 05:00", 14,
            TextAlignmentOptions.MidlineRight, font, layer);
        Stretch(restock.rectTransform, new Vector2(.57f, .08f), new Vector2(.83f, .52f));

        CreateButton(header, "Close Button", "X", .90f, .16f, .97f, .84f, font, layer);
    }

    private static void BuildToolbar(Transform board, int layer)
    {
        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        Button all = CreateButton(board, "All Filter", "ALL", .025f, .815f, .145f, .875f, font, layer);
        Button gear = CreateButton(board, "Equipment Filter", "EQUIPMENT", .16f, .815f, .36f, .875f, font, layer);
        Button consumables = CreateButton(board, "Consumables Filter", "CONSUMABLES", .375f, .815f, .60f, .875f, font, layer);
        Button buy = CreateButton(board, "Buy Mode", "BUY", .70f, .815f, .81f, .875f, font, layer);
        Button sell = CreateButton(board, "Sell Mode", "SELL", .825f, .815f, .975f, .875f, font, layer);

        all.GetComponent<Image>().color = new Color32(151, 95, 43, 255);
        gear.GetComponent<Image>().color = consumables.GetComponent<Image>().color = new Color32(81, 55, 34, 255);
        buy.GetComponent<Image>().color = new Color32(151, 95, 43, 255);
        sell.GetComponent<Image>().color = new Color32(81, 55, 34, 255);
    }

    private static void BuildItemList(Transform board, int layer)
    {
        RectTransform listPanel = Panel(board, "Item List", .025f, .08f, .595f, .80f, layer);
        listPanel.GetComponent<Image>().color = new Color32(35, 46, 37, 255);
        TMP_FontAsset font = TMP_Settings.defaultFontAsset;

        TMP_Text heading = Text(listPanel, "List Heading", "AVAILABLE GOODS", 16,
            TextAlignmentOptions.MidlineLeft, font, layer);
        Stretch(heading.rectTransform, new Vector2(.03f, .92f), new Vector2(.68f, .995f));

        TMP_Text capacity = Text(listPanel, "List Capacity", "0 GOODS", 14,
            TextAlignmentOptions.MidlineRight, font, layer);
        Stretch(capacity.rectTransform, new Vector2(.68f, .92f), new Vector2(.97f, .995f));

        RectTransform scrollRectTransform = Panel(listPanel, "Item Scroll View", .015f, .02f, .985f, .90f, layer);
        ScrollRect scroll = scrollRectTransform.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 45f;

        RectTransform viewport = Panel(scrollRectTransform, "Viewport", Vector2.zero, Vector2.one, layer);
        viewport.gameObject.AddComponent<RectMask2D>();
        viewport.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
        scroll.viewport = viewport;

        GameObject contentObject = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
        contentObject.layer = layer;
        RectTransform content = contentObject.GetComponent<RectTransform>();
        content.SetParent(viewport, false);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(.5f, 1);
        content.sizeDelta = Vector2.zero;
        GridLayoutGroup grid = contentObject.GetComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(150, 130);
        grid.spacing = new Vector2(10, 10);
        grid.padding = new RectOffset(12, 12, 12, 12);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 3;
        ContentSizeFitter fitter = contentObject.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = content;

        CreateItemTemplate(content, layer, font);
    }

    private static GameObject CreateItemTemplate(Transform parent, int layer, TMP_FontAsset font)
    {
        GameObject card = new GameObject("Shop Item Entry Template",
            typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline),
            typeof(LayoutElement), typeof(MerchantShopItemEntryUI));
        card.layer = layer;
        card.transform.SetParent(parent, false);
        Image background = card.GetComponent<Image>();
        background.color = new Color32(42, 53, 43, 255);
        Button selectButton = card.GetComponent<Button>();
        selectButton.targetGraphic = background;
        Outline outline = card.GetComponent<Outline>();
        outline.effectColor = new Color32(129, 93, 53, 255);
        outline.effectDistance = new Vector2(2, -2);

        Image icon = Panel(card.transform, "Icon", .30f, .48f, .70f, .88f, layer).GetComponent<Image>();
        icon.color = new Color32(54, 67, 47, 255);
        icon.preserveAspect = true;
        TMP_Text name = Text(card.transform, "Item Name", "Item", 13,
            TextAlignmentOptions.Center, font, layer);
        Stretch(name.rectTransform, new Vector2(.03f, .28f), new Vector2(.97f, .50f));
        name.fontStyle = FontStyles.Bold;
        TMP_Text detail = Text(card.transform, "Item Type", "Common · Consumable", 11,
            TextAlignmentOptions.Center, font, layer);
        Stretch(detail.rectTransform, new Vector2(.03f, .13f), new Vector2(.97f, .29f));
        TMP_Text quantity = Text(card.transform, "Quantity", "×1", 12,
            TextAlignmentOptions.MidlineRight, font, layer);
        Stretch(quantity.rectTransform, new Vector2(.67f, .80f), new Vector2(.97f, .98f));
        TMP_Text price = Text(card.transform, "Price", "BUY 70", 12,
            TextAlignmentOptions.Center, font, layer);
        Stretch(price.rectTransform, new Vector2(.03f, .00f), new Vector2(.97f, .15f));

        MerchantShopItemEntryUI view = card.GetComponent<MerchantShopItemEntryUI>();
        SerializedObject serialized = new SerializedObject(view);
        SetReference(serialized, "selectButton", selectButton);
        SetReference(serialized, "background", background);
        SetReference(serialized, "icon", icon);
        SetReference(serialized, "nameText", name);
        SetReference(serialized, "detailText", detail);
        SetReference(serialized, "quantityText", quantity);
        SetReference(serialized, "priceText", price);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        card.SetActive(false);
        return card;
    }

    private static void BuildDetails(Transform board, int layer)
    {
        RectTransform details = Panel(board, "Item Details", .615f, .08f, .975f, .80f, layer);
        details.GetComponent<Image>().color = new Color32(35, 46, 37, 255);
        TMP_FontAsset font = TMP_Settings.defaultFontAsset;

        TMP_Text heading = Text(details, "Details Heading", "ITEM DETAILS", 18,
            TextAlignmentOptions.MidlineLeft, font, layer);
        Stretch(heading.rectTransform, new Vector2(.045f, .91f), new Vector2(.95f, .99f));

        Image icon = Panel(details, "Selected Item Icon", .045f, .74f, .30f, .89f, layer).GetComponent<Image>();
        icon.color = new Color32(54, 67, 47, 255);
        icon.preserveAspect = true;

        TMP_Text name = Text(details, "Selected Item Name", "Select an item", 22,
            TextAlignmentOptions.MidlineLeft, font, layer);
        Stretch(name.rectTransform, new Vector2(.34f, .79f), new Vector2(.96f, .91f));
        TMP_Text type = Text(details, "Selected Item Type", "", 14,
            TextAlignmentOptions.MidlineLeft, font, layer);
        Stretch(type.rectTransform, new Vector2(.34f, .72f), new Vector2(.96f, .81f));
        TMP_Text stats = Text(details, "Selected Item Stats", "", 14,
            TextAlignmentOptions.TopLeft, font, layer);
        Stretch(stats.rectTransform, new Vector2(.045f, .59f), new Vector2(.96f, .70f));

        TMP_Text descriptionHeading = Text(details, "Description Heading", "DESCRIPTION", 15,
            TextAlignmentOptions.MidlineLeft, font, layer);
        Stretch(descriptionHeading.rectTransform, new Vector2(.045f, .51f), new Vector2(.96f, .58f));
        TMP_Text description = Text(details, "Selected Item Description", "", 14,
            TextAlignmentOptions.TopLeft, font, layer);
        Stretch(description.rectTransform, new Vector2(.045f, .32f), new Vector2(.96f, .51f));

        TMP_Text message = Text(details, "Shop Message", "", 13,
            TextAlignmentOptions.MidlineLeft, font, layer);
        Stretch(message.rectTransform, new Vector2(.045f, .22f), new Vector2(.96f, .30f));

        TMP_Text price = Text(details, "Selected Item Price", "", 18,
            TextAlignmentOptions.MidlineLeft, font, layer);
        Stretch(price.rectTransform, new Vector2(.045f, .10f), new Vector2(.50f, .19f));

        CreateButton(details, "Shop Action Button", "BUY", .53f, .08f, .955f, .20f, font, layer);
    }

    private static Button CreateButton(Transform parent, string name, string label,
        float x0, float y0, float x1, float y1, TMP_FontAsset font, int layer)
    {
        GameObject buttonObject = new GameObject(name,
            typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        buttonObject.layer = layer;
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Stretch(rect, new Vector2(x0, y0), new Vector2(x1, y1));
        Image image = buttonObject.GetComponent<Image>();
        image.color = new Color32(94, 62, 37, 255);
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        Outline outline = buttonObject.GetComponent<Outline>();
        outline.effectColor = new Color32(190, 143, 78, 255);
        outline.effectDistance = new Vector2(2, -2);
        TMP_Text text = Text(buttonObject.transform, "Label", label, 16,
            TextAlignmentOptions.Center, font, layer);
        Stretch(text.rectTransform, Vector2.zero, Vector2.one);
        text.fontStyle = FontStyles.Bold;
        return button;
    }

    private static TMP_Text Text(Transform parent, string name, string value, float size,
        TextAlignmentOptions alignment, TMP_FontAsset font, int layer)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.layer = layer;
        textObject.transform.SetParent(parent, false);
        TMP_Text text = textObject.GetComponent<TMP_Text>();
        text.text = value;
        text.font = font;
        text.fontSize = size;
        text.alignment = alignment;
        text.color = TextColor;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.Normal;
        return text;
    }

    private static RectTransform Panel(Transform parent, string name,
        float x0, float y0, float x1, float y1, int layer)
    {
        return Panel(parent, name, new Vector2(x0, y0), new Vector2(x1, y1), layer);
    }

    private static RectTransform Panel(Transform parent, string name,
        Vector2 min, Vector2 max, int layer)
    {
        GameObject panel = new GameObject(name, typeof(RectTransform), typeof(Image));
        panel.layer = layer;
        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Stretch(rect, min, max);
        return rect;
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void WireController(MerchantShopUI controller, GameObject overlay)
    {
        Transform root = overlay.transform;
        SerializedObject serialized = new SerializedObject(controller);
        SetReference(serialized, "panelRoot", overlay);
        SetReference(serialized, "merchantNameText", Child<TMP_Text>(root, "Merchant Name"));
        SetReference(serialized, "coinText", Child<TMP_Text>(root, "Coin Count"));
        SetReference(serialized, "restockText", Child<TMP_Text>(root, "Restock Timer"));
        SetReference(serialized, "capacityText", Child<TMP_Text>(root, "List Capacity"));
        SetReference(serialized, "closeButton", Child<Button>(root, "Close Button"));
        SetReference(serialized, "allButton", Child<Button>(root, "All Filter"));
        SetReference(serialized, "equipmentButton", Child<Button>(root, "Equipment Filter"));
        SetReference(serialized, "consumablesButton", Child<Button>(root, "Consumables Filter"));
        SetReference(serialized, "buyButton", Child<Button>(root, "Buy Mode"));
        SetReference(serialized, "sellButton", Child<Button>(root, "Sell Mode"));
        SetReference(serialized, "itemContent", Child<RectTransform>(root, "Content"));
        SetReference(serialized, "itemEntryTemplate", Child<Transform>(root, "Shop Item Entry Template").gameObject);
        SetReference(serialized, "selectedIcon", Child<Image>(root, "Selected Item Icon"));
        SetReference(serialized, "selectedNameText", Child<TMP_Text>(root, "Selected Item Name"));
        SetReference(serialized, "selectedTypeText", Child<TMP_Text>(root, "Selected Item Type"));
        SetReference(serialized, "selectedStatsText", Child<TMP_Text>(root, "Selected Item Stats"));
        SetReference(serialized, "selectedDescriptionText", Child<TMP_Text>(root, "Selected Item Description"));
        SetReference(serialized, "selectedPriceText", Child<TMP_Text>(root, "Selected Item Price"));
        SetReference(serialized, "messageText", Child<TMP_Text>(root, "Shop Message"));
        SetReference(serialized, "actionButton", Child<Button>(root, "Shop Action Button"));
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(controller);
    }

    private static T Child<T>(Transform root, string name) where T : Component
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.name != name) continue;
            T component = child.GetComponent<T>();
            if (component != null) return component;
        }
        return null;
    }

    private static void SetReference(SerializedObject serialized, string propertyName, Object value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property != null) property.objectReferenceValue = value;
    }

    private static GameObject FindObject(Scene scene, string objectName)
    {
        foreach (GameObject sceneRoot in scene.GetRootGameObjects())
        {
            foreach (Transform child in sceneRoot.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == objectName)
                    return child.gameObject;
            }
        }
        return null;
    }
}
