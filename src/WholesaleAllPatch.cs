using System;

// "Buy wholesale" buys everything the seller brought.
//
// Since the game's December update, a seller with more goods than the counter
// holds keeps the rest on stock pages; the wholesale button then buys only
// the page on the counter and stays open for the next, so a big seller (Juan's
// food) took several presses. One press now buys every page, as long as you
// can pay for it. What you buy goes on your side of the counter and into your
// inventory as usual; whatever finds no room stays on their side, yours.
[HarmonyLib.HarmonyPatch(typeof(NegociationUIManager), "OnWholesaleClick")]
public static class WholesaleAllPatch
{
    private static bool _busy;
    private static bool _heldBack;

    public static bool Prepare() { return ModPatches.Open; }

    // The outer press: from here until the last page is bought, the game's
    // "Anything else you want to buy?" after each page is held back. It used
    // to play after the first page and drown out the goodbye the last page
    // starts, so the seller stayed at an empty counter.
    public static void Prefix(out bool __state)
    {
        __state = !_busy;
        if (__state)
        {
            _busy = true;
            _heldBack = false;
        }
    }

    public static void Postfix(NegociationUIManager __instance, bool __state)
    {
        if (!__state)
        {
            return;
        }

        try
        {
            ModSafety.Try("WholesaleAllPatch.Postfix", () =>
            {
                for (int page = 0; page < 20 && More(); page++)
                {
                    int before = PlayerStore.Instance.playerCash;
                    __instance.OnWholesaleClick();
                    if (PlayerStore.Instance.playerCash == before)
                    {
                        break;
                    }
                }
            });
        }
        finally
        {
            _busy = false;
        }

        // Stopped with goods still on their side (you ran out of cash): the
        // one line the game would have said.
        ModSafety.Try("WholesaleAllPatch.After", () =>
        {
            if (!_heldBack || PlayerStore.Instance.currentClientInstance == null)
            {
                return;
            }

            _heldBack = false;
            StoreClient c = PlayerStore.Instance.currentClientInstance.GetClientBlueprint();
            if (c != null && StoreClientInstance.IsCurrentClientStillHaveThingToSell())
            {
                c.OnDealAccepted();
            }
        });
    }

    // Called by OnWholesaleClick after a page when more is held back.
    public static bool HoldBack(StoreClient c, Dialogue hostLine)
    {
        if (!_busy || hostLine != null || c == null)
        {
            return true;
        }

        _heldBack = true;
        Action cb = c.onDealAccepted;
        if (cb != null)
        {
            ModSafety.Try("WholesaleAllPatch.Callback", cb);
        }

        return false;
    }

    // Another page held back, still on wholesale terms, and you can pay it.
    private static bool More()
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null || store.currentClientInstance == null)
        {
            return false;
        }

        StoreClient c = store.currentClientInstance.GetClientBlueprint();
        // Still on wholesale terms with goods of theirs on the counter (a page
        // the game just laid out) or held back on another page.
        if (c == null || !c.isOfferWholesale || (EmporiumEntry.Instance.GetAllNonOwnedItem().Count == 0 && !Held(c)))
        {
            return false;
        }

        int price = store.GetWholesalePrice();
        return price > 0 && store.playerCash >= price;
    }

    // Game versions without stock pages have no StockPageHelper.
    private static bool _noPaging;

    private static bool Held(StoreClient c)
    {
        if (_noPaging)
        {
            return false;
        }

        try
        {
            return HasHeld(c);
        }
        catch (Exception)
        {
            _noPaging = true;
            return false;
        }
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool HasHeld(StoreClient c)
    {
        return StockPageHelper.HasHeldStock(c);
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClient), "OnDealAccepted")]
public static class WholesaleAllQuietPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(StoreClient __instance, Dialogue hostLine)
    {
        return ModSafety.TryGet("WholesaleAllQuietPatch.Prefix", () => WholesaleAllPatch.HoldBack(__instance, hostLine), true);
    }
}
