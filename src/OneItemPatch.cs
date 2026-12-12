using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

// Some buyers only want one thing. The game has buyers who take everything
// that fits and "Variety" buyers who take one of each; this adds a third kind:
// a walk-in who buys a single item and is done. About 15% of ordinary named
// buyers, twice that for broke ones. Never pleas, Security, story characters,
// clearance buyers (already paying under market), someone the game already
// marks Variety, or anyone with a big budget (it would cost you most of a big
// sale). They pay 30% over market for the one thing, so the sale is still
// worth having. Shown on the tablet as "One item".
public static class OneItem
{
    private sealed class Visit
    {
        public bool One;
        public int Bought;
    }

    private static readonly System.Random Rng = ModRandom.New();
    private static readonly ConditionalWeakTable<StoreClient, Visit> Visits = new ConditionalWeakTable<StoreClient, Visit>();

    private static Visit For(StoreClient c)
    {
        Visit v;
        if (Visits.TryGetValue(c, out v))
        {
            return v;
        }

        v = new Visit { One = Eligible(c) && Rng.Next(100) < Chance(c) };
        Visits.Add(c, v);
        if (v.One)
        {
            Attach(c);
        }

        return v;
    }

    private const string BonusId = "oneItemBuyerBonus";
    public const int Pct = 30;
    public const int MaxBudget = 350;

    private static ItemFeature Bonus()
    {
        ItemFeature f = new ItemFeature(ItemFeature.FeatureType.ClientTemporary);
        f.identifier = BonusId;
        f.category = BonusId;
        f.valueStage = ItemFeature.ValueStage.Market;
        const string label = "One-item buyer"; // the game adds the percentage
        f.SetPublicDisplay(label);
        f.SetActualDisplay(label);
        f.isFeatureMatch = true;
        f.SetPreExposedValueMod(Pct);
        return f;
    }

    // The same way the game gives Variety buyers their 15%.
    private static void Attach(StoreClient c)
    {
        c.onItemAddedToCounters = (Action<GameItem>)Delegate.Combine(c.onItemAddedToCounters, (Action<GameItem>)(item =>
        {
            if (GeneralHelper.IsItemOwned(item) && item.FindItemFeatureByID(BonusId) == null)
            {
                item.AddItemFeature(Bonus());
            }
        }));
        c.onItemRemovedToCounters = (Action<GameItem>)Delegate.Combine(c.onItemRemovedToCounters, (Action<GameItem>)(item =>
        {
            if (GeneralHelper.IsItemOwned(item))
            {
                item.itemFeatures.Remove(item.FindItemFeatureByID(BonusId));
            }
        }));
        HarmonyLib.AccessTools.Method(typeof(StoreClient), "StampOwnedCounterItems").Invoke(c, new object[] { (Func<ItemFeature>)Bonus });
    }

    private static bool Clearance(StoreClient c)
    {
        return c.clientItemFeatureBuying != null && c.clientItemFeatureBuying.Exists(f => f != null && (f.StartsWith("discountedBuy", StringComparison.Ordinal) || f == "merchantDiscountBuy"));
    }

    private static bool Eligible(StoreClient c)
    {
        if (c.clientIntent != StoreClient.ClientIntent.BUY || c.isRequireVariety || Clearance(c) || c.isSecurity || c == Gift.GiftTo || Aftermath.IsPlea(c.identifier))
        {
            return false;
        }

        // Big spenders (or no budget limit at all) are never held to one item.
        if (!c.useClientBudget || c.GetBudget() >= MaxBudget)
        {
            return false;
        }

        Person p = People.Of(c);
        return p != null && !p.Unique;
    }

    private static int Chance(StoreClient c)
    {
        Person p = People.Of(c);
        return p != null && p.Trait == "broke" ? 30 : 15;
    }

    public static bool Is(StoreClient c)
    {
        return c != null && For(c).One;
    }

    // Debug: make the client at the counter a one-item buyer.
    public static bool Force(StoreClient c)
    {
        if (c == null)
        {
            return false;
        }

        Visit v = For(c);
        if (!v.One)
        {
            v.One = true;
            Attach(c);
        }

        return true;
    }

    public static bool Done(StoreClient c)
    {
        Visit v;
        return c != null && Visits.TryGetValue(c, out v) && v.One && v.Bought > 0;
    }

    public static void OnSold(StoreClient c)
    {
        Visit v;
        if (c != null && Visits.TryGetValue(c, out v) && v.One)
        {
            v.Bought++;
        }
    }

    public static void Trim(StoreClient c, List<GameItem> sellable)
    {
        if (sellable == null || !Is(c))
        {
            return;
        }

        if (Done(c))
        {
            sellable.Clear();
        }
        else if (sellable.Count > 1)
        {
            sellable.RemoveRange(1, sellable.Count - 1);
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(NegociationUIManager), "GetSellableBackInvItems")]
public static class OneItemSellablePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient storeClient, List<GameItem> __result)
    {
        ModSafety.Try("OneItem.Trim", () => OneItem.Trim(storeClient, __result));
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClient), "IsClientBuyingThisItem", new[] { typeof(GameItem), typeof(bool) })]
public static class OneItemBuyingPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient __instance, ref bool __result)
    {
        if (__result && OneItem.Done(__instance))
        {
            __result = false;
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreReputation), "OnItemTraded")]
public static class OneItemTradePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient storeClient, bool isPlayerSold)
    {
        if (isPlayerSold)
        {
            ModSafety.Try("OneItem.OnSold", () => OneItem.OnSold(storeClient));
        }
    }
}
