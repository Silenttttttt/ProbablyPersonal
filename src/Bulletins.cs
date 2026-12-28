using System;
using System.Collections.Generic;
using Newtonsoft.Json;

// Security bulletins (1.0.74, reworked in 1.1.0).
//
// When something happens, Security posts an order: one rule, for one to three
// days, with its reason (OrderChain: what brings it on, and what it leaves
// behind). In between there are quiet days. An order is a choice:
//
//   keep it    Security standing at the end, and a favour owed: the next
//              breach that reaches them is let go
//   break it   whoever it shuts out pays extra, trusts you more, and may send
//              people (Referrals); whether Security hears depends on who they
//              are to you and to the people you know
//
// What an order would forbid says so on the counter before you sell it. One
// of the strangers may be Security in plain clothes: they ask about the rules
// where nobody else would. Standing with Security decides how much warning
// you get, how long the quiet lasts, and what a breach costs.
public sealed class BulletinState
{
    public int Day = -1;
    public string Rule;
    public int Broken;           // times broken today
    public int CleanStreak;      // bulletin days in a row with nothing broken
    public string LastRule;
    public int Until = -1;       // last day of the order
    public int NextDay = -1;     // the day the next one comes; with none decided, the first day one may
    public string Next;          // already decided
    public bool Told;            // you were told of it a day ahead
    public List<OrderCause> Causes = new List<OrderCause>(); // what happened lately (OrderChain)
    public string NextWhy;
    public string Why;           // what brought it on
    public int Reported;         // breaches of this order that reached Security
    public int Served;           // people served against it
    public int Favours;          // breaches Security will let go
    public bool Check;           // someone in plain clothes comes during this order
    public string Checker;       // who it is (person id)
    public bool Checked;         // they came and went
    public bool Tipped;          // a regular warned you
    public int OfficerDay = -1;  // an officer comes by about it (OrderVisits, 1.2.0)
    public int PaperDay = -1;    // someone comes round with a paper against it
    public bool Pledged;         // you gave the officer your word
    public bool Warned;          // someone who owed you warns you of the next one
    public int PledgedAt;        // breaches they already knew of then
    public bool Exempt;          // you paid for an exception
    public bool Signed;          // you signed the paper
    public int TurnedIn;         // people you reported for trying to get round this order
    public int QuietUntil = -1;  // inspections come later until this day
    public Dictionary<string, int> FoodTo = new Dictionary<string, int>(); // food sold per customer today (rationing)
    public Dictionary<string, int> MedsTo = new Dictionary<string, int>();
    public HashSet<int> Tested = new HashSet<int>(); // water tested today, by the item's id in the save (water_tested)
}

public static class Bulletins
{
    private const string SaveKey = "MoreConsequences.Bulletin";
    public const string Crime = "MC_BULLETIN";
    public const int FirstDay = 5;
    private static readonly Random Rng = ModRandom.New();
    public static BulletinState State = new BulletinState();

    public static readonly string[] Rules = { "chem_ll", "water_tested", "no_arms", "bm_curfew", "rationing", "no_scav_buy", "luxury_ul", "meds_ration" };

    public static string Text(string rule)
    {
        switch (rule)
        {
            case "chem_ll": return Tr.T("No chemicals or narcotics to Lower Levels residents (anything with a chemical purity counts, even medicine).");
            case "water_tested": return Tr.T("All water sold must be tested today.");
            case "no_arms": return Tr.T("No weapons or ammunition sold to anyone but Security.");
            case "bm_curfew": return Tr.T("Black Market curfew: no trade with Black Market customers.");
            case "rationing": return Tr.T("Food rationing: no more than three food items per customer.");
            case "no_scav_buy": return Tr.T("Salvage controls: buy nothing from scavengers.");
            case "luxury_ul": return Tr.T("Luxury goods are for Upper Levels residents only.");
            case "meds_ration": return Tr.T("Medical supplies are rationed: no more than two per customer.");
        }

        return "";
    }

    public static bool Active()
    {
        return State.Rule != null && State.Day == People.Today() && Features.Enabled("bulletins") && Features.OrdersPercent > 0;
    }

    public static void Save(Dictionary<string, string> modData)
    {
        modData[SaveKey] = JsonConvert.SerializeObject(State);
    }

    public static void Load(Dictionary<string, string> modData)
    {
        State = new BulletinState();
        int loaded = People.Today();
        LoadDay = loaded > 0 ? loaded : -1;
        string json;
        if (modData.TryGetValue(SaveKey, out json) && !string.IsNullOrEmpty(json))
        {
            BulletinState restored = JsonConvert.DeserializeObject<BulletinState>(json);
            if (restored != null)
            {
                State = restored;
            }
        }

        if (State.FoodTo == null) State.FoodTo = new Dictionary<string, int>();
        if (State.MedsTo == null) State.MedsTo = new Dictionary<string, int>();
        if (State.Tested == null) State.Tested = new HashSet<int>();
        if (State.Causes == null) State.Causes = new List<OrderCause>();
    }

    public static void Reset()
    {
        State = new BulletinState();
        LoadDay = -1;
    }

