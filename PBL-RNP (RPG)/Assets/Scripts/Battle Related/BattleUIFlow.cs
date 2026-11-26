using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using TMPro;
using Revitalization.Items;

// Handles player input and target selection. BattleManager resolves selected actions.
public class BattleUIFlow : MonoBehaviour
{
    public enum ActionType
    {
        Attack,
        Skill,
        Item
    }

    public enum TargetType
    {
        SingleEnemy,
        SingleAlly,
        Self,
        AllEnemies,
        AllAllies,
        NoTarget
    }

    public enum TargetSide
    {
        None,
        Player,
        Enemy
    }

    [System.Serializable]
    public class ActionOption
    {
        public string optionName;

        [TextArea]
        public string description;

        public TargetType targetType;
        public bool isAvailable = true;
        [System.NonSerialized] public BattleCombatant.MoveData moveData;
        [System.NonSerialized] public int inventorySlotIndex = -1;
        [System.NonSerialized] public ConsumableData consumable;
    }

    // One player choice saved for this round until the player confirms the round.
    public class PlannedAction
    {
        public int playerIndex;
        public ActionType actionType;
        public ActionOption action;
        public TargetType targetType;
        public TargetSide targetSide;
        public int targetIndex;
    }

    private int activePlayerCount = 4;
    private int activeEnemyCount = 4;

    [SerializeField] private GameObject battlePhaseParent;

    [Header("Player picture Buttons - array order is turn order")]
    [SerializeField] private Button[] playerButtons = new Button[4];

    [Header("Enemy picture Buttons")]
    [SerializeField] private Button[] enemyButtons = new Button[4];

    [Header("Four command Buttons")]
    [SerializeField] private Button attackButton;
    [SerializeField] private Button skillButton;
    [SerializeField] private Button itemButton;
    [SerializeField] private Button runButton;

    [Header("Three reusable option Buttons")]
    [SerializeField] private Button[] optionButtons = new Button[3];

    [Header("Options for each command")]
    [SerializeField] private ActionOption[] attackOptions;
    [SerializeField] private ActionOption[] skillOptions;
    [SerializeField] private ActionOption[] itemOptions;

    [Header("Expanded action information")]
    [SerializeField] private TMP_Text expandedInfoText;

    [Header("Stats text")] // add a button on this object to close the stats view and return to the command view
    [SerializeField] private TMP_Text statsText;

    [Header("Run confirmation overlay")]
    [SerializeField] private GameObject runConfirmationOverlay;
    [SerializeField] private Button confirmRunButton;
    [SerializeField] private Button cancelRunButton;

    [Header("Round planning")]
    [SerializeField] private Button undoButton;
    [SerializeField] private GameObject startRoundPanel;
    [SerializeField] private TMP_Text startRoundPrompt;
    [SerializeField] private Button startRoundYesButton;
    [SerializeField] private Button startRoundCancelButton;

    [Header("One arrow for the current player and target")]
    [SerializeField] private RectTransform selectionArrow;
    [SerializeField] private float arrowHeightOffset = 70f;
    [SerializeField] private float targetArrowDisplayTime = 0.35f;

    [Header("Action preview")]
    [SerializeField, Min(0f)] private float noTargetActionDelaySeconds = 3f;

    // A future combat script can read these when onActionConfirmed fires.
    public int SelectedPlayerIndex { get; private set; }
    public int SelectedTargetIndex { get; private set; } = -1;
    public TargetSide SelectedTargetSide { get; private set; }
    public ActionType SelectedActionType { get; private set; }
    public ActionOption SelectedAction { get; private set; }

    public UnityEvent onActionConfirmed = new UnityEvent();
    public UnityEvent onRunConfirmed = new UnityEvent();
    public UnityEvent onItemMenuRequested = new UnityEvent();
    public UnityEvent onStartRoundConfirmed = new UnityEvent();

    private readonly List<BattleCombatant> activePlayers = new List<BattleCombatant>();
    private readonly List<BattleCombatant> activeEnemies = new List<BattleCombatant>();

    private int currentPlayerIndex = -1;
    private readonly List<int> planningOrder = new List<int>();
    private PlannedAction[] plannedActions = new PlannedAction[0];
    private int planningStep;

    private ActionType currentActionType;
    private TargetType currentTargetType;

    private bool isInActionMenu;
    private bool isChoosingTarget;
    private bool isProcessingAction;
    private bool isShowingStats;
    private bool allySelectionLayoutActive;
    private bool isPlanningRound;
    private bool isWaitingForRoundConfirmation;
    private bool isRunConfirmation;
    private int itemPageIndex;

    private Transform[] originalPlayerParents;
    private int[] originalPlayerSiblingIndices;
    private Vector3[] originalPlayerLocalPositions;
    private Quaternion[] originalPlayerLocalRotations;
    private Vector3[] originalPlayerLocalScales;
    private bool[] originalEnemyActiveStates;

