using System.Collections;
using System.Collections.Generic;
using Action = System.Action;
using UnityEngine;
using UnityEngine.SceneManagement;
using Revitalization.Combat;
using Revitalization.Items;

public enum BattleQuestAction
{
    None,
    StartQuest,
    SetQuestStage,
    CompleteQuest
}

[System.Serializable]
public class BattleQuestProgression
{
    public bool enabled;
    public BattleQuestAction action = BattleQuestAction.None;
    public string questID;
    public string requiredCurrentStage;
    public string nextStage;
    public string initialStage;
}

// Runs battles, schedules turns by Agility, and connects actions to the party inventory.
public class BattleManager : MonoBehaviour
{
    private enum EnemyPoolSource
    {
        Array,
        ParentObject
    }

    public static bool IsBattleActive { get; private set; }
    [SerializeField] private BattleUIFlow battleUI;
    [SerializeField] private BattleCombatant[] partyMembers;
    [Header("Random Enemy Pool")]
    [SerializeField] private EnemyPoolSource enemyPoolSource = EnemyPoolSource.Array;
    [SerializeField] private BattleCombatant[] randomEnemyPool;
    [SerializeField] private Transform randomEnemyParent;
    [SerializeField] private InventoryManager partyInventory;
    [SerializeField] private LootDropCollector lootDropCollector;
    [SerializeField] private EncounterLootBundle victoryRewards = new EncounterLootBundle();
    [SerializeField] private bool isBossBattle;
    [SerializeField] private GameObject defeatOverlay;
    [SerializeField] private string mainMenuSceneName = "Main_Menu";

    [Header("Battle pacing")]
    [SerializeField, Min(0f)] private float turnDelaySeconds = 1f;

    [Header("Enemy skill schedule")]
    [SerializeField, Min(1)] private int enemySkillEveryNRounds = 4;

    private readonly List<BattleCombatant> currentEnemies = new List<BattleCombatant>();
    private readonly List<BattleCombatant> currentParty = new List<BattleCombatant>();
    private readonly Dictionary<BattleCombatant, int> gunReloadCounts = new Dictionary<BattleCombatant, int>();
    private readonly Dictionary<BattleCombatant, int> nextEnemySkillIndex =
        new Dictionary<BattleCombatant, int>();
    private readonly AgilityPriorityQueue turnQueue = new AgilityPriorityQueue();

    private float currentTurnTime;
    private long scheduleOrder;
    private int currentBattleRound;
    private bool battleEnded;
    private bool uiEventsConnected;
    private bool scriptedLossEncounter;
    private Action scriptedLossAction;
    private int? encounterXPRewardOverride;
    private BattleQuestProgression encounterQuestProgression;
    private EncounterLootBundle encounterLootOverride;
    private BattleCombatant[] encounterPartyOverride;

    public IReadOnlyList<BattleCombatant> PartyMembers => currentParty;
    public IReadOnlyList<BattleCombatant> CurrentEnemies => currentEnemies;

    // Starts a story battle that should continue the story instead of showing Defeat.
    public void StartScriptedLossBattle(BattleCombatant[] enemies, Action onLoss)
    {
        StartFixedBattle(
            true,
            enemies,
            null,
            null,
            true,
            onLoss);
    }

    private struct TurnEntry
    {
        public BattleCombatant combatant;
        public bool isPlayer;
        public float actionTime;
        public long order;
        public BattleUIFlow.PlannedAction plannedAction;
    }

    // A small binary min-heap: the battler with the earliest next action is dequeued first.
    private class AgilityPriorityQueue
    {
        private readonly List<TurnEntry> heap = new List<TurnEntry>();
        public int Count => heap.Count;

        public void Clear() => heap.Clear();

        public void Enqueue(TurnEntry entry)
        {
            heap.Add(entry);
            int child = heap.Count - 1;
            while (child > 0)
            {
                int parent = (child - 1) / 2;
                if (!ComesBefore(heap[child], heap[parent])) break;
                Swap(child, parent);
                child = parent;
            }
        }

        public bool Remove(BattleCombatant combatant)
        {
            int index = heap.FindIndex(entry => entry.combatant == combatant);
            if (index < 0) return false;

            int last = heap.Count - 1;
            if (index == last)
            {
                heap.RemoveAt(last);
                return true;
            }

            heap[index] = heap[last];
            heap.RemoveAt(last);
            while (index > 0)
            {
                int parent = (index - 1) / 2;
                if (!ComesBefore(heap[index], heap[parent])) break;
                Swap(index, parent);
                index = parent;
            }
            while (true)
            {
                int left = index * 2 + 1;
                int right = left + 1;
                int earliest = index;
                if (left < heap.Count && ComesBefore(heap[left], heap[earliest])) earliest = left;
                if (right < heap.Count && ComesBefore(heap[right], heap[earliest])) earliest = right;
                if (earliest == index) break;
                Swap(index, earliest);
                index = earliest;
            }
            return true;
        }