    // Yesterday's slip, wherever it was left, goes before today's arrives.
    private static void ClearOld()
    {
        if (Notice.Muted)
        {
            return;
        }

        Slip.RemoveOld(Tr.T("Security bulletin"), Tr.T("By order of Station Security."));
        Slip.RemoveOld(Tr.T("Security bulletin"), Tr.T("By order of Station Security, for today only:"));
    }

    private static void GiveSlip(string when, string rule, string why)
    {
        if (Notice.Muted)
        {
            return;
        }

        Slip.Give(Tr.T("Security bulletin"), Slip.Dated(Tr.T("By order of Station Security.") + "\n" + when + "\n\n" + Text(rule) + "\n\n" + Because(rule, why) + "\n\n" + Tr.T("Breaches go on your file.")));
    }

    private static void GiveSlip()
    {
        GiveSlip(State.Until > State.Day ? string.Format(Tr.T("In force until the end of day {0}."), State.Until) : Tr.T("In force today."), State.Rule, State.Why);
    }

    // Why Security posted it. Orders from before 1.3.0 had a usual reason when
    // nothing had happened: one still up keeps it.
    public static string Because(string rule, string why)
    {
        string reason = OrderChain.Reason(rule, why);
        if (reason != null)
        {
            return reason;
        }

        if (why == "short")
        {
            return Tr.T("Reason: supplies are short this week.");
        }

        switch (rule)
        {
            case "chem_ll": return Tr.T("Reason: overdoses in the lower corridors.");
            case "water_tested": return Tr.T("Reason: contaminated water found in a corridor shop.");
            case "no_arms": return Tr.T("Reason: weapons found at a checkpoint.");
            case "bm_curfew": return Tr.T("Reason: smugglers seen near the docks.");
            case "no_scav_buy": return Tr.T("Reason: station parts are turning up as salvage.");
            case "luxury_ul": return Tr.T("Reason: complaints from the Upper Levels.");
            default: return Tr.T("Reason: a delayed supply ship.");
        }
    }

    // After a load: today's order still on the counter. A save from before
    // slips were saved (1.0.93) had none to put back, and the order was
    // already posted, so the counter stayed empty.
    public static void AfterLoad()
    {
        ModSafety.Try("Bulletins.ClearOld", ClearOld);
        if (Active() && !Slip.HasToday(Tr.T("Security bulletin")))
        {
            GiveSlip();
        }
    }

    public static int Standing { get { return OneItem.FactionRep(StoreClient.FACTION_SECURITY); } }

    // Quiet days after an order, whatever happens: more when Security trusts you.
    private static int Gap()
    {
        int rep = Standing;
        double days = (2 + Rng.Next(4)) * (rep >= 50 ? 1.4 : rep <= -20 ? 0.6 : 1.0) * 100 / Math.Max(1, Features.OrdersPercent);
        return Math.Max(0, (int)Math.Round(days));
    }

    // Each morning: settle an order that has run out, keep one that hasn't,
    // or see whether something calls for the next.
    public static void OnDayStart()
    {
        if (!Features.Enabled("bulletins"))
        {
            return;
        }

        int today = People.Today();
        if (LoadDay < 0)
        {
            LoadDay = today;
        }

        if (State.Day == today)
        {
            return;
        }

        ModSafety.Try("Bulletins.ClearOld", ClearOld);
        State.Day = today;
        State.FoodTo.Clear();
        State.MedsTo.Clear();
        State.Tested.Clear();
        if (Features.OrdersPercent <= 0)
        {
            State.Rule = null;
            State.Next = null;
            State.NextDay = -1;
            return;
        }

        ModSafety.Try("OrderChain.Look", OrderChain.Look);

        if (State.Rule != null && today <= State.Until && OrderVisits.Withdrawn())
        {
            ModSafety.Try("OrderChain.Ended", () => OrderChain.Ended(true));
            State.LastRule = State.Rule;
            State.Rule = null;
            State.NextDay = today + Math.Max(2, Gap());
        }

        if (State.Rule != null && today <= State.Until)
        {
            GiveSlip();
            return;
        }

        if (State.Rule != null)
        {
            Close();
            ModSafety.Try("OrderChain.Ended", () => OrderChain.Ended(false));
            State.LastRule = State.Rule;
            State.Rule = null;
            State.NextDay = today + Gap();
        }

        if (State.NextDay < 0)
        {
            State.NextDay = Math.Max(today, FirstDay);
        }

        if (State.Next != null && today >= State.NextDay)
        {
            Post(today);
            return;
        }

        string rule, why;
        if (State.Next == null && OrderChain.Decide(today, out rule, out why))
        {
            State.Next = rule;
            State.NextWhy = why;
            State.NextDay = today + 1 + Rng.Next(2);
            State.Told = false;
        }

        if (State.Next != null && !State.Told && today == State.NextDay - 1 && (Standing >= 30 || State.Warned))
        {
            // They trust you enough to say what's coming.
            State.Told = true;
            if (State.Warned)
            {
                State.Warned = false;
                Notice.Log(string.Format(Tr.T("Word came early, as promised: tomorrow Security posts an order. {0}"), Text(State.Next)), Notice.Good);
                return;
            }

            GiveSlip(Tr.T("In force from tomorrow. You are told a day ahead as a trader in good standing."), State.Next, State.NextWhy);
        }
    }

