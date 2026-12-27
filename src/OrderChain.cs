using System;
using System.Collections.Generic;
using System.Linq;

// What brings Security's orders on, and what they leave behind (1.3.0).
//
//   something happens   a station event, a Security status, something you did
//   -> an order         a day or two later, and it says why
//   -> an event         when it ends, depending on whether it held
//   -> the next order   that event can be what brings it on
//
// Your shop is part of it: the more you broke an order, the likelier it ends badly.
public sealed class OrderCause
{
    public string Source;
    public int Start;       // the day it began
    public int Seen;        // the day Security took note
    public bool Used;       // an order came of it
}

public static class OrderChain
{
    private const int Fresh = 4;        // days a cause stays worth an order
    private const int Again = 12;       // days before the same thing counts as new, when it has no start day
    private const int Restless = 10;    // quiet days past due before a routine order may come
    public const string Routine = "routine";

    private static readonly Random Rng = ModRandom.New();
    private static BulletinState S { get { return Bulletins.State; } }

    private sealed class Cause
    {
        public string Source;
        public string Rule;
        public int Weight;
        public Func<string> Reason;

        public Cause(string source, string rule, int weight, Func<string> reason)
        {
            Source = source;
            Rule = rule;
            Weight = weight;
            Reason = reason;
        }
    }

    private const int Station = 1, Chain = 4, Yours = 5;

