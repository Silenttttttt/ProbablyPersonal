using System;
using System.Collections.Generic;
using System.Linq;

// Wild's Network, "Favors" tab: things only Wild can fix, tied to this mod's
// consequences. Registered through the game's own mod API
// (ModHelper.AddNetworkUpgrade), so they show in his screen, cost Favor first
// and credits for the rest, and come back after a cooldown.
//
//   Make it go away   ends every faction vendetta and planned retaliation.
//   Clean papers      clears extra inspection pressure (shootings, waste,
//                     Officer Lun's spite).
//   Spring the clerk  gets a jailed Trade Board official out early. Same
//                     person comes back, owes you, no bribe debt; Security
//                     notices.
//   Ask around        Wild reads you who is angry at you and why.
//
// Wild also remembers: turning a Lower Levels or Revolution customer in to
// Security costs Favor with him.
public static class Wild
{
    public const string ModId = "local.silent.moreconsequences";
    public const string Tab = "mc_favors";

    private const string Bury = "MC_BURY_GRUDGE";
    private const string Clean = "MC_CLEAN_PAPERS";
    private const string Spring = "MC_SPRING_CLERK";
    private const string Ask = "MC_ASK_AROUND";
    private const string Collect = "MC_COLLECT_DEBTS";
    private const string GunBack = "MC_GUN_BACK";
    private const string Smooth = "MC_SMOOTH_OVER";
    private const string Calm = "MC_CALM_CORRIDOR";
    public static string Icon(string key) { return ModId + ":" + key; }

