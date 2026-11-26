using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Revitalization.Items;

public static class InventoryOverlayBuilder
{
    private const string SampleScenePath = "Assets/Scenes/Testing/SampleScene.unity";
    private const string FramePath = "Assets/2D/Sprites/UI/Inventory/InventoryPanelFrame.png";
    private static readonly Color32 TextColor = new Color32(246, 232, 202, 255);

    private class Refs
    {
        public GameObject root, itemTemplate, partyTemplate;
        public InventoryManager inventory;
        public Button inventoryButton, close, all, equipment, consumables, equip;
        public TMP_Text capacity, noItems, name, type, stats, description, partyCount, equipped;
        public RectTransform itemContent, partyContent;
        public Image selectedIcon;
        public GridLayoutGroup itemGrid;
        public ScrollRect itemScroll;
        public Sprite frame;
    }

    [MenuItem("Tools/Inventory/Build Editable SampleScene Overlay")]
    private static void BuildIfNeeded()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Scene scene = EditorSceneManager.GetActiveScene();
        if (scene.path != SampleScenePath) return;

        LinkIconFolder("Assets/2D/Game Items/Items", "Equipment");
        LinkIconFolder("Assets/2D/Game Items/Consumable", "Consumables");
        AssetDatabase.SaveAssets();

        GameObject existingOverlay = FindObject(scene, "Inventory Overlay");
        if (existingOverlay != null)
        {
            RepairOverlayAppearance(existingOverlay);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Inventory] Repaired the editable inventory overlay colors and text readability.");
            return;
        }
        Refs r = new Refs();
        r.frame = AssetDatabase.LoadAssetAtPath<Sprite>(FramePath);
        GameObject invButtonObject = GameObject.Find("Btn - Inventory");
        r.inventoryButton = invButtonObject != null ? invButtonObject.GetComponent<Button>() : null;
        Canvas canvas = invButtonObject != null ? invButtonObject.GetComponentInParent<Canvas>() : null;
        GameObject managerObject = GameObject.Find("UI Manager");
        InventoryPanelUI controller = managerObject != null ? managerObject.GetComponent<InventoryPanelUI>() : null;
        r.inventory = Object.FindFirstObjectByType<InventoryManager>();

        if (canvas == null || controller == null || r.frame == null)
        {
            Debug.LogError("[Inventory] Could not find the Canvas, UI Manager controller, or wood frame.");
            return;
        }

        int layer = canvas.gameObject.layer;
        r.root = new GameObject("Inventory Overlay", typeof(RectTransform), typeof(Image));
        r.root.layer = layer;
        RectTransform rootRect = r.root.GetComponent<RectTransform>();
        rootRect.SetParent(canvas.transform, false);
        Stretch(rootRect, Vector2.zero, Vector2.one);
        Image dim = r.root.GetComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.76f);
        dim.raycastTarget = true;

        RectTransform frame = Panel(r.root.transform, "Wood Frame", .035f, .055f, .965f, .945f, layer);
        Image frameImage = frame.GetComponent<Image>();
        frameImage.sprite = r.frame;
        frameImage.type = Image.Type.Sliced;
        frameImage.raycastTarget = true;
        RectTransform board = Panel(frame, "Board", .045f, .045f, .955f, .955f, layer);
        board.GetComponent<Image>().color = new Color32(30, 40, 33, 255);

        BuildHeader(board, r, layer);
        BuildCategories(board, r, layer);
        BuildList(board, r, layer);
        BuildDetails(board, r, layer);
        WireController(controller, r);

        r.root.SetActive(false);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Inventory] Created editable Inventory Overlay objects in SampleScene.");
    }

    // Keeps the overlay as regular Canvas objects, and fixes the default white Images
    // that were hiding the light text in the list and item-details sections.
    private static void RepairOverlayAppearance(GameObject overlay)
    {
        SetPanelColor(overlay.transform, "Item Scroll View", new Color32(35, 46, 37, 255));
        SetPanelColor(overlay.transform, "Item Details", new Color32(35, 46, 37, 255));
        SetPanelColor(overlay.transform, "Unlocked Party", new Color32(48, 58, 45, 255));
        SetPanelColor(overlay.transform, "Selected Item Icon", new Color32(24, 31, 25, 255));

        TMP_Text[] labels = overlay.GetComponentsInChildren<TMP_Text>(true);
        foreach (TMP_Text label in labels)
        {
            label.color = TextColor;
            label.textWrappingMode = TextWrappingModes.Normal;
        }

        SetTextSize(overlay.transform, "Selected Item Name", 26);
        SetTextSize(overlay.transform, "Selected Item Type", 17);
        SetTextSize(overlay.transform, "Selected Item Stats", 17);
        SetTextSize(overlay.transform, "Selected Item Description", 17);
        SetTextSize(overlay.transform, "Party Count", 18);
        SetTextSize(overlay.transform, "Equipped Items", 16);
    }

    private static void SetPanelColor(Transform root, string objectName, Color color)
    {
        Transform target = FindChild(root, objectName);
        Image image = target != null ? target.GetComponent<Image>() : null;
        if (image != null) image.color = color;
    }

    private static void SetTextSize(Transform root, string objectName, float size)
    {
        Transform target = FindChild(root, objectName);
        TMP_Text text = target != null ? target.GetComponent<TMP_Text>() : null;
        if (text != null) text.fontSize = size;
    }

    private static Transform FindChild(Transform root, string objectName)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            if (child.name == objectName) return child;
        return null;
    }

    private static void LinkIconFolder(string dataFolder, string spriteCategory)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { dataFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid).Replace("\\", "/");
            ScriptableObject asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
            if (asset == null) continue;

            SerializedObject data = new SerializedObject(asset);
            SerializedProperty icon = data.FindProperty("icon");
            if (icon == null) continue;

            string rarity = new DirectoryInfo(Path.GetDirectoryName(path)).Name;
            string iconPath = "Assets/2D/Sprites/Items/" + spriteCategory + "/" +
                              rarity + "/" + Path.GetFileNameWithoutExtension(path) + ".png";
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
            if (sprite == null)
            {
                Debug.LogWarning("[Inventory] Missing Sprite at " + iconPath);
                continue;
            }

            if (icon.objectReferenceValue != sprite)
            {
                icon.objectReferenceValue = sprite;
                data.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }
        }
    }

    private static void BuildHeader(RectTransform board, Refs r, int layer)
    {
        RectTransform header = Panel(board, "Header", .025f, .875f, .975f, .965f, layer);
        header.GetComponent<Image>().color = new Color32(111, 70, 35, 255);
        header.GetComponent<Image>().sprite = r.frame;
        header.GetComponent<Image>().type = Image.Type.Sliced;

        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        TMP_Text title = Text(header, "Title", "INVENTORY", 30, TextAlignmentOptions.MidlineLeft, font, layer);
        Stretch(title.rectTransform, new Vector2(.035f, 0), new Vector2(.55f, 1));
        title.fontStyle = FontStyles.Bold;
        r.capacity = Text(header, "Capacity", "0 / 50", 20, TextAlignmentOptions.MidlineRight, font, layer);
        Stretch(r.capacity.rectTransform, new Vector2(.7f, 0), new Vector2(.91f, 1));
        r.close = Button(header, "Close Button", "X", .925f, .18f, .975f, .82f, font, layer);
    }

    private static void BuildCategories(RectTransform board, Refs r, int layer)
    {
        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        r.all = Button(board, "All Filter", "ALL", .025f, .84f, .15f, .905f, font, layer);
        r.equipment = Button(board, "Equipment Filter", "EQUIPMENT", .18f, .84f, .38f, .905f, font, layer);
        r.consumables = Button(board, "Consumables Filter", "CONSUMABLES", .395f, .84f, .615f, .905f, font, layer);
        r.all.GetComponent<Image>().color = new Color32(151, 95, 43, 255);
        r.equipment.GetComponent<Image>().color = r.consumables.GetComponent<Image>().color = new Color32(81, 55, 34, 255);
    }

    private static void BuildList(RectTransform board, Refs r, int layer)
    {
        RectTransform scrollRect = Panel(board, "Item Scroll View", .025f, .08f, .595f, .825f, layer);
        ScrollRect scroll = scrollRect.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 45f;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

        RectTransform viewport = Panel(scrollRect, "Viewport", .015f, .015f, .955f, .985f, layer);
        viewport.gameObject.AddComponent<RectMask2D>();
        viewport.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
        viewport.GetComponent<Image>().raycastTarget = true;
        scroll.viewport = viewport;

        GameObject contentObject = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
        contentObject.layer = layer;
        r.itemContent = contentObject.GetComponent<RectTransform>();
        r.itemContent.SetParent(viewport, false);
        r.itemContent.anchorMin = new Vector2(0, 1);
        r.itemContent.anchorMax = new Vector2(1, 1);
        r.itemContent.pivot = new Vector2(.5f, 1);
        r.itemContent.sizeDelta = Vector2.zero;
        r.itemGrid = contentObject.GetComponent<GridLayoutGroup>();
        r.itemGrid.cellSize = new Vector2(190, 154);
        r.itemGrid.spacing = new Vector2(12, 12);
        r.itemGrid.padding = new RectOffset(14, 14, 14, 14);
        r.itemGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        r.itemGrid.constraintCount = 3;
        r.itemGrid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        ContentSizeFitter fitter = contentObject.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = r.itemContent;
        r.itemScroll = scroll;

        RectTransform barRect = Panel(scrollRect, "Vertical Scrollbar", .965f, .04f, .99f, .96f, layer);
        Scrollbar bar = barRect.gameObject.AddComponent<Scrollbar>();
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.targetGraphic = barRect.GetComponent<Image>();
        RectTransform handle = Panel(barRect, "Handle", 0, 0, 1, 1, layer);
        handle.GetComponent<Image>().color = new Color32(181, 130, 67, 255);
        bar.handleRect = handle;
        scroll.verticalScrollbar = bar;

        r.noItems = Text(scrollRect, "No Items Message", "No items in this category.",
            18, TextAlignmentOptions.Center, TMP_Settings.defaultFontAsset, layer);
        Stretch(r.noItems.rectTransform, new Vector2(.05f, .4f), new Vector2(.95f, .6f));

        r.itemTemplate = CreateItemTemplate(r.itemContent, layer);
    }

    private static GameObject CreateItemTemplate(RectTransform parent, int layer)
    {
        GameObject card = new GameObject("Item Entry Template",
            typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline),
            typeof(LayoutElement), typeof(InventoryItemEntryUI));
        card.layer = layer;
        card.transform.SetParent(parent, false);
        Image background = card.GetComponent<Image>();
        background.color = new Color32(42, 53, 43, 255);
        Button button = card.GetComponent<Button>();
        button.targetGraphic = background;
        Outline outline = card.GetComponent<Outline>();
        outline.effectColor = new Color32(129, 93, 53, 255);
        outline.effectDistance = new Vector2(2, -2);

        Image icon = Panel(card.transform, "Icon", .28f, .4f, .72f, .89f, layer).GetComponent<Image>();
        icon.color = Color.white;
        icon.preserveAspect = true;
        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        TMP_Text name = Text(card.transform, "Item Name", "Item Name", 14, TextAlignmentOptions.Center, font, layer);
        Stretch(name.rectTransform, new Vector2(.04f, .07f), new Vector2(.96f, .36f));
        name.fontStyle = FontStyles.Bold;
        RectTransform countBox = Panel(card.transform, "Quantity Background", .74f, .03f, .97f, .23f, layer);
        countBox.GetComponent<Image>().color = new Color32(18, 24, 19, 235);
        TMP_Text quantity = Text(card.transform, "Quantity", "", 13, TextAlignmentOptions.Center, font, layer);
        Stretch(quantity.rectTransform, new Vector2(.74f, .03f), new Vector2(.97f, .23f));

        InventoryItemEntryUI view = card.GetComponent<InventoryItemEntryUI>();
        SerializedObject s = new SerializedObject(view);
        Ref(s, "selectButton", button); Ref(s, "background", background);
        Ref(s, "icon", icon); Ref(s, "itemName", name); Ref(s, "quantityText", quantity);
        s.ApplyModifiedPropertiesWithoutUndo();
        card.SetActive(false);
        return card;
    }

    private static void BuildDetails(RectTransform board, Refs r, int layer)
    {
        RectTransform details = Panel(board, "Item Details", .615f, .08f, .975f, .905f, layer);
        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        Text(details, "Details Heading", "ITEM DETAILS", 19, TextAlignmentOptions.MidlineLeft, font, layer);
        RectTransform heading = details.Find("Details Heading") as RectTransform;
        Stretch(heading, new Vector2(.045f, .91f), new Vector2(.95f, .99f));

        RectTransform iconRect = Panel(details, "Selected Item Icon", .045f, .69f, .31f, .89f, layer);
        r.selectedIcon = iconRect.GetComponent<Image>();
        r.selectedIcon.color = new Color32(54, 67, 47, 255);
        r.selectedIcon.preserveAspect = true;

        r.name = Text(details, "Selected Item Name", "Select an item", 22, TextAlignmentOptions.MidlineLeft, font, layer);
        Stretch(r.name.rectTransform, new Vector2(.34f, .78f), new Vector2(.96f, .91f));
        r.type = Text(details, "Selected Item Type", "", 14, TextAlignmentOptions.MidlineLeft, font, layer);
        Stretch(r.type.rectTransform, new Vector2(.34f, .72f), new Vector2(.96f, .80f));
        r.stats = Text(details, "Selected Item Stats", "", 14, TextAlignmentOptions.MidlineLeft, font, layer);
        Stretch(r.stats.rectTransform, new Vector2(.34f, .65f), new Vector2(.96f, .73f));

        TMP_Text descriptionLabel = Text(details, "Description Label", "DESCRIPTION", 16,
            TextAlignmentOptions.MidlineLeft, font, layer);
        Stretch(descriptionLabel.rectTransform, new Vector2(.045f, .57f), new Vector2(.95f, .64f));
        r.description = Text(details, "Selected Item Description", "", 14, TextAlignmentOptions.TopLeft, font, layer);
        Stretch(r.description.rectTransform, new Vector2(.045f, .43f), new Vector2(.95f, .57f));

        r.partyCount = Text(details, "Party Count", "PARTY 0 / 4", 16, TextAlignmentOptions.MidlineLeft, font, layer);
        Stretch(r.partyCount.rectTransform, new Vector2(.045f, .345f), new Vector2(.95f, .42f));
        RectTransform partyRect = Panel(details, "Unlocked Party", .045f, .245f, .95f, .345f, layer);
        HorizontalLayoutGroup partyLayout = partyRect.gameObject.AddComponent<HorizontalLayoutGroup>();
        partyLayout.spacing = 4;
        partyLayout.childAlignment = TextAnchor.MiddleLeft;
        partyLayout.childControlWidth = true;
        partyLayout.childForceExpandWidth = true;
        partyLayout.childForceExpandHeight = true;
        r.partyContent = partyRect;
        r.partyTemplate = CreatePartyTemplate(partyRect, layer);

        TMP_Text equipLabel = Text(details, "Equipped Label", "CURRENTLY EQUIPPED", 14,
            TextAlignmentOptions.MidlineLeft, font, layer);
        Stretch(equipLabel.rectTransform, new Vector2(.045f, .18f), new Vector2(.95f, .245f));
        r.equipped = Text(details, "Equipped Items", "", 13, TextAlignmentOptions.TopLeft, font, layer);
        Stretch(r.equipped.rectTransform, new Vector2(.045f, .09f), new Vector2(.95f, .18f));

        r.equip = Button(details, "Equip Button", "EQUIP", .045f, .015f, .95f, .085f, font, layer);
        r.equip.gameObject.SetActive(false);
    }

    private static GameObject CreatePartyTemplate(RectTransform parent, int layer)
    {
        GameObject card = new GameObject("Party Entry Template",
            typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline),
            typeof(LayoutElement), typeof(InventoryPartyEntryUI));
        card.layer = layer;
        card.transform.SetParent(parent, false);
        Image background = card.GetComponent<Image>();
        background.color = new Color32(43, 51, 42, 255);
        Button button = card.GetComponent<Button>();
        button.targetGraphic = background;
        Outline outline = card.GetComponent<Outline>();
        outline.effectColor = new Color32(122, 91, 55, 255);
        outline.effectDistance = new Vector2(2, -2);
        LayoutElement layout = card.GetComponent<LayoutElement>();
        layout.preferredWidth = -1;
        layout.minWidth = 0;
        layout.flexibleWidth = 1;

        Image portrait = Panel(card.transform, "Portrait", .04f, .18f, .30f, .82f, layer).GetComponent<Image>();
        portrait.preserveAspect = true;
        TMP_Text name = Text(card.transform, "Character Name", "Member", 11,
            TextAlignmentOptions.MidlineLeft, TMP_Settings.defaultFontAsset, layer);
        Stretch(name.rectTransform, new Vector2(.32f, .1f), new Vector2(.98f, .9f));
        InventoryPartyEntryUI view = card.GetComponent<InventoryPartyEntryUI>();
        SerializedObject s = new SerializedObject(view);
        Ref(s, "selectButton", button); Ref(s, "background", background);
        Ref(s, "portrait", portrait); Ref(s, "characterName", name);
        s.ApplyModifiedPropertiesWithoutUndo();
        card.SetActive(false);
        return card;
    }

    private static Button Button(Transform parent, string name, string label,
        float x0, float y0, float x1, float y1, TMP_FontAsset font, int layer)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        go.layer = layer;
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Stretch(rect, new Vector2(x0, y0), new Vector2(x1, y1));
        Image image = go.GetComponent<Image>();
        image.color = new Color32(94, 62, 37, 255);
        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        Outline outline = go.GetComponent<Outline>();
        outline.effectColor = new Color32(190, 143, 78, 255);
        outline.effectDistance = new Vector2(2, -2);
        TMP_Text text = Text(go.transform, "Label", label, 16, TextAlignmentOptions.Center, font, layer);
        Stretch(text.rectTransform, Vector2.zero, Vector2.one);
        text.fontStyle = FontStyles.Bold;
        return button;
    }

    private static TMP_Text Text(Transform parent, string name, string value, float size,
        TextAlignmentOptions alignment, TMP_FontAsset font, int layer)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.layer = layer;
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        TMP_Text text = go.GetComponent<TMP_Text>();
        text.text = value;
        text.font = font;
        text.fontSize = size;
        text.alignment = alignment;
        text.color = TextColor;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform Panel(Transform parent, string name,
        float x0, float y0, float x1, float y1, int layer)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = layer;
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Stretch(rect, new Vector2(x0, y0), new Vector2(x1, y1));
        return rect;
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void WireController(InventoryPanelUI controller, Refs r)
    {
        SerializedObject s = new SerializedObject(controller);
        Ref(s, "inventory", r.inventory); Ref(s, "inventoryButton", r.inventoryButton);
        Ref(s, "woodFrame", r.frame); Ref(s, "panelRoot", r.root);
        Ref(s, "capacityText", r.capacity); Ref(s, "closeButton", r.close);
        Ref(s, "allButton", r.all); Ref(s, "equipmentButton", r.equipment);
        Ref(s, "consumablesButton", r.consumables); Ref(s, "itemContent", r.itemContent);
        Ref(s, "itemEntryTemplate", r.itemTemplate); Ref(s, "noItemsText", r.noItems);
        Ref(s, "itemGrid", r.itemGrid); Ref(s, "itemScroll", r.itemScroll);
        Ref(s, "selectedIcon", r.selectedIcon); Ref(s, "selectedNameText", r.name);
        Ref(s, "selectedTypeText", r.type); Ref(s, "selectedStatsText", r.stats);
        Ref(s, "selectedDescriptionText", r.description); Ref(s, "equipButton", r.equip);
        Ref(s, "partyCountText", r.partyCount); Ref(s, "partyContent", r.partyContent);
        Ref(s, "partyEntryTemplate", r.partyTemplate); Ref(s, "equippedItemsText", r.equipped);
        s.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(controller);
    }

    private static void Ref(SerializedObject s, string name, Object value)
    {
        SerializedProperty p = s.FindProperty(name);
        if (p != null) p.objectReferenceValue = value;
    }

    private static GameObject FindObject(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == name) return child.gameObject;
        return null;
    }
}
