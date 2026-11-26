using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using TMPro;

// Shows one owned inventory entry and its stack count.
public class InventoryItemEntryUI : MonoBehaviour
{
    [SerializeField] private Button selectButton;
    [SerializeField] private Image background;
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text itemName;
    [SerializeField] private TMP_Text quantityText;

    public void Bind(Sprite itemIcon, string label, int quantity, bool selected, UnityAction onSelected)
    {
        if (icon != null)
            icon.sprite = itemIcon;

        if (itemName != null)
            itemName.text = label;

        if (quantityText != null)
        {
            quantityText.text = "×" + Mathf.Max(0, quantity);
            quantityText.gameObject.SetActive(true);
        }

        if (background != null)
            background.color = selected
                ? new Color32(80, 76, 46, 255)
                : new Color32(42, 53, 43, 255);

        Outline outline = GetComponent<Outline>();
        if (outline != null)
            outline.effectColor = selected
                ? new Color32(240, 204, 128, 255)
                : new Color32(129, 93, 53, 255);

        if (selectButton != null)
        {
            selectButton.onClick.RemoveAllListeners();
            selectButton.onClick.AddListener(onSelected);
        }
    }
}