    private void Awake()
    {
        AutoWireChildReferences();
        FindRoundPlanningObjects();
        ReportMissingReferences();

        if (attackButton != null)
            attackButton.onClick.AddListener(
                () => HandleCommandButton(ActionType.Attack));

        if (skillButton != null)
            skillButton.onClick.AddListener(
                () => HandleCommandButton(ActionType.Skill));

        if (itemButton != null)
            itemButton.onClick.AddListener(
                () => HandleCommandButton(ActionType.Item));

        if (runButton != null)
            runButton.onClick.AddListener(OpenRunConfirmation);

        if (confirmRunButton != null)
            confirmRunButton.onClick.AddListener(ConfirmCurrentPrompt);

        if (cancelRunButton != null)
            cancelRunButton.onClick.AddListener(CancelCurrentPrompt);

        if (undoButton != null)
            undoButton.onClick.AddListener(UndoSelection);

        // The round panel has its own Yes/Cancel buttons in SampleScene.
        if (startRoundYesButton != null && startRoundYesButton != confirmRunButton)
            startRoundYesButton.onClick.AddListener(ConfirmStartRound);

        if (startRoundCancelButton != null && startRoundCancelButton != cancelRunButton)
            startRoundCancelButton.onClick.AddListener(CancelStartRound);

        // Clicking the stats text closes the stats view.
        if (statsText != null)
        {
            Button statsButton = statsText.GetComponent<Button>();

            if (statsButton != null)
                statsButton.onClick.AddListener(ShowCommands);
        }

        // Player pictures show stats or select an ally during targeting.
        for (int i = 0; i < playerButtons.Length; i++)
        {
            int playerIndex = i;

            if (playerButtons[i] != null)
            {
                playerButtons[i].onClick.AddListener(
                    () => ClickPlayer(playerIndex));
            }
        }

        // The enemy picture itself is the Button.
        for (int i = 0; i < enemyButtons.Length; i++)
        {
            int enemyIndex = i;

            if (enemyButtons[i] != null)
            {
                enemyButtons[i].onClick.AddListener(
                    () => SelectEnemy(enemyIndex));
            }
        }
    }

    // The battle panel keeps a consistent child naming scheme across scenes,
    // so its buttons and labels can be found without scene-by-scene Inspector links.
    private void AutoWireChildReferences()
    {
        if (battlePhaseParent == null)
            battlePhaseParent = gameObject;

        Transform root = battlePhaseParent.transform;

        if (playerButtons == null || playerButtons.Length != 4)
            playerButtons = new Button[4];
        if (enemyButtons == null || enemyButtons.Length != 4)
            enemyButtons = new Button[4];
        if (optionButtons == null || optionButtons.Length != 3)
            optionButtons = new Button[3];

        for (int i = 0; i < 4; i++)
        {
            Button playerButton = FindChildComponent<Button>(root, "PCharacter_" + (i + 1));
            Button enemyButton = FindChildComponent<Button>(root, "ECharacter_" + (i + 1));
            if (playerButton != null) playerButtons[i] = playerButton;
            if (enemyButton != null) enemyButtons[i] = enemyButton;
        }

        attackButton = FindByNameOrKeep(attackButton, root, "Btn - Attack");
        skillButton = FindByNameOrKeep(skillButton, root, "Btn - Skill");
        itemButton = FindByNameOrKeep(itemButton, root, "Btn - Item");
        runButton = FindByNameOrKeep(runButton, root, "Btn - Escape");
        if (runButton == null)
            runButton = FindChildComponent<Button>(root, "Btn - Run");

        for (int i = 0; i < optionButtons.Length; i++)
        {
            Button optionButton = FindChildComponent<Button>(root, "Selection " + (i + 1));
            if (optionButton != null) optionButtons[i] = optionButton;
        }

        expandedInfoText = FindTextByNameOrKeep(expandedInfoText, root, "Description Text");
        statsText = FindTextByNameOrKeep(statsText, root, "Player Stats Text");

        GameObject confirmation = FindChildObject(root, "Confirmation Panel");
        if (confirmation != null) runConfirmationOverlay = confirmation;
        if (confirmRunButton == null && runConfirmationOverlay != null)
            confirmRunButton = FindChildComponent<Button>(runConfirmationOverlay.transform, "Btn-Yes");
        if (cancelRunButton == null && runConfirmationOverlay != null)
            cancelRunButton = FindChildComponent<Button>(runConfirmationOverlay.transform, "Btn-No");

        RectTransform arrow = FindChildComponent<RectTransform>(root, "Arrow Pointer Parent");
        if (arrow != null) selectionArrow = arrow;
    }

    private Button FindByNameOrKeep(Button current, Transform root, string childName)
    {
        Button found = FindChildComponent<Button>(root, childName);
        return found != null ? found : current;
    }

    private TMP_Text FindTextByNameOrKeep(TMP_Text current, Transform root, string childName)
    {
        TMP_Text found = FindChildComponent<TMP_Text>(root, childName);
        return found != null ? found : current;
    }

    // One clear warning helps spot a child that was renamed or left out of a scene copy.
    private void ReportMissingReferences()
    {
        List<string> missing = new List<string>();

        for (int i = 0; i < 4; i++)
        {
            if (playerButtons[i] == null) missing.Add("PCharacter_" + (i + 1));
            if (enemyButtons[i] == null) missing.Add("ECharacter_" + (i + 1));
        }

        if (attackButton == null) missing.Add("Btn - Attack");
        if (skillButton == null) missing.Add("Btn - Skill");
        if (itemButton == null) missing.Add("Btn - Item");
        if (runButton == null) missing.Add("Btn - Escape");
        for (int i = 0; i < optionButtons.Length; i++)
            if (optionButtons[i] == null) missing.Add("Selection " + (i + 1));

        if (expandedInfoText == null) missing.Add("Description Text");
        if (selectionArrow == null) missing.Add("Arrow Pointer Parent");

        if (missing.Count > 0)
        {
            Debug.LogWarning(
                "[BattleUIFlow] Could not find these children under the Battle Phase panel: " +
                string.Join(", ", missing) + ". Check their names and make sure they are children of the panel.",
                this);
        }
    }

