using UnityEngine;
using Revitalization.Items;

// Put this on the wares or counter trigger, separately from the merchant NPC.
[RequireComponent(typeof(BoxCollider2D))]
public class MerchantShopTrigger : InteractableBase
{
    [SerializeField] private MerchantShopData merchant;
    [SerializeField] private MerchantShopUI shopUI;

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    public override void Interact()
    {
        if (merchant == null)
        {
            Debug.LogWarning("Merchant shop trigger has no Merchant Shop Data assigned.", this);
            return;
        }

        if (shopUI == null)
            shopUI = FindFirstObjectByType<MerchantShopUI>();

        if (shopUI == null)
        {
            Debug.LogWarning("Merchant shop trigger could not find MerchantShopUI in this scene.", this);
            return;
        }

        shopUI.Open(merchant);
    }
}
