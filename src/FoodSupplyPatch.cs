using System;
using System.Collections.Generic;
using System.Linq;

// Nobody selling you what your shop runs on for days (bad luck in the game's
// random customer draw) stalls your trade. For each kind of goods (food,
// medical supplies, materials, household goods): if you've been selling it in
// the last few days (or, for food, keep animals to feed) and no seller of it
// has reached your counter in two full days, word gets round and a scavenger
// may bring some: at most one a day, likelier the better the Lower Levels see
// you. Trades you don't deal in never trigger it.
public static class FoodSupply
{
    private sealed class Trade
    {
        public string Type, Id, Key, Words;
    }

    private static readonly Random Rng = ModRandom.New();

    private static readonly Trade[] Trades =
    {
        new Trade { Type = "FOOD", Id = "scavGenericFoodSeller", Key = "food", Words = "food" },
        new Trade { Type = "MEDICAL", Id = "scavGenericMedSeller", Key = "med", Words = Tr.T("medical supplies") },
        new Trade { Type = "MATERIAL", Id = "scavGenericMaterialSeller", Key = "material", Words = "materials" },
        new Trade { Type = "HOUSEHOLD_GOOD", Id = "scavGenericHouseholdSeller", Key = "household", Words = Tr.T("household goods") },
    };

    private const int NeedDays = 5;

    private static bool Is(GameItem item, Trade t)
    {
        return item != null && (t.Type == "FOOD" ? IsFood(item) || item.IsGameItemType("FOOD") : item.IsGameItemType(t.Type));
    }

    private static int SeenDay(Trade t)
    {
        int d;
        return t.Type == "FOOD" ? Aftermath.State.FoodSeenDay : (Aftermath.State.SupplySeen.TryGetValue(t.Type, out d) ? d : -1);
    }

    private static void SetSeen(Trade t, int day)
    {
        if (t.Type == "FOOD") Aftermath.State.FoodSeenDay = day;
        else Aftermath.State.SupplySeen[t.Type] = day;
    }

    private static bool Promised(Trade t, int today)
    {
        int d;
        return t.Type == "FOOD" ? Aftermath.State.FoodPromisedDay == today : Aftermath.State.SupplyPromised.TryGetValue(t.Type, out d) && d == today;
    }

    private static void SetPromised(Trade t, int day)
    {
        if (t.Type == "FOOD") Aftermath.State.FoodPromisedDay = day;
        else Aftermath.State.SupplyPromised[t.Type] = day;
    }