    private static void Post(int today)
    {
        State.Rule = State.Next;
        State.Why = State.NextWhy;
        State.Next = null;
        State.NextWhy = null;
        State.Until = today + Rng.Next(3);
        State.Broken = 0;
        State.Reported = 0;
        State.Served = 0;
        State.TurnedIn = 0;
        State.Checker = null;
        State.Checked = false;
        State.Tipped = false;
        State.Pledged = State.Exempt = State.Signed = false;
        OrderVisits.Plan(today);
        int rep = Standing;
        State.Check = Rng.Next(100) < Severity.Against(rep >= 50 ? 15 : rep <= -20 ? 60 : 35);
        if (rep >= 60)
        {
            State.Favours = Math.Max(1, State.Favours);
        }

        GiveSlip();
        News.Add(Tr.T("Security bulletin"), string.Format(Tr.T("Station Security has posted an order for Lower Levels traders: {0}"), Text(State.Rule)) + " " + Because(State.Rule, State.Why), 1);
        ModSafety.Try("Teach.orders", () => FieldManualHelper.Teach("orders", Tr.T("Security has posted an order. Keep it or break it: both have a price.")));
    }

    // The order is over: what Security thinks you did.
    public static void Close()
    {
        if (State.Reported > 0)
        {
            State.CleanStreak = 0;
            if (State.Pledged && State.Reported > State.PledgedAt)
            {
                Rep.Mod(StoreClient.FACTION_SECURITY, -3);
                Notice.Log(Tr.T("You gave an officer your word on the order, and they know you broke it. Security standing -3."), Notice.Bad);
            }

            if (State.Reported >= 3)
            {
                Aftermath.AddInspectionPressure(4);
                Notice.Log(string.Format(Tr.T("Security's order is over. They heard you broke it {0} times: expect an inspection sooner."), State.Reported), Notice.Bad);
            }

            return;
        }

        if (State.Exempt && State.Broken == 0)
        {
            return;     // paid for: neither kept nor broken
        }

        if (State.Broken > 0)
        {
            Notice.Log(Tr.T("Security's order is over. You broke it, and as far as they know, you didn't."), Notice.Neutral);
            return;
        }

        State.CleanStreak++;
        State.Favours = Math.Min(2, State.Favours + 1);
        bool third = State.CleanStreak % 3 == 0;
        Rep.Mod(StoreClient.FACTION_SECURITY, third ? 3 : 1);
        if (State.Pledged)
        {
            Rep.Mod(StoreClient.FACTION_SECURITY, 1);
            Notice.Log(Tr.T("You kept the word you gave the officer: Security standing +1 more."), Notice.Good);
        }

        if (third)
        {
            State.QuietUntil = People.Today() + 6;
        }

        Notice.Log(third ? Tr.T("Security's order is over: the third in a row you kept. Security standing +3, and the next inspection can wait.")
            : Tr.T("Security's order is over and you kept it: standing +1. They'll let a breach go if one reaches them."), Notice.Good);
    }

    // Positive = inspections sooner (Aftermath.InspectionShift).
    public static int InspectionShift()
    {
        return People.Today() <= State.QuietUntil ? -2 : 0;
    }

    private static bool Any(GameItem item, params string[] types)
    {
        foreach (string t in types)
        {
            if (item.IsGameItemType(t))
            {
                return true;
            }
        }

        return false;
    }

    private static string Key(StoreClient c)
    {
        Person p = People.Of(c);
        return p != null && p.Id != null ? p.Id : (c.identifier ?? "") + "|" + (c.displayName ?? "");
    }

