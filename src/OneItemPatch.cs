using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

// Some buyers only want one thing. The game has buyers who take everything
// that fits and "Variety" buyers who take one of each; this adds a third kind:
// a walk-in who buys a single item and is done. About 15% of ordinary named
// buyers, twice that for broke ones. Never pleas, Security, story characters,
// clearance buyers (already paying under market), someone the game already
// marks Variety, or anyone with a big budget (it would cost you most of a big
// sale). For the one thing they pay well over market, more the better they
// stand with you: +35% from a stranger, up to +55% from a friendly regular,
// down to +15% from someone with a grudge or a faction that dislikes you.
// They bring 1.5 times the usual budget for it. Only the first item they'd
// take counts; others on the counter are greyed out so the wrong one can't be
// sold by accident. Shown on the tablet as "One item".
public static class OneItem
{
    private sealed class Visit
    {
        public bool One;
        public int Bought;
        public int Pct;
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
            Attach(c, v);
        }

        return v;
    }

    private const string BonusId = "oneItemBuyerBonus";
    public const int BasePct = 35;
    public const int Swing = 20;
    public const int MaxBudget = 350;

    private static ItemFeature Bonus(int pct)
    {
        ItemFeature f = new ItemFeature(ItemFeature.FeatureType.ClientTemporary);
        f.identifier = BonusId;
        f.category = BonusId;
        f.valueStage = ItemFeature.ValueStage.Market;
        string label = Tr.T("One-item buyer"); // the game adds the percentage
        f.SetPublicDisplay(label);
        f.SetActualDisplay(label);
        f.isFeatureMatch = true;
        f.SetPreExposedValueMod(pct);
        return f;
    }

    // The same way the game gives Variety buyers their 15%.
    // +35% from a stranger; standing moves it by up to 20 either way: half
    // from their faction's view of you, half from them (trust, or a grudge).
    public static int PctFor(StoreClient c)
    {
        Person p = People.Of(c);
        double faction = p == null ? 0 : Math.Max(-1.0, Math.Min(1.0, FactionRep(p.Faction) / 50.0));
        double own = p == null ? 0 : p.Grudge ? -1.0 : Math.Min(6, p.GoodTrades) / 6.0;
        int pct = (int)Math.Round((BasePct + Swing * (faction + own) / 2) / 5) * 5;
        return Math.Max(BasePct - Swing, Math.Min(BasePct + Swing, pct));
    }

    private static int FactionRep(string faction)
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null || store.storeReputations == null || string.IsNullOrEmpty(faction))
        {
            return 0;
        }

        foreach (StoreReputation r in store.storeReputations)
        {
            if (r != null && r.factionId == faction)
            {
                return r.GetReputation();
            }
        }

        return 0;
    }

    // They came out for one good thing and brought the money for it.
    public const double BudgetFactor = 1.5;

    private static void Attach(StoreClient c, Visit v)
    {
        v.Pct = PctFor(c);
        int pct = v.Pct;
        if (c.useClientBudget && c.GetBudget() > 0)
        {
            c.OverrideBudget((int)Math.Round(c.GetBudget() * BudgetFactor));
        }
        c.onItemAddedToCounters = (Action<GameItem>)Delegate.Combine(c.onItemAddedToCounters, (Action<GameItem>)(item =>
        {
            if (GeneralHelper.IsItemOwned(item) && ForSale(item) && item.FindItemFeatureByID(BonusId) == null)
            {
                item.AddItemFeature(Bonus(pct));
            }
        }));
        c.onItemRemovedToCounters = (Action<GameItem>)Delegate.Combine(c.onItemRemovedToCounters, (Action<GameItem>)(item =>
        {
            if (GeneralHelper.IsItemOwned(item))
            {
                item.itemFeatures.Remove(item.FindItemFeatureByID(BonusId));
            }
        }));
        HarmonyLib.AccessTools.Method(typeof(StoreClient), "StampOwnedCounterItems").Invoke(c, new object[] { (Func<ItemFeature>)(() => Bonus(pct)) });
        Sweep(false);
    }

    // Papers on the counter (slips, the Security record) aren't for sale:
    // the label stuck to a bulletin slip and stayed (1.0.99).
    private static bool ForSale(GameItem item)
    {
        return item != null && !item.IsGameItemType("DOCUMENT") && item.identifier != "slip";
    }

    // Takes the label off papers, or (each morning) off everything: nobody
    // is at the counter then, and older saves kept some.
    public static void Sweep(bool all)
    {
        EmporiumEntry e = EmporiumEntry.Instance;
        if (e == null)
        {
            return;
        }

        foreach (GameItem item in e.GetAllItems())
        {
            if (item != null && item.itemFeatures != null && (all || !ForSale(item)))
            {
                item.itemFeatures.RemoveAll(f => f != null && f.identifier == BonusId);
            }
        }
    }

    private static bool Clearance(StoreClient c)
    {
        return c.clientItemFeatureBuying != null && c.clientItemFeatureBuying.Exists(f => f != null && (f.StartsWith("discountedBuy", StringComparison.Ordinal) || f == "merchantDiscountBuy"));
    }

    private static bool Eligible(StoreClient c)
    {
        // Buyers for an institution (the food bank, Security requisitions)
        // fill an order, not a wish.
        if (Institutional(c.identifier))
        {
            return false;
        }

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

    private static bool Institutional(string id)
    {
        return id == "foodBankBuyer" || id == "secRequisitionOfficer" || id == "secSurplusMerchant" || id == "officerLunSurplus" || id == "upperLevelCharity" || id == "clinicVolunteer";
    }

    private static int Chance(StoreClient c)
    {
        Person p = People.Of(c);
        return (p != null && p.Trait == "broke" ? 30 : 15) * Features.OneItemPercent / 100;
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
            Attach(c, v);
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

    // The item that would be sold: the first one on the counter they'd take.
    public static GameItem Kept(StoreClient c)
    {
        if (!Is(c) || Done(c) || EmporiumEntry.Instance == null)
        {
            return null;
        }

        foreach (GameItem item in EmporiumEntry.Instance.GetBackInvItems())
        {
            if (GeneralHelper.IsItemOwned(item) && !ItemPinHelper.IsPinned(item) && c.IsClientBuyingThisItem(item))
            {
                return item;
            }
        }

        return null;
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

// Items past the one they'll buy show greyed out with a reason, like items
// they aren't interested in, so only the one that counts can be sold.
[HarmonyLib.HarmonyPatch(typeof(NegociationUIManager), "GetRefusalLabel")]
public static class OneItemRefusalPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient storeClient, GameItem gameItem, ref string __result)
    {
        if (!string.IsNullOrEmpty(__result) || storeClient == null || gameItem == null || !OneItem.Is(storeClient))
        {
            return;
        }

        string label = null;
        ModSafety.Try("OneItem.Refusal", () =>
        {
            if (GeneralHelper.IsItemOwned(gameItem) && OneItem.Kept(storeClient) != gameItem)
            {
                label = Tr.T("One item only");
            }
        });
        if (label != null)
        {
            __result = label;
        }
    }
}

// Last, so another mod's postfix (Common Sense, VCE's beer and water
// buyers) can't flip a one-item buyer back to buying more.
[HarmonyLib.HarmonyPatch(typeof(StoreClient), "IsClientBuyingThisItem", new[] { typeof(GameItem), typeof(bool) })]
[HarmonyLib.HarmonyPriority(HarmonyLib.Priority.Last)]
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

// A one-item buyer who got their item is done: they say goodbye and leave
// instead of asking "Was there anything else?".
[HarmonyLib.HarmonyPatch(typeof(StoreClientInstance), "IsClientBusinessDone")]
public static class OneItemDonePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClientInstance currentInstance, ref bool __result)
    {
        if (__result || currentInstance == null || currentInstance.GetClientBlueprint() == null)
        {
            return;
        }

        StoreClient c = currentInstance.GetClientBlueprint();
        __result = ModSafety.TryGet("OneItemDonePatch.Postfix", () => c.clientIntent == StoreClient.ClientIntent.BUY && OneItem.Done(c), false);
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class OneItemDaySweepPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("OneItem.Sweep", () => OneItem.Sweep(true));
    }
}