    public static void Register()
    {
        ModHelper.SetNetworkTabLabel(Tab, () => Tr.T("Favors"));

        Safe(() => ModHelper.AddNetworkUpgrade(ModId, Bury, 400, "Fixer",
            () => Tr.T("Make It Go Away"),
            () => Tr.T("Wild talks to whoever is angry at you. Every faction vendetta ends and any planned hit on your storefront is called off.\n\nRight now: ") + BuryStatus(),
            () => Do(Bury, CanBury, DoBury),
            Tab, "EVIDENCE_REMOVAL", null, 10));

        Safe(() => ModHelper.AddNetworkUpgrade(ModId, Clean, 300, "Fixer",
            () => Tr.T("Clean Papers"),
            () => Tr.T("Wild's friend in Security loses some paperwork. Extra inspection pressure from shootings, waste barrels and Officer Lun's spite is gone.\n\nRight now: ") + CleanStatus(),
            () => Do(Clean, CanClean, DoClean),
            Tab, "SEC_GRACE", null, 7));

        Safe(() => ModHelper.AddNetworkUpgrade(ModId, Spring, 350, Tr.T("People"),
            () => Tr.T("Spring the Clerk"),
            () => Tr.T("Wild gets the Trade Board official out of holding early. She comes back to your corridor knowing who got her out: no bribe debt, cheaper permit. Security will not like it.\n\nRight now: ") + SpringStatus(),
            () => Do(Spring, CanSpring, DoSpring),
            Tab, "LANDLORD_GRACE", null, 7));

        Safe(() => ModHelper.AddNetworkUpgrade(ModId, Ask, 120, Tr.T("People"),
            () => Tr.T("Ask Around"),
            () => Tr.T("Wild tells you who on the station is angry at you, who is in holding, and what is planned against your shop. The answer goes to the Nightly Report."),
            () => Do(Ask, () => true, DoAsk),
            Tab, "WILD_FIXER", null, 3));

        Safe(() => ModHelper.AddNetworkUpgrade(ModId, Collect, 200, Tr.T("People"),
            () => Tr.T("Collect Debts"),
            () => Tr.T("Wild sends someone round to everyone who owes you and is late: dodged tabs, unpaid fakes. They pay. Wild keeps ") + DebtCollect.WildCutPercent + Tr.T("%, and every one of them holds it against you.\n\nRight now: ") + DebtCollect.Status(),
            () => Do(Collect, () => DebtCollect.Debtors().Count > 0, DebtCollect.Collect),
            Tab, "CRIMINEL_NETWORK", null, 5));

        Safe(() => ModHelper.AddNetworkUpgrade(ModId, GunBack, 450, "Fixer",
            () => Tr.T("Get the Gun Back"),
            () => Tr.T("Wild's contact in the evidence locker signs your shotgun out early. It's under the counter by morning, and the investigation on you stays exactly where it is.\n\nRight now: ") + (Confiscation.State.Confiscated ? Tr.T("Security is holding your shotgun.") : Tr.T("you have your shotgun. Wild would refund you.")),
            () => Do(GunBack, () => Confiscation.State.Confiscated, () => Confiscation.GiveBack(Tr.T("Wild's contact in the evidence locker signed it out. Nobody at Security will say how."), Tr.T("Wild got your shotgun back."))),
            Tab, Icon("mc_gun_back"), null, 10));

        Safe(() => ModHelper.AddNetworkUpgrade(ModId, Smooth, 250, Tr.T("People"),
            () => Tr.T("Smooth Things Over"),
            () => Tr.T("Wild buys a round for the ") + SmoothCount + Tr.T(" regulars who hold the oldest grudges against you, and talks you up. They stop holding it against you. Family of someone you killed won't listen.\n\nRight now: ") + SmoothStatus(),
            () => Do(Smooth, () => Grudges().Count > 0, DoSmooth),
            Tab, Icon("mc_smooth_over"), null, 7));

        Safe(() => ModHelper.AddNetworkUpgrade(ModId, Calm, 300, Tr.T("People"),
            () => Tr.T("Calm the Corridor"),
            () => Tr.T("Wild's people tell a better story about the shooting and the hold-ups at your counter. Customers stop staying away over them. A wrecked storefront still scares them off.\n\nRight now: ") + (Fear.Scared() ? Tr.T("people are avoiding your counter (Fear on the attractiveness meter).") : Tr.T("nobody is staying away over a shooting or robbery. Wild would refund you.")),
            () => Do(Calm, Fear.Scared, DoCalm),
            Tab, Icon("mc_calm_corridor"), null, 7));

        // Next to the game's two taps (quality), on their Water card: three
        // steps of amount.
        string[] what =
        new[] {
            Tr.T("A tank above the shop fills overnight from your water line."),
            Tr.T("A pump on your water line pulls harder than the station meant you to."),
            Tr.T("A wider pipe from the main. Low-pressure days are never as bad."),
        };
        for (int i = 0; i < Faucet.AmountIds.Length; i++)
        {
            int k = i;
            Safe(() => ModHelper.AddNetworkUpgrade(ModId, Faucet.AmountIds[k], Faucet.AmountCosts[k], "Water",
                () => Faucet.AmountNames[k],
                () => what[k] + Tr.T(" The tap gives ") + Faucet.AmountLiters[k] + Tr.T(" more liters every day."),
                () => ModSafety.Try("Faucet." + Faucet.AmountIds[k], Faucet.UpdateTooltip), null, Icon(Faucet.AmountIds[k].ToLowerInvariant()),
                new[] { k == 0 ? "GUTTERFLOW_TAP" : Faucet.AmountIds[k - 1] }));
        }
    }

    // At mod start the game has no store yet: the definition registers, then
    // the game's attempt to add it to the (not yet existing) store throws.
    // Each one is tried on its own, and Register runs again every morning so
    // the store gets them once it exists (registering is idempotent).
    private static void Safe(Action add)
    {
        try
        {
            add();
        }
        catch (Exception)
        {
        }
    }

    public static void Unregister()
    {
        ModHelper.RemoveNetworkUpgrades(ModId);
    }

    // Paid for, but nothing to fix: Wild hands the price back as Favor.
    private static void Do(string id, Func<bool> can, Action act)
    {
        ModSafety.Try("Wild." + id, () =>
        {
            if (!can())
            {
                Refund(id);
                return;
            }

            act();
        });
    }