        public TurnEntry Dequeue()
        {
            TurnEntry first = heap[0];
            int last = heap.Count - 1;
            heap[0] = heap[last];
            heap.RemoveAt(last);

            int parent = 0;
            while (true)
            {
                int left = parent * 2 + 1;
                int right = left + 1;
                int earliest = parent;
                if (left < heap.Count && ComesBefore(heap[left], heap[earliest])) earliest = left;
                if (right < heap.Count && ComesBefore(heap[right], heap[earliest])) earliest = right;
                if (earliest == parent) break;
                Swap(parent, earliest);
                parent = earliest;
            }
            return first;
        }

        private bool ComesBefore(TurnEntry a, TurnEntry b)
        {
            if (a.actionTime != b.actionTime) return a.actionTime < b.actionTime;
            return a.order < b.order;
        }

        private void Swap(int a, int b)
        {
            TurnEntry temp = heap[a];
            heap[a] = heap[b];
            heap[b] = temp;
        }
    }

    private void Awake()
    {
        if (battleUI == null)
            battleUI = FindFirstObjectByType<BattleUIFlow>(FindObjectsInactive.Include);
        if (partyInventory == null)
            partyInventory = FindFirstObjectByType<InventoryManager>();
        if (lootDropCollector == null)
            lootDropCollector = GetComponent<LootDropCollector>();
        if (lootDropCollector == null)
            lootDropCollector = FindFirstObjectByType<LootDropCollector>();

        if (lootDropCollector != null && partyInventory != null)
            lootDropCollector.SetPartyInventory(partyInventory);
    }

    // Starts a normal fixed encounter. Use StartBossBattle for bosses.
    public void StartBattle(params BattleCombatant[] enemies)
    {
        StartFixedBattle(isBossBattle, enemies);
    }

    // Starts a fixed encounter with XP set by its trigger instead of the Inspector default.
    public void StartBattleWithExperience(int xpReward, params BattleCombatant[] enemies)
    {
        StartFixedBattle(isBossBattle, enemies, Mathf.Max(0, xpReward));
    }

    public void StartBossBattle(params BattleCombatant[] enemies)
    {
        StartFixedBattle(true, enemies);
    }

    // Starts a boss encounter with XP set by its trigger instead of the Inspector default.
    public void StartBossBattleWithExperience(int xpReward, params BattleCombatant[] enemies)
    {
        StartFixedBattle(true, enemies, Mathf.Max(0, xpReward));
    }

    // Lets a battle trigger attach quest progress that should happen only after victory.
    public void StartTriggeredBattle(
        bool bossBattle,
        bool overrideXPReward,
        int xpReward,
        BattleQuestProgression questProgression,
        params BattleCombatant[] enemies)
    {
        StartFixedBattle(
            bossBattle,
            enemies,
            overrideXPReward ? Mathf.Max(0, xpReward) : (int?)null,
            questProgression);
    }

    // Allows a fixed encounter to use its own reward bundle, or fall back to this manager's default.
    public void StartTriggeredBattleWithRewards(
        bool bossBattle,
        bool overrideXPReward,
        int xpReward,
        BattleQuestProgression questProgression,
        EncounterLootBundle rewardOverride,
            BattleCombatant[] partyRosterOverride,
            params BattleCombatant[] enemies)
    {
        StartFixedBattle(
            bossBattle,
            enemies,
            overrideXPReward ? Mathf.Max(0, xpReward) : (int?)null,
            questProgression,
            rewardOverride: rewardOverride,
            partyRosterOverride: partyRosterOverride);
    }

    private void StartFixedBattle(
        bool bossBattle,
        BattleCombatant[] enemies,
        int? xpRewardOverride = null,
        BattleQuestProgression questProgression = null,
        bool isScriptedLoss = false,
        Action onScriptedLoss = null,
        EncounterLootBundle rewardOverride = null,
        BattleCombatant[] partyRosterOverride = null)
    {
        if (IsBattleActive)
        {
            Debug.LogWarning("[BattleManager] Ignored a new encounter because one is already active.");
            return;
        }
        isBossBattle = bossBattle;
        encounterXPRewardOverride = xpRewardOverride;
        encounterQuestProgression = questProgression;
        encounterLootOverride = rewardOverride;
        encounterPartyOverride = partyRosterOverride != null && partyRosterOverride.Length > 0
            ? partyRosterOverride
            : null;
        scriptedLossEncounter = isScriptedLoss;
        scriptedLossAction = onScriptedLoss;
        currentEnemies.Clear();
        if (enemies != null)
        {
            foreach (BattleCombatant enemy in enemies)
                if (IsValid(enemy) && currentEnemies.Count < 4) currentEnemies.Add(enemy);
        }
        BeginBattle();
    }

    // Chooses a random group from the Inspector pool without duplicates.
    public void StartRandomBattle(int minimumEnemies = 1, int maximumEnemies = 2)
    {
        StartRandomBattleInternal(minimumEnemies, maximumEnemies, null, null);
    }

    // Starts a random encounter with XP set by its area trigger.
    public void StartRandomBattleWithExperience(
        int minimumEnemies,
        int maximumEnemies,
        int xpReward)
    {
        StartRandomBattleInternal(
            minimumEnemies,
            maximumEnemies,
            Mathf.Max(0, xpReward),
            null);
    }