    // Do you actually need this trade? You sold it lately, or (food) you keep animals.
    private static bool Needed(Trade t, int today)
    {
        int sold;
        if (Aftermath.State.SupplySold.TryGetValue(t.Type, out sold) && today - sold <= NeedDays)
        {
            return true;
        }

        if (t.Type == "FOOD" && EmporiumEntry.Instance != null)
        {
            foreach (GameItem it in EmporiumEntry.Instance.GetInvItems())
            {
                if (it != null && it.identifier != null && it.identifier.IndexOf("cage", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static void OnPlayerSold(GameItem item)
    {
        foreach (Trade t in Trades)
        {
            if (Is(item, t))
            {
                Aftermath.State.SupplySold[t.Type] = People.Today();
            }
        }
    }

    public static void OnPlayerBought(GameItem item)
    {
        foreach (Trade t in Trades)
        {
            if (Is(item, t))
            {
                SetSeen(t, People.Today());
            }
        }
    }

    public static bool IsFood(GameItem item)
    {
        return item != null && (item.IsTag("FOOD") || item.IsTag("FRESH_FOOD") || item.IsTag("PROCESSED_FOOD"));
    }

    // A food seller only counts once they are actually at the counter: a seller
    // drawn into the day's line who never gets served (closing time, a long
    // queue) used to reset the count and starve the fallback.
    public static void OnAtCounter(StoreClient c)
    {
        if (c == null || string.IsNullOrEmpty(c.identifier))
        {
            return;
        }

        string id = c.identifier;
        bool sells = c.clientIntent == StoreClient.ClientIntent.SELL || c.clientIntent == StoreClient.ClientIntent.SELLNBUY || c.clientIntent == StoreClient.ClientIntent.BARTER;
        if (!sells || id.IndexOf("buyer", StringComparison.OrdinalIgnoreCase) >= 0 || id.IndexOf("thief", StringComparison.OrdinalIgnoreCase) >= 0 || id.IndexOf("tourist", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return;
        }

        foreach (Trade t in Trades)
        {
            if (id.IndexOf(t.Key, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                SetSeen(t, People.Today());
            }
        }
    }

    // Selling food to the food bank (half price, triple Lower Levels standing in
    // the base game) also feeds the corridor: nobody needs to steal food from
    // you for a while, and the morning report says so.
    public static void OnFoodBankSale(GameItem item, int paid)
    {
        if (!IsFood(item))
        {
            return;
        }

        int today = People.Today();
        Aftermath.State.FoodBankGiven += Math.Max(1, paid * 2);
        Aftermath.State.FoodBankUntil = Math.Max(Aftermath.State.FoodBankUntil, today + 5);
    }

    public static void OnDayStart(PlayerStore store)
    {
        if (store == null || store.storeClientManager == null)
        {
            return;
        }

        int today = People.Today();
        if (Aftermath.State.FoodBankGiven > 0)
        {
            Notice.Log(Tr.T("The food bank handed out the food you sold them (about ") + Aftermath.State.FoodBankGiven + Tr.T("₵ worth). Nobody on your corridor needs to steal food from you until day ") + Aftermath.State.FoodBankUntil + ".", Notice.Good);
            Aftermath.State.FoodBankGiven = 0;
        }

        if (today < 4)
        {
            return;
        }

        // At most one scavenger a day: the trade that has waited longest
        // (food first on a tie). The others keep their place for the next days.
        Trade due = null;
        int dueSeen = int.MaxValue;
        foreach (Trade t in Trades)
        {
            int seen = SeenDay(t);
            if (seen < 0 || seen > today || !Needed(t, today))
            {
                // Not part of your trade right now: the clock only starts once it is.
                SetSeen(t, today);
                continue;
            }

            // Two full days with none: seen on day N, nothing on N+1 and N+2,
            // the scavenger comes on N+3.
            if (today - seen >= 3 && seen < dueSeen)
            {
                due = t;
                dueSeen = seen;
            }
        }

        // Whether a scavenger bothers depends on how the Lower Levels (where
        // scavengers come from) see you: likely when they like you, rare when
        // they don't, and half as likely while they hold a vendetta. Each extra
        // day of waiting makes it likelier, so it comes in the end.
        if (due != null)
        {
            int rep = StoreReputation.GetLLReputation();
            int chance = Math.Max(10, Math.Min(90, 40 + rep + 15 * (today - dueSeen - 3)));
            if (People.IsVendetta("FACTION_LOWER_LEVEL"))
            {
                chance /= 2;
            }

            if (Rng.Next(100) >= chance)
            {
                return;
            }

            SetPromised(due, today);
            SetSeen(due, today);
            string bag = (due.Type == "FOOD" ? Tr.T("a bag of it") : Tr.T("a bag of them"));
            Notice.Log(rep >= 30
                ? Tr.T("Word got round you're short of ") + due.Words + Tr.T(". A scavenger who likes your shop is bringing ") + bag + Tr.T(" today.")
                : rep < 0
                    ? Tr.T("Nobody has brought you ") + due.Words + Tr.T(" in days, and the Lower Levels aren't fond of you. One scavenger will come today anyway, with ") + bag + "."
                    : Tr.T("Word got round that nobody has brought you ") + due.Words + Tr.T(" in days. A scavenger with ") + bag + Tr.T(" is coming today."),
                Notice.Neutral);
        }
    }

    // The promised seller joins when the day's customers are drawn (shutter
    // open), so a reload after the morning report does not lose them.
    public static void OnGenerate()
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null || store.storeClientManager == null)
        {
            return;
        }

        foreach (Trade t in Trades)
        {
            if (!Promised(t, People.Today()))
            {
                continue;
            }

            bool there = false;
            foreach (StoreClient c in store.storeClientManager.clientStack)
            {
                if (c != null && c.identifier == t.Id)
                {
                    there = true;
                    break;
                }
            }

            StoreClient seller = there ? null : StoreClientListSupplier.CreateScavGenericSeller(t.Type, t.Id);
            if (seller != null)
            {
                store.storeClientManager.AddClient(seller);
            }
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreReputation), "OnItemTraded")]
public static class FoodSupplyTradePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(bool isPlayerSold, GameItem gameItem, StoreClient storeClient, int originalValue)
    {
        ModSafety.Try("FoodSupplyTradePatch.Postfix", () =>
        {
            if (!isPlayerSold)
            {
                FoodSupply.OnPlayerBought(gameItem);
            }
            else if (storeClient == null || storeClient.identifier != "foodBankBuyer")
            {
                FoodSupply.OnPlayerSold(gameItem);
            }

            if (isPlayerSold && storeClient != null && storeClient.identifier == "foodBankBuyer")
            {
                FoodSupply.OnFoodBankSale(gameItem, originalValue);
            }
        });
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class FoodSupplyDayPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(PlayerStore __instance)
    {
        ModSafety.Try("FoodSupplyDayPatch.Postfix", () => FoodSupply.OnDayStart(__instance));
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientManager), "GenerateClient")]
public static class FoodSupplyGeneratePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("FoodSupplyGeneratePatch.Postfix", FoodSupply.OnGenerate);
    }
}

// Barter skips the game's trade hook, so food (or anything) you take in a
// barter is counted here.
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "AcceptBarter")]
public static class FoodSupplyBarterPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(out List<GameItem> __state)
    {
        List<GameItem> got = null;
        ModSafety.Try("FoodSupplyBarterPatch.Prefix", () =>
        {
            EmporiumEntry e = EmporiumEntry.Instance;
            got = e != null && e.frontInvinvElement != null ? e.frontInvinvElement.childItems.Where(i => i != null && !GeneralHelper.IsItemOwned(i)).ToList() : null;
        });
        __state = got;
    }

    public static void Postfix(List<GameItem> __state)
    {
        if (__state == null)
        {
            return;
        }

        ModSafety.Try("FoodSupplyBarterPatch.Postfix", () =>
        {
            foreach (GameItem i in __state)
            {
                FoodSupply.OnPlayerBought(i);
            }
        });
    }
}