    private static void Refund(string id)
    {
        PlayerStore store = PlayerStore.Instance;
        NetworkUpgrade up = NetworkUpgrade.GetDefinition(id);
        if (store == null || up == null)
        {
            return;
        }

        // Give back what was actually paid (the price shown in his screen),
        // not the base price before the run's price changes.
        NetworkUpgrade bought;
        int paid = store.networkUpgrade != null && store.networkUpgrade.TryGetValue(id, out bought) ? bought.GetCost() : up.GetCost();
        store.wildFavor += paid;
        Notice.Post(Tr.T("Wild: \"Nothing to fix. Keep your money.\""), Tr.T("There was nothing for Wild to do there, so he gave the price back as Favor."), Notice.Neutral);
    }

    // ----- make it go away -----------------------------------------------

    private static bool CanBury()
    {
        int today = People.Today();
        if (People.State.RetaliationDay.Count > 0)
        {
            return true;
        }

        foreach (KeyValuePair<string, int> v in People.State.VendettaUntil)
        {
            if (today <= v.Value)
            {
                return true;
            }
        }

        return false;
    }

    private static string BuryStatus()
    {
        int today = People.Today();
        List<string> who = new List<string>();
        foreach (KeyValuePair<string, int> v in People.State.VendettaUntil)
        {
            if (today <= v.Value)
            {
                who.Add(People.FactionName(v.Key) + " (" + (v.Value - today + 1) + Tr.T(" more days)"));
            }
        }

        foreach (string f in People.State.RetaliationDay.Keys)
        {
            who.Add(People.FactionName(f) + Tr.T(" plans a hit"));
        }

        return who.Count == 0 ? Tr.T("nobody is after you. Wild would refund you.") : News.JoinNames(who) + ".";
    }

    private static void DoBury()
    {
        People.State.VendettaUntil.Clear();
        People.State.RetaliationDay.Clear();
        News.Add(Tr.T("Corridor feud quietly ends"), Tr.T("A dispute between a Lower Levels shop and several station crews ended this week without a shot fired. Nobody will say who brokered it."), 2);
        Notice.Post(Tr.T("Wild made it go away."), Tr.T("Every vendetta against you is over and no one is planning a hit on your storefront. The people involved still remember what happened; they have just agreed to let it go."), Notice.Good);
    }

    // ----- clean papers --------------------------------------------------

    private static bool CanClean()
    {
        int today = People.Today();
        AftermathState s = Aftermath.State;
        return today <= s.PressureUntil || today <= s.WasteUntil || today <= s.LunSpiteUntil;
    }

    private static string CleanStatus()
    {
        int shift = Aftermath.InspectionShift();
        return CanClean() ? Tr.T("inspections are coming about ") + Math.Max(1, shift) + Tr.T(" day(s) sooner than normal.") : Tr.T("no extra pressure on you. Wild would refund you.");
    }

    private static void DoClean()
    {
        int today = People.Today();
        AftermathState s = Aftermath.State;
        s.PressureUntil = 0;
        s.LunSpiteUntil = 0;
        if (today <= s.WasteUntil)
        {
            s.WasteUntil = today;
        }

        Notice.Post(Tr.T("Wild cleaned your file."), Tr.T("Security's extra attention on your shop is gone: inspections are back to their normal schedule."), Notice.Good);
    }

    // ----- spring the clerk ----------------------------------------------

    private static bool CanSpring()
    {
        return Clerk.State.Fate == 2 && People.Today() < Clerk.State.ReturnDay;
    }

    private static string SpringStatus()
    {
        if (Clerk.State.Fate == 2)
        {
            return Clerk.Name + Tr.T(" is in holding for ") + Math.Max(0, Clerk.State.ReturnDay - People.Today()) + Tr.T(" more day(s).");
        }

        if (Clerk.State.Fate == 1)
        {
            return Tr.T("the official is dead. Nobody can get her out. Wild would refund you.");
        }

        return Tr.T("the official is not in holding. Wild would refund you.");
    }

