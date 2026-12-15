using System;
using System.Linq;

// Credit for people you know.
//
// Vanilla: a customer short on cash can still have the goods if you say Yes
// to the budget warning; the rest is simply lost (the mod counts that as
// generosity and the corridor notices).
//
// Now regulars (traded well with you before, alive, not a story character) get a third
// answer: "On their tab". They take the goods, owe you the rest and come back
// within a few days to settle. How that goes depends on who they are: loyal
// people usually pay, broke ones often can't, and someone who keeps not paying
// eventually skips out and their standing with you sinks.
//
// Credit is a real risk, not free money: each person has a credit limit that
// grows slowly with trust, they can only run one tab at a time, and even a
// good regular fails to pay now and then.
public static class Tab
{
    public const int MaxTab = 250;
    public const int MinTab = 10; // smaller shortfalls aren't worth a tab
    private static readonly Random Rng = ModRandom.New();

    // Set while the tab sale goes through, so the sale isn't also counted as generosity.
    public static StoreClient Selling;

    // Debug: why the last budget warning did or didn't offer a tab.
    public static string LastWhy = Tr.T("no budget warning yet");

    public static string Why(StoreClient c)
    {
        Person p = People.Of(c);
        if (p == null) return Tr.T("no person record");
        return "unique " + p.Unique + ", fate " + p.Fate + ", aug " + (p.AugDay >= 0 || c.isAug) + ", visits " + p.Visits + ", trust " + p.GoodTrades
            + Tr.T(", grudge ") + p.Grudge + Tr.T(", fake debt ") + p.FakeDebt + Tr.T(", tab ") + p.TabDebt + Tr.T(", misses ") + p.TabMisses
            + Tr.T(", archetype ") + p.Archetype + Tr.T(" (known ") + (!string.IsNullOrEmpty(p.Archetype) && StoreClientListDict.storeClientDict.ContainsKey(p.Archetype)) + "), sprite " + p.Sprite;
    }

    public static bool Eligible(StoreClient c, out Person p)
    {
        p = People.Of(c);
        return p != null && !p.Unique && p.Fate == People.Alive && p.AugDay < 0 && !c.isAug
            && p.GoodTrades >= 1 && !p.Grudge && p.FakeDebt <= 0
            && p.TabDebt <= 0 && p.TabMisses < 2
            && !string.IsNullOrEmpty(p.Archetype) && !string.IsNullOrEmpty(p.Sprite)
            && StoreClientListDict.storeClientDict.ContainsKey(p.Archetype);
    }

    // How much this person can owe you: starts small and grows with trust.
    public static int Limit(Person p)
    {
        double l = 40 + 12 * Math.Min(p.GoodTrades, 15);
        if (p.Trait == "broke") l *= 0.5;
        else if (p.Trait == "flush") l *= 1.5;
        else if (p.Trait == "loyal") l *= 1.25;
        if (p.Faction == "FACTION_BLACK_MARKET") l *= 0.75;
        return Math.Min(MaxTab, (int)(l / 5) * 5);
    }

    // The budget warning is up: offer the tab as a third button.
    public static void OnConfirmPanel(NegociationUIManager ui, NegotiationTabletFrame frame)
    {
        PlayerStore store = PlayerStore.Instance;
        StoreClient c = store != null && store.currentClientInstance != null ? store.currentClientInstance.GetClientBlueprint() : null;
        Person p;
        LastWhy = c == null ? Tr.T("no client") : frame == null ? Tr.T("no frame") : Why(c);
        if (c == null || frame == null || !Eligible(c, out p))
        {
            LastWhy = Tr.T("not offered: ") + LastWhy;
            string why = NoTabReason(c);
            if (frame != null && why != null)
            {
                frame.confirmText.text += "\n<size=85%>" + why + "</size>";
            }

            return;
        }

        int shortfall = ui.GetMultiSellValue() - c.GetBudget();
        if (shortfall <= 0)
        {
            LastWhy = Tr.T("no shortfall (") + shortfall + ")";
            return;
        }

        if (shortfall < MinTab)
        {
            LastWhy = Tr.T("too small for a tab (") + shortfall + ")";
            return;
        }

        int limit = Limit(p);
        if (shortfall > limit)
        {
            LastWhy = Tr.T("over the limit (") + shortfall + " > " + limit + "): " + LastWhy;
            frame.confirmText.text += "\n<size=85%>" + p.Name + Pron.Fill(p, Tr.T("'s credit with you only goes to ") + limit + Tr.T("₵. Too much for a tab.")) + "</size>";
            return;
        }

        LastWhy = Tr.T("offered (limit ") + limit + "): " + LastWhy;

        int owed = shortfall;
        frame.confirmText.text += "\n<size=85%>" + p.Name + Pron.Fill(p, Tr.T(" could owe you the ") + owed + Tr.T("₵ instead")) + Tr.T(" (credit up to ") + limit + "₵).</size>";
        TabletUI.ClearChildren(frame.confirmButtonHost);
        const float W = 160f;
        TabletUI.BigButton(frame, frame.confirmButtonHost, 14f, 0f, LocHelper.GetLocalizedMainMenu("yes"), ui.OnConfirmPanelYes, W);
        TabletUI.BigButton(frame, frame.confirmButtonHost, 14f + W + 10f, 0f, Tr.T("On their tab"), () => ModSafety.Try("Tab.Sell", () => Ask(ui, c, p, owed)), W);
        TabletUI.BigButton(frame, frame.confirmButtonHost, 14f + 2f * (W + 10f), 0f, LocHelper.GetLocalizedMainMenu("no"), ui.OnConfirmPanelNo, W);
    }

