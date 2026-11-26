using System.Collections;
using System;
using TMPro;
using UnityEngine;

public class DialogueManager : MonoBehaviour
{
    public static DialogueManager Instance { get; private set; }

    [Header("UI References")]
    [SerializeField] private GameObject gameplayUI;
    [SerializeField] private GameObject dialoguePanel;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text dialogueText;

    [Header("Text Settings")]
    [SerializeField] private float typingSpeed = 0.03f;
    [SerializeField] private string playerCharacterName = "Helios";

    private InteractableNPC activeNPC;
    private InteractableNPC.DialogueSection activeSection;
    private string[] currentDialogueLines;
    private string[] currentDialogueSpeakers;
    private Action dialogueFinishedAction;
    private string activeSpeakerName;

    private int currentLine;
    private bool dialogueOpen;
    private bool isTyping;
    private Coroutine typingCoroutine;

    public bool IsDialogueOpen => dialogueOpen;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        dialoguePanel.SetActive(false);
    }

    public void StartDialogue(
        InteractableNPC npc,
        InteractableNPC.DialogueSection section)
    {
        if (dialogueOpen || npc == null || section == null)
            return;

        activeNPC = npc;
        activeSection = section;
        currentDialogueLines = npc.GetDialogueLines(section);
        currentDialogueSpeakers = npc.GetDialogueSpeakers(section, playerCharacterName);
        dialogueFinishedAction = null;
        activeSpeakerName = npc.NPCName;

        if (currentDialogueLines == null ||
            currentDialogueLines.Length == 0)
        {
            activeNPC = null;
            activeSection = null;
            currentDialogueSpeakers = null;
            return;
        }

        currentLine = 0;
        dialogueOpen = true;

        CharacterController.SetMovementLocked(this, true);
        gameplayUI.SetActive(false);
        dialoguePanel.SetActive(true);

        nameText.text = activeSpeakerName;

        ShowCurrentLine();
    }

    // Wait until the previous dialogue panel has fully closed before opening the chained section.
    private IEnumerator StartNextDialogueSectionAfterOneFrame(
        InteractableNPC npc,
        string sectionID)
    {
        yield return null;
        if (npc != null)
            npc.StartDialogueSectionByID(sectionID);
    }

    // Opens the same dialogue panel for doors or other objects without quest dialogue sections.
    public void StartSimpleDialogue(string speakerName, string[] lines, Action onFinished = null)
    {
        if (dialogueOpen || lines == null || lines.Length == 0)
            return;

        activeNPC = null;
        activeSection = null;
        currentDialogueLines = lines;
        currentDialogueSpeakers = new string[lines.Length];
        for (int i = 0; i < currentDialogueSpeakers.Length; i++)
            currentDialogueSpeakers[i] = speakerName;
        dialogueFinishedAction = onFinished;
        activeSpeakerName = string.IsNullOrWhiteSpace(speakerName) ? "" : speakerName;
        currentLine = 0;
        dialogueOpen = true;

        CharacterController.SetMovementLocked(this, true);
        gameplayUI.SetActive(false);
        dialoguePanel.SetActive(true);
        nameText.text = activeSpeakerName;
        ShowCurrentLine();
    }

    // Handles dialogue scene transitions from here so hiding the speaking NPC cannot cancel them.
    public void LoadSceneAfterDialogue(string sceneName, string spawnPointName)
    {
        StartCoroutine(LoadSceneAfterOneFrame(sceneName, spawnPointName));
    }

    private IEnumerator LoadSceneAfterOneFrame(string sceneName, string spawnPointName)
    {
        yield return null;
        Redirector.LoadSceneAtSpawnPoint(sceneName, spawnPointName);
    }

    public void AdvanceDialogue()
    {
        if (!dialogueOpen) return;

        // If text is still typing, show the whole line immediately.
        if (isTyping)
        {
            if (typingCoroutine != null)
                StopCoroutine(typingCoroutine);

            dialogueText.text = GetCurrentLineWithPlayerName();

            typingCoroutine = null;
            isTyping = false;
            return;
        }

        currentLine++;

        if (currentLine >= currentDialogueLines.Length)
        {
            InteractableNPC finishedNPC = activeNPC;
            string nextSectionID = activeSection != null
                ? activeSection.nextDialogueSectionAfterDialogue
                : "";

            if (finishedNPC != null)
                finishedNPC.ApplyDialogueAction(activeSection);

            Action finishedAction = dialogueFinishedAction;
            CloseDialogue();
            finishedAction?.Invoke();

            if (finishedNPC != null && !string.IsNullOrWhiteSpace(nextSectionID))
                StartCoroutine(StartNextDialogueSectionAfterOneFrame(finishedNPC, nextSectionID));

            return;
        }

        ShowCurrentLine();
    }

    private void ShowCurrentLine()
    {
        if (nameText != null)
        {
            nameText.text = currentDialogueSpeakers != null &&
                            currentLine < currentDialogueSpeakers.Length
                ? currentDialogueSpeakers[currentLine]
                : activeSpeakerName;
        }

        typingCoroutine = StartCoroutine(
            TypeLine(GetCurrentLineWithPlayerName())
        );
    }

    private string GetCurrentLineWithPlayerName()
    {
        string line = currentDialogueLines[currentLine];
        string playerName = AuthSession.Username;

        if (string.IsNullOrEmpty(playerName))
            playerName = "Traveler";

        return line.Replace("[playername]", playerName);
    }

    private IEnumerator TypeLine(string line)
    {
        isTyping = true;
        dialogueText.text = "";

        foreach (char letter in line)
        {
            dialogueText.text += letter;
            yield return new WaitForSecondsRealtime(typingSpeed);
        }

        dialogueText.text = line;
        isTyping = false;
        typingCoroutine = null;
    }

    private void CloseDialogue()
    {
        if (typingCoroutine != null)
            StopCoroutine(typingCoroutine);

        typingCoroutine = null;
        isTyping = false;
        dialogueOpen = false;

        activeNPC = null;
        activeSection = null;
        currentDialogueLines = null;
        currentDialogueSpeakers = null;
        dialogueFinishedAction = null;
        activeSpeakerName = null;

        dialoguePanel.SetActive(false);
        gameplayUI.SetActive(true);
        CharacterController.SetMovementLocked(this, false);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}