    private static void DoSpring()
    {
        string name = Clerk.Name;
        Clerk.State.Fate = 0;
        Clerk.State.ReturnDay = People.Today();
        Clerk.State.Bribes = 0;
        Clerk.State.LastBribeDay = -1;
        Clerk.State.PriceMode = 1;
        Clerk.ResetBribeDebt();
        Rep.Mod(StoreClient.FACTION_SECURITY, -3, false);
        Rep.Mod("FACTION_UPPER_LEVEL", 2, false);
        News.Add(Tr.T("Extortion charges against Trade Board official dropped"), name + Tr.T(" walked out of holding this week after witnesses withdrew their statements. Security calls it \"a procedural matter\"."), 3);
        Notice.Post(name + Tr.T(" is out, and knows who to thank."), name + Tr.T(" is back on your corridor. She owes you: no bribe debt and the permit stays 25% cheaper. Security noticed the case fell apart: Security reputation -3."), Notice.Good);
    }

    // ----- smooth things over / calm the corridor -------------------------

    public const int SmoothCount = 3;

    // Regulars first: the ones who come in most are the ones worth winning back.
    private static List<Person> Grudges()
    {
        return People.State.All.Values
            .Where(p => p.Grudge && p.Fate == People.Alive && !p.Unique && string.IsNullOrEmpty(p.BloodFor))
            .OrderByDescending(p => p.Visits)
            .Take(SmoothCount)
            .ToList();
    }

    private static string SmoothStatus()
    {
        List<Person> g = Grudges();
        return g.Count == 0 ? Tr.T("nobody Wild can talk round holds a grudge. Wild would refund you.") : News.JoinNames(g.Select(p => p.Name).ToList()) + ".";
    }

    private static void DoSmooth()
    {
        List<string> names = new List<string>();
        foreach (Person p in Grudges())
        {
            p.Grudge = false;
            p.GrudgeWhy = null;
            names.Add(p.Name);
        }

        Notice.Post(Tr.T("Wild smoothed things over."), News.JoinNames(names) + (names.Count == 1 ? Tr.T(" doesn't") : Tr.T(" don't")) + Tr.T(" hold it against you any more. Wild's round cost more than the drinks."), Notice.Good);
    }

    private static void DoCalm()
    {
        Confiscation.State.CalmDay = People.Today();
        Notice.Post(Tr.T("Wild calmed the corridor."), Tr.T("The story going round now is that whoever got hurt at your counter had it coming. People stop staying away over it."), Notice.Good);
    }

    // ----- ask around ----------------------------------------------------

    private static void DoAsk()
    {
        int today = People.Today();
        List<string> lines = new List<string>();

        // One line per kind of trouble, so the answer reads as a briefing and
        // not a wall of the Nightly Report.
        List<string> away = new List<string>();
        foreach (KeyValuePair<string, int> v in People.State.VendettaUntil)
        {
            if (today <= v.Value)
            {
                away.Add(People.FactionName(v.Key) + " (" + (v.Value - today + 1) + Tr.T(" more day(s))"));
            }
        }

        foreach (KeyValuePair<string, int> r in People.State.RetaliationDay)
        {
            away.Add(People.FactionName(r.Key) + Tr.T(" plans to hit your storefront in about ") + Math.Max(0, r.Value - today) + Tr.T(" day(s)"));
        }

        if (away.Count > 0)
        {
            lines.Add(Tr.T("Keeping their people away from you: ") + string.Join("; ", away.ToArray()) + ".");
        }

        List<string> held = new List<string>();
        List<string> grudge = new List<string>();
        int moreGrudges = 0;
        foreach (Person p in People.State.All.Values)
        {
            if (p.Fate == People.Jailed)
            {
                int left = p.ReleaseDay - today;
                held.Add(p.Name + " (" + (left <= 0 ? Tr.T("out any day now") : left + Tr.T(" more day(s)")) + ")");
            }
            else if (p.Fate == People.Alive && p.Grudge)
            {
                if (grudge.Count < 5)
                {
                    grudge.Add(p.Name + " (" + p.Role + ")");
                }
                else
                {
                    moreGrudges++;
                }
            }
        }

        if (held.Count > 0)
        {
            lines.Add(Tr.T("In holding and blaming you: ") + string.Join(", ", held.ToArray()) + ".");
        }

        if (grudge.Count > 0)
        {
            lines.Add(Tr.T("Holding a grudge: ") + string.Join(", ", grudge.ToArray()) + (moreGrudges > 0 ? Tr.T(", and ") + moreGrudges + Tr.T(" more") : "") + ".");
        }

        List<string> talk = new List<string>();
        talk.AddRange(Kin.DealerLines());
        talk.AddRange(Infection.Rumours());
        if (talk.Count > 0)
        {
            lines.Add(string.Join(" ", talk.ToArray()));
        }

        if (lines.Count == 0)
        {
            lines.Add(Tr.T("Nobody is angry at you. Enjoy it while it lasts."));
        }

        Notice.Toast(Tr.T("Wild sent word on who is angry at you. See the Nightly Report."));
        foreach (string line in lines)
        {
            Notice.Log(Tr.T("Wild: ") + line, Notice.Neutral);
        }
    }