    private static bool IsScav(StoreClient c)
    {
        string id = c.identifier ?? "";
        return id.IndexOf("scav", StringComparison.OrdinalIgnoreCase) >= 0 || id.IndexOf("junk", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    // "Tested first" means tested today: the order is for today only, and a
    // test from last week says nothing about today. The game's own checks
    // (flashlight, testing strip, AquaScan, anything that discovers the
    // water's purity) note the bottle here until the next morning, and the save
    // keeps the note. Water already known without one (tested in an older save,
    // or bought already labelled) counts as tested only on the day of the load.
    public static int LoadDay = -1;

    public static void OnTested(GameItem item)
    {
        if (item == null || !Features.Enabled("bulletins"))
        {
            return;
        }

        State.Tested.Add(item.GetUniqueID());
        Unflag(item);
    }

    private static bool IsWater(GameItem item)
    {
        return (item.IsTag("WATER") || Any(item, "WATER", "WATER_RATION")) && item.IsTag("LIQUID_CONTAINER_TAG") && !WaterHelper.IsEmpty(item);
    }

    private static bool Untested(GameItem item)
    {
        if (!IsWater(item))
        {
            return false;
        }

        ItemFeature f = WaterFeatureHelper.GetWaterFeature(item);
        if (f == null)
        {
            return false;
        }

        if (State.Tested.Contains(item.GetUniqueID()))
        {
            return false;
        }

        return (!f.IsFeatureDiscovered() && !f.IsExposed()) || (LoadDay >= 0 && LoadDay != People.Today());
    }

    public const string FlagId = "mc_not_tested_today";

    public static string DebugWater(GameItem item)
    {
        ItemFeature f = WaterFeatureHelper.GetWaterFeature(item);
        return item.GetDisplayName() + ": water " + IsWater(item) + ", purity feature " + (f != null) + (f != null ? " discovered " + f.IsFeatureDiscovered() + " exposed " + f.IsExposed() : "")
            + ", id " + item.GetUniqueID() + ", tested today " + State.Tested.Contains(item.GetUniqueID()) + ", load day " + LoadDay + ", untested today " + Untested(item) + ", flag " + (item.FindItemFeatureByID(FlagId) != null);
    }

    // While the water order is up, untested water put on the counter says so.
    private static void Flag(GameItem item, StoreClient c)
    {
        if (c != null && Active() && State.Rule != "water_tested")
        {
            Mark(c, null);
            return;
        }

        if (item == null || !Active() || State.Rule != "water_tested" || !GeneralHelper.IsItemOwned(item) || item.FindItemFeatureByID(FlagId) != null || !Untested(item))
        {
            return;
        }

        // Under Condition, beside the water's purity, and with no "(0%)": it
        // says something about the bottle, not its price.
        item.AddItemFeature(Label(FlagId, Tr.T("Not tested today"), 0, ItemFeature.ValueStage.Innate));
    }

    public const string AgainstId = "mc_against_order";

    private static ItemFeature Label(string id, string text, int pct, ItemFeature.ValueStage stage)
    {
        ItemFeature f = new ItemFeature(ItemFeature.FeatureType.ClientTemporary);
        f.identifier = id;
        f.category = id;
        f.valueStage = stage;
        f.SetPublicDisplay(text);
        f.SetActualDisplay(text);
        f.isFeatureMatch = true;
        f.SetPreExposedValueMod(pct);
        return f;
    }

    // What they pay on top for something nobody else will sell them. Someone
    // in plain clothes offers it too.
    private static int Premium(StoreClient c)
    {
        return c.clientFaction == StoreClient.FACTION_SECURITY ? 0 : 25;
    }

    // Everything on the counter the order would forbid selling them says so.
    // For the rationing orders that's what goes past the limit, counting what
    // they already bought, in the order it lies there.
    private static void Mark(StoreClient c, GameItem gone)
    {
        int n;
        Bought.TryGetValue(Key(c), out n);

        foreach (GameItem item in EmporiumEntry.Instance.GetBackInvItems())
        {
            if (item == null || item == gone || item.identifier == "slip" || !GeneralHelper.IsItemOwned(item))
            {
                continue;
            }

            bool wanted = c.IsClientBuyingThisItem(item);
            if (wanted && Rationed(item))
            {
                n++;
            }

            ItemFeature had = item.FindItemFeatureByID(AgainstId);
            bool against = wanted && Against(item, c, n);
            if (against && had == null)
            {
                item.AddItemFeature(Label(AgainstId, State.Exempt ? Tr.T("Nobody else may sell this") : Tr.T("Against Security's order"), Premium(c), ItemFeature.ValueStage.Market));
                object told;
                if (!State.Exempt && !Warned.TryGetValue(c, out told))
                {
                    Warned.Add(c, c);
                    Notice.Toast(Tr.T("Selling them this would break Security's order."));
                }
            }
            else if (!against && had != null)
            {
                item.RemoveItemFeatureByID(AgainstId);
            }
        }
    }

    // Taken back off the counter: the mark goes, and the rest are counted again.
    private static void OnTakenBack(StoreClient c, GameItem item)
    {
        if (item != null && Active() && GeneralHelper.IsItemOwned(item))
        {
            item.RemoveItemFeatureByID(AgainstId);
            Mark(c, item);
        }
    }

    // What each customer bought today of what is rationed.
    private static Dictionary<string, int> Bought { get { return State.Rule == "rationing" ? State.FoodTo : State.MedsTo; } }

    private static bool Rationed(GameItem item)
    {
        return (State.Rule == "rationing" && IsFood(item)) || (State.Rule == "meds_ration" && Any(item, "MEDICAL"));
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, object> Watched = new System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, object>();

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, object> Warned = new System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, object>();

    private static void Watch(StoreClient c)
    {
        object seen;
        if (c != null && !Watched.TryGetValue(c, out seen))
        {
            Watched.Add(c, c);
            c.onItemRemovedToCounters = (Action<GameItem>)Delegate.Combine(c.onItemRemovedToCounters, (Action<GameItem>)(item => ModSafety.Try("Bulletins.OnTakenBack", () => OnTakenBack(c, item))));
        }
    }

    private static void Unflag(GameItem item)
    {
        ModSafety.Try("Bulletins.Unflag", () => item.RemoveItemFeatureByID(FlagId));
    }

    // The item's tooltip (shelf, stock, anywhere): while the water order is
    // up, untested water says so under its label. Worked out each time, so it
    // goes the moment the bottle is tested or the order ends.
    public static void Tooltip(RichTextBuilder b, GameItem item)
    {
        ModSafety.Try("Bulletins.Tooltip", () =>
        {
            if (b == null || item == null || !Features.Enabled("bulletins") || !Active() || State.Rule != "water_tested"
                || !GeneralHelper.IsItemOwned(item) || item.FindItemFeatureByID(FlagId) != null || !Untested(item))
            {
                return;
            }

            b.AddLine(Tr.T("Not tested today"), true, RenderHandler.ColorPalette.LightOrange);
        });
    }

    // An item put on the counter for the customer (the game's own step that
    // adds a customer's price changes): flag it while the water order is up.
    public static void OnCounter(GameItem item)
    {
        PlayerStore store = PlayerStore.Instance;
        StoreClient c = store != null && store.currentClientInstance != null ? store.currentClientInstance.GetClientBlueprint() : null;
        Watch(c);
        Flag(item, c);
    }

    private static bool IsFood(GameItem item)
    {
        return item.IsTag("FOOD") || Any(item, "FOOD");
    }

    // Would selling this to them break the order? nth: how many of its kind
    // that makes for them, for the rationing orders.
    private static bool Against(GameItem item, StoreClient c, int nth)
    {
        switch (State.Rule)
        {
            case "chem_ll": return c.clientFaction == "FACTION_LOWER_LEVEL" && (Any(item, "SUBSTANCE", "NARCOTIC") || item.IsTag("CHEMICAL_PRODUCT_TAG"));
            case "water_tested": return Untested(item);
            case "no_arms": return c.clientFaction != StoreClient.FACTION_SECURITY && Any(item, "WEAPON", "FIREARM", "AMMUNITION");
            case "bm_curfew": return c.clientFaction == "FACTION_BLACK_MARKET";
            case "rationing": return IsFood(item) && nth > 3;
            case "meds_ration": return Any(item, "MEDICAL") && nth > 2;
            case "luxury_ul": return Any(item, "LUXURY_ITEM") && c.clientFaction != "FACTION_UPPER_LEVEL";
            default: return false;
        }
    }

    // You sold this item to this customer.
    public static void OnSold(GameItem item, StoreClient c)
    {
        if (!Active() || item == null || c == null)
        {
            return;
        }

        int nth = Rationed(item) ? Count(Bought, Key(c)) : 0;
        if (Against(item, c, nth))
        {
            Breach(item, c, true);
        }
    }

    // You bought this item from this customer.
    public static void OnBought(GameItem item, StoreClient c)
    {
        if (Active() && item != null && c != null && ShutsOutSeller(c))
        {
            Breach(item, c, false);
        }
    }

    // ----- who the order shuts out ------------------------------------------

    private static bool ShutsOutSeller(StoreClient c)
    {
        return (State.Rule == "bm_curfew" && c.clientFaction == "FACTION_BLACK_MARKET") || (State.Rule == "no_scav_buy" && IsScav(c));
    }

    private static bool Wants(StoreClient c, params string[] types)
    {
        return c.clientBuyingTagList != null && Array.Exists(types, t => c.clientBuyingTagList.Contains(t));
    }

    private static bool ShutsOutBuyer(StoreClient c)
    {
        switch (State.Rule)
        {
            case "chem_ll": return c.clientFaction == "FACTION_LOWER_LEVEL" && Wants(c, "SUBSTANCE", "NARCOTIC");
            case "no_arms": return c.clientFaction != StoreClient.FACTION_SECURITY && Wants(c, "WEAPON", "FIREARM", "AMMUNITION");
            case "bm_curfew": return c.clientFaction == "FACTION_BLACK_MARKET";
            case "luxury_ul": return c.clientFaction != "FACTION_UPPER_LEVEL" && Wants(c, "LUXURY_ITEM");
            default: return false;
        }
    }

    // They came for what the order forbids you to sell or buy.
    public static bool Breaking(StoreClient c)
    {
        if (c == null || !Active() || c.isAug || c.isSecurity || c.clientFaction == StoreClient.FACTION_SECURITY)
        {
            return false;
        }

        return (c.clientIntent != StoreClient.ClientIntent.BUY && ShutsOutSeller(c)) || (c.clientIntent != StoreClient.ClientIntent.SELL && ShutsOutBuyer(c));
    }

    public static bool IsChecker(Person p)
    {
        return p != null && Active() && !State.Checked && State.Checker == p.Id;
    }

    // You reported them for it. The first of each order counts like keeping one.
    public static void OnTurnedIn(Person p)
    {
        State.TurnedIn++;
        if (State.TurnedIn == 1)
        {
            State.Favours = Math.Min(2, State.Favours + 1);
            Notice.Log(string.Format(Tr.T("{0} wanted what Security's order forbids, and you turned them in. If you break an order yourself, Security will let it go once."), p.Name), Notice.Good);
        }
    }

    // You reported the one in plain clothes, which is what the order asks.
    public static void OnCheckerTurnedIn(Person p)
    {
        State.Checked = true;
        p.PlainClothes = true;
        Notice.Log(string.Format(Tr.T("{0} was Security in plain clothes, checking on the order, and you reported them for asking. Security standing +2."), p.Name), Notice.Good);
    }

    private static bool Outlaw(StoreClient c)
    {
        return c.isWanted || Gossip.Outlaws(c.clientFaction);
    }

    private static readonly string[] BuyerAsks = Tr.L(new[] {
        "I know about the order. Sell to me anyway and I'll pay extra.",
        "Everyone else turned me away today. I'll make it worth your while.",
        "Security says no. I'm asking you, not them."
    });

    private static readonly string[] SellerAsks = Tr.L(new[] {
        "Nobody will buy from me with that order up. You can have it cheap.",
        "I have to get rid of this today. The order's killing me. Good price."
    });

    private static readonly string[] CheckerAsks = Tr.L(new[] {
        "So what's the rule on this sort of thing these days? Just asking.",
        "You do know there's an order up? Not that I mind.",
        "Would you get in trouble for selling to me? I'm only curious."
    });

    private static readonly string[] Tips = Tr.L(new[] {
        "Security has someone going round in plain clothes. If a stranger asks you about the rules, mind what you sell them.",
        "A word to the wise: one of this week's new faces works for Security. They like to ask about the order."
    });

    public static bool ForceCheck;  // debug

    public static void OnAdmitted(StoreClient c)
    {
        Person p = People.Of(c);
        if (!Active() || p == null || p.Unique || c.mainDialogue == null || c.isAug || Infection.Taken(p) || Aftermath.IsPlea(c.identifier) || !c.dismissable)
        {
            return;
        }

        bool sells = c.clientIntent == StoreClient.ClientIntent.SELL || c.clientIntent == StoreClient.ClientIntent.SELLNBUY;
        bool buys = c.clientIntent == StoreClient.ClientIntent.BUY || c.clientIntent == StoreClient.ClientIntent.SELLNBUY;
        if (buys && (State.Check || ForceCheck) && !State.Exempt && State.Checker == null && p.Visits <= 1 && p.SentBy == null && !p.Grudge && !Outlaw(c) && State.Rule != "no_scav_buy"
            && (ForceCheck || Rng.Next(100) < 35))
        {
            ForceCheck = false;
            State.Checker = p.Id;
            Talk.Aside(c, CheckerAsks[Rng.Next(CheckerAsks.Length)]);
            c.OnDismiss = (Action)Delegate.Combine(c.OnDismiss, (Action)(() => ModSafety.Try("Bulletins.CheckerLeft", () => CheckerLeft(p))));
            return;
        }

        if (State.Check && !State.Checked && !State.Tipped && !p.Grudge && p.GoodTrades >= 6 && Rng.Next(100) < 50)
        {
            State.Tipped = true;
            Talk.Aside(c, Tips[Rng.Next(Tips.Length)]);
            return;
        }

        if (sells && ShutsOutSeller(c))
        {
            c.buyPriceModifier -= 15;
            Talk.Aside(c, SellerAsks[Rng.Next(SellerAsks.Length)]);
        }
        else if (buys && ShutsOutBuyer(c))
        {
            if (c.useClientBudget && c.GetBudget() > 0)
            {
                c.OverrideBudget((int)Math.Round(c.GetBudget() * 1.3));
            }

            Talk.Aside(c, BuyerAsks[Rng.Next(BuyerAsks.Length)]);
        }
    }

    // The one in plain clothes walked out: they saw you keep the order.
    private static void CheckerLeft(Person p)
    {
        if (State.Checked || State.Checker != p.Id || p.Fate != People.Alive || p.Grudge)
        {
            return;
        }

        State.Checked = true;
        p.PlainClothes = true;
        Rep.Mod(StoreClient.FACTION_SECURITY, 1);
        Notice.Log(string.Format(Tr.T("{0} was Security in plain clothes, checking on the order. You sold them nothing you shouldn't: standing +1."), p.Name), Notice.Good);
    }

    private static int Count(Dictionary<string, int> d, string key)
    {
        int n;
        d.TryGetValue(key, out n);
        d[key] = n + 1;
        return n + 1;
    }

    // Does it get back to Security? It depends on who they are to you: a
    // regular who trusts you says nothing, and neither does anyone on the
    // wrong side of the law. A stranger mostly keeps quiet, since they wanted
    // it. Someone whose people hold something against you is likelier to talk.
    public static int TellOdds(StoreClient c, Person p)
    {
        if (c.clientFaction == StoreClient.FACTION_SECURITY || (p != null && p.PlainClothes))
        {
            return 100;
        }

        if (Outlaw(c) || c.isAug)
        {
            return 0;
        }

        int odds = 35;
        if (p != null)
        {
            if (!p.Grudge && p.Shot == 0 && p.GoodTrades >= 6)
            {
                return 0;
            }

            odds = p.Grudge ? 90 : p.GoodTrades >= 2 ? 15 : 35;
            odds += p.Trait == "connected" || p.Trait == "sharp" ? 10 : p.Trait == "loyal" ? -10 : 0;
            odds -= Gossip.On ? 5 * p.Heard : 0;
            List<Person> close = Kin.Close(p);
            odds += close.Exists(q => q.Grudge) ? 20 : close.Exists(q => q.GoodTrades >= 6) ? -15 : 0;
        }

        int rep = Standing;
        odds += (rep <= -20 ? 15 : rep >= 60 ? -10 : 0) + MoreEvents.ReportShift();
        return Severity.Against(Math.Max(5, Math.Min(95, odds)));
    }

    private sealed class Told { public bool Yes; public bool Checker; }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, Told> Decided = new System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, Told>();

    private static void Breach(GameItem item, StoreClient c, bool sold)
    {
        if (State.Exempt)
        {
            Person served = People.Of(c);
            object seen;
            if (served != null && !served.Unique && !Warned.TryGetValue(c, out seen))
            {
                Warned.Add(c, c);
                People.AddTrust(served, 0.6);
                Referrals.Spark(served, "served", 25);
            }

            return;
        }

        State.Broken++;
        RunTally.Inc("bulletin_broken");
        Person p = People.Of(c);
        bool checker = p != null && State.Checker == p.Id && !State.Checked;
        if (checker)
        {
            State.Checked = true;
            p.PlainClothes = true;
        }

        // One visit, one decision, however many items they take.
        Told told;
        bool first = !Decided.TryGetValue(c, out told);
        if (first)
        {
            told = new Told { Yes = checker || Rng.Next(100) < TellOdds(c, p), Checker = checker };
            Decided.Add(c, told);
        }

        checker = told.Checker;

        string order = Text(State.Rule);
        if (!told.Yes)
        {
            if (first)
            {
                State.Served++;
                bool trusts = p != null && !p.Grudge && p.GoodTrades >= 6;
                Notice.Toast(trusts ? string.Format(Tr.T("That broke Security's order. {0} trusts you and won't say a word."), p.Name) : Tr.T("That broke Security's order. Nobody seems to have noticed."));
                if (p != null && !p.Unique)
                {
                    // You served them when nobody else would.
                    People.AddTrust(p, 0.6);
                    p.ServedOrder = true;
                    Referrals.Spark(p, "served", 25);
                }
            }

            return;
        }

        if (!checker && State.Favours > 0)
        {
            if (first)
            {
                State.Favours--;
                Notice.Toast(Tr.T("That broke Security's order, and they heard. They're letting it go this once."));
                Notice.Log(string.Format(Tr.T("Security heard you broke their order (\"{0}\") and let it go: you've kept their orders before."), order), Notice.Neutral);
                told.Yes = false;
            }

            return;
        }

        int amount = Math.Max(20, (int)item.GetNegociatedValue() / 2);
        amount = checker ? amount * 2 : Standing <= -20 || State.Pledged ? amount * 3 / 2 : amount;
        PlayerStore store = PlayerStore.Instance;
        if (store != null && store.secData != null)
        {
            store.secData.CommitCrime(Crime, amount);
        }

        // One report a visit; the rest of what they took only adds to it.
        if (!first)
        {
            return;
        }

        State.Reported++;
        // Read in the next morning's report: say which order it was.
        string what = item.GetDisplayName();
        if (checker)
        {
            Notice.Toast(Tr.T("That customer was Security in plain clothes. It's on your file."));
            Notice.Log(string.Format(Tr.T("{0} was Security in plain clothes. {1} broke their order of day {2} (\"{3}\"): it's on your file, counted double."), p.Name, what, People.Today(), order), Notice.Bad);
            return;
        }

        Notice.Toast(Tr.T("That broke Security's order, and someone told them. It's on your file."));
        Notice.Log(string.Format(sold ? Tr.T("Selling {0} broke the Security bulletin of day {1} (\"{2}\"). A customer reported it: it's on your file.") : Tr.T("Buying {0} broke the Security bulletin of day {1} (\"{2}\"). A customer reported it: it's on your file."), what, People.Today(), order), Notice.Bad);
    }

    // Debug: bulletin [rule]
    public static string Debug(string rest)
    {
        if (rest != null && rest.StartsWith("loadday "))
        {
            int.TryParse(rest.Substring(8), out LoadDay);
        }
        else if (rest != null && rest.StartsWith("streak "))
        {
            int n;
            int.TryParse(rest.Substring(7), out n);
            State.CleanStreak = n;
        }
        else if (rest != null && rest.StartsWith("favours "))
        {
            int.TryParse(rest.Substring(8), out State.Favours);
        }
        else if (rest != null && rest.StartsWith("standing "))
        {
            StoreReputation.GetStoreReputation(StoreClient.FACTION_SECURITY).SetReputation(int.Parse(rest.Substring(9)));
        }
        else if (rest != null && rest.StartsWith("cause "))
        {
            // Something happened: an order may come of it from the next morning.
            OrderChain.Happened(rest.Substring(6));
            State.NextDay = Math.Min(State.NextDay, People.Today());
        }
        else if (rest == "held" || rest == "failed")
        {
            OrderChain.Leave(State.Rule ?? State.LastRule, rest == "held");
        }
        else if (rest == "check")
        {
            ForceCheck = true;
        }
        else if (rest == "checker")
        {
            // The one at the counter is Security in plain clothes.
            Person p = People.Of(People.CurrentClient());
            State.Checker = p != null ? p.Id : null;
            State.Checked = false;
        }
        else if (rest == "norecord")
        {
            Confiscation.State.Kills.Clear();
            Confiscation.State.Robberies.Clear();
            PlayerStore.Instance.secData.ResetCrime();
        }
        else if (!string.IsNullOrEmpty(rest))
        {
            State.Day = State.Until = People.Today();
            State.Rule = rest.Trim();
            State.Broken = State.Reported = State.Served = State.TurnedIn = 0;
            State.Checker = null;
            State.Checked = State.Tipped = false;
            State.Pledged = State.Exempt = State.Signed = false;
        }

        return "bulletin day " + State.Day + ", rule " + (State.Rule ?? "none") + " (" + Text(State.Rule ?? "") + "), broken " + State.Broken + ", clean streak " + State.CleanStreak + ", active " + Active() + ", load day " + LoadDay
            + ", until " + State.Until + ", next " + State.NextDay + " " + State.Next + ", why " + State.Why + ", next why " + State.NextWhy + ", causes " + string.Join(" ", State.Causes.ConvertAll(c => c.Source + "@" + c.Start + (c.Used ? "*" : "")).ToArray()) + ", reported " + State.Reported + ", served " + State.Served + ", turned in " + State.TurnedIn + ", favours " + State.Favours
            + ", check " + State.Check + " by " + State.Checker + " done " + State.Checked + ", tipped " + State.Tipped + ", standing " + Standing + ", pledged " + State.Pledged + ", exempt " + State.Exempt + ", signed " + State.Signed + ", officer day " + State.OfficerDay + ", paper day " + State.PaperDay + ", events " + OrderChain.DebugEvents();
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "SellItem")]
public static class BulletinSellPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(PlayerStore __instance, GameItem item)
    {
        ModSafety.Try("BulletinSellPatch.Prefix", () =>
        {
            StoreClient c = __instance.currentClientInstance != null ? __instance.currentClientInstance.GetClientBlueprint() : null;
            Bulletins.OnSold(item, c);
        });
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "OnItemBought")]
public static class BulletinBuyPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(PlayerStore __instance, GameItem gameItem)
    {
        ModSafety.Try("BulletinBuyPatch.Prefix", () =>
        {
            StoreClient c = __instance.currentClientInstance != null ? __instance.currentClientInstance.GetClientBlueprint() : null;
            Bulletins.OnBought(gameItem, c);
        });
    }
}

[HarmonyLib.HarmonyPatch(typeof(ItemFeature), "GetFormattedFakeModifier")]
public static class BulletinFlagTextPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ItemFeature __instance, ref string __result)
    {
        if (__instance != null && __instance.identifier == Bulletins.FlagId)
        {
            __result = "";
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(GameItem), "OnAddedToWeightedArea")]
public static class BulletinCounterPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(GameItem __instance)
    {
        ModSafety.Try("BulletinCounterPatch", () => Bulletins.OnCounter(__instance));
    }
}