    // Finds the existing SampleScene controls by name, so they do not need duplicate inspector references.
    private void FindRoundPlanningObjects()
    {
        if (battlePhaseParent == null)
            return;

        undoButton = undoButton != null ? undoButton : FindChildComponent<Button>(battlePhaseParent.transform, "Btn - Undo");
        startRoundPanel = startRoundPanel != null ? startRoundPanel : FindChildObject(battlePhaseParent.transform, "Start Round Panel");

        // Older test scenes do not have the Undo object yet, so make a matching button from Run.
        if (undoButton == null && runButton != null)
        {
            undoButton = Instantiate(runButton, runButton.transform.parent);
            undoButton.name = "Btn - Undo";
            undoButton.onClick.RemoveAllListeners();

            RectTransform undoRect = undoButton.GetComponent<RectTransform>();
            if (undoRect != null)
            {
                undoRect.anchorMin = new Vector2(0.5f, 0.5f);
                undoRect.anchorMax = new Vector2(0.5f, 0.5f);
                undoRect.anchoredPosition = new Vector2(381f, 335f);
                undoRect.sizeDelta = new Vector2(128f, 32f);
                undoRect.localScale = new Vector3(2f, 2f, 2f);
            }

            TMP_Text undoLabel = undoButton.GetComponentInChildren<TMP_Text>(true);
            if (undoLabel == null)
            {
                GameObject labelObject = new GameObject("Undo Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                labelObject.transform.SetParent(undoButton.transform, false);
                RectTransform labelRect = labelObject.GetComponent<RectTransform>();
                labelRect.anchorMin = Vector2.zero;
                labelRect.anchorMax = Vector2.one;
                labelRect.offsetMin = Vector2.zero;
                labelRect.offsetMax = Vector2.zero;
                undoLabel = labelObject.GetComponent<TextMeshProUGUI>();
                undoLabel.font = TMP_Settings.defaultFontAsset;
                undoLabel.fontSize = 18f;
                undoLabel.alignment = TextAlignmentOptions.Center;
                undoLabel.raycastTarget = false;

                Image buttonImage = undoButton.GetComponent<Image>();
                if (buttonImage != null)
                {
                    buttonImage.sprite = null;
                    buttonImage.color = new Color32(74, 54, 32, 255);
                }
            }

            undoLabel.text = "UNDO";
        }

        if (startRoundPanel != null)
        {
            startRoundPrompt = startRoundPrompt != null ? startRoundPrompt : FindChildComponent<TMP_Text>(startRoundPanel.transform, "Confirm Prompt");
            startRoundYesButton = startRoundYesButton != null ? startRoundYesButton : FindChildComponent<Button>(startRoundPanel.transform, "Btn-Confirm");
            startRoundCancelButton = startRoundCancelButton != null ? startRoundCancelButton : FindChildComponent<Button>(startRoundPanel.transform, "Btn-Cancel");
        }
    }

    private GameObject FindChildObject(Transform parent, string objectName)
    {
        foreach (Transform child in parent)
        {
            if (child.name == objectName)
                return child.gameObject;

            GameObject found = FindChildObject(child, objectName);
            if (found != null)
                return found;
        }

        return null;
    }

    private T FindChildComponent<T>(Transform parent, string objectName) where T : Component
    {
        GameObject found = FindChildObject(parent, objectName);
        return found != null ? found.GetComponent<T>() : null;
    }

    private void Start()
    {
        CachePortraitLayout();
        if (!isProcessingAction)
            ShowCommands();
    }

    // Saves the original player portrait positions so they can be restored after ally selection.
    private void CachePortraitLayout()
    {
        if (originalPlayerParents == null ||
            originalPlayerParents.Length != playerButtons.Length)
        {
            originalPlayerParents = new Transform[playerButtons.Length];
            originalPlayerSiblingIndices = new int[playerButtons.Length];
            originalPlayerLocalPositions = new Vector3[playerButtons.Length];
            originalPlayerLocalRotations = new Quaternion[playerButtons.Length];
            originalPlayerLocalScales = new Vector3[playerButtons.Length];

            for (int i = 0; i < playerButtons.Length; i++)
            {
                if (playerButtons[i] == null)
                    continue;

                Transform portrait = playerButtons[i].transform;

                originalPlayerParents[i] = portrait.parent;
                originalPlayerSiblingIndices[i] = portrait.GetSiblingIndex();
                originalPlayerLocalPositions[i] = portrait.localPosition;
                originalPlayerLocalRotations[i] = portrait.localRotation;
                originalPlayerLocalScales[i] = portrait.localScale;
            }
        }

        if (originalEnemyActiveStates == null ||
            originalEnemyActiveStates.Length != enemyButtons.Length)
        {
            originalEnemyActiveStates = new bool[enemyButtons.Length];
        }
    }

    // Restores player portraits and enemy visibility after ally selection.
    private void RestoreAllyPortraitLayout()
    {
        if (!allySelectionLayoutActive)
            return;

        for (int i = 0; i < playerButtons.Length; i++)
        {
            if (playerButtons[i] == null ||
                originalPlayerParents[i] == null)
            {
                continue;
            }

            Transform portrait = playerButtons[i].transform;

            portrait.SetParent(originalPlayerParents[i], false);
            portrait.SetSiblingIndex(originalPlayerSiblingIndices[i]);
            portrait.localPosition = originalPlayerLocalPositions[i];
            portrait.localRotation = originalPlayerLocalRotations[i];
            portrait.localScale = originalPlayerLocalScales[i];
        }

        for (int i = 0; i < enemyButtons.Length; i++)
        {
            if (enemyButtons[i] != null)
            {
                enemyButtons[i].gameObject.SetActive(
                    originalEnemyActiveStates[i]);
            }
        }

        allySelectionLayoutActive = false;
    }

    // Clicking the current command again returns to the command view.
    private void HandleCommandButton(ActionType actionType)
    {
        if (isProcessingAction)
            return;

        if (isInActionMenu && currentActionType == actionType)
        {
            ShowCommands();
            return;
        }

        ShowOptions(actionType);
    }

    // Uses the same three text Buttons for Attack, Skill, and Item.
    private void ShowOptions(ActionType actionType)
    {
        ShowOptions(actionType, true);
    }

    private void ShowOptions(ActionType actionType, bool resetItemPage)
    {
        if (actionType == ActionType.Item)
        {
            onItemMenuRequested?.Invoke();
            if (resetItemPage) itemPageIndex = 0;
        }

        SetOptionsForCurrentPlayer(actionType);
        currentActionType = actionType;
        isInActionMenu = true;
        isChoosingTarget = false;

        HideStats();
        SetPlayerButtonsVisible(false);
        SetPlayerButtonsInteractable(false);
        SetEnemyButtonsInteractable(false);
        SetExpandedInfoVisible(false);
        SetOptionButtonsVisible(false);
        HideArrow();

        ActionOption[] options = GetOptions(actionType);

        for (int i = 0; i < optionButtons.Length; i++)
        {
            Button optionButton = optionButtons[i];

            if (optionButton == null)
                continue;

            int optionIndex = actionType == ActionType.Item ? itemPageIndex * 2 + i : i;
            bool showNextPage = actionType == ActionType.Item && i == 2 &&
                options != null && options.Length > itemPageIndex * 2 + 3;
            bool hasOption = showNextPage || (options != null && optionIndex < options.Length);
            optionButton.gameObject.SetActive(hasOption);
            optionButton.onClick.RemoveAllListeners();

            if (!hasOption)
                continue;

            optionButton.interactable = showNextPage || options[optionIndex].isAvailable;

            // The Button and TMP_Text are on the same GameObject.
            TMP_Text buttonText = optionButton.GetComponent<TMP_Text>();

            if (buttonText != null)
                buttonText.text = showNextPage ? "Next Items >" : options[optionIndex].optionName;

            if (showNextPage)
            {
                optionButton.onClick.AddListener(ShowNextItemPage);
                continue;
            }

            optionButton.onClick.AddListener(
                () => ChooseAction(options[optionIndex]));
        }
    }

    private void ShowNextItemPage()
    {
        itemPageIndex++;
        ShowOptions(ActionType.Item, false);
    }

    private void SetOptionsForCurrentPlayer(ActionType actionType)
    {
        if (actionType == ActionType.Item || currentPlayerIndex < 0 ||
            currentPlayerIndex >= activePlayers.Count)
            return;

        BattleCombatant actor = activePlayers[currentPlayerIndex];
        if (actor == null) return;

        IReadOnlyList<BattleCombatant.MoveData> moves =
            actionType == ActionType.Attack ? actor.BasicAttacks : actor.Skills;

        ActionOption[] options = new ActionOption[moves.Count];
        for (int i = 0; i < moves.Count; i++)
        {
            options[i] = new ActionOption
            {
                optionName = actionType == ActionType.Skill
                    ? moves[i].moveName + " (" + Mathf.Max(0, moves[i].manaCost) + " MP)"
                    : moves[i].moveName,
                description = actionType == ActionType.Skill
                    ? moves[i].description + "\nMP cost: " + Mathf.Max(0, moves[i].manaCost) +
                      " | Current MP: " + (actor.Stats != null ? actor.Stats.currentMana : 0)
                    : moves[i].description,
                targetType = moves[i].targetType,
                moveData = moves[i],
                isAvailable = actionType != ActionType.Skill ||
                    (actor.Stats != null && actor.Stats.currentMana >= Mathf.Max(0, moves[i].manaCost))
            };
        }

        if (actionType == ActionType.Attack) attackOptions = options;
        else skillOptions = options;
    }

    // Opens the details and starts target selection if this action needs it.
    private void ChooseAction(ActionOption option)
    {
        if (option == null || !option.isAvailable)
            return;

        SelectedAction = option;
        SelectedActionType = currentActionType;
        SelectedPlayerIndex = currentPlayerIndex;
        SelectedTargetIndex = -1;
        SelectedTargetSide = TargetSide.None;
        currentTargetType = option.targetType;

        SetOptionButtonsVisible(false);
        SetExpandedInfoVisible(true);
        HideStats();

        if (expandedInfoText != null)
        {
            expandedInfoText.text =
                option.optionName + "\n" + option.description;
        }

        switch (currentTargetType)
        {
            case TargetType.SingleEnemy:
                BeginEnemySelection();
                break;

            case TargetType.SingleAlly:
                BeginAllySelection();
                break;

            case TargetType.Self:
                SelectedTargetSide = TargetSide.Player;
                SelectedTargetIndex = currentPlayerIndex;
                BeginSelfSelection();
                break;

            case TargetType.AllEnemies:
            case TargetType.AllAllies:
            case TargetType.NoTarget:
                // Keep the move description visible briefly before advancing.
                ConfirmWithoutPortraitSelection();
                break;
        }
    }

    // Shows enemy pictures and moves the arrow above the first one.
    private void BeginEnemySelection()
    {
        RestoreAllyPortraitLayout();

        isChoosingTarget = true;
        SetPlayerButtonsVisible(false);
        SetEnemyButtonsInteractable(true);

        for (int i = 0; i < enemyButtons.Length; i++)
        {
            if (enemyButtons[i] != null && IsEnemyAliveForSelection(i))
            {
                ShowArrowAbove(enemyButtons[i].gameObject);
                return;
            }
        }

        HideArrow();
    }

    // Hides enemies and temporarily moves player pictures to the enemy area.
    private void BeginAllySelection()
    {
        BeginPartyPortraitSelection(false);
    }

    // Self skills use the same layout, but only show the character using the skill.
    private void BeginSelfSelection()
    {
        BeginPartyPortraitSelection(true);
    }

    private void BeginPartyPortraitSelection(bool selfOnly)
    {
        CachePortraitLayout();
        allySelectionLayoutActive = true;
        isChoosingTarget = true;

        // Remember which enemy portraits were visible, then hide them.
        for (int i = 0; i < enemyButtons.Length; i++)
        {
            if (enemyButtons[i] == null)
                continue;

            originalEnemyActiveStates[i] =
                enemyButtons[i].gameObject.activeSelf;

            enemyButtons[i].gameObject.SetActive(false);
        }

        // Move each player picture to the matching enemy picture position.
        int count = Mathf.Min(playerButtons.Length, enemyButtons.Length);

        for (int i = 0; i < count; i++)
        {
            if (playerButtons[i] == null || enemyButtons[i] == null)
                continue;

            Transform playerPortrait = playerButtons[i].transform;
            Transform enemyPortrait = enemyButtons[i].transform;

            playerPortrait.SetParent(enemyPortrait.parent, true);
            playerPortrait.position = enemyPortrait.position;
        }

        // Keep the expanded skill information visible while choosing an ally.
        SetExpandedInfoVisible(true);
        SetPlayerButtonsVisible(true);
        SetPlayerButtonsInteractable(true);
        SetEnemyButtonsInteractable(false);

        for (int i = 0; i < playerButtons.Length; i++)
        {
            if (playerButtons[i] == null)
                continue;

            bool showPortrait = !selfOnly || i == currentPlayerIndex;
            playerButtons[i].gameObject.SetActive(showPortrait && i < activePlayerCount);
            playerButtons[i].interactable = showPortrait;

            if (showPortrait)
            {
                ShowArrowAbove(playerButtons[i].gameObject);
                if (selfOnly)
                    return;
            }
        }
    }

    // Clicking an enemy selects it immediately.
    private void SelectEnemy(int enemyIndex)
    {
        if (!isChoosingTarget ||
            currentTargetType != TargetType.SingleEnemy ||
            isProcessingAction ||
            enemyIndex < 0 ||
            enemyIndex >= enemyButtons.Length ||
            enemyButtons[enemyIndex] == null ||
            !IsEnemyAliveForSelection(enemyIndex))
        {
            return;
        }

        SelectedTargetIndex = enemyIndex;
        SelectedTargetSide = TargetSide.Enemy;

        ShowArrowAbove(enemyButtons[enemyIndex].gameObject);
        ConfirmSelectedTarget();
    }

    // Player pictures show stats normally, or select an ally during targeting.
    private void ClickPlayer(int playerIndex)
    {
        if (playerIndex < 0 || playerIndex >= playerButtons.Length)
            return;

        if (isChoosingTarget &&
            currentTargetType == TargetType.SingleAlly)
        {
            SelectAlly(playerIndex);
            return;
        }

        if (isChoosingTarget &&
            currentTargetType == TargetType.Self &&
            playerIndex == currentPlayerIndex)
        {
            SelectAlly(playerIndex);
            return;
        }

        if (!isInActionMenu && !isProcessingAction)
            ShowStats(playerIndex);
    }

    private void SelectAlly(int playerIndex)
    {
        if (playerButtons[playerIndex] == null)
            return;

        SelectedTargetIndex = playerIndex;
        SelectedTargetSide = TargetSide.Player;

        ShowArrowAbove(playerButtons[playerIndex].gameObject);
        ConfirmSelectedTarget();
    }

    // Saves a clicked target as a pending choice. It is not executed yet.
    private void ConfirmSelectedTarget()
    {
        if (isProcessingAction || !isPlanningRound)
            return;

        isChoosingTarget = false;
        isProcessingAction = true;
        SelectedPlayerIndex = currentPlayerIndex;

        SetPlayerButtonsInteractable(false);
        SetEnemyButtonsInteractable(false);

        SaveCurrentPlan();
        if (gameObject.activeInHierarchy)
            StartCoroutine(AdvanceAfterTargetSelection());
    }

    private IEnumerator AdvanceAfterTargetSelection()
    {
        yield return new WaitForSecondsRealtime(targetArrowDisplayTime);
        isProcessingAction = false;
        MoveToNextPlannedPlayer();
    }

    // AoE and no-target actions are saved, then leave time to read the description.
    private void ConfirmWithoutPortraitSelection()
    {
        if (isProcessingAction || !isPlanningRound)
            return;

        isChoosingTarget = false;
        isProcessingAction = true;
        SelectedPlayerIndex = currentPlayerIndex;

        SaveCurrentPlan();
        if (gameObject.activeInHierarchy)
            StartCoroutine(AdvanceAfterNoTargetAction());
    }

    private IEnumerator AdvanceAfterNoTargetAction()
    {
        if (noTargetActionDelaySeconds > 0f)
            yield return new WaitForSecondsRealtime(noTargetActionDelaySeconds);

        isProcessingAction = false;
        MoveToNextPlannedPlayer();
    }

    private void SaveCurrentPlan()
    {
        if (currentPlayerIndex < 0 || currentPlayerIndex >= plannedActions.Length || SelectedAction == null)
            return;

        plannedActions[currentPlayerIndex] = new PlannedAction
        {
            playerIndex = currentPlayerIndex,
            actionType = SelectedActionType,
            action = SelectedAction,
            targetType = currentTargetType,
            targetSide = SelectedTargetSide,
            targetIndex = SelectedTargetIndex
        };
    }

    private void MoveToNextPlannedPlayer()
    {
        SelectedAction = null;
        SelectedTargetIndex = -1;
        SelectedTargetSide = TargetSide.None;

        planningStep++;
        if (planningStep >= planningOrder.Count)
        {
            ShowStartRoundPanel();
            return;
        }

        currentPlayerIndex = planningOrder[planningStep];
        ShowCommands();
    }

    private void ShowStartRoundPanel()
    {
        isWaitingForRoundConfirmation = true;
        isInActionMenu = false;
        isChoosingTarget = false;
        isProcessingAction = false;
        SetOptionButtonsVisible(false);
        SetExpandedInfoVisible(false);
        SetCommandButtonsInteractable(false);
        SetPlayerButtonsInteractable(false);
        SetUndoVisible(false);
        HideArrow();

        if (startRoundPrompt != null)
            startRoundPrompt.text = "Start Round?";

        if (startRoundPanel != null)
        {
            startRoundPanel.SetActive(true);
        }
        else if (runConfirmationOverlay != null)
        {
            // Other test scenes can reuse the existing confirmation overlay.
            isRunConfirmation = false;
            TMP_Text prompt = runConfirmationOverlay.GetComponentInChildren<TMP_Text>(true);
            if (prompt != null)
                prompt.text = "Start Round?";
            runConfirmationOverlay.SetActive(true);
        }
        else
        {
            Debug.LogWarning("BattleUIFlow has no Start Round Panel or confirmation overlay. Starting the round automatically.");
            ConfirmStartRound();
        }
    }

    private void ConfirmCurrentPrompt()
    {
        if (isRunConfirmation)
            ConfirmRun();
        else
            ConfirmStartRound();
    }

    private void CancelCurrentPrompt()
    {
        if (isRunConfirmation)
            CancelRun();
        else
            CancelStartRound();
    }

    private void ConfirmStartRound()
    {
        if (!isPlanningRound || !isWaitingForRoundConfirmation)
            return;

        isWaitingForRoundConfirmation = false;
        if (startRoundPanel != null)
            startRoundPanel.SetActive(false);
        if (runConfirmationOverlay != null && !isRunConfirmation)
            runConfirmationOverlay.SetActive(false);

        isPlanningRound = false;
        onStartRoundConfirmed?.Invoke();
    }

    // Cancel on the final prompt clears the last character's pending choice and lets them choose again.
    private void CancelStartRound()
    {
        if (!isWaitingForRoundConfirmation)
            return;

        isWaitingForRoundConfirmation = false;
        if (startRoundPanel != null)
            startRoundPanel.SetActive(false);
        if (runConfirmationOverlay != null && !isRunConfirmation)
            runConfirmationOverlay.SetActive(false);

        isRunConfirmation = false;
        planningStep = Mathf.Max(0, planningOrder.Count - 1);
        currentPlayerIndex = planningOrder.Count > 0 ? planningOrder[planningStep] : -1;
        ClearPlansFromStep(planningStep);
        ClearCurrentActionSelection();
        ShowCommands();
    }

    // Undo cancels the current action screen first, then goes to the previous character on the next press.
    public void UndoSelection()
    {
        if (!isPlanningRound || isWaitingForRoundConfirmation || planningOrder.Count == 0)
            return;

        if (isShowingStats || isInActionMenu || isChoosingTarget || SelectedAction != null)
        {
            StopAllCoroutines();
            ClearCurrentActionSelection();
            ShowCommands();
            return;
        }

        if (planningStep <= 0)
            return;

        planningStep--;
        currentPlayerIndex = planningOrder[planningStep];
        ClearPlansFromStep(planningStep);
        ClearCurrentActionSelection();
        ShowCommands();
    }

    private void ClearPlansFromStep(int step)
    {
        for (int i = step; i < planningOrder.Count; i++)
            plannedActions[planningOrder[i]] = null;
    }

    private void ClearCurrentActionSelection()
    {
        SelectedAction = null;
        SelectedTargetIndex = -1;
        SelectedTargetSide = TargetSide.None;
        isChoosingTarget = false;
        isInActionMenu = false;
        isProcessingAction = false;
        HideStats();
        RestoreAllyPortraitLayout();
    }

    private void SetUndoVisible(bool visible)
    {
        if (undoButton != null)
            undoButton.gameObject.SetActive(visible);
    }

    // Shows the command view and points the arrow at the current player.
    private void ShowCommands()
    {
        RestoreAllyPortraitLayout();

        isInActionMenu = false;
        isChoosingTarget = false;
        isProcessingAction = false;
        isShowingStats = false;

        SetOptionButtonsVisible(false);
        SetExpandedInfoVisible(false);
        SetEnemyButtonsInteractable(false);
        SetPlayerButtonsVisible(true);
        SetPlayerButtonsInteractable(true);
        SetCommandButtonsInteractable(true);
        SetUndoVisible(isPlanningRound && !isWaitingForRoundConfirmation);

        if (statsText != null)
            statsText.gameObject.SetActive(false);

        HideArrow();

        if (currentPlayerIndex >= 0 &&
            currentPlayerIndex < playerButtons.Length &&
            playerButtons[currentPlayerIndex] != null)
        {
            ShowArrowAbove(playerButtons[currentPlayerIndex].gameObject);
        }
    }

    // Returns to the current character's commands if a skill fails its MP check.
    public void ReturnToCommandMenu()
    {
        StopAllCoroutines();
        SelectedAction = null;
        SelectedTargetIndex = -1;
        SelectedTargetSide = TargetSide.None;
        ShowCommands();
    }

    // Shows that player's stats and hides the player portrait choices.
    private void ShowStats(int playerIndex)
    {
        if (statsText == null)
            return;

        BattleCombatant combatant = playerIndex >= 0 && playerIndex < activePlayers.Count
            ? activePlayers[playerIndex]
            : null;

        if (combatant == null || combatant.Stats == null)
        {
            statsText.text = "Character stats are unavailable.";
        }
        else
        {
            var stats = combatant.Stats;
            statsText.text =
                $"{stats.characterName}  |  Level {stats.level}\n" +
                $"HP: {stats.currentHP}/{stats.GetMaxHP()}\n" +
                $"MP: {stats.currentMana}/{stats.GetMaxMana()}\n" +
                $"AD: {stats.GetTotalAD():0.#}   AP: {stats.GetTotalAP():0.#}\n" +
                $"AR: {stats.GetTotalAR()}   MR: {stats.GetTotalMR()}\n" +
                $"Speed: {stats.GetTotalSpeed()}   Mana Regen: {stats.GetManaRegen()}\n" +
                $"XP: {stats.currentXP}/{stats.xpToNextLevel}";
        }

        isShowingStats = true;
        SetPlayerButtonsVisible(false);
        SetPlayerButtonsInteractable(false);
        HideArrow();

        statsText.gameObject.SetActive(true);
    }

    private void HideStats()
    {
        isShowingStats = false;

        if (statsText != null)
            statsText.gameObject.SetActive(false);
    }

    private void OpenRunConfirmation()
    {
        if (!isPlanningRound || isWaitingForRoundConfirmation)
            return;

        // If stats are open, return to the command view behind the overlay.
        if (isShowingStats)
            ShowCommands();

        isRunConfirmation = true;
        TMP_Text prompt = runConfirmationOverlay != null
            ? runConfirmationOverlay.GetComponentInChildren<TMP_Text>(true)
            : null;
        if (prompt != null)
            prompt.text = "Try To Escape?";

        if (runConfirmationOverlay != null)
            runConfirmationOverlay.SetActive(true);
    }

    private void CancelRun()
    {
        if (runConfirmationOverlay != null)
            runConfirmationOverlay.SetActive(false);
        isRunConfirmation = false;
    }

    // Run is only a confirmation UI until escape logic is implemented.
    private void ConfirmRun()
    {
        if (runConfirmationOverlay != null)
            runConfirmationOverlay.SetActive(false);

        isRunConfirmation = false;
        onRunConfirmed?.Invoke();

        ResetBattleUI();

        if (battlePhaseParent != null)
            battlePhaseParent.SetActive(false);
    }

    private void ResetBattleUI()
    {
        StopAllCoroutines();

        isPlanningRound = false;
        isWaitingForRoundConfirmation = false;
        isRunConfirmation = false;
        planningOrder.Clear();
        plannedActions = new PlannedAction[0];
        planningStep = 0;

        if (startRoundPanel != null)
            startRoundPanel.SetActive(false);
        SetUndoVisible(false);

        currentPlayerIndex = activePlayerCount > 0 ? 0 : -1;

        isInActionMenu = false;
        isChoosingTarget = false;
        isProcessingAction = false;

        SelectedAction = null;
        SelectedTargetIndex = -1;
        SelectedTargetSide = TargetSide.None;

        ShowCommands();
    }

    private ActionOption[] GetOptions(ActionType actionType)
    {
        switch (actionType)
        {
            case ActionType.Attack:
                return attackOptions;

            case ActionType.Skill:
                return skillOptions;

            case ActionType.Item:
                return itemOptions;

            default:
                return null;
        }
    }

    private void SetOptionButtonsVisible(bool visible)
    {
        foreach (Button button in optionButtons)
        {
            if (button != null)
                button.gameObject.SetActive(visible);
        }
    }

    private void SetExpandedInfoVisible(bool visible)
    {
        if (expandedInfoText != null)
            expandedInfoText.gameObject.SetActive(visible);
    }

    private void SetPlayerButtonsVisible(bool visible)
    {
        for (int i = 0; i < playerButtons.Length; i++)
        {
            if (playerButtons[i] != null)
                playerButtons[i].gameObject.SetActive(visible && i < activePlayerCount);
        }
    }

    private void SetPlayerButtonsInteractable(bool interactable)
    {
        foreach (Button button in playerButtons)
        {
            if (button != null)
                button.interactable = interactable;
        }
    }

    private void SetEnemyButtonsInteractable(bool interactable)
    {
        int count = Mathf.Min(activeEnemyCount, enemyButtons.Length);

        for (int i = 0; i < count; i++)
        {
            if (enemyButtons[i] != null)
            {
                enemyButtons[i].interactable =
                    interactable && IsEnemyAliveForSelection(i);
            }
        }
    }

    // Defeated enemies stay visible but cannot be selected as targets.
    private bool IsEnemyAliveForSelection(int enemyIndex)
    {
        if (enemyIndex < 0 || enemyIndex >= activeEnemyCount ||
            enemyIndex >= activeEnemies.Count)
        {
            return false;
        }

        BattleCombatant enemy = activeEnemies[enemyIndex];
        return enemy != null && enemy.Stats != null &&
            enemy.Stats.currentHP > 0;
    }

    private void SetCommandButtonsInteractable(bool interactable)
    {
        if (attackButton != null) attackButton.interactable = interactable;
        if (skillButton != null) skillButton.interactable = interactable;
        if (itemButton != null) itemButton.interactable = interactable;
        if (runButton != null) runButton.interactable = interactable;
    }

    // Moves the shared arrow above a player or enemy picture.
    private void ShowArrowAbove(GameObject picture)
    {
        if (selectionArrow == null || picture == null)
            return;

        RectTransform pictureRect =
            picture.GetComponent<RectTransform>();

        if (pictureRect == null)
            return;

        selectionArrow.gameObject.SetActive(true);
        selectionArrow.SetParent(pictureRect, false);
        selectionArrow.anchoredPosition =
            new Vector2(0f, arrowHeightOffset);
    }

    private void HideArrow()
    {
        if (selectionArrow != null)
            selectionArrow.gameObject.SetActive(false);
    }

    public void ConfigureRoster(
    IReadOnlyList<BattleCombatant> players,
    IReadOnlyList<BattleCombatant> enemies)
    {
        activePlayers.Clear();
        activeEnemies.Clear();
        foreach (BattleCombatant player in players)
            if (player != null) activePlayers.Add(player);
        foreach (BattleCombatant enemy in enemies)
            if (enemy != null) activeEnemies.Add(enemy);

        activePlayerCount = Mathf.Min(players.Count, playerButtons.Length);
        activeEnemyCount = Mathf.Min(enemies.Count, enemyButtons.Length);

        for (int i = 0; i < playerButtons.Length; i++)
        {
            ConfigurePortrait(
                playerButtons[i],
                i < activePlayerCount ? players[i] : null);
        }

        for (int i = 0; i < enemyButtons.Length; i++)
        {
            ConfigurePortrait(
                enemyButtons[i],
                i < activeEnemyCount ? enemies[i] : null);
        }

        currentPlayerIndex = activePlayerCount > 0 ? 0 : -1;
        plannedActions = new PlannedAction[activePlayerCount];
        ShowCommands();
    }

    // Starts the selection phase for the round. Party choices are collected left-to-right.
    public void BeginRoundPlanning()
    {
        planningOrder.Clear();
        plannedActions = new PlannedAction[activePlayerCount];

        for (int i = 0; i < activePlayerCount; i++)
        {
            BattleCombatant player = i < activePlayers.Count ? activePlayers[i] : null;
            if (player != null && player.Stats != null && player.Stats.currentHP > 0)
                planningOrder.Add(i);
        }

        if (planningOrder.Count == 0)
            return;

        isPlanningRound = true;
        isWaitingForRoundConfirmation = false;
        planningStep = 0;
        currentPlayerIndex = planningOrder[planningStep];
        ClearCurrentActionSelection();
        ShowCommands();
    }

    public IReadOnlyList<PlannedAction> GetPlannedActions()
    {
        List<PlannedAction> result = new List<PlannedAction>();
        foreach (int playerIndex in planningOrder)
        {
            PlannedAction plan = plannedActions[playerIndex];
            if (plan != null)
                result.Add(plan);
        }
        return result;
    }

    // Loads one saved choice into the existing action event so BattleManager can resolve it.
    public void PreparePlannedActionForExecution(PlannedAction plan)
    {
        if (plan == null)
            return;

        currentPlayerIndex = plan.playerIndex;
        SelectedPlayerIndex = plan.playerIndex;
        SelectedActionType = plan.actionType;
        SelectedAction = plan.action;
        currentTargetType = plan.targetType;
        SelectedTargetSide = plan.targetSide;
        SelectedTargetIndex = plan.targetIndex;

        RestoreAllyPortraitLayout();
        isInActionMenu = false;
        isChoosingTarget = false;
        isProcessingAction = true;
        SetOptionButtonsVisible(false);
        SetExpandedInfoVisible(false);
        SetPlayerButtonsVisible(true);
        SetPlayerButtonsInteractable(false);
        SetEnemyButtonsInteractable(false);
        SetCommandButtonsInteractable(false);

        if (plan.targetSide == TargetSide.Enemy && plan.targetIndex >= 0 && plan.targetIndex < enemyButtons.Length)
            ShowArrowAbove(enemyButtons[plan.targetIndex].gameObject);
        else if (plan.targetSide == TargetSide.Player && plan.targetIndex >= 0 && plan.targetIndex < playerButtons.Length)
            ShowArrowAbove(playerButtons[plan.targetIndex].gameObject);
        else if (plan.playerIndex >= 0 && plan.playerIndex < playerButtons.Length)
            ShowArrowAbove(playerButtons[plan.playerIndex].gameObject);
    }

    public void FinishPlannedActionExecution()
    {
        isProcessingAction = false;
        SelectedAction = null;
        SelectedTargetIndex = -1;
        SelectedTargetSide = TargetSide.None;
    }

    // Lets BattleManager show whichever player was selected by the agility queue.
    public void SetCurrentPlayerSlot(int playerIndex)
    {
        if (playerIndex < 0 || playerIndex >= activePlayerCount) return;
        currentPlayerIndex = playerIndex;
        ShowCommands();
    }

    // Locks player controls and points the arrow at the enemy while it acts.
    public void SetCurrentEnemySlot(int enemyIndex)
    {
        if (enemyIndex < 0 || enemyIndex >= activeEnemyCount || enemyButtons[enemyIndex] == null) return;
        RestoreAllyPortraitLayout();
        isInActionMenu = false;
        isChoosingTarget = false;
        isProcessingAction = true;
        SetOptionButtonsVisible(false);
        SetExpandedInfoVisible(false);
        SetPlayerButtonsVisible(true);
        SetPlayerButtonsInteractable(false);
        SetEnemyButtonsInteractable(false);
        SetCommandButtonsInteractable(false);
        HideArrow();
        ShowArrowAbove(enemyButtons[enemyIndex].gameObject);
    }

    // Supplies the current consumables from InventoryManager to the reusable item buttons.
    public void SetItemOptions(ActionOption[] options)
    {
        itemOptions = options ?? new ActionOption[0];
    }

    // Called by BattleManager when the encounter ends through victory, defeat, or escape.
    public void CloseBattleFromManager()
    {
        ResetBattleUI();
        if (battlePhaseParent != null)
            battlePhaseParent.SetActive(false);
        else
            gameObject.SetActive(false);
    }

    private void ConfigurePortrait(
        Button portraitButton,
        BattleCombatant combatant)
    {
        if (portraitButton == null)
            return;

        portraitButton.gameObject.SetActive(combatant != null);

        if (combatant == null)
            return;

        Image portraitImage = portraitButton.GetComponent<Image>();

        if (portraitImage != null)
            portraitImage.sprite = combatant.Portrait;

        BattlePortraitVitalsUI vitals =
            portraitButton.GetComponent<BattlePortraitVitalsUI>();

        if (vitals != null)
            vitals.SetCharacterStats(combatant.Stats);
    }
}