    // Lets a random encounter advance a quest only if that encounter is won.
    public void StartRandomBattleWithQuestProgression(
        int minimumEnemies,
        int maximumEnemies,
        bool overrideXPReward,
        int xpReward,
        BattleQuestProgression questProgression)
    {
        StartRandomBattleInternal(
            minimumEnemies,
            maximumEnemies,
            overrideXPReward ? Mathf.Max(0, xpReward) : (int?)null,
            questProgression);
    }

    private void StartRandomBattleInternal(
        int minimumEnemies,
        int maximumEnemies,
        int? xpRewardOverride,
        BattleQuestProgression questProgression)
    {
        if (IsBattleActive)
        {
            Debug.LogWarning("[BattleManager] Ignored a new encounter because one is already active.");
            return;
        }

        List<BattleCombatant> available = new List<BattleCombatant>();

        if (enemyPoolSource == EnemyPoolSource.Array)
        {
            if (randomEnemyPool != null)
            {
                foreach (BattleCombatant enemy in randomEnemyPool)
                    AddEnemyToPool(available, enemy);
            }
        }
        else if (randomEnemyParent != null)
        {
            BattleCombatant[] childEnemies =
                randomEnemyParent.GetComponentsInChildren<BattleCombatant>(true);

            foreach (BattleCombatant enemy in childEnemies)
                AddEnemyToPool(available, enemy);
        }

        if (available.Count == 0)
        {
            Debug.LogWarning("[BattleManager] Random enemy pool is empty.");
            return;
        }

        int min = Mathf.Clamp(minimumEnemies, 1, available.Count);
        int max = Mathf.Clamp(maximumEnemies, min, available.Count);
        currentEnemies.Clear();
        int count = Random.Range(min, max + 1);
        for (int i = 0; i < count; i++)
        {
            int choice = Random.Range(0, available.Count);
            currentEnemies.Add(available[choice]);
            available.RemoveAt(choice);
        }

        isBossBattle = false;
        encounterXPRewardOverride = xpRewardOverride;
        encounterQuestProgression = questProgression;
        encounterLootOverride = null;
        BeginBattle();
    }

    private void AddEnemyToPool(List<BattleCombatant> pool, BattleCombatant enemy)
    {
        if (IsValid(enemy) && !pool.Contains(enemy))
            pool.Add(enemy);
    }

    private void BeginBattle()
    {
        if (currentEnemies.Count == 0)
        {
            Debug.LogWarning("[BattleManager] No valid enemies were provided.");
            return;
        }
        if (battleUI == null)
        {
            Debug.LogError("[BattleManager] Assign Battle UI in the Inspector.");
            return;
        }

        // Enemy GameObjects are reused from the pool, so restore them for this encounter.
        foreach (BattleCombatant enemy in currentEnemies)
        {
            if (!IsValid(enemy))
                continue;

            enemy.Stats.InitializeVitals();

            if (enemy.Stats.activeEffects != null)
                enemy.Stats.activeEffects.Clear();

            if (enemy.Stats.activeStatBuffs != null)
                enemy.Stats.activeStatBuffs.Clear();
        }

        currentParty.Clear();
        BattleCombatant[] partyToUse = encounterPartyOverride ?? partyMembers;
        if (partyToUse != null)
            foreach (BattleCombatant member in partyToUse)
                if (IsValid(member) && member.UnlockedForParty) currentParty.Add(member);

        if (currentParty.Count == 0)
        {
            Debug.LogError("[BattleManager] The party has no unlocked members.");
            return;
        }

        battleEnded = false;
        IsBattleActive = true;
        currentBattleRound = 0;
        currentTurnTime = 0f;
        scheduleOrder = 0;
        gunReloadCounts.Clear();
        nextEnemySkillIndex.Clear();
        turnQueue.Clear();
        CharacterController.SetMovementLocked(this, true);
        battleUI.gameObject.SetActive(true);
        ConnectBattleUIEvents();
        battleUI.ConfigureRoster(currentParty, currentEnemies);
        RefreshItemOptions();
        battleUI.BeginRoundPlanning();
    }

    // Connect after the inactive battle panel is enabled, so its UnityEvents are ready.
    private void ConnectBattleUIEvents()
    {
        if (uiEventsConnected || battleUI == null) return;
        if (battleUI.onActionConfirmed == null) battleUI.onActionConfirmed = new UnityEngine.Events.UnityEvent();
        if (battleUI.onRunConfirmed == null) battleUI.onRunConfirmed = new UnityEngine.Events.UnityEvent();
        if (battleUI.onItemMenuRequested == null) battleUI.onItemMenuRequested = new UnityEngine.Events.UnityEvent();
        if (battleUI.onStartRoundConfirmed == null) battleUI.onStartRoundConfirmed = new UnityEngine.Events.UnityEvent();
        battleUI.onActionConfirmed.AddListener(ResolveSelectedAction);
        battleUI.onRunConfirmed.AddListener(HandleEscape);
        battleUI.onItemMenuRequested.AddListener(RefreshItemOptions);
        battleUI.onStartRoundConfirmed.AddListener(BeginRoundExecution);
        uiEventsConnected = true;
    }