[HarmonyLib.HarmonyPatch(typeof(WaterFeatureHelper), "HandleWaterCheckFlashlight")]
public static class BulletinFlashlightPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(GameItem targetGameItem)
    {
        ModSafety.Try("BulletinFlashlightPatch", () => Bulletins.OnTested(targetGameItem));
    }
}

// The strip item's own check. WaterFeatureHelper has one of the same name that
// nothing in the game calls: hooked there, strips counted for nothing (1.0.111).
[HarmonyLib.HarmonyPatch(typeof(WaterTestHelper), "HandleWaterCheckTestingStrip")]
public static class BulletinStripPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(GameItem targetGameItem)
    {
        ModSafety.Try("BulletinStripPatch", () => Bulletins.OnTested(targetGameItem));
    }
}

// The AquaScan shows the reading in its window and stamps the bottle's last
// scan, without marking the label as checked: it counted for nothing (1.0.105).
[HarmonyLib.HarmonyPatch(typeof(WaterHelper), "SetLastScanResult")]
public static class BulletinScanPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(GameItem gameItem)
    {
        ModSafety.Try("BulletinScanPatch", () => Bulletins.OnTested(gameItem));
    }
}

// Any other check that finds out what's in a bottle (another tool, another
// mod's) does it by discovering its water purity: that counts too.
[HarmonyLib.HarmonyPatch(typeof(ItemFeature), "DiscoverFeature")]
public static class BulletinDiscoverPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ItemFeature __instance)
    {
        if (__instance != null && __instance.category == "CATEGORY_WATER_PURITY")
        {
            ModSafety.Try("BulletinDiscoverPatch", () => Bulletins.OnTested(__instance.GetParentItem()));
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class BulletinDayPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("Bulletins.OnDayStart", Bulletins.OnDayStart);
    }
}
