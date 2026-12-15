using System;
using System.Collections.Generic;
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

    public static int ForceChance = -1;   // debug

    public static int Chance(StoreClient c, GameItem item)
    {
        if (ForceChance >= 0)
        {
            return ForceChance;
        }

        if (c == null)
        {
            return 100;
        }

        if (c.isSecurity || c.clientFaction == StoreClient.FACTION_SECURITY)
        {
            return 100;
        }

        // A wanted fugitive doesn't walk into Security to report anyone,
        // and neither does an aug hiding in someone's skin.
        if (c.isWanted || c.isAug)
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
        return told;
    }

    // ---- reports wait until the buyer has walked out ----
    // The game books a sale on your file the moment it's made. A buyer who
    // is going to report it has to leave first: shot, killed or taken by
    // Security at the counter, they tell no one.
    private sealed class Pending
    {
        public StoreClient Client;
        public List<KeyValuePair<string, int>> Crimes = new List<KeyValuePair<string, int>>();
        public bool Cancelled;
    }

    private static readonly List<Pending> Waiting = new List<Pending>();

    private static Pending For(StoreClient c)
    {
        Pending w = Waiting.Find(x => x.Client == c);
        if (w == null)
        {
            w = new Pending { Client = c };
            Waiting.Add(w);
        }

        return w;
    }

    // Security buys in person: it's on file at once. Everyone else, later.
    public static bool Defer(StoreClient c)
    {
        return c != null && !c.isSecurity && c.clientFaction != StoreClient.FACTION_SECURITY;
    }

    // What the game would book for this item, held until they leave.
    public static void Hold(SecData sec, GameItem item, StoreClient c)
    {
        Pending w = For(c);
        if (item.IsTag("STOLEN_TAG"))
        {
            int pct = item.GetTagReadonly("STOLEN_VALUE_INT").GetInt();
            int a = RNG.MultiplyAndRound((int)item.GetNegociatedValue(), pct / 100f);
            w.Crimes.Add(new KeyValuePair<string, int>("FENCING", sec.ApplyCrimeModifier(c, a)));
        }

        if (item.IsTag("CONTRABAND_ITEM_TAG"))
        {
            int v = sec.ApplyCrimeModifier(c, (int)item.GetNegociatedValue());
            string crime = item.IsGameItemType("SUBSTANCE") ? "DRUG_TRAFFICKING"
                : item.IsGameItemType("WEAPON") ? "WEAPON_TRAFFICKING"
                : item.IsGameItemType("ACCESS_CARD") ? "CARD_TRAFFICKING"
                : "CONTRABAND_TRAFFICKING";
            w.Crimes.Add(new KeyValuePair<string, int>(crime, v));
        }
    }

    public static void Cancel(StoreClient c)
    {
        Pending w = c != null ? Waiting.Find(x => x.Client == c) : null;
        if (w != null)
        {
            w.Cancelled = true;
        }
    }

    // Everyone who has left (anyone but the person at the counter, or
    // everyone when the shutter comes down) goes to Security now.
    public static void Settle(bool all)
    {
        StoreClient here = null;
        if (!all && PlayerStore.Instance != null && PlayerStore.Instance.currentClientInstance != null)
        {
            here = PlayerStore.Instance.currentClientInstance.GetClientBlueprint();
        }

        SecData sec = PlayerStore.Instance != null ? PlayerStore.Instance.secData : null;
        foreach (Pending w in Waiting.ToArray())
        {
            if (w.Client == here)
            {
                continue;
            }

            Waiting.Remove(w);
            Person p = People.Of(w.Client);
            if (w.Cancelled || w.Crimes.Count == 0 || sec == null || (p != null && p.Fate != People.Alive))
            {
                continue;
            }

            foreach (KeyValuePair<string, int> cr in w.Crimes)
            {
                sec.CommitCrime(cr.Key, cr.Value);
                Witnesses.Add(p, cr.Key, cr.Value);
            }

            string who = p != null ? p.Name : w.Client.displayName;
            Notice.Log(who + (p != null ? Pron.Fill(p, Tr.T(" told Security what you sold {them}. It's on your file now.")) : Tr.T(" told Security what you sold them. It's on your file now.")), Notice.Bad);
        }
    }

    public static void Reset() { Waiting.Clear(); }

    public static int WaitingCount() { return Waiting.Count; }
}

[HarmonyLib.HarmonyPatch(typeof(SecData), "CheckSoldContraband")]
public static class ReportSalePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(SecData __instance, GameItem gameItem, StoreClient client)
    {
        if (gameItem == null || client == null || (!gameItem.IsTag("STOLEN_TAG") && !gameItem.IsTag("CONTRABAND_ITEM_TAG")))
        {
            return true;
        }

        return ModSafety.TryGet("ReportSalePatch.Prefix", () =>
        {
            if (client.isNoContributeToEvidence || !Report.Reported(client, gameItem))
            {
                return false;
            }

            if (!Report.Defer(client))
            {
                return true;
            }

            Report.Hold(__instance, gameItem, client);
            return false;
        }, true);
    }
}

// A new customer at the counter: whoever was here before has left.
[HarmonyLib.HarmonyPatch(typeof(StoreUIManager), "OnNextClientArrived")]
public static class ReportLeftPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix()
    {
        ModSafety.Try("ReportLeftPatch.Prefix", () => Report.Settle(false));
    }
}

// Shot at the counter: no report.
[HarmonyLib.HarmonyPatch(typeof(AugHelper), "GetShootResult")]
public static class ReportShotPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix()
    {
        ModSafety.Try("ReportShotPatch.Prefix", () =>
        {
            StoreClientInstance shot = AugHelper.GetShotClient();
            Report.Cancel(shot != null ? shot.GetClientBlueprint() : null);
        });
    }
}

// Reported to Security at the counter: they leave with an escort, not to
// file a report on you.
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "OnCustomerReported")]
public static class ReportArrestPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix()
    {
        ModSafety.Try("ReportArrestPatch.Prefix", () =>
        {
            PlayerStore ps = PlayerStore.Instance;
            Report.Cancel(ps != null && ps.currentClientInstance != null ? ps.currentClientInstance.GetClientBlueprint() : null);
        });
    }
}
