using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Revitalization.Combat;

public class BattlePortraitVitalsUI : MonoBehaviour
{
    [SerializeField] private CharacterStats characterStats;

    private TMP_Text hpText;
    private Slider hpSlider;
    private TMP_Text mpText;
    private Slider mpSlider;

    private void Awake()
    {
        if (characterStats == null)
            characterStats = GetComponentInParent<CharacterStats>();

        // These names match the current battle portrait hierarchy. The first
        // name in each list also supports the older HP/MP naming convention.
        hpText = FindChildComponent<TMP_Text>("HP Text", "Health");
        hpSlider = FindChildComponent<Slider>("HP Slider", "Health Bar");
        mpText = FindChildComponent<TMP_Text>("MP Text", "Magic Points");
        mpSlider = FindChildComponent<Slider>("MP Slider", "Mana Bar");

        RefreshVitals();
    }

    private void Update()
    {
        RefreshVitals();
    }

    private void RefreshVitals()
    {
        if (characterStats == null)
            return;

        int maxHP = characterStats.GetMaxHP();
        int maxMP = characterStats.GetMaxMana();

        if (hpText != null)
            hpText.text = $"{characterStats.currentHP}/{maxHP}";

        if (hpSlider != null)
        {
            hpSlider.maxValue = Mathf.Max(1, maxHP);
            hpSlider.value = characterStats.currentHP;
        }

        if (mpText != null)
            mpText.text = $"{characterStats.currentMana}/{maxMP}";

        if (mpSlider != null)
        {
            mpSlider.maxValue = Mathf.Max(1, maxMP);
            mpSlider.value = characterStats.currentMana;
        }
    }

    private T FindChildComponent<T>(params string[] childNames) where T : Component
    {
        foreach (string childName in childNames)
        {
            Transform child = FindChildByName(transform, childName);
            if (child == null)
                continue;

            T component = child.GetComponent<T>();
            if (component != null)
                return component;
        }

        Debug.LogWarning(
            $"[BattlePortraitVitalsUI] Could not find {typeof(T).Name} child ({string.Join(" or ", childNames)}) under {name}.");
        return null;
    }

    private Transform FindChildByName(Transform parent, string childName)
    {
        foreach (Transform child in parent)
        {
            if (child.name == childName)
                return child;

            Transform nestedChild = FindChildByName(child, childName);

            if (nestedChild != null)
                return nestedChild;
        }

        return null;
    }

    public void SetCharacterStats(CharacterStats stats)
    {
        characterStats = stats;
        RefreshVitals();
    }
}
