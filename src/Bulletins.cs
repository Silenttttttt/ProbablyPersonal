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
            case "water_tested": return Tr.T("All water sold must be tested first.");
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
    }

    public static void Reset()
    {
        State = new BulletinState();
    }

    // Each morning: settle yesterday's, post today's.
    public static void OnDayStart()
    {
        if (!Features.Enabled("bulletins"))
        {
            return;
        }

        int today = People.Today();
        if (State.Day == today)
        {
            return;
        }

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
        Slip.Give(Tr.T("Security bulletin"), Slip.Dated(Tr.T("By order of Station Security, for today only:") + "\n\n" + text + "\n\n" + Tr.T("Breaches go on your file.")));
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

    private static bool Untested(GameItem item)
    {
        if (!(item.IsTag("WATER") || Any(item, "WATER", "WATER_RATION")) || !item.IsTag("LIQUID_CONTAINER_TAG") || WaterHelper.IsEmpty(item))
        {
            return false;
        }

        ItemFeature f = WaterFeatureHelper.GetWaterFeature(item);
        return f != null && !f.IsFeatureDiscovered() && !f.IsExposed();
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
            Breach(item, c);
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
            Breach(item, c);
        }
    }

    private static int Count(Dictionary<string, int> d, string key)
    {
        int n;
        d.TryGetValue(key, out n);
        d[key] = n + 1;
        return n + 1;
    }

    private static void Breach(GameItem item, StoreClient c)
    {
        State.Broken++;
        RunTally.Inc("bulletin_broken");
        bool seen = c.clientFaction == StoreClient.FACTION_SECURITY || Rng.Next(100) < 50;
        string what = item.GetDisplayName();
        if (seen)
        {
            PlayerStore store = PlayerStore.Instance;
            int amount = Math.Max(20, (int)item.GetNegociatedValue() / 2);
            if (store != null && store.secData != null)
            {
                store.secData.CommitCrime(Crime, amount);
            }

            Notice.Toast(Tr.T("That broke today's Security bulletin, and someone noticed. It's on your file."));
            Notice.Log(string.Format(Tr.T("You broke today's Security bulletin ({0}) and it was reported. It's on your file."), what), Notice.Bad);
        }
        else
        {
            Notice.Toast(Tr.T("That broke today's Security bulletin. Nobody seems to have noticed."));
        }
    }

    // Debug: bulletin [rule]
    public static string Debug(string rest)
    {
        if (rest != null && rest.StartsWith("streak "))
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

        return "bulletin day " + State.Day + ", rule " + (State.Rule ?? "none") + " (" + Text(State.Rule ?? "") + "), broken " + State.Broken + ", clean streak " + State.CleanStreak + ", active " + Active();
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

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class BulletinDayPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("Bulletins.OnDayStart", Bulletins.OnDayStart);
    }
}
