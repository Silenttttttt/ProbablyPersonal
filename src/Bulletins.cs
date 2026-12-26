using System;
using System.Collections.Generic;
using Newtonsoft.Json;

// Security bulletins (1.0.74).
//
// From day 5, every morning Security posts one rule for the day: a slip on
// the counter and a line in the paper. Breaking it at the counter shows a
// notice straight away; about half the time someone saw it and it goes on
// your Security file as "Breaking a Security bulletin" (always, if the
// customer was Security). Three clean bulletin days in a row and Security
// notices: standing +1.
public sealed class BulletinState
{
    public int Day = -1;
    public string Rule;
    public int Broken;           // times broken today
    public int CleanStreak;      // bulletin days in a row with nothing broken
    public string LastRule;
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

    private static readonly string[] Rules = { "chem_ll", "water_tested", "no_arms", "bm_curfew", "rationing", "no_scav_buy", "luxury_ul", "meds_ration" };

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
        return State.Rule != null && State.Day == People.Today() && Features.Enabled("bulletins");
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
    }

    public static void Reset()
    {
        State = new BulletinState();
        LoadDay = -1;
    }

    // Yesterday's order, wherever it was left, goes before today's arrives.
    private static void ClearOld()
    {
        Slip.RemoveOld(Tr.T("Security bulletin"), Tr.T("By order of Station Security, for today only:"));
    }

    private static void GiveSlip(string text)
    {
        Slip.Give(Tr.T("Security bulletin"), Slip.Dated(Tr.T("By order of Station Security, for today only:") + "\n\n" + text + "\n\n" + Tr.T("Breaches go on your file.")));
    }

    // After a load: today's order still on the counter. A save from before
    // slips were saved (1.0.93) had none to put back, and the order was
    // already posted, so the counter stayed empty.
    public static void AfterLoad()
    {
        ModSafety.Try("Bulletins.ClearOld", ClearOld);
        if (Features.Enabled("bulletins") && State.Rule != null && State.Day == People.Today() && !Slip.HasToday(Tr.T("Security bulletin")))
        {
            GiveSlip(Text(State.Rule));
        }
    }

    // Each morning: settle yesterday's, post today's.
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

        if (State.Rule != null && State.Day >= 0)
        {
            if (State.Broken == 0)
            {
                State.CleanStreak++;
                if (State.CleanStreak % 3 == 0)
                {
                    Rep.Mod(StoreClient.FACTION_SECURITY, 1);
                    Notice.Log(Tr.T("Three days in a row you kept to Security's bulletins. They noticed: Security standing +1."), Notice.Good);
                }
            }
            else
            {
                State.CleanStreak = 0;
            }
        }

        State.Day = today;
        State.Broken = 0;
        State.FoodTo.Clear();
        State.MedsTo.Clear();
        State.Tested.Clear();
        State.LastRule = State.Rule;
        if (today < FirstDay)
        {
            State.Rule = null;
            return;
        }

        List<string> pool = new List<string>(Rules);
        pool.Remove(State.LastRule ?? "");
        State.Rule = pool[Rng.Next(pool.Count)];
        string text = Text(State.Rule);
        GiveSlip(text);
        News.Add(Tr.T("Security bulletin"), string.Format(Tr.T("Station Security has posted today's order for Lower Levels traders: {0}"), text), 1);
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
        if (item == null || !Active() || State.Rule != "water_tested" || !GeneralHelper.IsItemOwned(item) || item.FindItemFeatureByID(FlagId) != null || !Untested(item))
        {
            return;
        }

        ItemFeature f = new ItemFeature(ItemFeature.FeatureType.ClientTemporary);
        f.identifier = FlagId;
        f.category = FlagId;
        // Under Condition, beside the water's purity, and with no "(0%)": it
        // says something about the bottle, not its price.
        f.valueStage = ItemFeature.ValueStage.Innate;
        f.SetPublicDisplay(Tr.T("Not tested today"));
        f.SetActualDisplay(Tr.T("Not tested today"));
        f.isFeatureMatch = true;
        f.SetPreExposedValueMod(0);
        item.AddItemFeature(f);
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
        Flag(item, c);
    }

    // You sold this item to this customer.
    public static void OnSold(GameItem item, StoreClient c)
    {
        if (!Active() || item == null || c == null)
        {
            return;
        }

        bool broke = false;
        switch (State.Rule)
        {
            case "chem_ll":
                broke = c.clientFaction == "FACTION_LOWER_LEVEL" && (Any(item, "SUBSTANCE", "NARCOTIC") || item.IsTag("CHEMICAL_PRODUCT_TAG"));
                break;
            case "water_tested":
                broke = Untested(item);
                break;
            case "no_arms":
                broke = c.clientFaction != StoreClient.FACTION_SECURITY && Any(item, "WEAPON", "FIREARM", "AMMUNITION");
                break;
            case "bm_curfew":
                broke = c.clientFaction == "FACTION_BLACK_MARKET";
                break;
            case "rationing":
                if (item.IsTag("FOOD") || Any(item, "FOOD"))
                {
                    broke = Count(State.FoodTo, Key(c)) > 3;
                }

                break;
            case "meds_ration":
                if (Any(item, "MEDICAL"))
                {
                    broke = Count(State.MedsTo, Key(c)) > 2;
                }

                break;
            case "luxury_ul":
                broke = Any(item, "LUXURY_ITEM") && c.clientFaction != "FACTION_UPPER_LEVEL";
                break;
        }

        if (broke)
        {
            Breach(item, c, true);
        }
    }

    // You bought this item from this customer.
    public static void OnBought(GameItem item, StoreClient c)
    {
        if (!Active() || item == null || c == null)
        {
            return;
        }

        bool broke = (State.Rule == "bm_curfew" && c.clientFaction == "FACTION_BLACK_MARKET") || (State.Rule == "no_scav_buy" && IsScav(c));
        if (broke)
        {
            Breach(item, c, false);
        }
    }

    private static int Count(Dictionary<string, int> d, string key)
    {
        int n;
        d.TryGetValue(key, out n);
        d[key] = n + 1;
        return n + 1;
    }

    private static void Breach(GameItem item, StoreClient c, bool sold)
    {
        State.Broken++;
        RunTally.Inc("bulletin_broken");
        // Whether it reaches Security is mostly up to the customer: a regular
        // who trusts you keeps it to themselves, someone who knows you a
        // little usually does, a stranger is a coin toss. Security's own
        // people always report it.
        Person p = People.Of(c);
        bool security = c.clientFaction == StoreClient.FACTION_SECURITY;
        bool trusts = p != null && !p.Grudge && p.Shot == 0 && p.GoodTrades >= 6;
        int odds = p != null && p.Grudge ? 90 : p != null && !p.Grudge && p.GoodTrades >= 2 ? 25 : 50;
        bool seen = security || (!trusts && Rng.Next(100) < odds);
        string what = item.GetDisplayName();
        if (!security && trusts)
        {
            Notice.Toast(string.Format(Tr.T("That broke today's Security bulletin. {0} trusts you and won't say a word."), p.Name));
            return;
        }

        if (seen)
        {
            PlayerStore store = PlayerStore.Instance;
            int amount = Math.Max(20, (int)item.GetNegociatedValue() / 2);
            if (store != null && store.secData != null)
            {
                store.secData.CommitCrime(Crime, amount);
            }

            Notice.Toast(Tr.T("That broke today's Security bulletin, and someone noticed. It's on your file."));
            // Read in the next morning's report, under the next day's
            // bulletin: say which order it was, not "today's".
            Notice.Log(string.Format(sold ? Tr.T("Selling {0} broke the Security bulletin of day {1} (\"{2}\"). A customer reported it: it's on your file.") : Tr.T("Buying {0} broke the Security bulletin of day {1} (\"{2}\"). A customer reported it: it's on your file."), what, People.Today(), Text(State.Rule)), Notice.Bad);
        }
        else
        {
            Notice.Toast(Tr.T("That broke today's Security bulletin. Nobody seems to have noticed."));
        }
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
        else if (!string.IsNullOrEmpty(rest))
        {
            State.Day = People.Today();
            State.Rule = rest.Trim();
            State.Broken = 0;
        }

        return "bulletin day " + State.Day + ", rule " + (State.Rule ?? "none") + " (" + Text(State.Rule ?? "") + "), broken " + State.Broken + ", clean streak " + State.CleanStreak + ", active " + Active() + ", load day " + LoadDay;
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