    private bool IsValid(BattleCombatant combatant)
    {
        return combatant != null && combatant.Stats != null && combatant.Actions != null;
    }

    private bool IsAlive(BattleCombatant combatant)
    {
        return combatant != null && combatant.Stats != null && combatant.Stats.currentHP > 0;
    }

    // Builds one round of planned player actions and enemy turns, then the agility queue sorts them.
    private void BeginRoundExecution()
    {
        if (battleEnded || battleUI == null)
            return;

        currentBattleRound++;
        turnQueue.Clear();
        currentTurnTime = 0f;
        scheduleOrder = 0;

        foreach (BattleUIFlow.PlannedAction plan in battleUI.GetPlannedActions())
        {
            if (plan == null || plan.playerIndex < 0 || plan.playerIndex >= currentParty.Count)
                continue;

            BattleCombatant player = currentParty[plan.playerIndex];
            if (!IsAlive(player))
                continue;

            float recovery = plan.action != null && plan.action.moveData != null
                ? Mathf.Max(0.1f, plan.action.moveData.recoveryMultiplier)
                : 1f;
            EnqueueRoundTurn(player, true, recovery, plan);
        }

        foreach (BattleCombatant enemy in currentEnemies)
            EnqueueRoundTurn(enemy, false, 1f, null);

        StartNextTurn();
    }

    private void EnqueueRoundTurn(
        BattleCombatant combatant,
        bool isPlayer,
        float recoveryMultiplier,
        BattleUIFlow.PlannedAction plan)
    {
        if (!IsAlive(combatant))
            return;

        float actionTime = 100f / Mathf.Max(1, combatant.Stats.GetTotalSpeed());
        actionTime *= Mathf.Max(0.1f, recoveryMultiplier);
        turnQueue.Enqueue(new TurnEntry
        {
            combatant = combatant,
            isPlayer = isPlayer,
            actionTime = actionTime,
            order = scheduleOrder++,
            plannedAction = plan
        });
    }

    // Pulls the next living battler from the agility priority queue.
    private void StartNextTurn()
    {
        if (battleEnded) return;
        if (CheckBattleEnd()) return;
        if (turnQueue.Count == 0)
        {
            battleUI.BeginRoundPlanning();
            return;
        }

        TurnEntry next = turnQueue.Dequeue();
        currentTurnTime = next.actionTime;
        if (!IsAlive(next.combatant))
        {
            StartNextTurn();
            return;
        }

        bool stunned = ConsumeStun(next.combatant.Stats);
        next.combatant.Stats.ProcessTurnEnd();
        if (!IsAlive(next.combatant))
        {
            CheckBattleEnd();
            if (!battleEnded) StartNextTurn();
            return;
        }
        if (stunned)
        {
            Debug.Log(next.combatant.Stats.characterName + " is stunned and loses this turn.");
            StartCoroutine(ContinueAfterTurnDelay());
            return;
        }

        if (next.isPlayer)
        {
            battleUI.PreparePlannedActionForExecution(next.plannedAction);
            battleUI.onActionConfirmed?.Invoke();
            if (!battleEnded && !CheckBattleEnd())
            {
                battleUI.FinishPlannedActionExecution();
                StartCoroutine(ContinueAfterTurnDelay());
            }
        }
        else
        {
            int enemySlot = currentEnemies.IndexOf(next.combatant);
            battleUI.SetCurrentEnemySlot(enemySlot);
            StartCoroutine(ExecuteEnemyTurn(next.combatant));
        }
    }

    private void ResolveSelectedAction()
    {
        if (battleEnded || battleUI == null) return;
        int playerIndex = battleUI.SelectedPlayerIndex;
        if (playerIndex < 0 || playerIndex >= currentParty.Count) return;
        BattleCombatant actor = currentParty[playerIndex];
        if (!IsAlive(actor)) return;

        BattleCombatant.MoveData move = battleUI.SelectedAction != null ? battleUI.SelectedAction.moveData : null;
        if (battleUI.SelectedActionType == BattleUIFlow.ActionType.Skill && move != null)
        {
            int manaCost = Mathf.Max(0, move.manaCost);
            if (!actor.Stats.TrySpendMana(manaCost))
            {
                Debug.Log(actor.Stats.characterName + " does not have enough MP for " + move.moveName + ".");
                return;
            }
        }

        if (battleUI.SelectedActionType == BattleUIFlow.ActionType.Item)
            UseSelectedItem(actor);
        else
            UseSelectedMove(actor, move);

    }

    // Leaves a short pause after each player action so the next turn is readable.
    private IEnumerator ContinueAfterTurnDelay()
    {
        if (turnDelaySeconds > 0f)
            yield return new WaitForSecondsRealtime(turnDelaySeconds);

        StartNextTurn();
    }

    private void UseSelectedMove(BattleCombatant actor, BattleCombatant.MoveData move)
    {
        if (move == null)
        {
            Debug.LogWarning("[BattleManager] This action has no move data.");
            return;
        }
        if (move.effect == BattleCombatant.MoveEffect.Reload)
        {
            int reloads = gunReloadCounts.ContainsKey(actor) ? gunReloadCounts[actor] : 0;
            if (reloads < 5) gunReloadCounts[actor] = reloads + 1;
            Debug.Log(actor.Stats.characterName + " reloaded. Gun damage reduction: " + gunReloadCounts[actor] + "/5.");
            return;
        }

        List<BattleCombatant> targets = GetSelectedTargets(move.targetType);
        ExecuteMoveOnTargets(actor, move, targets);
    }