    private static readonly Cause[] Causes =
    {
        // the game's events, and the mod's
        new Cause("water_treatment_breakdown", "water_tested", Station, () => Tr.T("Reason: the treatment plant broke down, and nobody can say what's in the pipes.")),
        new Cause("scheduled_treatment_maintenance", "water_tested", Station, () => Tr.T("Reason: the treatment plant is down for maintenance, and untested water is being sold.")),
        new Cause(MoreEvents.Rationing, "water_tested", Station, () => Tr.T("Reason: with water rationed, people sell whatever comes out of the pipes.")),
        new Cause("badNutrifruitHarvest", "rationing", Station, () => Tr.T("Reason: the nutrifruit harvest failed.")),
        new Cause("seedShortage", "rationing", Station, () => Tr.T("Reason: seed was stolen from the farms, and food is running short.")),
        new Cause(MoreEvents.Strike, "rationing", Station, () => Tr.T("Reason: the strike is holding up food deliveries.")),
        new Cause("medicalSuppliesShortage", "meds_ration", Station, () => Tr.T("Reason: counterfeit medicine was found in the clinics, and the real thing is short.")),
        new Cause("oxymoreWave", "chem_ll", Station, () => Tr.T("Reason: Oxymore overdoses across the station.")),
        new Cause("lower_level_mob_justice", "no_arms", Station, () => Tr.T("Reason: a mob took the law into its own hands on the Lower Levels.")),
        new Cause("stationWideBlackout", "no_arms", Station, () => Tr.T("Reason: people armed themselves during the blackout.")),
        new Cause("powerShortage", "no_scav_buy", Station, () => Tr.T("Reason: a generator failed, and people are stripping the others for parts.")),
        new Cause("construction_project", "no_scav_buy", Station, () => Tr.T("Reason: materials are going missing from the building sites.")),
        new Cause("storeroom_excavated", "no_scav_buy", Station, () => Tr.T("Reason: scavengers emptied a storeroom that wasn't theirs.")),
        new Cause("cruiseShipDocked", "luxury_ul", Station, () => Tr.T("Reason: a cruise ship is in, and the Upper Levels want their luxury goods kept for them.")),
        new Cause(MoreEvents.Payday, "luxury_ul", Station, () => Tr.T("Reason: the docks have been paid, and the Upper Levels complain their goods are selling out.")),
        new Cause("evidenceLockerBreakIn", "bm_curfew", Station, () => Tr.T("Reason: Security's evidence locker was broken into, and they expect it to be sold on.")),
        new Cause(MoreEvents.Sweep, "bm_curfew", Station, () => Tr.T("Reason: the sweep found stolen goods on their way to the docks.")),
        new Cause("bm_illegal_weapon_shipment", "no_arms", Station, () => Tr.T("Reason: a shipment of illegal weapons got past the patrols.")),
        new Cause("bm_illegal_weapon_shipment", "bm_curfew", Station, () => Tr.T("Reason: a shipment of illegal weapons got past the patrols.")),
        new Cause("rev_mobilization_secret", "no_arms", Station, () => Tr.T("Reason: somebody is quietly buying up weapons.")),
        new Cause("martial_law", "no_arms", Station, () => Tr.T("Reason: martial law.")),
        new Cause("security_checkpoint", "no_arms", Station, () => Tr.T("Reason: weapons found at the new checkpoint.")),
        new Cause("security_crackdown", "bm_curfew", Station, () => Tr.T("Reason: the crackdown on crime.")),

        // what you did, or what came of it
        new Cause("shooting", "no_arms", Yours, () => Tr.T("Reason: shots fired at a Lower Levels shop.")),
        new Cause("robbery", "no_arms", Yours, () => Tr.T("Reason: a customer was robbed at gunpoint in a Lower Levels shop.")),
        new Cause("quarrel", "no_arms", Yours, () => Tr.T("Reason: a quarrel on the Lower Levels ended with two people dead.")),
        new Cause("wrecked", "no_arms", Yours, () => Tr.T("Reason: a Lower Levels shop was smashed up overnight.")),
        new Cause("breakin", "no_scav_buy", Yours, () => Tr.T("Reason: break-ins on the Lower Levels, and stolen goods changing hands.")),
        new Cause("breakin", "bm_curfew", Yours, () => Tr.T("Reason: break-ins on the Lower Levels, and stolen goods changing hands.")),
        new Cause("batch", "chem_ll", Yours, () => Tr.T("Reason: people taken ill from a bad batch.")),
        new Cause("overdose", "chem_ll", Yours, () => Tr.T("Reason: a Lower Levels resident died of an overdose.")),
        new Cause("clinic", "meds_ration", Yours, () => Tr.T("Reason: patients were taken ill by medicine from a corridor shop.")),

        // what an earlier order left behind
        new Cause("ll_riot", "no_arms", Chain, () => Tr.T("Reason: the riots on the Lower Levels.")),
        new Cause("ll_worker_strike", "rationing", Chain, () => Tr.T("Reason: the workers are on strike, and food isn't getting through.")),
        new Cause("bm_gang_war", "no_arms", Chain, () => Tr.T("Reason: the gang war.")),
        new Cause("sec_raid_black_market", "bm_curfew", Chain, () => Tr.T("Reason: what Security found when it raided the Black Market.")),
        new Cause("rev_raid_upper_level", "no_scav_buy", Chain, () => Tr.T("Reason: goods stolen in the raid on the Upper Levels are being sold down here.")),
        new Cause("pp_order_guns_underground", "bm_curfew", Chain, () => Tr.T("Reason: banned weapons are being sold at the docks.")),
        new Cause("pp_order_resentment", "no_arms", Chain, () => Tr.T("Reason: an angry crowd at the lift to the Upper Levels.")),
        new Cause("pp_order_dock_fight", "no_arms", Chain, () => Tr.T("Reason: the fighting at the docks since the curfew.")),
        new Cause("pp_order_food_queues", "no_arms", Chain, () => Tr.T("Reason: fights in the food queues.")),
        new Cause("pp_order_dry_docks", "chem_ll", Chain, () => Tr.T("Reason: with the docks closed, people take whatever gets mixed down here.")),
        new Cause("pp_order_withdrawal", "bm_curfew", Chain, () => Tr.T("Reason: dealers moved in where the shops stopped selling.")),
        new Cause("pp_order_overdoses", "meds_ration", Chain, () => Tr.T("Reason: the clinics are using up their stock on overdoses.")),
        new Cause("pp_order_bad_water", "meds_ration", Chain, () => Tr.T("Reason: the clinics are full of people who drank bad water.")),
        new Cause("pp_order_clinics_empty", "bm_curfew", Chain, () => Tr.T("Reason: medicine is being bought up and sold on at the docks.")),
        new Cause("pp_order_stripped", "bm_curfew", Chain, () => Tr.T("Reason: station parts are leaving through the docks.")),
        new Cause("pp_order_luxury_spree", "no_scav_buy", Chain, () => Tr.T("Reason: Upper Levels homes were robbed, and the goods sold as salvage.")),
    };

    private static bool Known(string source)
    {
        return Array.Exists(Causes, c => c.Source == source);
    }

