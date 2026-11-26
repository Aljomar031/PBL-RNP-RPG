using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Checks the quest, scrolls the story text, and closes the overlay when it passes the screen.
public class QuestStoryCrawl : MonoBehaviour
{
    [Header("Quest Check")]
    [SerializeField] private string requiredQuestID = "Mission two";
    [SerializeField] private string requiredQuestStage;

    [Tooltip("This hidden quest ID remembers that the crawl was already shown in the save.")]
    [SerializeField] private string playedFlagQuestID = "Mission two Reflection Seen";

    [Header("Quest Changes After Crawl")]
    [SerializeField] private string completeQuestAfterCrawl;
    [SerializeField] private string startQuestAfterCrawlID;
    [SerializeField] private string initialStageForStartedQuest;
    [Tooltip("Optional Character ID whose natural mana awakens when this crawl ends.")]
    [SerializeField] private string characterIDToAwakenMana;

    [Header("Scroller Objects")]
    [SerializeField] private GameObject crawlOverlay;
    [SerializeField] private RectTransform viewport;
    [SerializeField] private TMP_Text crawlText;
    [TextArea(8, 25)]
    [SerializeField] private string crawlStoryText;

    [Header("Scroll Speed")]
    [SerializeField, Min(0f)] private float scrollSpeed = 25f;
    [SerializeField, Min(1f)] private float holdSpeedMultiplier = 3f;
    [SerializeField, Min(0f)] private float bottomPadding = 160f;

    [Header("Optional next-day scene transition")]
    [SerializeField] private string nextSceneName;
    [SerializeField] private string nextSpawnPointName;

    private bool isPlaying;
    private bool isReadyToScroll;
    private bool isReadyToCheckQuest;

    private void Start()
    {
        // If this scene does not already have a scroller panel, build a basic one under this Canvas.
        if (crawlOverlay == null || viewport == null || crawlText == null)
            BuildScrollerUI();

        if (crawlOverlay != null)
            crawlOverlay.SetActive(false);

        if (crawlOverlay == null || viewport == null || crawlText == null)
            Debug.LogWarning("QuestStoryCrawl needs its overlay, viewport, and TMP text references.", this);

        StartCoroutine(WaitForLoadedQuestData());
    }

    private void Update()
    {
        if (!isReadyToCheckQuest)
            return;

        if (!isPlaying)
        {
            CheckIfCrawlShouldStart();
            return;
        }

        if (!isReadyToScroll)
            return;

        float speed = scrollSpeed;
        if (Input.GetMouseButton(0) || Input.touchCount > 0)
            speed *= holdSpeedMultiplier;

        crawlText.rectTransform.anchoredPosition +=
            Vector2.up * speed * Time.unscaledDeltaTime;

        if (HasScrolledPastViewport())
            FinishCrawl();
    }

    // Wait until the loaded quest data is restored before deciding whether to play.
    private IEnumerator WaitForLoadedQuestData()
    {
        while (SupabaseCloudSave.Instance != null &&
               SupabaseCloudSave.Instance.IsRestoringSaveData)
        {
            yield return null;
        }

        // Let the scene finish its first frame before checking persistent managers.
        yield return null;

        isReadyToCheckQuest = true;
        CheckIfCrawlShouldStart();
    }

    // The Manager stores quest progress in the save, so no separate GameState flag is needed.
    private void CheckIfCrawlShouldStart()
    {
        if (QuestManager.Instance == null)
        {
            return;
        }

        // A stage name checks for an active quest stage; without one, use the old completed-quest check.
        bool questConditionMet = string.IsNullOrWhiteSpace(requiredQuestID);
        if (!questConditionMet && !string.IsNullOrWhiteSpace(requiredQuestStage))
        {
            questConditionMet =
                QuestManager.Instance.GetQuestStatus(requiredQuestID) == QuestManager.QuestStatus.Active &&
                QuestManager.Instance.GetQuestStage(requiredQuestID) == requiredQuestStage;
        }
        else if (!questConditionMet)
        {
            questConditionMet = QuestManager.Instance.IsQuestCompleted(requiredQuestID);
        }

        bool alreadyPlayed = !string.IsNullOrWhiteSpace(playedFlagQuestID) &&
            QuestManager.Instance.IsQuestCompleted(playedFlagQuestID);

        if (!questConditionMet)
            return;

        // If an earlier build saved the crawl as seen but missed its quest handoff,
        // replay it once while the next story quest is still unstarted.
        bool nextQuestStillNeedsToStart =
            !string.IsNullOrWhiteSpace(startQuestAfterCrawlID) &&
            QuestManager.Instance.GetQuestStatus(startQuestAfterCrawlID) ==
                QuestManager.QuestStatus.NotStarted;

        if (alreadyPlayed && !nextQuestStillNeedsToStart)
        {
            ApplyCrawlCompletionEffects();
            CharacterController.SetMovementLocked(this, false);
            return;
        }

        if (crawlOverlay == null || viewport == null || crawlText == null)
            return;

        // Multiple crawls can reuse the same overlay, so each one loads its own text when it starts.
        if (!string.IsNullOrWhiteSpace(crawlStoryText))
            crawlText.text = crawlStoryText;

        if (!string.IsNullOrWhiteSpace(playedFlagQuestID) &&
            QuestManager.Instance.GetQuestStatus(playedFlagQuestID) ==
            QuestManager.QuestStatus.NotStarted)
        {
            QuestManager.Instance.StartQuest(playedFlagQuestID);
        }

        Debug.Log("Story crawl started: " + playedFlagQuestID, this);
        isPlaying = true;
        CharacterController.SetMovementLocked(this, true);
        crawlOverlay.SetActive(true);
        StartCoroutine(PrepareCrawl());
    }

