using System;
using System.Collections.Generic;

// Four more station events, rolled with the game's own (same list, same
// newspaper and calendar), each tied to one of the mod's systems:
//
//   Security sweep      3 days  buyers report contraband more (+25 points);
//                               drugs dearer, weapons and ammo cheaper.
//   Water rationing     3 days  the tap gives half its liters; water and
//                               purification supplies dearer.
//   Payday at the docks 2 days  new customers bring 30% more money; food and
//                               household goods a little dearer.
//   Corridor strike     3 days  Security is busy elsewhere: contraband
//                               reports drop (-20 points); materials and food
//                               dearer.
public static class MoreEvents
{
    public const string Sweep = "pp_security_sweep";
    public const string Rationing = "pp_water_rationing";
    public const string Payday = "pp_dock_payday";
    public const string Strike = "pp_corridor_strike";

    private static readonly List<StoreEventBlueprint> Added = new List<StoreEventBlueprint>();

    public static void Register()
    {
        if (Added.Count > 0)
        {
            return;
        }

        Added.Add(new StoreEventBlueprint(SecuritySweep, 8, Sweep));
        Added.Add(new StoreEventBlueprint(WaterRationing, 8, Rationing));
        Added.Add(new StoreEventBlueprint(DockPayday, 10, Payday));
        Added.Add(new StoreEventBlueprint(CorridorStrike, 6, Strike));
        foreach (StoreEventBlueprint b in Added)
        {
            if (!StoreEventManager.normalEventBlueprints.Exists(x => x.identifier == b.identifier))
            {
                StoreEventManager.normalEventBlueprints.Add(b);
            }
        }
    }

    public static void Unregister()
    {
        foreach (StoreEventBlueprint b in Added)
        {
            StoreEventManager.normalEventBlueprints.Remove(b);
        }

        Added.Clear();
    }

    public static bool Active(string id)
    {
        StoreStation s = StoreStation.Instance;
        return s != null && s.storeEventManager != null && s.storeEventManager.IsEventActive(id);
    }

    private static StoreEvent Make(string id, string news, string display, string desc, int duration, int importance)
    {
        StoreEvent e = new StoreEvent();
        e.identifier = id;
        e.newsName = news;
        e.displayName = display;
        e.newsDescription = desc;
        e.duration = duration;
        e.importance = importance;
        e.eventType = StoreEvent.EventType.NORMALE;
        e.eventArea = StoreEvent.EventArea.ALL;
        return e;
    }

    private static void Price(StoreEvent e, string type, int pct)
    {
        e.negociationDatas.Add(new NegociationData(type, pct, e.newsName, e.displayName));
    }

    public static StoreEvent SecuritySweep()
    {
        StoreEvent e = Make(Sweep, Tr.T("Security sweeps the Lower Levels"), Tr.T("Security Sweep"),
            Tr.T("Patrols are stopping people in every corridor. Buyers are jumpy and more likely to report what they're sold; drugs are scarce, and people are dumping weapons before they get searched."), 3, 5);
        Price(e, "NARCOTIC", 30);
        Price(e, "WEAPON", -20);
        Price(e, "AMMUNITION", -20);
        e.imcompatibleEvents.Add(Strike);
        return e;
    }

    public static StoreEvent WaterRationing()
    {
        StoreEvent e = Make(Rationing, Tr.T("Water rationed on the lower decks"), Tr.T("Water Rationing"),
            Tr.T("The water authority has cut pressure to the lower decks. Shop taps give half their usual water, and everyone wants to buy some."), 3, 5);
        Price(e, "WATER", 35);
        Price(e, "WATER_RATION", 35);
        Price(e, "WATER_PURIFICATION_SUPPLY", 20);
        e.imcompatibleEvents.Add("water_treatment_breakdown");
        e.imcompatibleEvents.Add("scheduled_treatment_maintenance");
        return e;
    }

    public static StoreEvent DockPayday()
    {
        StoreEvent e = Make(Payday, Tr.T("Payday at the docks"), Tr.T("Dock Payday"),
            Tr.T("The dock crews have been paid. Customers come in with more money than usual, and spend it on food and things for home."), 2, 3);
        Price(e, "FOOD", 15);
        Price(e, "HOUSEHOLD_GOOD", 15);
        return e;
    }

    public static StoreEvent CorridorStrike()
    {
        StoreEvent e = Make(Strike, Tr.T("Workers strike on the Lower Levels"), Tr.T("Corridor Strike"),
            Tr.T("The Revolution has called a strike. Security is busy at the picket lines and barely looks at the shops; materials and food are short."), 3, 5);
        Price(e, "MATERIAL", 30);
        Price(e, "FOOD", 20);
        e.imcompatibleEvents.Add(Sweep);
        return e;
    }

    // Report.Chance adds this.
    public static int ReportShift()
    {
        return (Active(Sweep) ? 25 : 0) - (Active(Strike) ? 20 : 0);
    }

    // Faucet: halved while rationed.
    public static int TapLiters(int liters)
    {
        return Active(Rationing) ? Math.Max(1, liters / 2) : liters;
    }

    public static void OnGenerate(StoreClientManager m)
    {
        if (m == null || m.clientStack == null || !Active(Payday))
        {
            return;
        }

        foreach (StoreClient c in m.clientStack)
        {
            object seen;
            if (c != null && c.useClientBudget && c.GetBudget() > 0 && !Boosted.TryGetValue(c, out seen))
            {
                Boosted.Add(c, new object());
                c.OverrideBudget((int)Math.Round(c.GetBudget() * 1.3));
            }
        }
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, object> Boosted = new System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, object>();
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientManager), "GenerateClient")]
public static class MoreEventsPaydayPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClientManager __instance)
    {
        ModSafety.Try("MoreEventsPaydayPatch", () => MoreEvents.OnGenerate(__instance));
    }
}
