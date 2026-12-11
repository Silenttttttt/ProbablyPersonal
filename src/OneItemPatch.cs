using System.Collections.Generic;
using System.Runtime.CompilerServices;

// Some buyers only want one thing. The game has buyers who take everything
// that fits and "Variety" buyers who take one of each; this adds a third kind:
// a walk-in who buys a single item and is done. About 15% of ordinary named
// buyers, twice that for broke ones. Never pleas, Security, story characters,
// or someone the game already marks Variety. Shown on the tablet as a
// "Limit: One item" row.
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
        return Visits.GetValue(c, k => new Visit { One = Eligible(k) && Rng.Next(100) < Chance(k) });
    }

    private static bool Eligible(StoreClient c)
    {
        if (c.clientIntent != StoreClient.ClientIntent.BUY || c.isRequireVariety || c.isSecurity || c == Gift.GiftTo || Aftermath.IsPlea(c.identifier))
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

        For(c).One = true;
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