    // A tracked customer who can't run a tab here: say why, in one line.
    private static string NoTabReason(StoreClient c)
    {
        Person p = People.Of(c);
        if (p == null || p.Unique || p.Fate != People.Alive || c.isAug || p.AugDay >= 0)
        {
            return null;
        }

        if (p.TabDebt > 0) return string.Format(Tr.T("No tab: {0} already owes you {1}₵."), p.Name, p.TabDebt);
        if (p.FakeDebt > 0 || p.TabMisses >= 2) return string.Format(Tr.T("No tab: {0} didn't pay you last time."), p.Name);
        if (p.Grudge) return string.Format(Tr.T("No tab: {0} holds a grudge against you."), p.Name);
        if (p.GoodTrades < 1) return string.Format(Tr.T("No tab: you don't know {0} well enough yet. One good trade first."), p.Name);
        return null;
    }

    // Percent chance they agree to owe you: not everyone wants a debt.
    public static int AgreeChance(Person p)
    {
        switch (p.Trait)
        {
            case "broke": return 95;
            case "loyal": return 90;
            case "gullible": return 90;
            case "sharp": return 60;
            case "connected": return 65;
            case "flush": return 50;
            default: return 80;
        }
    }

    private static readonly string[] Refusals =
    Tr.L(new[] {
        "No tabs. I don't owe anyone, and I'm not starting with you.",
        "I'd rather go without than owe a shopkeeper.",
        "A debt to you? No. Take something off the counter instead.",
        "I pay what I have. That's how I keep out of trouble.",
    });

    // Their answer stands for the visit: asking again doesn't change it.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, object> Refused =
        new System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, object>();

    private static void Ask(NegociationUIManager ui, StoreClient c, Person p, int owed)
    {
        object no;
        if (Refused.TryGetValue(c, out no))
        {
            ui.OnConfirmPanelNo();
            Notice.Say(p.Name, Tr.T("I said no. No tab."));
            return;
        }

        if (Rng.Next(100) >= AgreeChance(p))
        {
            Refused.Add(c, new object());
            ui.OnConfirmPanelNo();
            Notice.Say(p.Name, Refusals[Rng.Next(Refusals.Length)]);
            return;
        }

        Sell(ui, c, p, owed);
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

        p.TabDebt = owed;
        p.TabDueDay = People.Today() + 2 + Rng.Next(3);

        Notice.Post(p.Name + Tr.T(" owes you ") + p.TabDebt + Tr.T("₵ on tab."),
            p.Name + Tr.T(" took the goods and owes you ") + owed + "₵" + Pron.Fill(p, Tr.T(". {They} said {they}'d be back in a few days to settle up.")),
            Notice.Neutral);
    }

    // Chance in 100 that they clear the whole tab when they come back.
    public static int PayChance(Person p)
    {
        int chance = 55;
        if (p.Trait == "loyal") chance = 75;
        else if (p.Trait == "flush") chance = 70;
        else if (p.Trait == "broke") chance = 30;
        if (p.Faction == "FACTION_BLACK_MARKET") chance -= 15;
        if (p.Shot > 0) chance -= 30;
        if (p.TabMisses > 0) chance -= 10; // already late once
        chance += Math.Min(10, p.GoodTrades);
        chance -= p.TabDebt * 15 / Math.Max(1, MaxTab); // bigger debts are harder to clear
        return Math.Max(5, Math.Min(85, chance));
    }