    // Waits one frame so TMP can calculate the full height of the story text.
    private IEnumerator PrepareCrawl()
    {
        yield return null;

        crawlText.ForceMeshUpdate();
        RectTransform textRect = crawlText.rectTransform;
        float textHeight = crawlText.preferredHeight + bottomPadding;
        textRect.SetSizeWithCurrentAnchors(
            RectTransform.Axis.Vertical,
            Mathf.Max(textHeight, viewport.rect.height));

        // Start the full text just below the black panel.
        Vector2 position = textRect.anchoredPosition;
        position.y = -viewport.rect.height * 0.5f - textRect.rect.height * 0.5f;
        textRect.anchoredPosition = position;

        isReadyToScroll = true;
    }

    // Checks if the bottom of the text has moved above the top edge of the panel.
    private bool HasScrolledPastViewport()
    {
        Vector3[] corners = new Vector3[4];
        crawlText.rectTransform.GetWorldCorners(corners);
        float textBottomY = viewport.InverseTransformPoint(corners[0]).y;
        return textBottomY >= viewport.rect.yMax;
    }

    // Save the one-time flag and move the story quests forward before loading the next scene.
    private void FinishCrawl()
    {
        isPlaying = false;
        isReadyToScroll = false;
        crawlOverlay.SetActive(false);
        CharacterController.SetMovementLocked(this, false);
        Debug.Log("Story crawl finished: " + playedFlagQuestID, this);

        ApplyCrawlCompletionEffects();

        // An assigned destination lets a story crawl end by loading at a named spawn point.
        if (!string.IsNullOrWhiteSpace(nextSceneName) &&
            !string.IsNullOrWhiteSpace(nextSpawnPointName))
        {
            Debug.Log("Story crawl loading " + nextSceneName + " at " + nextSpawnPointName, this);
            Redirector.LoadSceneAtSpawnPoint(nextSceneName, nextSpawnPointName);
        }
    }

    // Apply quest changes and the awakening whether the crawl played now or was already seen.
    private void ApplyCrawlCompletionEffects()
    {
        if (QuestManager.Instance != null)
        {
            if (!string.IsNullOrWhiteSpace(playedFlagQuestID) &&
                QuestManager.Instance.GetQuestStatus(playedFlagQuestID) == QuestManager.QuestStatus.Active)
            {
                QuestManager.Instance.CompleteQuest(playedFlagQuestID);
            }

            if (!string.IsNullOrWhiteSpace(completeQuestAfterCrawl) &&
                QuestManager.Instance.GetQuestStatus(completeQuestAfterCrawl) == QuestManager.QuestStatus.Active)
            {
                QuestManager.Instance.CompleteQuest(completeQuestAfterCrawl);
            }

            if (!string.IsNullOrWhiteSpace(startQuestAfterCrawlID))
            {
                QuestManager.Instance.StartQuest(
                    startQuestAfterCrawlID,
                    initialStageForStartedQuest);
            }
        }

        if (string.IsNullOrWhiteSpace(characterIDToAwakenMana))
            return;

        BattleCombatant[] combatants = FindObjectsByType<BattleCombatant>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (BattleCombatant combatant in combatants)
        {
            if (combatant == null || combatant.Stats == null ||
                !string.Equals(
                    combatant.CharacterId,
                    characterIDToAwakenMana,
                    System.StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            combatant.Stats.TriggerAct3Awakening();

            if (GameStateManager.Instance != null)
                GameStateManager.Instance.CapturePartyProgress();

            if (SupabaseCloudSave.Instance != null)
                SupabaseCloudSave.Instance.RequestAutoSave();

            return;
        }

        Debug.LogWarning(
            "Could not awaken mana because the character was not found: " +
            characterIDToAwakenMana,
            this);
    }

    // Make a simple full-screen black scroller if the scene has not made one in its Canvas yet.
    private void BuildScrollerUI()
    {
        GameObject overlayObject = new GameObject(
            "Story Crawl Overlay",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(RectMask2D));

        overlayObject.layer = gameObject.layer;
        overlayObject.transform.SetParent(transform, false);
        overlayObject.transform.SetAsLastSibling();

        RectTransform overlayRect = overlayObject.GetComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;

        Image background = overlayObject.GetComponent<Image>();
        background.color = Color.black;
        background.raycastTarget = true;

        GameObject textObject = new GameObject(
            "Story Crawl Text",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));

        textObject.layer = gameObject.layer;
        textObject.transform.SetParent(overlayObject.transform, false);

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0.1f, 0.5f);
        textRect.anchorMax = new Vector2(0.9f, 0.5f);
        textRect.pivot = new Vector2(0.5f, 0.5f);
        textRect.sizeDelta = new Vector2(0f, 720f);

        crawlText = textObject.GetComponent<TextMeshProUGUI>();
        crawlText.text = crawlStoryText;
        crawlText.color = Color.white;
        crawlText.fontSize = 34f;
        crawlText.alignment = TextAlignmentOptions.Center;
        crawlText.verticalAlignment = VerticalAlignmentOptions.Top;
        crawlText.enableWordWrapping = true;
        crawlText.margin = new Vector4(40f, 35f, 40f, 35f);

        if (crawlText.font == null)
        {
            TMP_Text[] sceneTexts = FindObjectsByType<TMP_Text>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

            foreach (TMP_Text sceneText in sceneTexts)
            {
                if (sceneText != null && sceneText.font != null)
                {
                    crawlText.font = sceneText.font;
                    break;
                }
            }
        }

        crawlOverlay = overlayObject;
        viewport = overlayRect;
    }
}
