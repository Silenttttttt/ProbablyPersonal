using System;
using System.Linq;

// Credit for people you know.
//
// Vanilla: a customer short on cash can still have the goods if you say Yes
// to the budget warning; the rest is simply lost (the mod counts that as
// generosity and the corridor notices).
//
// Now regulars (been in before, alive, not a story character) get a third
// answer: "On their tab". They take the goods, owe you the rest and come back
// within a few days to settle. How that goes depends on who they are: loyal
// people pay and add a little, broke ones may need more time, and someone who
// keeps not paying eventually skips out and their standing with you sinks.
public static class Tab
{
    public const int MaxTab = 400;
    private static readonly Random Rng = ModRandom.New();

    // Set while the tab sale goes through, so the sale isn't also counted as generosity.
    public static StoreClient Selling;

    // Debug: why the last budget warning did or didn't offer a tab.
    public static string LastWhy = "no budget warning yet";

    public static string Why(StoreClient c)
    {
        Person p = People.Of(c);
        if (p == null) return "no person record";
        return "unique " + p.Unique + ", fate " + p.Fate + ", aug " + (p.AugDay >= 0 || c.isAug) + ", visits " + p.Visits + ", trust " + p.GoodTrades
            + ", grudge " + p.Grudge + ", fake debt " + p.FakeDebt + ", tab " + p.TabDebt + ", misses " + p.TabMisses
            + ", archetype " + p.Archetype + " (known " + (!string.IsNullOrEmpty(p.Archetype) && StoreClientListDict.storeClientDict.ContainsKey(p.Archetype)) + "), sprite " + p.Sprite;
    }

    public static bool Eligible(StoreClient c, out Person p)
    {
        p = People.Of(c);
        return p != null && !p.Unique && p.Fate == People.Alive && p.AugDay < 0 && !c.isAug
            && (p.Visits >= 2 || p.GoodTrades >= 1) && !p.Grudge && p.FakeDebt <= 0
            && p.TabDebt < MaxTab && p.TabMisses < 2
            && !string.IsNullOrEmpty(p.Archetype) && !string.IsNullOrEmpty(p.Sprite)
            && StoreClientListDict.storeClientDict.ContainsKey(p.Archetype);
    }

    // The budget warning is up: offer the tab as a third button.
    public static void OnConfirmPanel(NegociationUIManager ui, NegotiationTabletFrame frame)
    {
        PlayerStore store = PlayerStore.Instance;
        StoreClient c = store != null && store.currentClientInstance != null ? store.currentClientInstance.GetClientBlueprint() : null;
        Person p;
        LastWhy = c == null ? "no client" : frame == null ? "no frame" : Why(c);
        if (c == null || frame == null || !Eligible(c, out p))
        {
            LastWhy = "not offered: " + LastWhy;
            return;
        }

        int shortfall = ui.GetMultiSellValue() - c.GetBudget();
        if (shortfall <= 0)
        {
            LastWhy = "no shortfall (" + shortfall + ")";
            return;
        }

        LastWhy = "offered: " + LastWhy;

        int owed = Math.Min(shortfall, MaxTab - p.TabDebt);
        frame.confirmText.text += "\n<size=85%>" + p.Name + Pron.Fill(p, " could owe you the " + owed + "₵ instead") + (p.TabDebt > 0 ? " (already owes " + p.TabDebt + "₵)" : "") + ".</size>";
        TabletUI.ClearChildren(frame.confirmButtonHost);
        const float W = 160f;
        TabletUI.BigButton(frame, frame.confirmButtonHost, 14f, 0f, LocHelper.GetLocalizedMainMenu("yes"), ui.OnConfirmPanelYes, W);
        TabletUI.BigButton(frame, frame.confirmButtonHost, 14f + W + 10f, 0f, "On their tab", () => ModSafety.Try("Tab.Sell", () => Sell(ui, c, p, owed)), W);
        TabletUI.BigButton(frame, frame.confirmButtonHost, 14f + 2f * (W + 10f), 0f, LocHelper.GetLocalizedMainMenu("no"), ui.OnConfirmPanelNo, W);
    }

    private static void Sell(NegociationUIManager ui, StoreClient c, Person p, int owed)
    {
        int cash = PlayerStore.Instance.playerCash;
        Selling = c;
        try
        {
            ui.OnConfirmPanelYes();
        }
        finally
        {
            Selling = null;
        }

        if (PlayerStore.Instance.playerCash <= cash)
        {
            return; // the sale didn't go through
        }

        p.TabDebt += owed;
        if (p.TabDueDay < 0)
        {
            p.TabDueDay = People.Today() + 2 + Rng.Next(3);
        }

        Notice.Post(p.Name + " owes you " + p.TabDebt + "₵ on tab.",
            p.Name + " took the goods and owes you " + owed + "₵" + (p.TabDebt > owed ? " (" + p.TabDebt + "₵ in all)" : "") + Pron.Fill(p, ". {They} said {they}'d be back in a few days to settle up."),
            Notice.Neutral);
    }

