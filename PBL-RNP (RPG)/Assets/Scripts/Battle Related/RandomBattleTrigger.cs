using UnityEngine;

public class RandomBattleTrigger : MonoBehaviour
{
    [SerializeField] private BattleManager battleManager;
    [SerializeField, Range(0, 100)] private int chancePercent = 20;
    [SerializeField, Range(1, 4)] private int minimumEnemies = 1;
    [SerializeField, Range(1, 4)] private int maximumEnemies = 2;
    [SerializeField] private bool overrideXPReward;
    [SerializeField, Min(0)] private int xpReward = 25;

    [Header("Optional Quest Progress After Victory")]
    [SerializeField] private BattleQuestProgression questProgressionOnVictory = new BattleQuestProgression();

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player") || battleManager == null || BattleManager.IsBattleActive)
            return;

        if (Random.Range(0, 100) < chancePercent)
        {
            battleManager.StartRandomBattleWithQuestProgression(
                minimumEnemies,
                maximumEnemies,
                overrideXPReward,
                xpReward,
                questProgressionOnVictory);
        }
    }
}
