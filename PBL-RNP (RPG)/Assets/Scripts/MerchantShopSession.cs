using System.Collections.Generic;
using UnityEngine;
using Revitalization.Items;

// Keeps rolled shop stock in memory across scene changes for the current game session.
public static class MerchantShopSession
{
    private class ShopState
    {
        public List<MerchantStockEntry> stock = new List<MerchantStockEntry>();
        public float nextRestockTime;
        public int revision;
    }

    private static readonly Dictionary<string, ShopState> shops =
        new Dictionary<string, ShopState>();

    // A new play session starts with fresh merchant stock and fresh timers.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForNewGameSession()
    {
        shops.Clear();
    }

    public static IReadOnlyList<MerchantStockEntry> GetStock(MerchantShopData shop)
    {
        ShopState state = GetState(shop);
        return state != null ? state.stock : new List<MerchantStockEntry>();
    }

    public static int GetRevision(MerchantShopData shop)
    {
        ShopState state = GetState(shop);
        return state != null ? state.revision : 0;
    }

    public static int GetSecondsUntilRestock(MerchantShopData shop)
    {
        ShopState state = GetState(shop);
        if (state == null) return 0;
        return Mathf.Max(0, Mathf.CeilToInt(state.nextRestockTime - Time.unscaledTime));
    }

    public static void RemoveOne(MerchantShopData shop, MerchantStockEntry entry)
    {
        ShopState state = GetState(shop);
        if (state == null || entry == null || !state.stock.Contains(entry)) return;

        entry.quantity--;
        state.revision++;
    }

    private static ShopState GetState(MerchantShopData shop)
    {
        if (shop == null) return null;

        string key = string.IsNullOrWhiteSpace(shop.merchantId)
            ? shop.name
            : shop.merchantId.Trim();

        if (!shops.TryGetValue(key, out ShopState state))
        {
            state = new ShopState();
            shops.Add(key, state);
            RollStock(shop, state);
            return state;
        }

        if (Time.unscaledTime >= state.nextRestockTime)
            RollStock(shop, state);

        return state;
    }

    private static void RollStock(MerchantShopData shop, ShopState state)
    {
        state.stock.Clear();

        foreach (MerchantStockRule rule in shop.stockRules)
        {
            if (rule == null || rule.itemCount <= 0) continue;

            List<MerchantStockEntry> candidates = GetCandidates(shop, rule.rarity);
            int count = Mathf.Min(rule.itemCount, candidates.Count);

            for (int i = 0; i < count; i++)
            {
                int selectedIndex = Random.Range(0, candidates.Count);
                MerchantStockEntry entry = candidates[selectedIndex];
                candidates.RemoveAt(selectedIndex);

                if (Random.value > rule.itemAppearanceChance) continue;

                entry.quantity = Mathf.Max(1, rule.startingQuantity);
                if (rule.bonusQuantityChance > 0f && Random.value <= rule.bonusQuantityChance)
                {
                    int min = Mathf.Max(entry.quantity, rule.bonusQuantityMin);
                    int max = Mathf.Max(min, rule.bonusQuantityMax);
                    entry.quantity = Random.Range(min, max + 1);
                }

                state.stock.Add(entry);
            }
        }

        state.nextRestockTime = Time.unscaledTime + Mathf.Max(1f, shop.restockSeconds);
        state.revision++;
    }

    private static List<MerchantStockEntry> GetCandidates(MerchantShopData shop, ItemRarity rarity)
    {
        List<MerchantStockEntry> candidates = new List<MerchantStockEntry>();

        foreach (ItemData item in shop.equipmentPool)
        {
            if (item != null && item.rarity == rarity)
                candidates.Add(new MerchantStockEntry { equipment = item });
        }

        foreach (ConsumableData item in shop.consumablePool)
        {
            if (item != null && item.rarity == rarity)
                candidates.Add(new MerchantStockEntry { consumable = item });
        }

        return candidates;
    }
}