    public static bool CanReturn(Person p)
    {
        return p != null && p.TabDebt > 0 && p.TabDueDay >= 0 && p.Fate == People.Alive && p.AugDay < 0
            && !string.IsNullOrEmpty(p.Archetype) && !string.IsNullOrEmpty(p.Sprite) && StoreClientListDict.storeClientDict.ContainsKey(p.Archetype);
    }

    // Back at the counter with a tab to settle (once per visit).
    public static void OnArrive(StoreClient c, Person p)
    {
        if (p == null || p.TabDebt <= 0)
        {
            return;
        }

        int today = People.Today();
        p.TabDueDay = -1;
        int chance = 75;
        if (p.Trait == "loyal") chance = 95;
        else if (p.Trait == "flush") chance = 90;
        else if (p.Trait == "broke") chance = 45;
        if (p.Faction == "FACTION_BLACK_MARKET") chance -= 15;
        if (p.Shot > 0) chance -= 30;
        chance += Math.Min(15, p.GoodTrades * 3);

        int debt = p.TabDebt;
        if (Rng.Next(100) < chance)
        {
            int extra = p.Trait == "loyal" || p.GoodTrades >= 5 ? Math.Max(2, debt / 10) : 0;
            PlayerStore.Instance.playerCash += debt + extra;
            p.TabDebt = 0;
            p.TabMisses = 0;
            p.GoodTrades += 1;
            Notice.Post(p.Name + " settled the tab: " + (debt + extra) + "₵.",
                p.Name + " paid off the " + debt + "₵ tab" + (extra > 0 ? " and put " + extra + "₵ on top: \"For trusting me.\"" : ": \"Told you I was good for it.\""),
                Notice.Good);
            return;
        }

        if (p.Trait == "broke" && debt >= 20 && p.TabMisses == 0)
        {
            int part = debt / 2;
            PlayerStore.Instance.playerCash += part;
            p.TabDebt -= part;
            p.TabMisses++;
            p.TabDueDay = today + 3 + Rng.Next(3);
            Notice.Post(p.Name + " paid half the tab.",
                p.Name + " counted out " + part + "₵ in small change: \"It's all I've got this week. The rest soon, I swear.\" Still owed: " + p.TabDebt + "₵.",
                Notice.Neutral);
            return;
        }

        p.TabMisses++;
        if (p.TabMisses >= 2)
        {
            Default(p, Pron.Fill(p, " shrugged when you brought up the tab: \"What tab?\" ") + "The " + p.TabDebt + "₵ is gone, and so is your trust in " + Pron.Fill(p, "{them}."));
            return;
        }

        p.TabDueDay = today + 3 + Rng.Next(3);
        Notice.Post(p.Name + " can't pay the tab yet.",
            p.Name + " couldn't pay the " + p.TabDebt + "₵: \"Next week. Things are tight.\" That's the one extension; " + Pron.Fill(p, "skip again and it's a debt {they're} dodging."),
            Notice.Neutral);
    }

    private static void Default(Person p, string what)
    {
        p.TabDebt = 0;
        p.TabDueDay = -1;
        p.TabMisses = 2;
        p.GoodTrades = Math.Max(0, p.GoodTrades - 3);
        p.TrustXp = 0;
        p.Grudge = true;
        Notice.Log(p.Name + what, Notice.Bad);
    }

    // Each morning: someone two weeks past due who never showed up has skipped town on you.
    public static void OnDayStart()
    {
        int today = People.Today();
        foreach (Person p in People.State.All.Values)
        {
            if (p.TabDebt > 0 && p.TabDueDay >= 0 && today - p.TabDueDay >= 6)
            {
                Default(p, " never came back to settle " + Pron.Fill(p, "{their}") + " tab. The " + p.TabDebt + "₵ is written off, and you won't extend " + Pron.Fill(p, "{them}") + " credit again.");
            }
            else if (p.TabDebt > 0 && p.Fate != People.Alive)
            {
                Notice.Log(p.Name + "'s tab of " + p.TabDebt + "₵ died with " + Pron.Fill(p, "{them}") + ".", Notice.Neutral);
                p.TabDebt = 0;
                p.TabDueDay = -1;
            }
        }
    }

    public static string Status(Person p)
    {
        return p != null && p.TabDebt > 0 ? "Owes " + p.TabDebt + "₵ on tab" : null;
    }
}

[HarmonyLib.HarmonyPatch(typeof(NegociationUIManager), "OpenConfirmPanel")]
public static class TabConfirmPatch
{
    public static void Postfix(NegociationUIManager __instance, NegotiationTabletFrame ___frame)
    {
        ModSafety.Try("TabConfirmPatch.Postfix", () => Tab.OnConfirmPanel(__instance, ___frame));
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class TabDayPatch
{
    public static void Postfix()
    {
        ModSafety.Try("TabDayPatch.Postfix", Tab.OnDayStart);
    }
}