    // Runs the move's effect against the targets chosen for a player or enemy action.
    private void ExecuteMoveOnTargets(
        BattleCombatant actor,
        BattleCombatant.MoveData move,
        List<BattleCombatant> targets)
    {
        if (actor == null || move == null || targets == null)
            return;

        if (move.effect == BattleCombatant.MoveEffect.Reload)
        {
            int reloads = gunReloadCounts.ContainsKey(actor) ? gunReloadCounts[actor] : 0;
            if (reloads < 5) gunReloadCounts[actor] = reloads + 1;
            Debug.Log(actor.Stats.characterName + " reloaded. Gun damage reduction: " + gunReloadCounts[actor] + "/5.");
            return;
        }

        foreach (BattleCombatant target in targets)
        {
            if (!IsAlive(target)) continue;
            if (move.effect == BattleCombatant.MoveEffect.Heal || move.effect == BattleCombatant.MoveEffect.HealAndCleanse)
            {
                int heal = Mathf.RoundToInt(target.Stats.GetMaxHP() * move.healMaxHpPercent);
                target.Stats.Heal(heal);
                if (move.effect == BattleCombatant.MoveEffect.HealAndCleanse && target.Stats.activeEffects.Count > 0)
                    target.Stats.activeEffects.RemoveAt(0);
                continue;
            }
            if (move.effect == BattleCombatant.MoveEffect.ApplyStatus)
            {
                TryApplyMoveStatus(actor, target, move);
                continue;
            }

            for (int hit = 0; hit < Mathf.Max(1, move.hitCount); hit++)
            {
                foreach (BattleCombatant.DamagePart part in move.damageParts)
                {
                    float scaling = part.scalingPercent;
                    if (move.moveId == "gun" && gunReloadCounts.TryGetValue(actor, out int reductions))
                        scaling *= Mathf.Pow(0.75f, reductions);
                    actor.Actions.ExecuteSkillAttack(target.Stats, scaling, part.damageType);
                }
                if (target.Stats.currentHP <= 0) break;
            }
            if (move.statusChance > 0f && !string.IsNullOrWhiteSpace(move.statusName))
                TryApplyMoveStatus(actor, target, move);
        }
    }

    private List<BattleCombatant> GetSelectedTargets(BattleUIFlow.TargetType type)
    {
        List<BattleCombatant> targets = new List<BattleCombatant>();
        if (type == BattleUIFlow.TargetType.AllEnemies) targets.AddRange(currentEnemies);
        else if (type == BattleUIFlow.TargetType.AllAllies) targets.AddRange(currentParty);
        else if (type == BattleUIFlow.TargetType.SingleEnemy && battleUI.SelectedTargetIndex >= 0 && battleUI.SelectedTargetIndex < currentEnemies.Count)
            targets.Add(currentEnemies[battleUI.SelectedTargetIndex]);
        else if (type == BattleUIFlow.TargetType.SingleAlly && battleUI.SelectedTargetIndex >= 0 && battleUI.SelectedTargetIndex < currentParty.Count)
            targets.Add(currentParty[battleUI.SelectedTargetIndex]);
        else if (type == BattleUIFlow.TargetType.Self && battleUI.SelectedPlayerIndex < currentParty.Count)
            targets.Add(currentParty[battleUI.SelectedPlayerIndex]);
        return targets;
    }

    // Enemy moves target the player's party for AllEnemies, like enemies are the acting side.
    private List<BattleCombatant> GetEnemyMoveTargets(
        BattleCombatant enemy,
        BattleUIFlow.TargetType type)
    {
        List<BattleCombatant> targets = new List<BattleCombatant>();

        if (type == BattleUIFlow.TargetType.AllEnemies)
        {
            foreach (BattleCombatant player in currentParty)
                if (IsAlive(player)) targets.Add(player);
        }
        else if (type == BattleUIFlow.TargetType.AllAllies)
        {
            foreach (BattleCombatant ally in currentEnemies)
                if (IsAlive(ally)) targets.Add(ally);
        }
        else if (type == BattleUIFlow.TargetType.SingleEnemy)
        {
            BattleCombatant target = ChooseEnemyTarget();
            if (IsAlive(target)) targets.Add(target);
        }
        else if (type == BattleUIFlow.TargetType.SingleAlly)
        {
            List<BattleCombatant> livingAllies = new List<BattleCombatant>();
            foreach (BattleCombatant ally in currentEnemies)
                if (IsAlive(ally)) livingAllies.Add(ally);

            if (livingAllies.Count > 0)
                targets.Add(livingAllies[Random.Range(0, livingAllies.Count)]);
        }
        else if (type == BattleUIFlow.TargetType.Self && IsAlive(enemy))
        {
            targets.Add(enemy);
        }

        return targets;
    }

