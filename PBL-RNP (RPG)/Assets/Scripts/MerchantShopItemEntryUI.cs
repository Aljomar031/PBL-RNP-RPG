using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Fills one clickable item tile in the shop list.
public class MerchantShopItemEntryUI : MonoBehaviour
{
    [SerializeField] private Button selectButton;
    [SerializeField] private Image background;
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text detailText;
    [SerializeField] private TMP_Text quantityText;
    [SerializeField] private TMP_Text priceText;

    public void Bind(Sprite itemIcon, string itemName, string itemDetails,
        int quantity, int price, bool selected, Action onSelected, bool selling)
    {
        if (icon != null)
        {
            icon.sprite = itemIcon;
            icon.enabled = itemIcon != null;
            icon.preserveAspect = true;
        }

        if (nameText != null) nameText.text = itemName;
        if (detailText != null) detailText.text = itemDetails;
        if (quantityText != null) quantityText.text = "×" + quantity;
        if (priceText != null) priceText.text = (selling ? "SELL " : "BUY ") + price;

        if (background != null)
            background.color = selected
                ? new Color32(64, 77, 51, 255)
                : new Color32(42, 53, 43, 255);

        if (selectButton != null)
        {
            selectButton.onClick.RemoveAllListeners();
            if (onSelected != null) selectButton.onClick.AddListener(() => onSelected());
        }
    }
}
