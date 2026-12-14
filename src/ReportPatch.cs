using System;
using System.Runtime.CompilerServices;

// A contraband sale only goes on your Security file if the buyer reports it.
//
// Vanilla: every stolen or contraband item you sell is booked as fencing or
// trafficking, whoever bought it (scaled down by faction). Nobody walks to
// Security to report the dealer who just sold them their fix. Now each buyer
// decides once per visit: an addict buying for themselves or a regular who
// trusts you almost never talks, Security always does, the Upper Levels
// often do, a grudge makes it likely. The morning report names who did.
public static class Report
{
    private static readonly Random Rng = ModRandom.New();
    private static readonly ConditionalWeakTable<StoreClient, object> Decided = new ConditionalWeakTable<StoreClient, object>();
    private static readonly object Yes = new object();
    private static readonly object No = new object();

    public static int Chance(StoreClient c, GameItem item)
    {
        if (c == null)
        {
            return 100;
        }

        if (c.isSecurity || c.clientFaction == StoreClient.FACTION_SECURITY)
        {
            return 100;
        }

        // A wanted fugitive doesn't walk into Security to report anyone.
        if (c.isWanted)
        {
            return 0;
        }

        // Your suppliers (the chem courier and the rest) are in the same
        // trade: they don't report the shop they deal with.
        if (c.identifier != null && c.identifier.StartsWith("courrier", StringComparison.Ordinal))
        {
            return 0;
        }

        Person p = People.Of(c);
        bool outlaw = c.clientFaction == "FACTION_BLACK_MARKET" || c.clientFaction == "FACTION_REVOLUTION" || c.clientFaction == "FACTION_CARTEL";
        int n;
        switch (c.clientFaction)
        {
            case StoreClient.FACTION_UPPER: n = 60; break;
            case "FACTION_BLACK_MARKET":
            case "FACTION_REVOLUTION": n = 10; break;
            case "FACTION_CARTEL": n = 0; break;
            default: n = 35; break;
        }

        // Buying drugs for themselves: they're not going to Security.
        if (item != null && item.IsGameItemType("SUBSTANCE") && c.IsClientBuyingThisItem(item))
        {
            n = Math.Min(n, 5);
        }

        if (p != null)
        {
            if (p.GoodTrades >= 6 || (p.Trait == "loyal" && p.GoodTrades >= 2) || p.Trait == "trusting")
            {
                n = Math.Min(n, 5);
            }

            if (p.Trait == "sharp" || p.Trait == "connected")
            {
                n += 10;
            }

            if (p.Grudge)
            {
                n += 30;
            }
        }

        // Security sweep / corridor strike (MoreEvents).
        n += MoreEvents.ReportShift();
        n = n * Features.ReportPercent / 100;

        // Outlaws settle things their own way, grudge or not, and never
        // report the goods they came to buy (that's their own business).
        if (outlaw)
        {
            if (item != null && c.IsClientBuyingThisItem(item))
            {
                return 0;
            }

            n = Math.Min(n, 5);
        }

        return Severity.Against(Math.Max(0, Math.Min(100, n)));
    }

    // True: let the game book it. Decided once per visit, on the first item.
    public static bool Reported(StoreClient c, GameItem item)
    {
        if (c == null)
        {
            return true;
        }

        object d;
        if (Decided.TryGetValue(c, out d))
        {
            return d == Yes;
        }

        bool told = Rng.Next(100) < Chance(c, item);
        Decided.Add(c, told ? Yes : No);
        if (told && !c.isSecurity && c.clientFaction != StoreClient.FACTION_SECURITY)
        {
            Person p = People.Of(c);
            string who = p != null ? p.Name : c.displayName;
            Notice.Log(who + (p != null ? Pron.Fill(p, Tr.T(" told Security what you sold {them}. It's on your file now.")) : Tr.T(" told Security what you sold them. It's on your file now.")), Notice.Bad);
        }

        return told;
    }
}

[HarmonyLib.HarmonyPatch(typeof(SecData), "CheckSoldContraband")]
public static class ReportSalePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(GameItem gameItem, StoreClient client)
    {
        if (gameItem == null || client == null || (!gameItem.IsTag("STOLEN_TAG") && !gameItem.IsTag("CONTRABAND_ITEM_TAG")))
        {
            return true;
        }

        return ModSafety.TryGet("ReportSalePatch.Prefix", () => Report.Reported(client, gameItem), true);
    }
}