    // Null when it isn't one of these (an order posted before 1.3.0).
    public static string Reason(string rule, string why)
    {
        if (why == Routine)
        {
            return Tr.T("Reason: a routine check. Nothing in particular happened.");
        }

        Cause c = Array.Find(Causes, x => x.Source == why && x.Rule == rule);
        return c != null ? c.Reason() : null;
    }

    // Tests.
    public static string DebugEvents()
    {
        StoreEventManager m = StoreStation.Instance != null ? StoreStation.Instance.storeEventManager : null;
        return m == null ? "none" : string.Join(" ", m.GetActiveEvents().ConvertAll(e => e.identifier + "@" + e.startDay + "+" + e.duration).ToArray()) + " | to come " + string.Join(" ", m.futurEvents.ConvertAll(e => e.identifier + "@" + e.startDay).ToArray());
    }

    public static bool FromOrder(string why) { return Array.Exists(Causes, c => c.Source == why && c.Weight == Chain); }
    public static int CausesOf(string rule) { return Causes.Count(c => c.Rule == rule); }
    public static List<string> Sources() { return Causes.Select(c => c.Source).Distinct().ToList(); }

    // ----- what happened --------------------------------------------------------

    // Something came of what you did (called where it happens).
    public static void Happened(string source)
    {
        if (!Notice.Muted)
        {
            Note(source, People.Today());
        }
    }

    private static void Note(string source, int start)
    {
        if (!S.Causes.Exists(c => c.Source == source && c.Start == start))
        {
            S.Causes.Add(new OrderCause { Source = source, Start = start, Seen = People.Today() });
        }
    }

    // For things that only say "now": new if it hasn't been noted lately.
    private static void NoteNow(string source)
    {
        int today = People.Today();
        if (!S.Causes.Exists(c => c.Source == source && today - c.Start < Again))
        {
            Note(source, today);
        }
    }

    // Each morning: what is going on, and what you did these last days.
    public static void Look()
    {
        int today = People.Today();
        S.Causes.RemoveAll(c => today - c.Start > 40 || c.Start > today);
        foreach (StoreEvent e in Events())
        {
            if (e != null && Known(e.identifier))
            {
                Note(e.identifier, e.startDay);
            }
        }

        if (Sim != null)
        {
            return;
        }

        FactionStatus status = WorldEventsState.ActiveStatus;
        if (status != null && Known(status.identifier))
        {
            NoteNow(status.identifier);
        }

        GunpointState guns = Confiscation.State;
        if (guns != null)
        {
            Recent(guns.Kills, "shooting");
            Recent(guns.Robberies, "robbery");
        }

        if (BreakIn.S.Day >= 0 && today - BreakIn.S.Day <= Fresh)
        {
            Note("breakin", BreakIn.S.Day);
        }

        if (ChemBatchRiskHelper.GetInspectionShiftDays() > 0)
        {
            NoteNow("batch");
        }
    }

    private static void Recent(List<int> days, string source)
    {
        int today = People.Today();
        foreach (int d in days)
        {
            if (d <= today && today - d <= Fresh)
            {
                Note(source, d);
            }
        }
    }

    private static List<StoreEvent> Events()
    {
        if (Sim != null)
        {
            return Sim;
        }

        StoreStation s = StoreStation.Instance;
        return s != null && s.storeEventManager != null ? s.storeEventManager.GetActiveEvents() : new List<StoreEvent>();
    }

    // Is there anything to post an order about? Security waits for the quiet
    // to be over, except when it was your doing.
    public static bool Decide(int today, out string rule, out string why)
    {
        rule = why = null;
        bool due = today >= S.NextDay;
        List<KeyValuePair<Cause, OrderCause>> pool = new List<KeyValuePair<Cause, OrderCause>>();
        int total = 0;
        foreach (OrderCause c in S.Causes)
        {
            if (c.Used || today - c.Seen > Fresh)
            {
                continue;
            }

            foreach (Cause k in Causes)
            {
                if (k.Source == c.Source && k.Rule != S.LastRule && (due || (k.Weight == Yours && Features.OrdersPercent >= 100)))
                {
                    pool.Add(new KeyValuePair<Cause, OrderCause>(k, c));
                    total += k.Weight;
                }
            }
        }

        if (total == 0)
        {
            if (today - S.NextDay < Restless || Rng.Next(100) >= 10)
            {
                return false;
            }

            string[] rules = Bulletins.Rules.Where(r => r != S.LastRule).ToArray();
            rule = rules[Rng.Next(rules.Length)];
            why = Routine;
            return true;
        }

        int roll = Rng.Next(total);
        KeyValuePair<Cause, OrderCause> pick = pool.First(p => (roll -= p.Key.Weight) < 0);
        // Three hold-ups in a row are one reason, not three.
        foreach (OrderCause c in S.Causes.Where(c => c.Source == pick.Value.Source))
        {
            c.Used = true;
        }

        rule = pick.Key.Rule;
        why = pick.Key.Source;
        return true;
    }

