using System;
using System.Collections.Generic;

// Good customers bring you better things.
//
// Sellers who trust you (trust is earned by real business, at most two points
// a day; see People.OnTrade) keep their better finds for you. While a seller's
// goods are being picked (they are at the counter and haven't shown their
// offer yet), each item has a chance to be the best of a few picks from the
// same loot table instead of one:
//
//   has dealt with you before (2+ good trades)  15%, best of 2
//   a regular who trusts you   (6+)            30%, best of 2
//   your supplier              (12+)           45%, best of 3
//
// A supplier also sometimes saves one extra find for you (25% a visit).
// Better goods cost more, so this widens what you can buy, not what you earn
// for free. Buyers who trust you bring 10/20/30% more money to spend.
// Anyone with a grudge, or who you have shot, brings nothing extra.
public static class Supplier
{
    private static readonly Random Rng = new Random();
    private static readonly Dictionary<string, int> ValueCache = new Dictionary<string, int>();
    private static bool _rolling;
    private static string _lastTable;
    private static StoreClient _lastClient;
    public static string Why = Tr.T("no roll seen yet");
    public static bool Hooked;

    public static void Register()
    {
        ModHook.OnLootRolled += OnLootRolled;
        Hooked = true;
    }

    public static void Unregister()
    {
        ModHook.OnLootRolled -= OnLootRolled;
    }

    // 0 none, 1 dealt with you, 2 regular, 3 supplier.
    public static int Tier(Person p)
    {
        if (p == null || p.Grudge || p.Shot > 0 || p.Fate != People.Alive)
        {
            return 0;
        }

        return p.GoodTrades >= 12 ? 3 : p.GoodTrades >= 6 ? 2 : p.GoodTrades >= 2 ? 1 : 0;
    }

    public static StoreClient AtCounter()
    {
        PlayerStore store = PlayerStore.Instance;
        return store != null && store.currentClientInstance != null ? store.currentClientInstance.GetClientBlueprint() : null;
    }

    private static void OnLootRolled(LootRollContext ctx)
    {
        if (_rolling || ctx == null || string.IsNullOrEmpty(ctx.tableId) || string.IsNullOrEmpty(ctx.itemId))
        {
            return;
        }

        ModSafety.Try("Supplier.OnLootRolled", () =>
        {
            // Only a seller whose goods are being picked (not yet shown).
            StoreClient c = AtCounter();
            if (c == null || c.isIntroduced || c.clientIntent != StoreClient.ClientIntent.SELL)
            {
                Why = "roll " + ctx.tableId + ": " + (c == null ? Tr.T("nobody at the counter") : "client " + c.identifier + " introduced=" + c.isIntroduced + " intent=" + c.clientIntent);
                return;
            }

            _lastTable = ctx.tableId;
            _lastClient = c;
            Person who = People.Of(c);
            int tier = Tier(who);
            int chance = tier == 3 ? 45 : tier == 2 ? 30 : tier == 1 ? 15 : 0;
            Why = "roll " + ctx.tableId + " for " + c.identifier + ": person " + (who == null ? "none" : who.Name + " trades " + who.GoodTrades) + Tr.T(", tier ") + tier;
            if (chance == 0 || Rng.Next(100) >= chance)
            {
                return;
            }

            string rolled = ctx.itemId;
            ctx.itemId = Best(ctx.tableId, rolled, tier == 3 ? 3 : 2);
            if (ctx.itemId != rolled)
            {
                UnityEngine.Debug.Log("[MoreConsequences] supplier (tier " + tier + ") brought " + ctx.itemId + " (" + ValueOf(ctx.itemId) + ") instead of " + rolled + " (" + ValueOf(rolled) + ")");
            }
        });
    }

    // The most valuable of `picks` rolls from the table (`first` counts as one).
    private static string Best(string table, string first, int picks)
    {
        string best = first;
        int bestValue = ValueOf(first);
        for (int i = 1; i < picks; i++)
        {
            string other = Roll(table);
            int v = ValueOf(other);
            if (v > bestValue)
            {
                best = other;
                bestValue = v;
            }
        }

        return best;
    }

    private static int ValueOf(string id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return -1;
        }

        int v;
        if (ValueCache.TryGetValue(id, out v))
        {
            return v;
        }

        v = -1;
        GameItem item = ItemSpawner.Spawn(id);
        if (item != null)
        {
            v = (int)item.GetNegociatedValue();
            item.Destroy();
        }

        ValueCache[id] = v;
        return v;
    }

    // Roll without our own hook upgrading the result.
    private static string Roll(string table)
    {
        _rolling = true;
        try
        {
            return ModHelper.RollLootTable(table);
        }
        finally
        {
            _rolling = false;
        }
    }

    // The buying side of the same trust: a regular who buys from you brings
    // more to spend (10%, 20% or 30% more budget by tier). Over budget the
    // game only takes what they have left, so this is real extra money.
    private static int BudgetBonus(int tier)
    {
        return tier == 3 ? 30 : tier == 2 ? 20 : tier == 1 ? 10 : 0;
    }

    public static bool BringsMore(StoreClient c, Person p)
    {
        return c != null && c.useClientBudget && c.GetBudget() > 0 && Tier(p) > 0
            && (c.clientIntent == StoreClient.ClientIntent.BUY || c.clientIntent == StoreClient.ClientIntent.SELLNBUY);
    }

    public static void OnArrive(StoreClient c, Person p)
    {
        if (!BringsMore(c, p))
        {
            return;
        }

        int budget = c.GetBudget();
        c.OverrideBudget(budget + budget * BudgetBonus(Tier(p)) / 100);
    }

    // Before the offer opens: a supplier may add one find they kept for you.
    public static void OnIntroduced(StoreClient c)
    {
        if (c == null || c.isIntroduced || c != _lastClient || _lastTable == null || c.clientIntent != StoreClient.ClientIntent.SELL)
        {
            return;
        }

        Person p = People.Of(c);
        if (Tier(p) < 3 || Rng.Next(100) >= 25)
        {
            return;
        }

        string id = Best(_lastTable, null, 4);
        if (string.IsNullOrEmpty(id))
        {
            return;
        }

        PlayerStore.Instance.AddDirectSellingItemToTable(id);
        Notice.Log(p.Name + Tr.T(" kept something back for you: \"Saved this one. Didn't show it to anyone else.\""), Notice.Good);
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClient), "OnIntroduced")]
public static class SupplierIntroPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(StoreClient __instance)
    {
        ModSafety.Try("SupplierIntroPatch.Prefix", () => Supplier.OnIntroduced(__instance));
    }
}
