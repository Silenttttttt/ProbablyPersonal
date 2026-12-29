using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

// Getting your money back from people who owe you.
//
// A dodged tab or a denied fake used to be a marker on a name. Now:
//   - Report them to Security (TabPatch/CounterfeitPatch: they're reportable).
//   - Raise the shotgun while they're at the counter: most pay up on the spot,
//     but it costs you their goodwill and the corridor hears about it.
//   - Pay Wild to collect from everyone who owes you. His people keep a cut.
public static class DebtCollect
{
    private static readonly Random Rng = ModRandom.New();
    private static readonly ConditionalWeakTable<StoreClient, object> Threatened = new ConditionalWeakTable<StoreClient, object>();
    public const int WildCutPercent = 30;

    public static int Owed(Person p)
    {
        return p == null ? 0 : Math.Max(0, p.TabDebt) + Math.Max(0, p.FakeDebt);
    }

    // Owes you and is late, dodging or denying: fair game for collectors.
    public static bool Overdue(Person p, int today)
    {
        if (p == null || p.Fate != People.Alive || Owed(p) <= 0)
        {
            return false;
        }

        bool tabLate = p.TabDebt > 0 && (Tab.Dodged(p) || (p.TabDueDay >= 0 && p.TabDueDay < today) || p.TabMisses > 0);
        bool fakeLate = p.FakeDebt > 0 && (p.FakeDenied || (p.FakeDueDay >= 0 && p.FakeDueDay < today));
        return tabLate || fakeLate;
    }

    public static void Clear(Person p)
    {
        ClearTab(p);
        ClearFake(p);
    }

    private static void ClearTab(Person p)
    {
        p.TabDebt = 0;
        p.TabDueDay = -1;
        p.TabMisses = 0;
    }

    private static void ClearFake(Person p)
    {
        p.FakeDebt = 0;
        p.FakeDenied = false;
        p.FakeDueDay = -1;
        p.FakeMisses = 0;
    }

    // Money handed over toward what they owe: the tab first, then fakes.
    // Whatever is left stays owed, with whatever status it already had.
    public static void Take(Person p, int amount)
    {
        int tab = Math.Min(Math.Max(0, p.TabDebt), amount);
        p.TabDebt -= tab;
        p.FakeDebt -= amount - tab;
        if (p.TabDebt <= 0) ClearTab(p);
        if (p.FakeDebt <= 0) ClearFake(p);
    }

    // "Still owed" line for slips and notices.
    public static string Left(Person p)
    {
        int left = Owed(p);
        return left > 0 ? Tr.T(" Still owed: ") + left + "₵." : Tr.T(" Nothing is owed.");
    }

    // What the debtor says when the gun comes up: the game's gun reaction
    // plays it (GunpointReactionPatch), so it isn't talked over.
    public static string PendingLine;

    // At gunpoint over what they owe: decided when the menu is built, so
    // their answer can be spoken. Returns their line and what happens.
    public static string Threat(StoreClient c, Person p, out Action act, out bool defied)
    {
        int owed = Owed(p);
        // Hard cases call the bluff.
        int stand = p.Faction == "FACTION_BLACK_MARKET" ? 35 : p.Trait == "sharp" ? 20 : 5;
        defied = Rng.Next(100) < stand;
        if (defied)
        {
            act = () =>
            {
                People.Hate(p, "you pulled the shotgun over their debt");
                Notice.Post(p.Name + Tr.T(" called your bluff over the debt."), p.Name + Pron.Fill(p, Tr.T(" looked down the barrel and didn't pay. Still owed: ")) + owed + "₵.", Notice.Bad);
            };
            return Tr.T("Go on, then. You won't. Not over ") + owed + "₵.";
        }

        int paid = p.Trait == "broke" ? Math.Max(1, owed * (50 + Rng.Next(51)) / 100) : owed;
        act = () =>
        {
            PlayerStore.Instance.playerCash += paid;
            Take(p, paid);
            People.Hate(p, "you pulled the shotgun to collect their debt");
            p.GoodTrades = Math.Max(0, p.GoodTrades - 2);
            p.TrustXp = 0;
            if (c.clientFaction == "FACTION_LOWER_LEVEL")
            {
                Rep.Mod("FACTION_LOWER_LEVEL", -2);
            }

            News.Add(Tr.T("Shopkeeper pulls a shotgun over a debt"), People.Describe(p) + Tr.T(" says a Lower Levels shopkeeper aimed a shotgun at ") + Pron.Fill(p, "{them}") + Tr.T(" over money owed. Neighbours are divided: some say debts are debts."), 2);
            Slip.Give(Tr.T("Debt collected"), Slip.Dated(p.Name + Tr.T(" paid ") + paid + Tr.T("₵ at gunpoint.") + (paid < owed ? Tr.T(" It was all ") + Pron.Fill(p, Tr.T("{they} had.")) : "") + Left(p)));
            Notice.Post(p.Name + Tr.T(" paid ") + paid + Tr.T("₵ at gunpoint."),
                paid + Tr.T("₵ collected") + (paid < owed ? Tr.T(" of ") + owed + Tr.T("₵, the rest still owed") : "") + ". " + Pron.Fill(p, Tr.T("{They} won't forget it, and the corridor will hear.")) + (c.clientFaction == "FACTION_LOWER_LEVEL" ? Tr.T(" Lower Levels reputation -2.") : ""),
                Notice.Neutral);
        };
        return paid < owed ? Tr.T("Okay! Okay! Take it, it's all I have!") : Tr.T("Okay! Okay! Here, ") + paid + Tr.T("₵. Take it!");
    }