    // Said "What tab?" or skipped town: the debt is still theirs, and you can
    // report it, threaten them, or have Wild collect it (see DebtCollect).
    public static bool Dodged(Person p)
    {
        return p != null && p.TabDebt > 0 && p.TabMisses >= 2;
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

        if (Dodged(p))
        {
            Notice.Toast(p.Name + Pron.Fill(p, Tr.T(" still owes you ") + p.TabDebt + Tr.T("₵ from the tab {they} dodged. Report {them}, raise the shotgun, or have Wild collect.")));
            return;
        }

        int today = People.Today();
        p.TabDueDay = -1;
        int debt = p.TabDebt;
        int chance = PayChance(p);

        if (Rng.Next(100) < chance)
        {
            int extra = p.Trait == "loyal" && Rng.Next(100) < 30 ? Math.Max(2, debt / 20) : 0;
            PlayerStore.Instance.playerCash += debt + extra;
            p.TabDebt = 0;
            p.TabMisses = 0;
            p.GoodTrades += 1;
            Slip.Give(Tr.T("Tab settled"), Slip.Dated(p.Name + Tr.T(" paid off ") + Pron.Fill(p, "{their}") + Tr.T(" tab: ") + debt + "₵" + (extra > 0 ? Tr.T(", plus ") + extra + Tr.T("₵ \"for trusting me\"") : "") + Tr.T(". Nothing is owed.")));
            Notice.Post(p.Name + Tr.T(" settled the tab: ") + (debt + extra) + "₵.",
                p.Name + Tr.T(" paid off the ") + debt + Tr.T("₵ tab") + (extra > 0 ? Tr.T(" and put ") + extra + Tr.T("₵ on top: \"For trusting me.\"") : Tr.T(": \"Told you I was good for it.\"")),
                Notice.Good);
            return;
        }

        // Many who can't clear it all scrape some together first.
        if (debt >= 20 && p.TabMisses == 0 && Rng.Next(100) < (p.Trait == "broke" ? 70 : 45))
        {
            int part = debt * (30 + Rng.Next(41)) / 100;
            PlayerStore.Instance.playerCash += part;
            p.TabDebt -= part;
            p.TabMisses++;
            p.TabDueDay = today + 3 + Rng.Next(3);
            Slip.Give(Tr.T("Tab: part payment"), Slip.Dated(p.Name + Tr.T(" paid ") + part + Tr.T("₵ toward ") + Pron.Fill(p, "{their}") + Tr.T(" tab. Still owed: ") + p.TabDebt + Tr.T("₵, due by day ") + p.TabDueDay + "."));
            Notice.Post(p.Name + Tr.T(" paid part of the tab."),
                p.Name + Tr.T(" counted out ") + part + Tr.T("₵ in small change: \"It's all I've got this week. The rest soon, I swear.\" Still owed: ") + p.TabDebt + "₵.",
                Notice.Neutral);
            return;
        }

        p.TabMisses++;
        if (p.TabMisses >= 2)
        {
            Default(p, Pron.Fill(p, Tr.T(" shrugged when you brought up the tab: \"What tab?\" ")) + Tr.T("Your trust in ") + Pron.Fill(p, Tr.T("{them} is gone, but the ")) + p.TabDebt + Pron.Fill(p, Tr.T("₵ is still {theirs}: report {them} to Security, raise the shotgun next time {they} come{s} in, or have Wild collect.")));
            return;
        }

        p.TabDueDay = today + 3 + Rng.Next(3);
        Notice.Post(p.Name + Tr.T(" can't pay the tab yet."),
            p.Name + Tr.T(" couldn't pay the ") + p.TabDebt + Tr.T("₵: \"Next week. Things are tight.\" That's the one extension; ") + Pron.Fill(p, Tr.T("skip again and it's a debt {they're} dodging.")),
            Notice.Neutral);
    }

    private static void Default(Person p, string what)
    {
        p.TabDueDay = -1;
        p.TabMisses = 2;
        p.GoodTrades = Math.Max(0, p.GoodTrades - 3);
        p.TrustXp = 0;
        People.Hate(p, "they skipped out on their tab and you cut them off");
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
                Default(p, Tr.T(" never came back to settle ") + Pron.Fill(p, "{their}") + Tr.T(" tab. You won't extend ") + Pron.Fill(p, "{them}") + Tr.T(" credit again, but the ") + p.TabDebt + Pron.Fill(p, Tr.T("₵ is still owed: report {them} if {they} show{s} up, or have Wild collect.")));
            }
            else if (p.TabDebt > 0 && p.Fate != People.Alive)
            {
                Notice.Log(p.Name + Tr.T("'s tab of ") + p.TabDebt + Tr.T("₵ died with ") + Pron.Fill(p, "{them}") + ".", Notice.Neutral);
                p.TabDebt = 0;
                p.TabDueDay = -1;
            }
        }
    }

    public static string Status(Person p)
    {
        if (Dodged(p))
        {
            return Tr.T("Dodged a ") + p.TabDebt + Tr.T("₵ tab · Reportable");
        }

        return p != null && p.TabDebt > 0 ? Tr.T("Owes ") + p.TabDebt + Tr.T("₵ on tab") : null;
    }
}

[HarmonyLib.HarmonyPatch(typeof(NegociationUIManager), "OpenConfirmPanel")]
public static class TabConfirmPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(NegociationUIManager __instance, NegotiationTabletFrame ___frame)
    {
        ModSafety.Try("TabConfirmPatch.Postfix", () => Tab.OnConfirmPanel(__instance, ___frame));
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class TabDayPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("TabDayPatch.Postfix", Tab.OnDayStart);
    }
}