    private void TryApplyMoveStatus(BattleCombatant actor, BattleCombatant target, BattleCombatant.MoveData move)
    {
        if (Random.value > move.statusChance) return;
        if (move.statusDamageScalingPercent > 0f)
        {
            actor.Actions.ExecuteStatusEffectApplication(target.Stats, move.statusName,
                move.statusDamageScalingPercent, move.statusDamageType, move.statusDurationTurns);
        }
        else
        {
            DamagePayload noDamage = new DamagePayload(0, DamageType.Pure, attacker: actor.gameObject);
            target.Stats.ApplyStatusEffect(new StatusEffect(move.statusName, noDamage, 0f, move.statusDurationTurns));
        }
    }

    private void UseSelectedItem(BattleCombatant actor)
    {
        BattleUIFlow.ActionOption option = battleUI.SelectedAction;
        if (partyInventory == null || option == null || option.consumable == null)
        {
            Debug.LogWarning("[BattleManager] No usable consumable was selected.");
            return;
        }

        int slotIndex = FindConsumableSlot(option);
        if (slotIndex < 0)
        {
            Debug.LogWarning("[BattleManager] " + option.consumable.consumableName + " is no longer available.");
            return;
        }

        BattleCombatant target = actor;
        if (battleUI.SelectedTargetSide == BattleUIFlow.TargetSide.Enemy && battleUI.SelectedTargetIndex >= 0 && battleUI.SelectedTargetIndex < currentEnemies.Count)
            target = currentEnemies[battleUI.SelectedTargetIndex];
        else if (battleUI.SelectedTargetSide == BattleUIFlow.TargetSide.Player && battleUI.SelectedTargetIndex >= 0 && battleUI.SelectedTargetIndex < currentParty.Count)
            target = currentParty[battleUI.SelectedTargetIndex];

        if (partyInventory.UseConsumable(slotIndex, actor.Stats, target.Stats,
            true, isBossBattle, out bool triggeredFlee))
        {
            if (triggeredFlee)
            {
                Debug.Log("Smoke Bomb: escaped from the non-boss battle.");
            HandleEscape();
                return;
            }
        // A speed change from an item affects initiative when the next round is queued.
            RefreshItemOptions();
        }
    }

    // Earlier planned items can remove inventory slots, so look up the item again before using it.
    private int FindConsumableSlot(BattleUIFlow.ActionOption option)
    {
        if (partyInventory == null || option == null || option.consumable == null)
            return -1;

        int oldIndex = option.inventorySlotIndex;
        if (oldIndex >= 0 && oldIndex < partyInventory.Slots.Count)
        {
            InventorySlot oldSlot = partyInventory.Slots[oldIndex];
            if (oldSlot != null && oldSlot.consumableItem == option.consumable && oldSlot.quantity > 0)
                return oldIndex;
        }

        for (int i = 0; i < partyInventory.Slots.Count; i++)
        {
            InventorySlot slot = partyInventory.Slots[i];
            if (slot != null && slot.consumableItem == option.consumable && slot.quantity > 0)
            {
                option.inventorySlotIndex = i;
                return i;
            }
        }

        return -1;
    }

    // Items are read from the inventory each time the Item menu opens, so consumed slots stay accurate.
    private void RefreshItemOptions()
    {
        if (battleUI == null) return;
        if (partyInventory == null) partyInventory = FindFirstObjectByType<InventoryManager>();

        List<BattleUIFlow.ActionOption> options = new List<BattleUIFlow.ActionOption>();
        if (partyInventory != null)
        {
            for (int i = 0; i < partyInventory.Slots.Count; i++)
            {
                InventorySlot slot = partyInventory.Slots[i];
                if (slot == null || slot.slotType != InventorySlotType.Consumable || slot.consumableItem == null || slot.quantity <= 0)
                    continue;
                ConsumableData item = slot.consumableItem;
                options.Add(new BattleUIFlow.ActionOption
                {
                    optionName = item.consumableName + " x" + slot.quantity,
                    description = item.description,
                    targetType = GetItemTargetType(item),
                    inventorySlotIndex = i,
                    consumable = item
                });
            }
        }
        battleUI.SetItemOptions(options.ToArray());
    }

    private BattleUIFlow.TargetType GetItemTargetType(ConsumableData item)
    {
        if (item.guaranteesFlee)
            return isBossBattle ? BattleUIFlow.TargetType.Self : BattleUIFlow.TargetType.NoTarget;
        if (item.throwableDamage > 0 || item.applyAntiHealPct > 0f)
            return BattleUIFlow.TargetType.SingleEnemy;
        if (item.flatHealAmount > 0 || item.percentMaxHPHeal > 0f || item.flatManaRestore > 0 ||
            item.percentMaxManaRestore > 0f || item.cleanseAllNegativeEffects ||
            (item.statusesToCleanse != null && item.statusesToCleanse.Length > 0) || item.buffDurationTurns > 0)
            return BattleUIFlow.TargetType.SingleAlly;
        return BattleUIFlow.TargetType.NoTarget;
    }