    // The player picked up the shotgun at someone the hold-up menu doesn't
    // cover (story characters): they settle on the spot.
    public static void OnGunRaised()
    {
        PlayerStore store = PlayerStore.Instance;
        StoreClient c = store != null && store.currentClientInstance != null ? store.currentClientInstance.GetClientBlueprint() : null;
        Person p = People.Of(c);
        object seen;
        if (c == null || Owed(p) <= 0 || p.Fate != People.Alive || Threatened.TryGetValue(c, out seen) || Gunpoint.Eligible(c, p))
        {
            return;
        }

        Threatened.Add(c, new object());
        Action act;
        bool defied;
        PendingLine = Threat(c, p, out act, out defied);
        act();
    }

    // Wild's "Collect Debts" favor: everyone overdue pays, minus Wild's cut.
    public static List<Person> Debtors()
    {
        int today = People.Today();
        return People.State.All.Values.Where(p => Overdue(p, today)).ToList();
    }

    public static string Status()
    {
        List<Person> d = Debtors();
        if (d.Count == 0)
        {
            return Tr.T("nobody owes you money that's overdue. Wild would refund you.");
        }

        int total = d.Sum(Owed);
        return string.Format(d.Count == 1 ? Tr.T("1 person owes you {1}₵ that's overdue: ") : Tr.T("{0} people owe you {1}₵ that's overdue: "), d.Count, total) + string.Join(", ", d.Take(4).Select(p => p.Name + " (" + Owed(p) + "₵)").ToArray()) + (d.Count > 4 ? ", ..." : "") + Tr.T(". You'd get about ") + (total * (100 - WildCutPercent) / 100) + "₵.";
    }

    public static void Collect()
    {
        List<Person> d = Debtors();
        int total = 0;
        foreach (Person p in d)
        {
            int owed = Owed(p);
            total += owed;
            Clear(p);
            People.Hate(p, "Wild's people collected their debt to you");
            p.GoodTrades = Math.Max(0, p.GoodTrades - 2);
            Notice.Log(Tr.T("Wild's people visited ") + p.Name + Tr.T(" about the ") + owed + "₵ " + Pron.Fill(p, Tr.T("{they} owed you. {They} paid.")) , Notice.Neutral);
        }

        int yours = total * (100 - WildCutPercent) / 100;
        PlayerStore.Instance.playerCash += yours;
        int lost = Math.Min(3, d.Count(p => p.Faction == "FACTION_LOWER_LEVEL"));
        if (lost > 0)
        {
            Rep.Mod("FACTION_LOWER_LEVEL", -lost);
        }

        Slip.Give(Tr.T("Wild: debts collected"), Slip.Dated(Tr.T("Collected ") + total + Tr.T("₵ from ") + d.Count + (d.Count == 1 ? Tr.T(" person") : Tr.T(" people")) + Tr.T(". Wild's cut: ") + (total - yours) + Tr.T("₵. Paid to you: ") + yours + "₵." + (lost > 0 ? Tr.T("\n\nWord travels: Lower Levels reputation -") + lost + "." : "")));
        Notice.Post(Tr.T("Wild collected ") + yours + Tr.T("₵ you were owed."),
            Tr.T("Wild's people collected ") + total + Tr.T("₵ from ") + d.Count + (d.Count == 1 ? Tr.T(" person") : Tr.T(" people")) + Tr.T(" who owed you and kept ") + (total - yours) + Tr.T("₵. They all hold it against you now.") + (lost > 0 ? Tr.T(" Lower Levels reputation -") + lost + "." : ""),
            Notice.Good);
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreUIManager), "EnterShootingMode")]
public static class DebtThreatenPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("DebtThreatenPatch.Postfix", DebtCollect.OnGunRaised);
    }
}
