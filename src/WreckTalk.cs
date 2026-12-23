using System;
using System.Collections.Generic;

// Why the storefront was wrecked, so the corridor can talk about the right
// thing (1.0.99). The game wrecks it for three reasons: the Butcher or John
// Smith getting back at you for turning them in, or a faction that hates you;
// the mod adds a faction answering for one of its own you killed. Customers
// used to say "people are saying you had it coming" even after you'd put the
// Butcher away.
public static class Wreck
{
    // "faction:<id>" from the game's own faction vandalism, "killed:<id>" from
    // the mod's retaliation; the day it happened.
    public static void Record(string by)
    {
        People.State.WreckBy = by;
        People.State.WreckDay = People.Today();
    }

    // Who did it, and the name to use: "revenge" (with who) or "faction" (with
    // the faction), or null when nobody knows.
    public static string Cause(out string who)
    {
        who = null;
        PlayerStore store = PlayerStore.Instance;
        if (store == null || !store.isVandalized)
        {
            return null;
        }

        int today = People.Today();
        StoreClientData d = store.storeClientData;
        if (d != null && d.isButcherVandalismDone && d.butcherVandalismMorningDay >= 0 && today - d.butcherVandalismMorningDay <= 6)
        {
            who = LocHelper.GetLocalizedClientName("name_the_butcher");
            return "revenge";
        }

        if (d != null && d.isJohnSmithVandalismDone && d.johnSmithReturnReportedDay >= 0 && today - d.johnSmithReturnReportedDay <= 8)
        {
            who = LocHelper.GetLocalizedClientName("name_john_smith");
            return "revenge";
        }

        string by = People.State.WreckBy;
        if (!string.IsNullOrEmpty(by) && today - People.State.WreckDay <= 6)
        {
            int colon = by.IndexOf(':');
            who = colon > 0 ? by.Substring(colon + 1) : null;
            return who != null ? "faction" : null;
        }

        return null;
    }

    public static readonly string[] RevengeOrdinary =
    Tr.L(new[] {
        "Heard {who}'s people did your front. For putting them away? Worth every scratch.",
        "People feel safer since {who} went away. Sorry about your shutter.",
        "Paint washes off. {who} is still locked up. I'd call that a win."
    });

    public static readonly string[] RevengeCrooked =
    Tr.L(new[] {
        "That's what talking to Security gets you around here.",
        "{who} had friends. You know that now."
    });

    public static readonly string[] FactionOwn =
    Tr.L(new[] {
        "You had it coming. Nobody crosses {fac} for free.",
        "Don't look at me like that. Ask yourself why {fac} came for your shop."
    });

    public static readonly string[] FactionOther =
    Tr.L(new[] {
        "I hear {fac} did your front. What did you do to them?",
        "Word is {fac} sent people round to your shutter. I'll be quick."
    });
}

// The game's faction vandalism: remember whose.
[HarmonyLib.HarmonyPatch(typeof(NightLog), "VandalizedByFaction")]
public static class WreckFactionPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(string factionId)
    {
        ModSafety.Try("Wreck.Faction", () => Wreck.Record("faction:" + factionId));
    }
}

// The Butcher and John Smith getting back at you make the paper.
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "HandleVandalism")]
public static class WreckRevengeNewsPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(PlayerStore __instance, out int __state)
    {
        StoreClientData d = __instance.storeClientData;
        __state = d == null ? 0 : (d.isButcherVandalismDone ? 1 : 0) | (d.isJohnSmithVandalismDone ? 2 : 0);
    }

    public static void Postfix(PlayerStore __instance, int __state)
    {
        ModSafety.Try("Wreck.News", () =>
        {
            StoreClientData d = __instance.storeClientData;
            if (d == null)
            {
                return;
            }

            string who = null;
            if (d.isButcherVandalismDone && (__state & 1) == 0)
            {
                who = LocHelper.GetLocalizedClientName("name_the_butcher");
            }
            else if (d.isJohnSmithVandalismDone && (__state & 2) == 0)
            {
                who = LocHelper.GetLocalizedClientName("name_john_smith");
            }

            if (who != null)
            {
                News.Add(Tr.T("Shopkeeper who turned in a wanted man hit back"), string.Format(Tr.T("The Lower Levels shop that helped Security catch {0} was smashed up overnight. Neighbours say they know who sent the men, and that the shopkeeper did the corridor a favour."), who), 3);
            }
        });
    }
}