    private IEnumerator ExecuteEnemyTurn(BattleCombatant enemy)
    {
        // Briefly show the acting enemy before its attack.
        yield return new WaitForSecondsRealtime(0.25f);
        if (battleEnded || !IsAlive(enemy))
        {
            StartNextTurn();
            yield break;
        }
        bool usedSkill = false;
        if (enemySkillEveryNRounds > 0 &&
            currentBattleRound % enemySkillEveryNRounds == 0 &&
            enemy.Skills.Count > 0)
        {
            int skillIndex = nextEnemySkillIndex.TryGetValue(enemy, out int savedIndex)
                ? savedIndex % enemy.Skills.Count
                : 0;

            // Use this enemy's next skill in order, then loop back to the first one.
            BattleCombatant.MoveData skill = enemy.Skills[skillIndex];
            if (skill != null)
            {
                List<BattleCombatant> skillTargets =
                    GetEnemyMoveTargets(enemy, skill.targetType);

                if (skillTargets.Count > 0 &&
                    enemy.Stats.TrySpendMana(Mathf.Max(0, skill.manaCost)))
                {
                    Debug.Log(enemy.Stats.characterName + " uses " + skill.moveName +
                        " on round " + currentBattleRound + ".");
                    ExecuteMoveOnTargets(enemy, skill, skillTargets);
                    nextEnemySkillIndex[enemy] = (skillIndex + 1) % enemy.Skills.Count;
                    usedSkill = true;
                }
                else if (skillTargets.Count == 0)
                {
                    Debug.LogWarning(enemy.Stats.characterName + " could not use " +
                        skill.moveName + " because it has no valid targets.");
                }
            }
        }

        // Keep the normal single-target physical attack as the fallback action.
        if (!usedSkill)
        {
            BattleCombatant target = ChooseEnemyTarget();
            if (target != null)
                enemy.Actions.ExecuteSkillAttack(target.Stats, 100f, DamageType.Physical);
        }

        if (CheckBattleEnd()) yield break;
        if (turnDelaySeconds > 0f)
            yield return new WaitForSecondsRealtime(turnDelaySeconds);
        StartNextTurn();
    }

    // Taunt redirects 75% of enemy target rolls to a living taunting party member.
    private BattleCombatant ChooseEnemyTarget()
    {
        List<BattleCombatant> living = new List<BattleCombatant>();
        List<BattleCombatant> taunting = new List<BattleCombatant>();
        foreach (BattleCombatant player in currentParty)
        {
            if (!IsAlive(player)) continue;
            living.Add(player);
            if (player.Stats.activeEffects.Exists(e => e.Name == "Taunt")) taunting.Add(player);
        }
        if (living.Count == 0) return null;
        if (taunting.Count > 0 && Random.value < 0.75f)
            return taunting[Random.Range(0, taunting.Count)];
        return living[Random.Range(0, living.Count)];
    }

    private bool ConsumeStun(CharacterStats stats)
    {
        int index = stats.activeEffects.FindIndex(e => e.Name == "Stun");
        if (index < 0) return false;
        stats.activeEffects.RemoveAt(index);
        return true;
    }

    private bool CheckBattleEnd()
    {
        if (battleEnded) return true;
        if (!currentEnemies.Exists(IsAlive))
        {
            Debug.Log("Battle won.");
            HandleVictory();
            return true;
        }
        if (!currentParty.Exists(IsAlive))
        {
            Debug.Log("Battle lost.");
            HandleDefeat();
            return true;
        }
        return false;
    }

    // Run and non-boss Smoke Bombs leave without rewards, then save the safe state.
    public void HandleEscape()
    {
        if (battleEnded) return;
        CloseBattleState();
        if (SupabaseCloudSave.Instance != null)
            SupabaseCloudSave.Instance.RequestAutoSave();
    }

    // Only a win grants XP and loot. Save after rewards have been added.
    private void HandleVictory()
    {
        if (battleEnded) return;

        if (lootDropCollector == null)
            lootDropCollector = FindFirstObjectByType<LootDropCollector>();

        if (lootDropCollector != null)
        {
            if (partyInventory == null)
                partyInventory = InventoryManager.Instance != null
                    ? InventoryManager.Instance
                    : FindFirstObjectByType<InventoryManager>();

            if (partyInventory != null)
                lootDropCollector.SetPartyInventory(partyInventory);

            List<CharacterStats> rewardParty = new List<CharacterStats>();
            foreach (BattleCombatant member in currentParty)
                if (member != null && member.Stats != null) rewardParty.Add(member.Stats);
            EncounterLootBundle rewardsForBattle =
                encounterLootOverride != null ? encounterLootOverride : victoryRewards;

            if (encounterXPRewardOverride.HasValue)
            {
                EncounterLootBundle defaultRewards =
                    rewardsForBattle ?? new EncounterLootBundle();

                rewardsForBattle = new EncounterLootBundle
                {
                    xpReward = encounterXPRewardOverride.Value,
                    equipmentDropTable = defaultRewards.equipmentDropTable,
                    consumableDrops = defaultRewards.consumableDrops
                };
            }

            lootDropCollector.CollectEncounterLoot(
                rewardsForBattle,
                rewardParty);
        }
        else
        {
            Debug.LogWarning("[BattleManager] No LootDropCollector is assigned; no XP or loot was granted.");
        }

        ApplyEncounterQuestProgression();

        CloseBattleState();
        if (SupabaseCloudSave.Instance != null)
            SupabaseCloudSave.Instance.RequestAutoSave();
    }