    // ----- Wild remembers ------------------------------------------------

    public static void OnReported(StoreClient c)
    {
        PlayerStore store = PlayerStore.Instance;
        // Calling Security on an aug isn't snitching: Wild sells you ways to
        // fight them.
        if (store == null || c == null || !c.reported || c.isWanted || c.isAug)
        {
            return;
        }

        if (c.clientFaction != "FACTION_LOWER_LEVEL" && c.clientFaction != "FACTION_REVOLUTION")
        {
            return;
        }

        Person p = People.Of(c);
        // A counterfeiter who burned a shop is bad for everyone's trade: Wild
        // barely minds that one.
        bool fraud = p != null && (FakeTrade.Reportable(p) || ReferenceEquals(FakeTrade.LastFraud, p));
        int loss = Math.Min(store.wildFavor, fraud ? 20 : 80);
        if (loss <= 0)
        {
            return;
        }

        store.wildFavor -= loss;
        if (fraud)
        {
            Notice.Log(Tr.T("Wild heard you turned in ") + People.Describe(p) + Tr.T(" over money owed. Cheats are bad for business, but he still doesn't like Security in the corridor: Favor -") + loss + ".", Notice.Neutral);
            return;
        }

        string who = p != null ? People.Describe(p) : (c.clientFaction == "FACTION_REVOLUTION" ? Tr.T("a Revolution sympathizer") : Tr.T("one of the Lower Levels"));
        Notice.Log(Tr.T("Wild heard you handed ") + who + Tr.T(" to Security. He does not like snitches: Favor -") + loss + ".", Notice.Bad);
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "OnCustomerReported")]
public static class WildReportPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(PlayerStore __instance, out StoreClient __state)
    {
        __state = null;
        try
        {
            if (__instance != null && __instance.currentClientInstance != null)
            {
                __state = __instance.currentClientInstance.GetClientBlueprint();
                // The game can run the report twice for one customer; only the
                // first one counts.
                if (__state != null && __state.reported)
                {
                    __state = null;
                }
            }
        }
        catch (Exception)
        {
            __state = null;
        }
    }

    public static void Postfix(StoreClient __state)
    {
        ModSafety.Try("WildReportPatch.Postfix", () => Wild.OnReported(__state));
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class WildRegisterDayPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix()
    {
        ModSafety.Try("WildRegisterDayPatch.Prefix", Wild.Register);
        ModSafety.Try("Teach.favors", () =>
        {
            PlayerStore store = PlayerStore.Instance;
            if (store != null && store.wildFavor > 0)
            {
                FieldManualHelper.Teach("favors", Tr.T("Wild's Network has a Favors tab now."));
            }
        });
    }
}