    // ----- what an order leaves behind --------------------------------------------

    private static bool On { get { return Features.Enabled("order_events"); } }

    // The order is over (or was withdrawn): did it hold?
    public static void Ended(bool withdrawn)
    {
        if (!On || S.Rule == null || Rng.Next(100) >= 80)
        {
            return;
        }

        int bad = withdrawn ? 60 : S.Broken >= 3 ? 75 : S.Broken > 0 || S.Exempt ? 50 : 30;
        bool held = Rng.Next(100) >= bad;
        Leave(S.Rule, held);
        if (held && S.Broken == 0 && !withdrawn)
        {
            Notice.Log(Tr.T("The order held along the lower corridors, your shop included. That will have effects of its own."), Notice.Neutral);
        }
        else if (!held && S.Broken > 0)
        {
            Notice.Log(Tr.T("Yours wasn't the only shop that sold against the order. The station is about to feel it."), Notice.Neutral);
        }
    }

    // It starts the next morning, like any other event: paper, calendar, prices.
    public static void Leave(string rule, bool held)
    {
        List<StoreEvent> theirs = Theirs(rule, held).Where(Free).ToList();
        StoreEvent e = theirs.Count > 0 && Rng.Next(100) < 40 ? theirs[Rng.Next(theirs.Count)] : After(rule, held);
        if (e == null)
        {
            return;
        }

        if (Sim != null)
        {
            e.startDay = People.Today() + 1;
            Sim.Add(e);
        }
        else if (!Notice.Muted && StoreStation.Instance != null && StoreStation.Instance.storeEventManager != null)
        {
            StoreStation.Instance.storeEventManager.QueueFuturEvent(e, 1, false);
        }
    }

    // Events the game has, written and priced, but never starts: they wait for
    // an unrest and faction power that nothing in it raises.
    public static List<StoreEvent> Theirs(string rule, bool held)
    {
        List<StoreEvent> l = new List<StoreEvent>();
        switch (rule + (held ? "+" : "-"))
        {
            case "luxury_ul+":
                l.Add(OperationListLL.WorkerStrike());
                l.Add(OperationListRev.RaidUpperLevel());
                break;
            case "rationing-":
                l.Add(OperationListLL.Riot());
                l.Add(OperationListUL.FoodDrive());
                break;
            case "bm_curfew-":
                l.Add(OperationListBM.GangWar());
                l.Add(OperationListSec.RaidBlackMarket());
                break;
            case "meds_ration-":
            case "water_tested-":
                l.Add(OperationListUL.MedicalAid());
                break;
        }

        return l;
    }

    private static bool Free(StoreEvent e)
    {
        StoreEventManager m = StoreStation.Instance != null ? StoreStation.Instance.storeEventManager : null;
        return Sim != null ? !Sim.Exists(x => x.identifier == e.identifier) : m != null && !m.IsEventActive(e.identifier) && !m.IsEventOnCooldown(e.identifier);
    }

