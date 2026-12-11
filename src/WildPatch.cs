using System;
using System.Collections.Generic;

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

    public static void Register()
    {
        ModHelper.SetNetworkTabLabel(Tab, () => "Favors");

        Safe(() => ModHelper.AddNetworkUpgrade(ModId, Bury, 400, "Fixer",
            () => "Make It Go Away",
            () => "Wild talks to whoever is angry at you. Every faction vendetta ends and any planned hit on your storefront is called off.\n\nRight now: " + BuryStatus(),
            () => Do(Bury, CanBury, DoBury),
            Tab, "EVIDENCE_REMOVAL", null, 10));

        Safe(() => ModHelper.AddNetworkUpgrade(ModId, Clean, 300, "Fixer",
            () => "Clean Papers",
            () => "Wild's friend in Security loses some paperwork. Extra inspection pressure from shootings, waste barrels and Officer Lun's spite is gone.\n\nRight now: " + CleanStatus(),
            () => Do(Clean, CanClean, DoClean),
            Tab, "SEC_GRACE", null, 7));

        Safe(() => ModHelper.AddNetworkUpgrade(ModId, Spring, 350, "People",
            () => "Spring the Clerk",
            () => "Wild gets the Trade Board official out of holding early. She comes back to your corridor knowing who got her out: no bribe debt, cheaper permit. Security will not like it.\n\nRight now: " + SpringStatus(),
            () => Do(Spring, CanSpring, DoSpring),
            Tab, "LANDLORD_GRACE", null, 7));

        Safe(() => ModHelper.AddNetworkUpgrade(ModId, Ask, 120, "People",
            () => "Ask Around",
            () => "Wild tells you who on the station is angry at you, who is in holding, and what is planned against your shop. The answer goes to the Nightly Report.",
            () => Do(Ask, () => true, DoAsk),
            Tab, "WILD_FIXER", null, 3));

        Safe(() => ModHelper.AddNetworkUpgrade(ModId, Collect, 200, "People",
            () => "Collect Debts",
            () => "Wild sends someone round to everyone who owes you and is late: dodged tabs, unpaid fakes. They pay. Wild keeps " + DebtCollect.WildCutPercent + "%, and every one of them holds it against you.\n\nRight now: " + DebtCollect.Status(),
            () => Do(Collect, () => DebtCollect.Debtors().Count > 0, DebtCollect.Collect),
            Tab, "CRIMINEL_NETWORK", null, 5));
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
        Notice.Post("Wild: \"Nothing to fix. Keep your money.\"", "There was nothing for Wild to do there, so he gave the price back as Favor.", Notice.Neutral);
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
                who.Add(People.FactionName(v.Key) + " (" + (v.Value - today + 1) + " more days)");
            }
        }

        foreach (string f in People.State.RetaliationDay.Keys)
        {
            who.Add(People.FactionName(f) + " plans a hit");
        }

        return who.Count == 0 ? "nobody is after you. Wild would refund you." : string.Join(", ", who.ToArray()) + ".";
    }

    private static void DoBury()
    {
        People.State.VendettaUntil.Clear();
        People.State.RetaliationDay.Clear();
        News.Add("Corridor feud quietly ends", "A dispute between a Lower Levels shop and several station crews ended this week without a shot fired. Nobody will say who brokered it.", 2);
        Notice.Post("Wild made it go away.", "Every vendetta against you is over and no one is planning a hit on your storefront. The people involved still remember what happened; they have just agreed to let it go.", Notice.Good);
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
        return CanClean() ? "inspections are coming about " + Math.Max(1, shift) + " day(s) sooner than normal." : "no extra pressure on you. Wild would refund you.";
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

        Notice.Post("Wild cleaned your file.", "Security's extra attention on your shop is gone: inspections are back to their normal schedule.", Notice.Good);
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
            return Clerk.Name + " is in holding for " + Math.Max(0, Clerk.State.ReturnDay - People.Today()) + " more day(s).";
        }

        if (Clerk.State.Fate == 1)
        {
            return "the official is dead. Nobody can get her out. Wild would refund you.";
        }

        return "the official is not in holding. Wild would refund you.";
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
        News.Add("Extortion charges against Trade Board official dropped", name + " walked out of holding this week after witnesses withdrew their statements. Security calls it \"a procedural matter\".", 3);
        Notice.Post(name + " is out, and knows who to thank.", name + " is back on your corridor. She owes you: no bribe debt and the permit stays 25% cheaper. Security noticed the case fell apart: Security reputation -3.", Notice.Good);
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
                away.Add(People.FactionName(v.Key) + " (" + (v.Value - today + 1) + " more day(s))");
            }
        }

        foreach (KeyValuePair<string, int> r in People.State.RetaliationDay)
        {
            away.Add(People.FactionName(r.Key) + " plans to hit your storefront in about " + Math.Max(0, r.Value - today) + " day(s)");
        }

        if (away.Count > 0)
        {
            lines.Add("Keeping their people away from you: " + string.Join("; ", away.ToArray()) + ".");
        }

        List<string> held = new List<string>();
        List<string> grudge = new List<string>();
        int moreGrudges = 0;
        foreach (Person p in People.State.All.Values)
        {
            if (p.Fate == People.Jailed)
            {
                int left = p.ReleaseDay - today;
                held.Add(p.Name + " (" + (left <= 0 ? "out any day now" : left + " more day(s)") + ")");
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
            lines.Add("In holding and blaming you: " + string.Join(", ", held.ToArray()) + ".");
        }

        if (grudge.Count > 0)
        {
            lines.Add("Holding a grudge: " + string.Join(", ", grudge.ToArray()) + (moreGrudges > 0 ? ", and " + moreGrudges + " more" : "") + ".");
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
            lines.Add("Nobody is angry at you. Enjoy it while it lasts.");
        }

        Notice.Toast("Wild sent word on who is angry at you. See the Nightly Report.");
        foreach (string line in lines)
        {
            Notice.Log("Wild: " + line, Notice.Neutral);
        }
    }

    // ----- Wild remembers ------------------------------------------------

    public static void OnReported(StoreClient c)
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null || c == null || !c.reported || c.isWanted)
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
            Notice.Log("Wild heard you turned in " + People.Describe(p) + " over money owed. Cheats are bad for business, but he still doesn't like Security in the corridor: Favor -" + loss + ".", Notice.Neutral);
            return;
        }

        string who = p != null ? People.Describe(p) : (c.clientFaction == "FACTION_REVOLUTION" ? "a Revolution sympathizer" : "one of the Lower Levels");
        Notice.Log("Wild heard you handed " + who + " to Security. He does not like snitches: Favor -" + loss + ".", Notice.Bad);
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
                FieldManualHelper.Teach("favors", "Wild's Network has a Favors tab now.");
            }
        });
    }
}