    // A defeat keeps the previous cloud checkpoint untouched so retrying cannot loop at zero HP.
    private void HandleDefeat()
    {
        if (battleEnded) return;

        bool continueStory = scriptedLossEncounter;
        Action continueStoryAction = scriptedLossAction;
        CloseBattleState();

        if (continueStory)
        {
            // The story continues after the loss, so restore the party for the next scene.
            foreach (BattleCombatant member in currentParty)
                if (member != null && member.Stats != null)
                    member.Stats.InitializeVitals();

            continueStoryAction?.Invoke();
            return;
        }

        if (defeatOverlay != null)
        {
            CharacterController.SetMovementLocked(this, true);
            defeatOverlay.SetActive(true);
        }
        else
            Debug.LogWarning("[BattleManager] Assign a separate Defeat Overlay object in the Inspector.");
    }

    // Applies the optional quest action after victory; escape and defeat never advance it.
    private void ApplyEncounterQuestProgression()
    {
        BattleQuestProgression progression = encounterQuestProgression;
        if (progression == null || !progression.enabled ||
            progression.action == BattleQuestAction.None)
            return;

        if (QuestManager.Instance == null)
        {
            Debug.LogWarning("[BattleManager] Quest progress was configured, but QuestManager was not found.");
            return;
        }

        if (string.IsNullOrWhiteSpace(progression.questID))
        {
            Debug.LogWarning("[BattleManager] Set a Quest ID for this battle's quest progress.");
            return;
        }

        QuestManager quests = QuestManager.Instance;
        QuestManager.QuestStatus status = quests.GetQuestStatus(progression.questID);

        if (progression.action == BattleQuestAction.StartQuest)
        {
            if (status != QuestManager.QuestStatus.NotStarted)
            {
                Debug.Log("[BattleManager] Quest was not started because it is already active or completed.");
                return;
            }

            quests.StartQuest(progression.questID, progression.initialStage);
            return;
        }

        if (status != QuestManager.QuestStatus.Active)
        {
            Debug.Log("[BattleManager] Quest progress was skipped because the quest is not active.");
            return;
        }

        if (!string.IsNullOrWhiteSpace(progression.requiredCurrentStage) &&
            quests.GetQuestStage(progression.questID) != progression.requiredCurrentStage)
        {
            Debug.Log("[BattleManager] Quest progress was skipped because the current stage did not match.");
            return;
        }

        if (progression.action == BattleQuestAction.SetQuestStage)
        {
            if (string.IsNullOrWhiteSpace(progression.nextStage))
            {
                Debug.LogWarning("[BattleManager] Set a Next Stage for this battle's quest progress.");
                return;
            }

            quests.SetQuestStage(progression.questID, progression.nextStage);
        }
        else if (progression.action == BattleQuestAction.CompleteQuest)
        {
            quests.CompleteQuest(progression.questID);
        }
    }

    private void CloseBattleState()
    {
        battleEnded = true;
        IsBattleActive = false;
        StopAllCoroutines();
        currentEnemies.Clear();
        turnQueue.Clear();
        if (battleUI != null) battleUI.CloseBattleFromManager();
        isBossBattle = false;
        encounterXPRewardOverride = null;
        encounterQuestProgression = null;
        encounterLootOverride = null;
        scriptedLossEncounter = false;
        scriptedLossAction = null;
        CharacterController.SetMovementLocked(this, false);
    }

    // Hook this to the defeat overlay's Load Checkpoint button.
    public void LoadLastSafeCheckpoint()
    {
        if (SupabaseCloudSave.Instance == null)
        {
            Debug.LogError("No SupabaseCloudSave is available to load the checkpoint.");
            return;
        }
        CharacterController.SetMovementLocked(this, false);
        SupabaseCloudSave.Instance.LoadSlot(1);
    }

    // Hook this to the defeat overlay's Main Menu button.
    public void ReturnToMainMenu()
    {
        CharacterController.SetMovementLocked(this, false);
        if (!string.IsNullOrWhiteSpace(mainMenuSceneName))
            SceneManager.LoadScene(mainMenuSceneName);
    }

    // Keeps compatibility with older buttons that call EndBattle; they count as an escape.
    public void EndBattle()
    {
        HandleEscape();
    }

    public void UnlockCharacter(string characterId)
    {
        if (string.IsNullOrWhiteSpace(characterId)) return;
        BattleCombatant[] combatants = FindObjectsByType<BattleCombatant>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (BattleCombatant combatant in combatants)
        {
            if (combatant != null && string.Equals(combatant.CharacterId, characterId, System.StringComparison.OrdinalIgnoreCase))
            {
                combatant.SetUnlockedForParty(true);
                if (SupabaseCloudSave.Instance != null) SupabaseCloudSave.Instance.RequestAutoSave();
                return;
            }
        }
        Debug.LogWarning("[BattleManager] Unknown character ID: " + characterId);
    }
}