    public static StoreEvent After(string rule, bool held)
    {
        switch (rule)
        {
            case "no_arms": return held
                ? Event("quiet", Tr.T("Quiet nights on the Lower Levels"), Tr.T("Quiet Corridors"),
                    Tr.T("Since Security's order on weapons, patrols report the calmest nights in months. Nobody is buying guns, and people mind their own business."), "WEAPON", -20, "AMMUNITION", -20)
                : Event("guns_underground", Tr.T("Weapons trade goes underground"), Tr.T("Guns Underground"),
                    Tr.T("Security's order on weapons emptied the shelves, not the corridors. Guns now change hands at the docks, for a lot more money."), "WEAPON", 35, "AMMUNITION", 35);
            case "bm_curfew": return held
                ? Event("dry_docks", Tr.T("Smuggling dries up after curfew"), Tr.T("Dry Docks"),
                    Tr.T("The Black Market curfew closed the usual routes. What used to come through the docks is hard to find, and people are making do with worse."), "NARCOTIC", 35)
                : Event("dock_fight", Tr.T("Fighting at the docks"), Tr.T("Dock Fighting"),
                    Tr.T("Smugglers and patrols have clashed since the Black Market curfew. Residents near the docks are buying whatever will protect them."), "ARMOR", 30, "WEAPON", 30, "MEDICAL", 15);
            case "chem_ll": return held
                ? Event("withdrawal", Tr.T("Withdrawal hits the lower corridors"), Tr.T("Withdrawal"),
                    Tr.T("With shops refusing to sell chemicals, addicts are going without. Clinics are treating the shakes, and dealers name their price."), "NARCOTIC", 40, "MEDICAL", 15)
                : Event("overdoses", Tr.T("Overdoses climb in spite of order"), Tr.T("Overdoses"),
                    Tr.T("Security's order on chemicals was ignored in half the corridors. Clinics count more overdoses than before it."), "MEDICAL", 30);
            case "water_tested": return held
                ? Event("clean_water", Tr.T("Lower Levels water declared safe"), Tr.T("Clean Water"),
                    Tr.T("After days of testing, the bad water is off the shelves. Residents have stopped hoarding, and the price is coming down."), "WATER", -15, "WATER_RATION", -15)
                : Event("bad_water", Tr.T("Bad water puts dozens in bed"), Tr.T("Bad Water"),
                    Tr.T("Shops went on selling untested water in spite of Security's order. Whole families are ill, and everyone wants medicine and filters."), "MEDICAL", 30, "WATER_PURIFICATION_SUPPLY", 30);
            case "rationing": return held
                ? Event("food_back", Tr.T("Food back on the shelves"), Tr.T("Food Restocked"),
                    Tr.T("Rationing did its job: there is food in every corridor again, and shops are cutting prices to move it."), "FOOD", -20)
                : Event("food_queues", Tr.T("Queues and shoving over food"), Tr.T("Food Queues"),
                    Tr.T("Rationing collapsed. Those with money bought all they could carry, and the rest are queueing for what's left."), "FOOD", 35);
            case "meds_ration": return held
                ? Event("clinics_full", Tr.T("Clinics restocked"), Tr.T("Clinics Restocked"),
                    Tr.T("Rationing gave the clinics time to refill their cabinets. Medical supplies are easy to find again."), "MEDICAL", -20)
                : Event("clinics_empty", Tr.T("Clinics run out of supplies"), Tr.T("Empty Clinics"),
                    Tr.T("Medicine was bought up in spite of rationing. Clinics are turning people away, and sending them to the shops."), "MEDICAL", 40);
            case "no_scav_buy": return held
                ? Event("scrap_short", Tr.T("Scavengers stay home, workshops run dry"), Tr.T("Scrap Shortage"),
                    Tr.T("With nobody allowed to buy salvage, scavengers stopped going out. Workshops are short of materials."), "MATERIAL", 25)
                : Event("stripped", Tr.T("Junction boxes stripped bare"), Tr.T("Stripped Corridors"),
                    Tr.T("Salvage controls did nothing: somebody is still buying. Scavengers have pulled the cells and cables out of three more corridors."), "ENERGY_CELL", 35, "MATERIAL", -15);
            case "luxury_ul": return held
                ? Event("resentment", Tr.T("\"Not for the likes of us\""), Tr.T("Resentment"),
                    Tr.T("The order that kept luxury goods for the Upper Levels has not been forgotten. The goods gather dust, and people are gathering at the lift."), "LUXURY_ITEM", -20)
                : Event("luxury_spree", Tr.T("Upper Levels finery all over the lower decks"), Tr.T("Luxury Spree"),
                    Tr.T("So much for the order: silk and perfume are turning up in every corridor, and some of it still has its owner's name on it."), "LUXURY_ITEM", -25);
            default: return null;
        }
    }

    private static StoreEvent Event(string id, string news, string display, string desc, params object[] prices)
    {
        StoreEvent e = MoreEvents.Make("pp_order_" + id, news, display, desc, 3, 5);
        for (int i = 0; i + 1 < prices.Length; i += 2)
        {
            MoreEvents.Price(e, (string)prices[i], (int)prices[i + 1]);
        }

        return e;
    }

    // Stand-in for the station's events while a simulation runs.
    public static List<StoreEvent> Sim;
}
