using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using TMPro;

// Shows one character who has joined the party.
public class InventoryPartyEntryUI : MonoBehaviour
{
    [SerializeField] private Button selectButton;
    [SerializeField] private Image background;
    [SerializeField] private Image portrait;
    [SerializeField] private TMP_Text characterName;

    public void Bind(string label, Sprite memberPortrait, bool selected, UnityAction onSelected, string vitals)
    {
        if (characterName != null)
        {
            characterName.text = string.IsNullOrWhiteSpace(vitals)
                ? label
                : label + "\n" + vitals;
            characterName.fontSize = 9f;
            characterName.textWrappingMode = TextWrappingModes.Normal;
        }

        if (portrait != null)
        {
            portrait.sprite = memberPortrait;
            portrait.enabled = memberPortrait != null;
        }

        if (background != null)
            background.color = selected
                ? new Color32(72, 83, 50, 255)
                : new Color32(43, 51, 42, 255);

        Outline outline = GetComponent<Outline>();
        if (outline != null)
            outline.effectColor = selected
                ? new Color32(240, 204, 128, 255)
                : new Color32(122, 91, 55, 255);

        if (selectButton != null)
        {
            selectButton.onClick.RemoveAllListeners();
            selectButton.interactable = onSelected != null;

            if (onSelected != null)
                selectButton.onClick.AddListener(onSelected);
        }
    }
}
