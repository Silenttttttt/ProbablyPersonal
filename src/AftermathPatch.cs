using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Newtonsoft.Json;

// Aftermath: what you do at the counter comes back later, and the station
// hears about it.
//
//   News        the mod's own headlines, printed in the game's newspaper next
//               to the vanilla events
//   Aftermath   delayed consequences for specific visitors (the Desperate
//               Lover, the Corporate Waste Manager, Officer Lun's "pain meds"
//               visit, shooting Security), inspection pressure, the power
//               bill, and the Information Dealer's extra briefing

public sealed class Headline
{
    public int Day;
    public int Until;
    public string Title;
    public string Key;     // what talk about it is filed under (world events); null: Title
    public string Body;
    public bool Countdown;
    public int Printed = -1;   // the one morning paper it ran in (stories run once; gossip keeps them longer)
    public int Edition = -1;   // first morning paper it can be in: news from a working day runs the next morning
}

public sealed class PendingOutcome
{
    public int Day;
    public string Kind;
    public int Amount;
    public AidRecord Aid;
}

// Everything handed over during one plea visit: sold, given, and what kind.
public sealed class AidRecord
{
    public int Day;
    public int Paid;
    public int Given;
    public int Items;
    public int Medical;
    public int Weapons;
    public int Guns;          // firearms among the weapons
    public int Blades;        // melee weapons (shivs, knives, batons)
    public string WeaponName; // the last weapon sold, for the story
    public int Armor;
    public int Tools;
    public int Food;
    public int Water;
    public int Narcotic;
    public int Doses;       // pills, injectors, bottles: things one can take too many of
    public string PersonId;
    public string Name;
    public string Sprite;
    public string Faction;
    public string Stance;
    public bool KeptWord;   // promised to help and did: said once, in their outcome line
    public bool WordSaid;
    public int Matching = -1; // your items they'd take when they asked (-1 unknown)

    // 0 token, 1 partial, 2 covered, 3 generous.
    public int Extra;       // help that counts for more than its price (the clinic queue fee)
    public int Fair;        // what the paid-for items were worth to them, before any discount

    public bool Acted;      // helped beyond the trade: paid a bed or the clinic, talked them down (1.0.108)

    // Sold at their full worth and nothing else: the need is met, but it was
    // a sale, not help.
    public bool FullPrice()
    {
        return Given == 0 && Extra == 0 && !Acted && Paid > 0 && Paid * 10 >= Fair * 9;
    }

    public int Tier(int need)
    {
        double score = (Paid + 1.5 * Given + Extra) / Math.Max(1, need);
        return score < 0.35 ? 0 : score < 1.0 ? 1 : score < 2.0 ? 2 : 3;
    }

    public bool MostlyGiven
    {
        get { return Given > 0 && Given >= Paid; }
    }
}

public sealed class AftermathState
{
    public Dictionary<string, AidRecord> Aid = new Dictionary<string, AidRecord>();
    public Dictionary<string, string> Stance = new Dictionary<string, string>();
    public List<Headline> News = new List<Headline>();
    public List<PendingOutcome> Queue = new List<PendingOutcome>();
    public int WasteUntil;
    public int FoodSeenDay = -1;  // last day someone offered you food to buy
    public int FoodPromisedDay = -1;
    public Dictionary<string, int> SupplySeen = new Dictionary<string, int>();     // other trades: last day a seller of it came
    public Dictionary<string, int> SupplySold = new Dictionary<string, int>();     // last day you sold that kind of goods
    public Dictionary<string, int> SupplyPromised = new Dictionary<string, int>();
    public int FoodBankUntil = -1;   // food bank fed the corridor: no food thieves until this day
    public int AugAlertBand;          // last aug presence step told (20/35/50/65/80/90/95; 50/70/85/95 before 1.0.89)
    public int ColdUntil = -1;       // "Not my problem." got around: half the people in need don't bother asking until this day
    public int FoodBankGiven;        // credits of food sold to the food bank, reported next morning
    public HashSet<string> WantedShown = new HashSet<string>();
    public Dictionary<string, int> WantedCaptureDay = new Dictionary<string, int>();
    public Dictionary<string, int> WantedCaptureCount = new Dictionary<string, int>();
    public string WorldEventId;
    public int WorldEventDays;
    public int WorldEventCooldown;
    public int WorldEventBias;
    public Dictionary<string, int> OfficerSeen = new Dictionary<string, int>();
    public int WasteBarrels;
    public int StreetCred;           // how the underworld sees you: + fence, - rat (Street)
    public int StreetGainDay = -1;   // day of the last fence gain, and how much that day
    public int StreetGainToday;
    public int StreetBand;           // last band announced (-2 rat .. 2 fence)
    public int PressureUntil;
    public int LunAskedDay = -1;
    public bool LunServed;
    public int LunFavorUntil;
    public int LunSpiteUntil;
    public int DarkLogDay = -1;
    public Dictionary<string, int> PleaSeen = new Dictionary<string, int>();
    public List<GiftReturn> Returns = new List<GiftReturn>();
}

public static class News
{
    public static void Add(string title, string body, int days)
    {
        if (Notice.Muted)
        {
            return;
        }

        if (string.IsNullOrEmpty(title) || string.IsNullOrEmpty(body))
        {
            return;
        }

        int today = People.Today();
        List<Headline> list = Aftermath.State.News;

        // The same story twice just runs longer.
        foreach (Headline existing in list)
        {
            if (existing.Title == title && today <= existing.Until)
            {
                existing.Until = Math.Max(existing.Until, today + Math.Max(1, days));
                if (existing.Body != body)
                {
                    existing.Printed = -1;
                }

                existing.Body = body;
                return;
            }
        }

        // This morning's paper is already out once the shutter is up.
        PlayerStore store = PlayerStore.Instance;
        bool afterPress = store != null && store.storeState == PlayerStore.StoreState.OPEN;
        list.Add(new Headline { Day = today, Until = today + Math.Max(1, days) + (afterPress ? 1 : 0), Title = title, Body = body, Edition = afterPress ? today + 1 : today });
        if (list.Count > 40)
        {
            list.RemoveRange(0, list.Count - 40);
        }
    }

    // A story that made today's paper runs in no later edition.
    public static void MarkPrinted(Headline h)
    {
        if (h != null && Aftermath.State.News.Contains(h))
        {
            h.Printed = People.Today();
        }
    }

    // "A", "A and B", "A, B and C".
    public static string JoinNames(List<string> names)
    {
        if (names == null || names.Count == 0)
        {
            return "";
        }

        return names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1).ToArray()) + Tr.T(" and ") + names[names.Count - 1];
    }

    // Newest first, still running. The newspaper (paper = true) prints each
    // story in one edition only: the first paper after it happened, and again
    // only if reopened that same day. Customers keep gossiping about it for
    // its full run.
    public static List<Headline> Current(bool paper = false)
    {
        int today = People.Today();
        List<Headline> result = new List<Headline>();
        HashSet<string> titles = new HashSet<string>();
        List<Headline> list = Aftermath.State.News;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            Headline h = list[i];
            if (today > h.Until || !titles.Add(h.Title ?? ""))
            {
                continue;
            }

            if (paper)
            {
                // Marked by MarkPrinted once it actually makes the page.
                if ((h.Printed >= 0 && h.Printed != today) || h.Edition > today)
                {
                    continue;
                }
            }

            result.Add(h);
        }

        return result;
    }
}

public static class Aftermath
{
    private const string SaveKey = "MoreConsequences.Aftermath";
    private const int WasteFinePerBarrel = 120;

    // Fines, theft and damage take what is in the till, never more: the game
    // won't end a day on negative funds, so going below zero would strand a
    // broke player (a Rock Bottom start) with no way forward.
    public static int TakeCash(int want)
    {
        PlayerStore store = PlayerStore.Instance;
        int took = store == null ? 0 : Math.Min(Math.Max(0, want), Math.Max(0, store.playerCash));
        if (took > 0)
        {
            store.ModCash(-took, true);
        }

        return took;
    }

    public static AftermathState State = new AftermathState();
    private static readonly Random Rng = ModRandom.New();
    private static readonly ConditionalWeakTable<StoreClient, object> Briefed = new ConditionalWeakTable<StoreClient, object>();

    public static void Save(Dictionary<string, string> modData)
    {
        modData[SaveKey] = JsonConvert.SerializeObject(State);
    }

    public static void Load(Dictionary<string, string> modData)
    {
        State = new AftermathState();
        string json;
        if (modData.TryGetValue(SaveKey, out json) && !string.IsNullOrEmpty(json))
        {
            AftermathState restored = JsonConvert.DeserializeObject<AftermathState>(json);
            if (restored != null)
            {
                State = restored;
            }
        }
    }

    public static void Reset()
    {
        State = new AftermathState();
    }

    private static void ModRep(string faction, int amount)
    {
        if (!string.IsNullOrEmpty(faction) && amount != 0)
        {
            Rep.Mod(faction, amount, false);
        }
    }

    private static void Queue(string kind, int inDays, int amount)
    {
        State.Queue.Add(new PendingOutcome { Day = People.Today() + inDays, Kind = kind, Amount = amount });
    }

    // ----- power bill ----------------------------------------------------

    // Whether the shop has power, as the game itself decides it (the power
    // service, Power Hijack, or the Makeshift Reactor start).
    public static bool PowerOn()
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null)
        {
            return true;
        }

        try
        {
            store.UpdatePowerState();
        }
        catch (Exception)
        {
        }

        return store.isPowerOn;
    }

    // A dark shop loses some of the better-off walk-in trade.
    public static bool TurnedAwayByDarkShop(StoreClient c)
    {
        if (c == null || PowerOn())
        {
            return false;
        }

        StoreService power = StoreService.GetPowerService();
        if (power == null || !power.unlocked)
        {
            return false;
        }

        if (c.clientFaction != "FACTION_UPPER_LEVEL" && c.clientFaction != "FACTION_MIDDLE" && c.clientFaction != "FACTION_TOURIST")
        {
            return false;
        }

        if (Rng.Next(100) >= 30)
        {
            return false;
        }

        int today = People.Today();
        if (State.DarkLogDay != today)
        {
            State.DarkLogDay = today;
            Notice.Log(Tr.T("With the power service off the shop front is dark. Some Middle and Upper Level customers and tourists walked past today."), Notice.Bad);
        }

        return true;
    }

    // ----- inspections ---------------------------------------------------

    public static void AddInspectionPressure(int days)
    {
        State.PressureUntil = Math.Max(State.PressureUntil, People.Today() + days);
    }

    // Positive = inspections come sooner by that many days; negative = later.
    public static int InspectionShift()
    {
        int today = People.Today();
        int shift = 0;
        if (today <= State.PressureUntil)
        {
            shift += 2;
        }

        if (today <= State.WasteUntil)
        {
            shift += 1;
        }

        if (today <= State.LunSpiteUntil)
        {
            shift += 2;
        }

        if (today <= State.LunFavorUntil)
        {
            shift -= 3;
        }

        shift += NightShift.InspectionShift() + Bulletins.InspectionShift();
        return shift;
    }

    // ----- shooting Security ---------------------------------------------

    public static void OnSecurityShot(StoreClient c, bool survived)
    {
        string name = c.displayName;
        ModRep(StoreClient.FACTION_SECURITY, survived ? -6 : -12);
        ModRep("FACTION_REVOLUTION", survived ? 2 : 5);
        ModRep("FACTION_BLACK_MARKET", survived ? 1 : 3);
        AddInspectionPressure(survived ? 7 : 14);
        ViolenceHeatHelper.RecordIncident();

        if (survived)
        {
            News.Add(Tr.T("Officer shot on duty"), name + Tr.T(" was shot inside a Lower Levels shop and is recovering. Security has put the shop on its watch list."), 4);
            Notice.Post(name + Tr.T(" was shot. Security is watching you."), name + Tr.T(" took a bullet in your store. Security will inspect you more often for a week. The Revolution approves."), Notice.Bad);
        }
        else
        {
            News.Add(Tr.T("Officer killed in shop"), name + Tr.T(" was shot dead inside a Lower Levels shop. Security has promised inspections \"until the corridor remembers who keeps order here\". Graffiti praising the shooter has already appeared on Deck 3."), 7);
            Notice.Post(name + Tr.T(" is dead. Security will not let it go."), name + Tr.T(" died in your store. Expect inspections much more often for two weeks. The Revolution and the black market think better of you for it."), Notice.Bad);
        }
    }

    // ----- trades with special visitors ----------------------------------

    private static readonly ConditionalWeakTable<StoreClient, int[]> Generosity = new ConditionalWeakTable<StoreClient, int[]>();

    // Paying a seller well over the going rate, or letting a buyer have it
    // well under, is noticed: a little reputation and a lot of goodwill from
    // that person. Capped per visit.
    private static void CheckGenerosity(StoreClient c, bool playerSold, GameItem item, int price)
    {
        if (string.IsNullOrEmpty(c.clientFaction) || price <= 0 || ReferenceEquals(Tab.Selling, c))
        {
            return;
        }

        long fair = item.GetCurrentValue(playerSold, true, true, false, 0);
        if (fair <= 0)
        {
            return;
        }

        double ratio = (double)price / fair;
        int gain = 0;
        if (!playerSold)
        {
            gain = ratio >= 1.5 ? 2 : (ratio >= 1.2 ? 1 : 0);
        }
        else
        {
            gain = ratio <= 0.5 ? 2 : (ratio <= 0.8 ? 1 : 0);
        }

        if (gain == 0)
        {
            return;
        }

        int[] given = Generosity.GetValue(c, k => new int[1]);
        gain = Math.Min(gain, 3 - given[0]);
        if (gain <= 0)
        {
            return;
        }

        given[0] += gain;
        ModRep(c.clientFaction, gain);
        Person p = People.Of(c);
        if (p != null)
        {
            p.GoodTrades += 2;
        }

        string who = p != null ? p.Name : c.displayName;
        Notice.Post(who + Tr.T(" noticed you were generous."),
            who + Tr.T(" noticed you ") + (playerSold ? Tr.T("let it go well under its value") : Tr.T("paid well over the going rate")) + ": " + People.FactionName(c.clientFaction) + Tr.T(" reputation +") + gain + Pron.Fill(p, Tr.T(", and {they} will remember it.")),
            Notice.Good);
    }

    private static bool IsMedicalBuyer(StoreClient c)
    {
        string role = (c.displayName ?? "") + " " + (People.Of(c) != null ? People.Of(c).Role : "");
        foreach (string word in new[] { "Doctor", "Nurse", "Clinic", "Pharmacist", "Caretaker", "Medic", "Hospital", "Volunteer" })
        {
            if (role.Contains(word))
            {
                return true;
            }
        }

        return c.identifier == "sickChildCaretaker" || c.identifier == "spacerMedical" || c.identifier == "medical_shortage_client";
    }

    private static readonly string[] TrueNameSuffixes = { "mech_suffix_counterfeit", "mech_suffix_expired", "mech_suffix_unusable" };

    private static bool Labelled(GameItem item)
    {
        if (string.IsNullOrEmpty(item.name))
        {
            return false;
        }

        foreach (string key in TrueNameSuffixes)
        {
            string k = key;
            if (ModSafety.TryGet("Aftermath.Labelled", () =>
            {
                string t = LocHelper.GetLocalizedMechanic(k);
                return !string.IsNullOrEmpty(t) && item.name.Contains(t);
            }, false))
            {
                return true;
            }
        }

        return false;
    }

    // Expired or fake goods do not just vanish into the customer's bag.
    private static void CheckBadGoods(StoreClient c, GameItem item)
    {
        bool expired = item.IsConditionActive("expired");
        bool fake = item.IsConditionActive("counterfeitInjector") || item.IsConditionActive("counterfeitCigarette") || item.IsConditionActive("counterfeitStamp");
        if (!expired && !fake)
        {
            return;
        }

        // Noticed at the counter, sold under its true name ("Immunivax
        // Injector (Counterfeit)"), or bought knowingly: the buyer can't blame
        // you. A clinic's patients didn't choose, though (below).
        bool knew = Fakes.KnowingBuyer(c) || Labelled(item);
        if (!knew && item.itemFeatures != null)
        {
            foreach (ItemFeature feature in item.itemFeatures)
            {
                if (feature.IsExposed())
                {
                    knew = true;
                    break;
                }
            }
        }

        if (knew && !IsMedicalBuyer(c))
        {
            return;
        }

        Person p = People.Of(c);
        string who = p != null ? p.Name : c.displayName;
        string what = string.Format(expired ? Tr.T("expired {0}") : Tr.T("fake {0}"), item.GetDisplayName());
        if (IsMedicalBuyer(c))
        {
            State.Queue.Add(new PendingOutcome { Day = People.Today() + 1 + Rng.Next(3), Kind = "badmed:" + who + "|" + what + "|" + (p != null ? p.Id : "") + "|" + (knew ? "knew" : ""), Amount = fake ? 2 : 1 });
            return;
        }

        if (p != null && (p.Trait == "sharp" || Rng.Next(100) < (p.Trait == "gullible" ? 5 : 20)))
        {
            People.Hate(p, "you sold them bad goods (" + what + ")");
            ModRep(c.clientFaction, -1);
            Notice.Log(who + Tr.T(" found out the ") + what + " " + Pron.Fill(p, Tr.T("you sold {them} was bad. {They} will not trust you again.")), Notice.Bad);
        }
    }

    public static void OnTrade(StoreClient c, bool playerSold, GameItem item, int price)
    {
        if (c == null || item == null || string.IsNullOrEmpty(c.identifier))
        {
            return;
        }

        if (c != Gift.GiftTo)
        {
            ModSafety.Try("Aftermath.Generosity", () => CheckGenerosity(c, playerSold, item, price));
        }
        if (!playerSold)
        {
            return;
        }

        ModSafety.Try("Aftermath.BadGoods", () => CheckBadGoods(c, item));

        // Pleas: add up everything handed over this visit. What happens next
        // is decided the next morning from the whole amount, not the first item.
        if (Pleas.Contains(c.identifier))
        {
            RecordAid(c, item, price, c == Gift.GiftTo);
            return;
        }

        if (c.identifier == "officerLunBackOnDuty")
        {
            int today = People.Today();
            if (!State.LunServed)
            {
                State.LunServed = true;
                State.LunFavorUntil = today + 10;
                State.LunSpiteUntil = 0;
                ModRep(StoreClient.FACTION_SECURITY, 2);
                Notice.Post(Tr.T("Officer Lun owes you one."), Tr.T("You sold Officer Lun what he came for, off the record. For the next 10 days inspections come later than usual. He will not say thank you."), Notice.Good);
            }
        }
    }

    public static void OnAdmitted(StoreClient c)
    {
        if (c != null && !string.IsNullOrEmpty(c.identifier) && Pleas.Contains(c.identifier))
        {
            State.PleaSeen[c.identifier] = People.Today();
            State.Stance.Remove(c.identifier);
            ModSafety.Try("PleaTalk.Attach", () => PleaTalk.Attach(c));
        }

        if (c != null && c.identifier == "officerLunBackOnDuty")
        {
            State.LunAskedDay = People.Today();
            State.LunServed = false;
        }
    }

    // Shot or reported: People handles that outcome, so the plea is closed.
    public static void PleaClosed(StoreClient c)
    {
        if (c != null && !string.IsNullOrEmpty(c.identifier))
        {
            State.PleaSeen.Remove(c.identifier);
        }
    }

    public static bool IsPlea(string identifier)
    {
        return !string.IsNullOrEmpty(identifier) && Pleas.Contains(identifier);
    }

    // Visitors who come with a need, not a plain trade. Selling them anything
    // counts as helping; letting them leave empty-handed counts as refusing.
    private static readonly HashSet<string> Pleas = new HashSet<string>
    {
        "lover", "sickChildCaretaker", "woundedMan", "desperateAddict", "spacerMedical", "scavWaterMinor",
        "sickLowers", "familyMother", "hungrySpacer", "thirstySpacer", "panickedShopkeeperWeaponBuyer",
        "medical_shortage_client", "weapon_armor_shortage_client"
    };

    // Whose story the next outcome lines tell (pronoun tokens in the log text).
    private static Person _pron;

    public static Person PersonFor(AidRecord rec)
    {
        Person p = null;
        if (rec != null && rec.PersonId != null && People.State.All.TryGetValue(rec.PersonId, out p))
        {
            return p;
        }

        return rec != null && !string.IsNullOrEmpty(rec.Name) ? People.State.All.Values.FirstOrDefault(q => q.Name == rec.Name) : null;
    }

    private static void Outcome(bool good, string title, string body, int days, string log, params object[] reps)
    {
        if (good && _fullPrice != null)
        {
            title = null;
            log = string.Format(Tr.T("{0} got what they needed from you, at full price. That's a sale, not help: the corridor gives you nothing for it."), _fullPrice);
            _fullPrice = null;
        }

        log = Pron.Fill(_pron, log);
        for (int i = 0; i + 1 < reps.Length; i += 2)
        {
            // What you said to them scales it (PleaTalk.Tone).
            int amount = (int)reps[i + 1];
            ModRep((string)reps[i], amount * (amount > 0 ? _gainPct : _lossPct) / 100);
        }

        if (title != null)
        {
            News.Add(title, body, days);
        }

        if (_kept != null)
        {
            // A promise to help that still ended badly: you tried, as you said.
            log += good ? _kept : Tr.T(" At least you tried, as you promised (+") + PleaTalk.KeptRep + ").";
            _kept = null;
        }

        if (_tail != null)
        {
            log += Pron.Fill(_pron, _tail);
            _tail = null;
        }

        Notice.Log(log, good ? Notice.Good : Notice.Bad);
    }

    // Set while settling someone you promised to help, so their one outcome
    // line also says you kept your word (instead of a line of its own).
    private static string _kept;

    // Set while settling a plea: how your answer scales their outcome's
    // reputation, and the line that says why.
    private static int _gainPct = 100;
    private static int _lossPct = 100;
    private static string _tail;
    // Set when they paid full price: a good outcome is told as a sale (no
    // "reputation up", no kindness headline), not as help.
    private static string _fullPrice;

    private static void SetTone(AidRecord aid, bool helped)
    {
        PleaTalk.Tone(aid, helped, out _gainPct, out _lossPct, out _tail);
        if (helped && aid != null && aid.FullPrice())
        {
            // Full price is a sale: they got what they needed, nobody calls it help.
            _gainPct = 0;
            _tail = null;
            _fullPrice = string.IsNullOrEmpty(aid.Name) ? Tr.T("They") : aid.Name;
        }
    }

    private static void ClearTone()
    {
        _gainPct = 100;
        _lossPct = 100;
        _tail = null;
        _kept = null;
        _fullPrice = null;
    }

    private static bool Roll(int percent)
    {
        return Rng.Next(100) < percent;
    }

    // ----- graded help ----------------------------------------------------

    // Roughly what it takes, in credits of goods, to actually solve their problem.
    public static int NeedFor(string id)
    {
        return Need(id);
    }

    private static int Need(string id)
    {
        switch (id)
        {
            case "sickChildCaretaker": return 140;
            case "woundedMan": return 140;
            case "medical_shortage_client": return 200;
            case "weapon_armor_shortage_client": return 250;
            case "panickedShopkeeperWeaponBuyer": return 180;
            case "desperateAddict": return 80;
            case "hungrySpacer":
            case "thirstySpacer":
            case "scavWaterMinor": return 60;
            case "lover": return 100;
            default: return 120;
        }
    }

    // The item's value without the plea discounts (your word -20%, kind price
    // -40%), so a promised or kind sale doesn't count as "paid full price".
    // The trade price itself with only the plea discounts switched off (the
    // way the game reads a donation's worth), so an event or market surcharge
    // counts on both sides: a promised sale during a price event read as
    // "paid full price" (1.0.95).
    private static long WorthBeforePlea(GameItem item)
    {
        List<ItemFeature> off = new List<ItemFeature>();
        foreach (string id in new[] { "mc_promise_price", "mc_kind_price" })
        {
            ItemFeature f = item.FindItemFeatureByID(id);
            if (f != null && !f.isDisabled)
            {
                f.isDisabled = true;
                off.Add(f);
            }
        }

        try
        {
            return item.GetNegociatedValue();
        }
        finally
        {
            foreach (ItemFeature f in off)
            {
                f.isDisabled = false;
            }
        }
    }

    private static void RecordAid(StoreClient c, GameItem item, int price, bool given)
    {
        AidRecord aid;
        if (!State.Aid.TryGetValue(c.identifier, out aid) || People.Today() - aid.Day > 1)
        {
            Person p = People.Of(c);
            aid = new AidRecord
            {
                Day = People.Today(),
                PersonId = p != null ? p.Id : null,
                Name = People.NameOrNull(c, p),
                Sprite = p != null && !string.IsNullOrEmpty(p.Sprite) ? p.Sprite : c.spriteName,
                Faction = c.clientFaction
            };
            State.Aid[c.identifier] = aid;
        }

        int value = Math.Max(0, price);
        if (given)
        {
            aid.Given += value;
        }
        else
        {
            aid.Paid += value;
            long worth = 0;
            ModSafety.Try("Aftermath.Fair", () => worth = WorthBeforePlea(item));
            aid.Fair += (int)Math.Max(value, worth);
        }

        aid.Items++;
        List<string> types = item.GetGameItemType();
        if (types != null)
        {
            if (types.Contains("MEDICAL")) aid.Medical++;
            NoteWeapon(aid, item, types);
            if (types.Contains("ARMOR")) aid.Armor++;
            if (types.Contains("TOOL")) aid.Tools++;
            if (types.Contains("FOOD")) aid.Food++;
            if (types.Contains("WATER")) aid.Water++;
            if (types.Contains("NARCOTIC")) aid.Narcotic++;
        }

        string iid = item.identifier ?? "";
        if ((types != null && (types.Contains("NARCOTIC") || types.Contains("SUBSTANCE"))) || iid.Contains("pill") || iid.Contains("injector") || iid.Contains("med_bottle") || iid.Contains("syringe") || iid.Contains("tablet"))
        {
            aid.Doses++;
        }

        // Make sure an unannounced visitor still gets settled tomorrow.
        if (!State.PleaSeen.ContainsKey(c.identifier))
        {
            State.PleaSeen[c.identifier] = People.Today();
        }
    }

    // Free goods: reputation and a later return visit scale with how much was given.
    private static void SettleGift(string id, AidRecord aid)
    {
        if (aid.Given <= 0)
        {
            return;
        }

        int need = Need(id);
        Person p = null;
        if (aid.PersonId != null)
        {
            People.State.All.TryGetValue(aid.PersonId, out p);
        }

        bool armedLover = id == "lover" && aid.Weapons > 0;
        double share = (double)aid.Given / need;
        if (share < 0.25)
        {
            Notice.Log((aid.Name ?? Tr.T("They")) + Pron.Fill(aid.Name, Tr.T(" thanked you for the small kindness. It did not change much for {them}.")), Notice.Neutral);
            return;
        }

        int rep = share < 0.75 ? 1 : share < 1.5 ? 3 : 5;
        if (!string.IsNullOrEmpty(aid.Faction))
        {
            ModRep(aid.Faction, rep);
        }

        if (p != null)
        {
            // A gift moves trust, but by steps, not all at once.
            p.GoodTrades += share < 0.75 ? 1 : share < 1.5 ? 2 : 3;
            p.Grudge = false;
            if (share >= 0.75)
            {
                Kin.OnGift(p);
            }
        }

        if (!armedLover && Rng.Next(100) < (share < 0.75 ? 35 : share < 1.5 ? 75 : 100))
        {
            State.Returns.Add(new GiftReturn
            {
                Day = People.Today() + 3 + Rng.Next(4),
                PersonId = aid.PersonId,
                Name = aid.Name,
                Sprite = aid.Sprite,
                Faction = aid.Faction,
                Need = id,
                Value = aid.Given
            });
        }

        string kept = aid.KeptWord ? Tr.T("You kept your word to ") + (aid.Name ?? Tr.T("them")) + Tr.T(", and word of what you gave (") : Tr.T("Word of what you gave ") + (aid.Name ?? Tr.T("them")) + " (";
        int shown = aid.KeptWord ? rep + PleaTalk.KeptRep : rep;
        aid.WordSaid = aid.WordSaid || aid.KeptWord;
        Notice.Log(kept + aid.Given + Tr.T("₵ worth, free) got around: ") + People.RepName(aid.Faction) + Tr.T(" reputation +") + shown + (share >= 0.75 ? Tr.T(", and the people close to them heard about it.") : "."), Notice.Good);
    }

    private static void QueueLover(AidRecord aid)
    {
        int today = People.Today();
        if (aid.Weapons > 0 && aid.Stance == "calmed" && Rng.Next(100) < 55)
        {
            Notice.Log((string.IsNullOrEmpty(aid.Name) ? Tr.T("The Desperate Lover") : aid.Name) + Tr.T(" bought the weapon, but what you said stayed with them. They sold it back on the corridor two days later and moved to another deck."), Notice.Good);
            return;
        }

        if (aid.Weapons > 0)
        {
            State.Queue.Add(new PendingOutcome { Day = today + 1 + Rng.Next(2), Kind = "lover_weapon", Amount = aid.Weapons, Aid = aid });
        }
        else if (aid.Doses > 0)
        {
            // Bandages and the like are no danger; pills and injectors are.
            State.Queue.Add(new PendingOutcome { Day = today + 1 + Rng.Next(2), Kind = "lover_medical", Amount = aid.Doses, Aid = aid });
        }
        else if (aid.Tools > 0)
        {
            State.Queue.Add(new PendingOutcome { Day = today + Rng.Next(2), Kind = "lover_tool", Amount = aid.Tools, Aid = aid });
        }
        else
        {
            State.Queue.Add(new PendingOutcome { Day = today + 1 + Rng.Next(2), Kind = "help:lover", Aid = aid });
        }
    }

    private static string Vary(params string[] lines)
    {
        return lines[Rng.Next(lines.Length)];
    }

    private static int Pick(params int[] weights)
    {
        int total = 0;
        foreach (int w in weights) total += Math.Max(0, w);
        int roll = Rng.Next(Math.Max(1, total));
        for (int i = 0; i < weights.Length; i++)
        {
            roll -= Math.Max(0, weights[i]);
            if (roll < 0) return i;
        }
        return weights.Length - 1;
    }

    private static string Kind(AidRecord aid)
    {
        return aid.MostlyGiven ? Tr.T("gave") : Tr.T("sold");
    }

    private static void ResolveHelp(PlayerStore store, string id, AidRecord aid)
    {
        const string Lower = "FACTION_LOWER_LEVEL";
        const string Market = "FACTION_BLACK_MARKET";
        string Sec = StoreClient.FACTION_SECURITY;
        int tier = aid.Tier(Need(id));
        string who = string.IsNullOrEmpty(aid.Name) ? Tr.T("They") : aid.Name;
        _pron = PersonFor(aid);
        if (_pron != null && (_pron.Fate != People.Alive || _pron.AugDay >= 0))
        {
            return;
        }

        _kept = aid.KeptWord && !aid.WordSaid ? Vary(Tr.T(" You kept your word, too (+") + PleaTalk.KeptRep + ").", Tr.T(" You said you'd see what you could do, and you did (+") + PleaTalk.KeptRep + ").", Tr.T(" Your promise held (+") + PleaTalk.KeptRep + ").", Tr.T(" People noticed you kept your word (+") + PleaTalk.KeptRep + ").") : null;
        aid.WordSaid = aid.WordSaid || aid.KeptWord;
        string how = Kind(aid);
        int o;

        switch (id)
        {
            case "sickChildCaretaker":
                if (aid.Medical == 0 && aid.Food == 0 && aid.Water == 0)
                {
                    Outcome(false, null, null, 0, who + Tr.T(" needed medicine for the child. What you ") + how + Tr.T(" did not help her. The child is still sick."), Lower, -1);
                    break;
                }
                // token / partial / covered / generous each lean a different way.
                o = tier == 0 ? Pick(45, 40, 15, 0) : tier == 1 ? Pick(15, 35, 50, 0) : tier == 2 ? Pick(3, 12, 75, 10) : Pick(0, 5, 45, 50);
                if (o == 0)
                {
                    Outcome(false, Tr.T("Child dies waiting for medicine"), Tr.T("A Lower Levels child died overnight. Her caretaker says a corridor shop helped, but it was too little, too late."), 3,
                        Tr.T("The sick child died. What you ") + how + Tr.T(" was not enough. ") + who + Tr.T(" does not blame you, but the corridor saw it."), Lower, -1);
                }
                else if (o == 1)
                {
                    Outcome(true, null, null, 0, Tr.T("The sick child is holding on but not getting better. ") + who + Tr.T(" made what you ") + how + Tr.T(" last as long as it could. They may be back."), Lower, 1);
                }
                else if (o == 2)
                {
                    Outcome(true, Tr.T("Sick child pulls through"), Tr.T("A Lower Levels child given up on by the clinic queue is back on her feet. Her caretaker credits a corridor shop that ") + how + Tr.T(" what the clinic could not."), 3,
                        Tr.T("The sick child is recovering. The Lower Levels heard: reputation up."), Lower, 4);
                }
                else
                {
                    Outcome(true, Tr.T("Corridor shop medicine saves three children"), Tr.T("A caretaker on the Lower Levels shared surplus medicine from a corridor shop with two other sick children on the same deck. All three are recovering."), 4,
                        Tr.T("You ") + how + Tr.T(" more than one child needed. ") + who + Tr.T(" shared the rest with two other sick kids on the deck. All three are recovering: Lower Levels reputation up a lot."), Lower, 7);
                }
                break;

            case "woundedMan":
                o = tier == 0 ? Pick(45, 45, 10, 0) : tier == 1 ? Pick(15, 35, 50, 0) : tier == 2 ? Pick(5, 10, 70, 15) : Pick(0, 5, 45, 50);
                if (o == 0)
                {
                    Outcome(false, Tr.T("Man bleeds out in corridor"), Tr.T("A man with a gunshot wound died in a Lower Levels corridor. He had been patched up at a corridor shop, badly."), 3,
                        who + Tr.T(" died anyway. What you ") + how + Tr.T(" was not enough to stop the bleeding. His people know you tried."), Market, -1);
                    MarkDied(aid.PersonId, "died");
                }
                else if (o == 1)
                {
                    Outcome(true, null, null, 0, who + Tr.T(" made it back to his people, barely. He will limp for life. The black market noted you helped."), Market, 2);
                }
                else if (o == 2)
                {
                    Outcome(true, null, null, 0, who + Tr.T(" made it back to his people. The black market owes you; Security is asking who treated him."), Market, 4, Sec, -2);
                    if (Roll(30))
                    {
                        AddInspectionPressure(3);
                        Notice.Log(Tr.T("Security followed the wounded man's blood trail to your door: inspections sooner for 3 days."), Notice.Bad);
                    }
                }
                else
                {
                    People.State.VendettaUntil.Remove(Market);
                    People.State.RetaliationDay.Remove(Market);
                    Outcome(true, Tr.T("Gang wound treated off the books"), Tr.T("A black market runner shot in a turf dispute is back on his feet. His crew says a corridor shop patched him up and asked for nothing."), 3,
                        who + Tr.T(" is fully back on his feet, and his crew took notice of how much you did. Black market reputation up a lot, and any grudge they held against you is dropped. Security is asking questions."), Market, 6, Sec, -2);
                    if (Roll(40))
                    {
                        AddInspectionPressure(4);
                    }
                }
                break;

            case "desperateAddict":
                {
                    int dose = aid.Narcotic + aid.Medical;
                    int od = dose == 0 ? 0 : Math.Min(85, 10 + 15 * dose + Naloxgone.WaveRisk());
                    bool odNow = Roll(od);
                    if (odNow && Naloxgone.TryRescue())
                    {
                        Outcome(true, Tr.T("Overdose reversed in a corridor"), Tr.T("An addict who collapsed on the Lower Levels was brought back by a neighbour with a Naloxgone injector. The injector came from a corridor shop that handed them out for free."), 2,
                            who + Tr.T(" overdosed on what you ") + how + Tr.T(", but a neighbour had one of the Naloxgone injectors you handed out. {They} lived. Lower Levels reputation up a little."), Lower, 1);
                    }
                    else if (odNow)
                    {
                        Outcome(false, Tr.T("Overdose on the Lower Levels"), Tr.T("An addict was found dead with a fresh supply from a corridor shop still in their pocket."), 3,
                            who + Tr.T(" overdosed on what you ") + how + "" + (dose > 2 ? Tr.T(". That much at once was never going to end well") : "") + Tr.T(". Lower Levels reputation down."), Lower, dose > 2 ? -4 : -2);
                        MarkDied(aid.PersonId, "died");
                    }
                    else if (dose >= 3 && !aid.MostlyGiven)
                    {
                        Outcome(false, null, null, 0, who + Tr.T(" did not use all of it: {they} {are} reselling what you ") + how + Tr.T(" on the corridor. The black market likes it; Security and the neighbours do not."), Market, 3, Sec, -1, Lower, -1);
                    }
                    else if (dose == 0 && (aid.Food > 0 || aid.Water > 0))
                    {
                        Outcome(true, null, null, 0, who + Tr.T(" wanted a fix but got a meal from you instead. {They} {are} still using, but {they} came by to say thanks."), Lower, 1);
                    }
                    else if (aid.MostlyGiven && tier >= 1 && Roll(30))
                    {
                        Outcome(true, Tr.T("Addict checks into clinic"), Tr.T("A Lower Levels addict walked into a clinic this week. They say a corridor shopkeeper treated them like a person."), 3,
                            who + Tr.T(" checked into a clinic. {They} told the staff you were kind to {them}: Lower Levels reputation up."), Lower, 3);
                    }
                    else
                    {
                        Outcome(true, null, null, 0, who + Tr.T(" is telling the other users you sell without questions."), Market, 2);
                    }
                }
                break;

            case "panickedShopkeeperWeaponBuyer":
            case "weapon_armor_shortage_client":
                {
                    int kit = aid.Weapons + aid.Armor;
                    int stop = Math.Min(85, 30 + 15 * kit + (aid.Armor > 0 ? 10 : 0));
                    int mistake = aid.Weapons > 0 && aid.Armor == 0 ? 25 : 10;
                    o = Pick(stop, mistake, 100 - stop - mistake);
                    if (kit >= 3 && Roll(35))
                    {
                        Outcome(true, Tr.T("Corridor shopkeepers arm up"), Tr.T("Traders on a Lower Levels corridor have formed a watch after one of them handed out gear bought from a neighbouring shop. Robberies are down; Security is unhappy."), 4,
                            Tr.T("What you ") + how + Tr.T(" armed more than one shop. The corridor formed a watch: Lower Levels reputation up, Security does not like armed shopkeepers."), Lower, 4, Sec, -2);
                    }
                    else if (o == 0)
                    {
                        Outcome(true, Tr.T("Shopkeeper fights off robbers"), Tr.T("A Lower Levels shopkeeper drove off two armed robbers with gear bought from a fellow trader the same week."), 3,
                            who + Tr.T(" used what you ") + how + Tr.T(" to stop a robbery. The corridor is grateful: reputation up."), Lower, 3, Sec, 1);
                    }
                    else if (o == 1)
                    {
                        Mistake(aid, who, Sec, Lower);
                    }
                    else
                    {
                        Outcome(true, null, null, 0, Tr.T("The robbers never came back to the Panicked Shopkeeper's stall. They feel safer and say so."), Lower, 1);
                    }
                }
                break;

            case "lover":
                Outcome(true, null, null, 0, who + Tr.T(" left with what you ") + how + Tr.T(" and got through the week. {They} seem{s} calmer."), Lower, tier >= 2 ? 2 : 1);
                break;

            default:
                o = tier == 0 ? Pick(60, 40, 0) : tier == 1 ? Pick(10, 70, 20) : tier == 2 ? Pick(0, 50, 50) : Pick(0, 20, 80);
                if (o == 0)
                {
                    Outcome(true, null, null, 0, Vary(
                        who + Tr.T(" got a little from you. It lasted a day. {They} {are} grateful, but nothing changed."),
                        who + Tr.T(" stretched what you ") + how + Tr.T(" as far as it would go. Two days, maybe. {They} still nodded to you on the stairs."),
                        Tr.T("What you {0} {1} helped for an evening. The next morning {they} {were} back where {they} started.").Replace("{0}", how).Replace("{1}", who)), Lower, 0);
                }
                else if (o == 1)
                {
                    Outcome(true, null, null, 0, Vary(
                        Tr.T("Word got around that you helped ") + who + Tr.T(" when {they} {were} in real need. Lower Levels reputation up."),
                        who + Tr.T(" told the whole stairwell what you did. People who never stopped at your counter are looking twice. Lower Levels reputation up."),
                        Tr.T("The corridor heard you didn't turn ") + who + Tr.T(" away. Down here that counts for something. Lower Levels reputation up."),
                        who + Tr.T(" is back on {their} feet for now and keeps mentioning your shop to anyone who'll listen. Lower Levels reputation up.")), Lower, 2);
                }
                else
                {
                    Outcome(true, Tr.T("Family back on its feet"), Tr.T("A Lower Levels family that ran out of everything says a corridor shop ") + how + Tr.T(" them enough to get through the month."), 3,
                        Vary(Tr.T("You {0} {1} enough to actually get through it, and {they} {are} telling everyone. Lower Levels reputation up.").Replace("{0}", how).Replace("{1}", who),
                            who + Tr.T(" made it through the month on what you ") + how + Tr.T(". {They} said the corridor owes you one, and the corridor seems to agree. Lower Levels reputation up."),
                            Tr.T("Because of you, ") + who + Tr.T(" didn't have to choose between rent and food this month. Word like that travels. Lower Levels reputation up.")), Lower, tier >= 3 ? 5 : 3);
                }
                break;
        }
    }

    private static void ResolvePlea(PlayerStore store, string id, bool helped, AidRecord rec)
    {
        const string Lower = "FACTION_LOWER_LEVEL";
        const string Market = "FACTION_BLACK_MARKET";
        string Sec = StoreClient.FACTION_SECURITY;

        if (rec == null)
        {
            State.Aid.TryGetValue(id, out rec);
        }

        string pid = rec != null ? rec.PersonId : null;
        _pron = PersonFor(rec);
        // Older records kept the job title ("Sick Child Caretaker") as the name.
        string who = rec != null && People.IsRealName(rec.Name) ? rec.Name : (_pron != null && People.IsRealName(_pron.Name) ? _pron.Name : null);
        // Whoever asked is dead, in holding, or was an aug wearing their face:
        // nobody is left to tell the corridor how it went (1.0.73).
        if (_pron != null && (_pron.Fate != People.Alive || _pron.AugDay >= 0))
        {
            return;
        }

        switch (id)
        {
            case "lover":
                if (!helped && Roll(40))
                {
                    Outcome(false, Tr.T("Resident found dead on Deck 4"), Tr.T("A Lower Levels resident was found dead in their cabin after a breakup. A neighbour says they had gone looking for help at a corridor shop and been sent away."), 3,
                        (who ?? Tr.T("The Desperate Lover")) + Tr.T(" you sent away was found dead. The Lower Levels know {they} came to you first: reputation down."), Lower, -3);
                    MarkDied(pid, "died");
                }

                break;

            case "sickChildCaretaker":
                if (helped)
                {
                    Outcome(true, Tr.T("Sick child pulls through"), Tr.T("A Lower Levels child given up on by the clinic queue is back on her feet. Her caretaker credits a corridor shop that sold what the clinic could not."), 3,
                        Tr.T("The sick child you sold medicine for is recovering. The Lower Levels heard: reputation up."), Lower, 5);
                }
                else if (Roll(60))
                {
                    Outcome(false, Tr.T("Child dies waiting for medicine"), Tr.T("A Lower Levels child died overnight. Her caretaker says the corridor shop had what she needed and would not sell."), 4,
                        (who ?? Tr.T("The caretaker who came in for a sick child")) + Tr.T(" left your store without the medicine. The child in {their} care died, and {they} {are} telling everyone you had it and would not sell: Lower Levels reputation down."), Lower, -6);
                }
                else
                {
                    Outcome(false, null, null, 0, (who ?? Tr.T("The caretaker who came in for a sick child")) + Tr.T(" found the medicine somewhere else. {They} will remember you turned {them} away."), Lower, -1);
                }

                break;

            case "woundedMan":
                if (helped)
                {
                    Outcome(true, null, null, 0, (who ?? Tr.T("The wounded man you patched up")) + Tr.T(" made it back to his people. The black market owes you; Security is asking who treated him."), Market, 4, Sec, -2);
                    if (Roll(30))
                    {
                        AddInspectionPressure(3);
                        Notice.Log(Tr.T("Security followed the wounded man's blood trail to your door: inspections sooner for 3 days."), Notice.Bad);
                    }
                }
                else if (Roll(40))
                {
                    Outcome(false, Tr.T("Man bleeds out in corridor"), Tr.T("A man with a gunshot wound died in a Lower Levels corridor a few steps from a shop that would not serve him. Security is not looking for witnesses."), 3,
                        (who ?? Tr.T("The wounded man")) + Tr.T(" you turned away bled out outside. His people know which door he knocked on: black market reputation down."), Market, -5);
                    MarkDied(pid, "died");
                }
                else
                {
                    Outcome(false, null, null, 0, (who ?? Tr.T("The wounded man")) + Tr.T(" got help elsewhere. He told his people you shut the door on him."), Market, -2);
                }

                break;

            case "desperateAddict":
                if (helped)
                {
                    bool od2 = Roll(40 + Naloxgone.WaveRisk());
                    if (od2 && Naloxgone.TryRescue())
                    {
                        Outcome(true, Tr.T("Overdose reversed in a corridor"), Tr.T("An addict who collapsed on the Lower Levels was brought back by a neighbour with a Naloxgone injector. The injector came from a corridor shop that handed them out for free."), 2,
                            (who ?? Tr.T("The Desperate Addict")) + Tr.T(" overdosed on what you sold, but a neighbour had one of the Naloxgone injectors you handed out. {They} lived. Lower Levels reputation up a little."), Lower, 1);
                    }
                    else if (od2)
                    {
                        Outcome(false, Tr.T("Overdose on the Lower Levels"), Tr.T("An addict was found dead with a fresh supply from a corridor shop still in their pocket."), 3,
                            (who ?? Tr.T("The Desperate Addict")) + Tr.T(" overdosed on what you sold. Lower Levels reputation down."), Lower, -3);
                        MarkDied(pid, "died");
                    }
                    else
                    {
                        Outcome(true, null, null, 0, (who ?? Tr.T("The Desperate Addict")) + Tr.T(" is telling the other users you sell without questions."), Market, 2);
                    }
                }
                else if (Roll(35))
                {
                    int taken = TakeCash(40 + Rng.Next(60));
                    Outcome(false, null, null, 0, (who ?? Tr.T("The Desperate Addict")) + Tr.T(" you turned away came back at night and forced the till: ")
                        + (taken > 0 ? taken + Tr.T(" credits gone.") : Tr.T("it was empty, so they left with nothing.")));
                }

                break;

            case "panickedShopkeeperWeaponBuyer":
                if (helped)
                {
                    if (Roll(50))
                    {
                        Outcome(true, Tr.T("Shopkeeper fights off robbers"), Tr.T("A Lower Levels shopkeeper drove off two armed robbers with a weapon bought from a fellow trader the same week."), 3,
                            (who ?? Tr.T("The Panicked Shopkeeper")) + Tr.T(" used your weapon to stop a robbery. The corridor is grateful: reputation up."), Lower, 3, Sec, 1);
                    }
                    else
                    {
                        Mistake(rec, who ?? Tr.T("The Panicked Shopkeeper"), Sec, Lower);
                    }
                }
                else if (Roll(50))
                {
                    Outcome(false, Tr.T("Shopkeeper beaten in robbery"), Tr.T("A Lower Levels shopkeeper was robbed and badly beaten. Friends say he had tried to buy protection the day before and was refused."), 3,
                        (who ?? Tr.T("The Panicked Shopkeeper")) + Tr.T(" you turned away was robbed and beaten. The other traders heard: Lower Levels reputation down."), Lower, -2);
                }

                break;

            case "spacerMedical":
            case "scavWaterMinor":
            case "sickLowers":
            case "familyMother":
                if (helped)
                {
                    Outcome(true, null, null, 0, Tr.T("Word got around that you helped someone in real need this week. Lower Levels reputation up."), Lower, 3);
                }
                else if (Roll(50))
                {
                    Outcome(false, Tr.T("Sickness on Deck 4"), Tr.T("A Lower Levels resident who could not get supplies has fallen ill, and says a corridor shop turned them away."), 3,
                        (who != null ? who + Tr.T(" came to you in real need, left with nothing and got worse.") : Tr.T("Someone in real need left your store with nothing and got worse.")) + Tr.T(" The neighbours blame your shop: Lower Levels reputation down."), Lower, -3);
                }

                break;

            default:
                if (helped)
                {
                    Outcome(true, null, null, 0, Tr.T("A customer in a tight spot got what they needed from you. A little goodwill on the Lower Levels."), Lower, 2);
                }
                else
                {
                    Outcome(false, null, null, 0, Tr.T("A customer in a tight spot left your store empty-handed. They will say so."), Lower, -1);
                }

                break;
        }
    }

    // ----- waste barrels -------------------------------------------------

    public static void OnWasteTaken(int barrels)
    {
        if (barrels <= 0)
        {
            return;
        }

        int today = People.Today();
        State.WasteBarrels += barrels;
        State.WasteUntil = Math.Min(today + 14, Math.Max(State.WasteUntil, today) + 2 * barrels);
        Queue("waste_trace", 3, barrels);
        Notice.Post(Tr.T("Hazardous waste on the premises."),
            Tr.T("You took ") + barrels + Tr.T(" barrel(s) of corporate waste. Get rid of them within 3 days: on day ") + (today + 3) + Tr.T(" Security may trace any still in your shop (") + Math.Min(90, 15 * barrels) + Tr.T("% chance, a fine of ") + WasteFinePerBarrel + Tr.T(" credits per barrel). Either way the neighbours smell it until day ") + State.WasteUntil + Tr.T(" (Lower Levels reputation drops a little each morning) and inspections come sooner."),
            Notice.Bad);
    }

    // ----- information dealer --------------------------------------------

    public static void OnBusinessCompleted(StoreClient c)
    {
        if (c == null || (c.identifier != "shadyCustomerInformation" && c.identifier != "beggerInformation"))
        {
            return;
        }

        object seen;
        if (Briefed.TryGetValue(c, out seen))
        {
            return;
        }

        Briefed.Add(c, new object());

        int today = People.Today();
        List<string> lines = new List<string>();

        foreach (KeyValuePair<string, int> entry in People.State.RetaliationDay)
        {
            int inDays = Math.Max(0, entry.Value - today);
            lines.Add(People.FactionName(entry.Key) + Tr.T(" plans to hit your storefront ") + (inDays <= 1 ? Tr.T("tonight or tomorrow") : Tr.T("within ") + inDays + Tr.T(" days")) + Tr.T(". Keep the power service paid: a lit shop turns half of them away."));
        }

        foreach (KeyValuePair<string, int> entry in People.State.VendettaUntil)
        {
            if (today <= entry.Value)
            {
                lines.Add(People.FactionName(entry.Key) + Tr.T(" is keeping its people away from you for ") + (entry.Value - today + 1) + Tr.T(" more day(s)."));
            }
        }

        // Only those who really hold it against you say so (1.0.83: everyone
        // in holding did, even someone jailed over a feud). They come first.
        foreach (Person p in People.State.All.Values.Where(q => q.Fate == People.Jailed).OrderByDescending(q => q.Grudge).Take(3))
        {
            int days = Math.Max(0, p.ReleaseDay - today);
            lines.Add(string.Format(days <= 0
                ? (p.Grudge ? Tr.T("{0} is due out of holding today, and holds a grudge.") : Tr.T("{0} is due out of holding today."))
                : (p.Grudge ? Tr.T("{0} gets out of holding in {1} day(s), and holds a grudge.") : Tr.T("{0} gets out of holding in {1} day(s).")), p.Name, days));
        }

        foreach (PendingOutcome pending in State.Queue)
        {
            if (pending.Kind == "waste_trace")
            {
                lines.Add(Tr.T("Security is tracing waste barrels. Any still in your shop in ") + Math.Max(0, pending.Day - today) + Tr.T(" day(s) can be found."));
            }
            else if (pending.Kind == "lover_weapon")
            {
                lines.Add(Tr.T("That lover you armed is asking where a certain someone sleeps. It will not end quietly."));
            }
        }

        lines.AddRange(Kin.DealerLines());
        lines.AddRange(Infection.Rumours());

        int shift = InspectionShift();
        if (shift > 0)
        {
            lines.Add(Tr.T("Security has you on a short leash: inspections are coming about ") + shift + Tr.T(" day(s) sooner than normal."));
        }
        else if (shift < 0)
        {
            lines.Add(Tr.T("Someone in Security is looking the other way for you: inspections are running late."));
        }

        if (lines.Count == 0)
        {
            lines.Add(Tr.T("Nobody is talking about you. Nothing is planned against the shop."));
        }

        Notice.Toast(Tr.T("The dealer adds what the station says about you. See the Nightly Report."));
        foreach (string line in lines)
        {
            Notice.Log(Tr.T("Dealer's word: ") + line, Notice.Neutral);
        }
    }

    // ----- morning -------------------------------------------------------

    public static void OnDayStart(PlayerStore store)
    {
        if (store == null)
        {
            return;
        }

        int today = People.Today();

        ModSafety.Try("Kin.Drift", Kin.Drift);
        ModSafety.Try("Feuds.Night", Feuds.Night);
        ModSafety.Try("Gossip.Night", Gossip.Night);
        ModSafety.Try("AskAround.Night", AskAround.Night);
        ModSafety.Try("Favours.Night", Favours.Night);
        ModSafety.Try("Referrals.OnDay", Referrals.OnDay);
        ModSafety.Try("Kin.BloodVisits", Kin.BloodVisits);
        ModSafety.Try("Gunpoint.Settle", Gunpoint.Settle);
        ModSafety.Try("Gunpoint.SentenceWarning", Gunpoint.SentenceWarning);
        ModSafety.Try("Infection.Spread", Infection.Spread);
        ModSafety.Try("Infection.RevealDue", Infection.RevealDue);

        // Officer Lun asked yesterday (or earlier) and left with nothing.
        if (State.LunAskedDay >= 0 && today > State.LunAskedDay)
        {
            if (!State.LunServed)
            {
                State.LunSpiteUntil = today + 7;
                Notice.Log(Tr.T("Officer Lun left your store without his \"pain medication\". For the next 7 days inspections come sooner."), Notice.Bad);
            }

            State.LunAskedDay = -1;
            State.LunServed = false;
        }

        List<string> unanswered = new List<string>();
        foreach (KeyValuePair<string, int> seen in State.PleaSeen)
        {
            if (today > seen.Value)
            {
                unanswered.Add(seen.Key);
            }
        }

        foreach (string id in unanswered)
        {
            State.PleaSeen.Remove(id);
            AidRecord aid;
            string stance;
            State.Stance.TryGetValue(id, out stance);
            State.Stance.Remove(id);
            bool aided = State.Aid.TryGetValue(id, out aid) && aid.Items > 0;
            if (aid != null)
            {
                aid.Stance = stance;
            }
            // Some pleas are a con: whatever you gave buys no goodwill.
            if (aided && PleaTalk.Con(id, aid))
            {
                State.Aid.Remove(id);
                continue;
            }

            bool handled = PleaTalk.Settle(id, stance, aided, aid);
            if (aided)
            {
                State.Aid.Remove(id);
                SettleGift(id, aid);
                if (id == "lover")
                {
                    QueueLover(aid);
                }
                else
                {
                    State.Queue.Add(new PendingOutcome { Day = today + Rng.Next(3), Kind = "help:" + id, Aid = aid });
                }
            }
            else
            {
                State.Aid.Remove(id);
                if (!handled)
                {
                    // Keep who it was and what you said for the outcome line.
                    State.Queue.Add(new PendingOutcome { Day = today + Rng.Next(2), Kind = "refuse:" + id, Aid = aid });
                }
            }
        }

        if (today <= State.WasteUntil && State.WasteBarrels > 0)
        {
            ModRep("FACTION_LOWER_LEVEL", State.WasteBarrels >= 5 ? -2 : -1);
            if (today == State.WasteUntil)
            {
                State.WasteBarrels = 0;
                Notice.Log(Tr.T("The smell of the waste barrels has finally faded. The neighbours have stopped complaining."), Notice.Good);
            }
        }

        List<PendingOutcome> due = new List<PendingOutcome>();
        foreach (PendingOutcome pending in State.Queue)
        {
            if (today >= pending.Day)
            {
                due.Add(pending);
            }
        }

        foreach (PendingOutcome pending in due)
        {
            State.Queue.Remove(pending);
            Resolve(store, pending);
        }

        // Ties you read about in this morning's report are now known.
        ModSafety.Try("Kin.RevealPending", Kin.RevealPending);
    }

    private static void NoteWeapon(AidRecord aid, GameItem item, List<string> types)
    {
        if (types.Contains("WEAPON") || types.Contains("FIREARM"))
        {
            aid.Weapons++;
            if (types.Contains("FIREARM")) aid.Guns++; else aid.Blades++;
            aid.WeaponName = item.GetDisplayName();
        }
    }

    // Debug: the lover and shopkeeper weapon stories for one item.
    public static string DebugWeaponStory(string itemId)
    {
        GameItem item = ModHelper.SpawnItem(itemId);
        if (item == null)
        {
            return "no item " + itemId;
        }

        AidRecord aid = new AidRecord { Name = "Test Lover", Items = 1, Paid = 50 };
        List<string> types = item.GetGameItemType() ?? new List<string>();
        NoteWeapon(aid, item, types);
        item.Destroy();
        PlayerStore store = PlayerStore.Instance;
        int logs = store.nightLogs.Count;
        Resolve(store, new PendingOutcome { Kind = "lover_weapon", Aid = aid });
        Mistake(aid, "Test Shopkeeper", StoreClient.FACTION_SECURITY, "FACTION_LOWER_LEVEL");
        return "types " + string.Join(",", types.ToArray()) + " guns " + aid.Guns + " blades " + aid.Blades + "\nnews: " + string.Join(" | ", News.Current(false).Select(h => h.Title).ToArray()) + "\nlogs: " + string.Join(" / ", store.nightLogs.Skip(logs).ToArray());
    }

    // A melee weapon story only when nothing sold was a gun. Records from
    // before the split have neither count and keep the gun story.
    private static bool Melee(AidRecord aid)
    {
        return aid != null && aid.Blades > 0 && aid.Guns == 0;
    }

    private static string WeaponOf(AidRecord aid)
    {
        return aid != null && !string.IsNullOrEmpty(aid.WeaponName) ? aid.WeaponName : Tr.T("weapon");
    }

    private static void Mistake(AidRecord aid, string who, string sec, string lower)
    {
        bool melee = Melee(aid);
        Outcome(false, melee ? Tr.T("Shopkeeper attacks customer by mistake") : Tr.T("Shopkeeper shoots customer by mistake"),
            Tr.T("A jumpy Lower Levels shopkeeper ") + (melee ? Tr.T("lashed out at") : Tr.T("shot")) + Tr.T(" a customer reaching for a wallet. Security traced the weapon to another shop on the corridor."), 3,
            who + (melee ? Tr.T(" hurt") : Tr.T(" shot")) + Tr.T(" an innocent customer with the ") + WeaponOf(aid) + Tr.T(" you sold. Security traced it: reputation down."), sec, -3, lower, -2);
    }

    // Debug: run a waste trace for n barrels now and report what it said.
    public static string DebugWasteTrace(int barrels)
    {
        PlayerStore store = PlayerStore.Instance;
        int logs = store.nightLogs.Count, cash = store.playerCash;
        int held = WasteOnPremises();
        Resolve(store, new PendingOutcome { Kind = "waste_trace", Amount = barrels });
        return "held " + held + ", cash " + (store.playerCash - cash) + ": " + string.Join(" / ", store.nightLogs.Skip(logs).ToArray());
    }

    private static int WasteOnPremises()
    {
        int n = 0;
        EmporiumEntry e = EmporiumEntry.Instance;
        if (e == null)
        {
            return 0;
        }

        foreach (GameItem item in e.GetAllOwnedItems())
        {
            if (item != null && item.identifier == "nuclear_waste")
            {
                n++;
            }
        }

        return n;
    }

    private static void LoverDied(AidRecord aid)
    {
        MarkDied(aid != null ? aid.PersonId : null, "died");
    }

    // Someone the player dealt with died of it: they stop coming, and the
    // people close to them react.
    private static void MarkDied(string personId, string how)
    {
        Person p;
        if (string.IsNullOrEmpty(personId) || !People.State.All.TryGetValue(personId, out p) || p.Fate != People.Alive || People.Protected(p))
        {
            return;
        }

        p.Fate = People.Dead;
        p.FateDay = People.Today();
        Kin.OnFate(p, how);
    }

    // Debug: an addict you sold a lot of narcotics to, resolved now.
    public static string DebugOverdose(int times)
    {
        int saved = Naloxgone.State.Saved;
        Naloxgone.State.GivenDays.Add(People.Today());
        Naloxgone.State.GivenDays.Add(People.Today());
        for (int i = 0; i < times; i++)
        {
            AidRecord aid = new AidRecord { Name = "Test Addict", Narcotic = 6, Items = 6, Paid = 100 };
            ResolveHelp(PlayerStore.Instance, "desperateAddict", aid);
        }

        return "rescued " + (Naloxgone.State.Saved - saved) + ", out now " + Naloxgone.Out();
    }

    private static void Resolve(PlayerStore store, PendingOutcome pending)
    {
        if (pending.Kind.StartsWith("badmed:"))
        {
            string[] parts = pending.Kind.Substring(7).Split('|');
            string who = parts[0];
            string what = parts.Length > 1 ? parts[1] : Tr.T("bad medicine");
            // They bought it knowing what it was: they share the blame, so it
            // goes wrong half as often and costs half as much, and they don't
            // hold it against you. The patients still didn't choose.
            bool knew = parts.Length > 3 && parts[3] == "knew";
            Person doctor;
            if (!knew && parts.Length > 2 && People.State.All.TryGetValue(parts[2], out doctor))
            {
                People.Hate(doctor, "the fake medicine you sold them hurt their patients");
            }

            if (Rng.Next(100) < (40 + 20 * pending.Amount) / (knew ? 2 : 1))
            {
                ModRep("FACTION_LOWER_LEVEL", knew ? -1 - pending.Amount / 2 : -2 - 2 * pending.Amount);
                OrderChain.Happened("clinic");
                News.Add(Tr.T("Patients sickened at Lower Levels clinic"), Tr.T("Several patients fell ill after treatment at a Lower Levels clinic. The ") + what + Tr.T(" used on them was bought from a corridor shop."), 3);
                Notice.Log(knew
                    ? who + Tr.T(" used the ") + what + Tr.T(" on patients knowing what it was, and some got worse. The clinic takes most of the blame, but your shop is named too: Lower Levels reputation down.")
                    : who + Tr.T(" used the ") + what + Tr.T(" you sold on patients, and some got worse. The clinic is naming your shop: Lower Levels reputation down, and ") + who + Tr.T(" will not trust you again."), Notice.Bad);
            }
            else if (!knew)
            {
                Notice.Log(who + Tr.T(" threw out the ") + what + Tr.T(" you sold before using it. No one was hurt, but ") + who + Tr.T(" will not trust you again."), Notice.Bad);
            }

            return;
        }

        if (pending.Kind.StartsWith("help:"))
        {
            AidRecord aid = pending.Aid ?? new AidRecord { Items = 1, Paid = 60 };
            SetTone(aid, true);
            try
            {
                ResolveHelp(store, pending.Kind.Substring(5), aid);
            }
            finally
            {
                ClearTone();
            }

            return;
        }

        if (pending.Kind.StartsWith("refuse:"))
        {
            SetTone(pending.Aid, false);
            try
            {
                ResolvePlea(store, pending.Kind.Substring(7), false, pending.Aid);
            }
            finally
            {
                ClearTone();
            }

            return;
        }

        string lover = pending.Aid != null && !string.IsNullOrEmpty(pending.Aid.Name) ? pending.Aid.Name : Tr.T("The Desperate Lover");
        switch (pending.Kind)
        {
            case "lover_weapon":
                ModRep(StoreClient.FACTION_SECURITY, -6);
                ModRep("FACTION_LOWER_LEVEL", -5);
                ViolenceHeatHelper.RecordIncident();
                AddInspectionPressure(5);
                bool melee = Melee(pending.Aid);
                OrderChain.Happened("quarrel");
                News.Add(melee ? Tr.T("Lover's quarrel ends in bloodshed") : Tr.T("Lover's quarrel ends in gunfire"),
                    melee ? Tr.T("A Lower Levels resident attacked their partner's new companion last night and then turned the weapon on themselves. Security traced it to a corridor shop that sold it over the counter two days earlier.")
                          : Tr.T("A Lower Levels resident shot their partner's new companion last night and then turned the weapon on themselves. Security traced the gun to a corridor shop that sold it over the counter two days earlier."), 4);
                Notice.Log(lover + Tr.T(" used the ") + WeaponOf(pending.Aid) + Tr.T(" you sold. Two people are dead, and Security traced ") + (melee ? Tr.T("the blade") : Tr.T("the gun")) + Tr.T(" to you: Security and Lower Levels reputation down, inspections sooner for 5 days."), Notice.Bad);
                LoverDied(pending.Aid);
                break;

            case "lover_medical":
                // One pill steadies a night; a bag of them is a way out.
                bool odLover = Rng.Next(100) < Math.Min(80, 15 + 20 * Math.Max(1, pending.Amount));
                if (odLover && Naloxgone.TryRescue())
                {
                    ModRep("FACTION_LOWER_LEVEL", 1);
                    News.Add(Tr.T("Overdose reversed on Deck 4"), Tr.T("A heartbroken Lower Levels resident who took too many pills was brought back by a neighbour with a Naloxgone injector from a corridor shop."), 2);
                    Notice.Log(lover + Tr.T(" took everything you sold them at once, but a neighbour had one of the Naloxgone injectors you handed out. They lived. Lower Levels reputation up a little."), Notice.Good);
                }
                else if (odLover)
                {
                    ModRep("FACTION_LOWER_LEVEL", -4);
                    OrderChain.Happened("overdose");
                    News.Add(Tr.T("Overdose on Deck 4"), Tr.T("A heartbroken Lower Levels resident was found dead of an overdose. The medication came from a corridor shop."), 3);
                    Notice.Log(lover + Tr.T(" took everything you sold them at once and did not wake up. Lower Levels reputation down."), Notice.Bad);
                    LoverDied(pending.Aid);
                }
                else
                {
                    ModRep("FACTION_LOWER_LEVEL", 4);
                    News.Add(Tr.T("Neighbours pull together"), Tr.T("A Lower Levels resident in a bad way was nursed through the week by neighbours, with supplies from a corridor shop."), 2);
                    Notice.Log(lover + Tr.T(" got through the week on what you sold them. The Lower Levels heard about it: reputation up."), Notice.Good);
                }

                break;

            case "lover_tool":
                ModRep(StoreClient.FACTION_SECURITY, -3);
                News.Add(Tr.T("Break-in on Deck 4"), Tr.T("Someone forced the door of a Lower Levels cabin last night to get to a former partner. The tools were bought at a corridor shop the day before."), 3);
                Notice.Log(lover + Tr.T(" used your tools to break into a cabin. Security noted where they were bought: reputation down."), Notice.Bad);
                break;

            case "waste_trace":
                // Only barrels still in the shop can be traced: dumping them
                // in time is the job you were paid for.
                int held = Math.Min(pending.Amount, WasteOnPremises());
                if (held <= 0)
                {
                    Notice.Log(Tr.T("Security came sniffing around about waste barrels, but there was nothing in your shop to find."), Notice.Good);
                    break;
                }

                int chance = Math.Min(90, 15 * held);
                if (Rng.Next(100) < chance)
                {
                    int fine = WasteFinePerBarrel * held;
                    int paid = TakeCash(fine);
                    // What you can't pay, Security takes out of your standing.
                    ModRep(StoreClient.FACTION_SECURITY, paid < fine ? -8 : -5);
                    ModRep("FACTION_LOWER_LEVEL", -3);
                    AddInspectionPressure(6);
                    News.Add(Tr.T("Radioactive barrels found in shop"), Tr.T("Security traced ") + held + Tr.T(" barrel(s) of unlicensed corporate waste to a Lower Levels shop. The shopkeeper was fined ") + fine + Tr.T(" credits. The company that produced the waste was not named."), 4);
                    Notice.Log(Tr.T("Security found ") + held + Tr.T(" waste barrel(s) still in your shop: fined ") + fine + Tr.T(" credits")
                        + (paid < fine ? Tr.T(" (you could pay ") + paid + Tr.T("; the rest went on your record, Security reputation down further)") : "")
                        + Tr.T(", Security and Lower Levels reputation down, inspections sooner for 6 days."), Notice.Bad);
                }
                else
                {
                    Notice.Log(Tr.T("Nobody traced the waste barrels to you. This time."), Notice.Good);
                }

                break;
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(NewsUIManager), "SelectLayout")]
public static class NewsPaperHeadlinesPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(List<StoreEvent> storeEvents)
    {
        ModSafety.Try("NewsPaperHeadlinesPatch.Prefix", () =>
        {
            if (storeEvents == null)
            {
                return;
            }

            List<Headline> current = News.Current(true);
            Headline world = WorldEventsState.CurrentHeadline();
            if (world != null)
            {
                current.Insert(0, world);
            }
            if (current.Count == 0)
            {
                return;
            }

            // The layout can be rebuilt on the same list: drop our earlier
            // copies first so nothing is listed twice.
            storeEvents.RemoveAll(e => e != null && (e.identifier == "allQuiet" || e.identifier == "mc_news"));
            // The paper has 4 slots, and up to two more stories go into the
            // empty space under the shorter cards (NewsPaperOverflowPatch).
            // The game's own events keep real slots: they are negotiation
            // tools and their countdowns matter.
            int real = storeEvents.Count;
            int room = Math.Max(0, 6 - real);
            int count = Math.Min(room, current.Count);
            if (count == 0)
            {
                return;
            }

            int lead = Math.Max(0, Math.Min(count, 4 - real)); // ours that get a slot of their own
            int today = People.Today();
            List<StoreEvent> ours = new List<StoreEvent>();
            NewsPaperOverflowListPatch.Stories.Clear();
            for (int i = 0; i < count; i++)
            {
                Headline h = current[i];
                News.MarkPrinted(h);
                StoreEvent e = new StoreEvent();
                e.identifier = "mc_news";
                e.newsName = h.Title;
                e.newsDescription = h.Body;
                e.duration = Math.Max(1, h.Until - today + 1);
                e.eventType = h.Countdown ? StoreEvent.EventType.NORMALE : StoreEvent.EventType.COSMETIC;
                e.eventArea = (StoreEvent.EventArea)2;
                e.importance = 1;
                e.cooldown = 0;
                ours.Add(e);
                NewsPaperOverflowListPatch.Stories[e] = h;
            }

            storeEvents.InsertRange(0, ours.GetRange(0, lead));
            storeEvents.AddRange(ours.GetRange(lead, count - lead));
        });
    }
}

// The game only fills 4 slots. Stories past the fourth go under the card with
// the most room, once the page has been filled in (the cards are hidden and
// empty while the layout is chosen).
[HarmonyLib.HarmonyPatch(typeof(NewsUIManager), "SelectLayout")]
public static class NewsPaperOverflowListPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static List<StoreEvent> Last;
    public static Dictionary<StoreEvent, Headline> Stories = new Dictionary<StoreEvent, Headline>();

    public static void Postfix(List<StoreEvent> storeEvents)
    {
        Last = storeEvents;
    }
}

[HarmonyLib.HarmonyPatch(typeof(NewsUIManager), "PopulateUI")]
public static class NewsPaperOverflowPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static string LastLog = "";

    public static void Postfix(NewsUIManager __instance)
    {
        ModSafety.Try("NewsPaperOverflowPatch.Postfix", () =>
        {
            List<StoreEvent> storeEvents = NewsPaperOverflowListPatch.Last;
            LastLog = "events " + (storeEvents == null ? -1 : storeEvents.Count);
            NewsPaperOverflowListPatch.Last = null;
            if (__instance == null || storeEvents == null || storeEvents.Count <= 4 || __instance.layout4Elements == null)
            {
                return;
            }

            List<NewsUIElement> slots = __instance.layout4Elements;
            foreach (NewsUIElement slot in slots)
            {
                ClearRules(slot);
            }

            UnityEngine.Canvas.ForceUpdateCanvases();
            for (int i = 4; i < storeEvents.Count; i++)
            {
                StoreEvent e = storeEvents[i];
                if (e == null || string.IsNullOrEmpty(e.newsName))
                {
                    continue;
                }

                // The card with the most room left once the story is added.
                NewsUIElement best = null;
                float bestFree = float.MinValue;
                string bestExtra = null;
                foreach (NewsUIElement slot in slots)
                {
                    if (slot == null || slot.textContent == null || !slot.gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    TMPro.TextMeshProUGUI tm = slot.textContent;
                    string extra = Extra(slot, e);
                    UnityEngine.Rect r = tm.rectTransform.rect;
                    float free = r.height - tm.GetPreferredValues(tm.text + extra, r.width, 0f).y;
                    LastLog += "\n" + e.newsName + " -> " + slot.name + ": rect " + r.height.ToString("0") + ", free " + free.ToString("0");
                    if (free > bestFree)
                    {
                        best = slot;
                        bestFree = free;
                        bestExtra = extra;
                    }
                }

                // Ours only go in where they fit; one that doesn't waits for
                // tomorrow's paper. The game's own events always go in.
                Headline story;
                bool ours = NewsPaperOverflowListPatch.Stories.TryGetValue(e, out story);
                if (best != null && (bestFree >= 0f || !ours))
                {
                    int at = best.textContent.text.Length;
                    best.textContent.text += bestExtra;
                    Rule(best.textContent, at);
                }
                else if (ours)
                {
                    story.Printed = -1;
                }
            }
        });
    }

    // A headline set like the card's own: centred, in the card's title size.
    private static string Extra(NewsUIElement slot, StoreEvent e)
    {
        float body = slot.textContent.fontSize;
        float size = slot.title != null ? Math.Min(slot.title.fontSize, body * 1.35f) : body * 1.2f;
        return "\n\n<align=center><b><size=" + size.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + ">"
            + e.newsName.ToUpperInvariant() + "</size></b></align>\n     " + (e.newsDescription ?? "");
    }

    private const string RuleName = "mcNewsRule";

    private static void ClearRules(NewsUIElement slot)
    {
        if (slot == null || slot.textContent == null)
        {
            return;
        }

        foreach (UnityEngine.Transform t in slot.textContent.transform)
        {
            if (t.name == RuleName)
            {
                UnityEngine.Object.Destroy(t.gameObject);
            }
        }
    }

    // A dividing line in the blank line above the added story, like the
    // rules between the paper's own cards.
    private static void Rule(TMPro.TextMeshProUGUI tm, int sourceIndex)
    {
        tm.ForceMeshUpdate();
        TMPro.TMP_TextInfo info = tm.textInfo;
        int titleLine = -1;
        for (int c = 0; c < info.characterCount; c++)
        {
            TMPro.TMP_CharacterInfo ch = info.characterInfo[c];
            if (ch.index >= sourceIndex && ch.isVisible)
            {
                titleLine = ch.lineNumber;
                break;
            }
        }

        if (titleLine <= 0)
        {
            return;
        }

        // Halfway between the last line of the story above and the headline.
        float above = info.lineInfo[titleLine - 1].descender;
        for (int l = titleLine - 1; l >= 0; l--)
        {
            if (info.lineInfo[l].visibleCharacterCount > 0)
            {
                above = info.lineInfo[l].descender;
                break;
            }
        }

        float y = (above + info.lineInfo[titleLine].ascender) / 2f;
        UnityEngine.GameObject go = new UnityEngine.GameObject(RuleName, typeof(UnityEngine.RectTransform), typeof(UnityEngine.UI.Image));
        UnityEngine.RectTransform rt = (UnityEngine.RectTransform)go.transform;
        rt.SetParent(tm.transform, false);
        UnityEngine.Rect r = tm.rectTransform.rect;
        rt.sizeDelta = new UnityEngine.Vector2(r.width, 2f);
        rt.localPosition = new UnityEngine.Vector3(r.center.x, y, 0f);
        UnityEngine.UI.Image img = go.GetComponent<UnityEngine.UI.Image>();
        UnityEngine.Color col = tm.color;
        col.a = 0.85f;
        img.color = col;
        img.raycastTarget = false;
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreReputation), "OnItemTraded")]
public static class AftermathTradePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(StoreClient storeClient, bool isPlayerSold, GameItem gameItem, int value)
    {
        ModSafety.Try("AftermathTradePatch.Prefix", () => Aftermath.OnTrade(storeClient, isPlayerSold, gameItem, value));
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientListMinor), "TakeNuclearWaste")]
public static class AftermathWastePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(int barrels)
    {
        ModSafety.Try("AftermathWastePatch.Postfix", () => Aftermath.OnWasteTaken(barrels));
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClient), "CompleteBusiness")]
public static class AftermathDealerPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient __instance)
    {
        ModSafety.Try("AftermathDealerPatch.Postfix", () => Aftermath.OnBusinessCompleted(__instance));
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientManager), "AddClient")]
public static class AftermathAdmitPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient storeClient)
    {
        ModSafety.Try("AftermathAdmitPatch.Postfix", () => Aftermath.OnAdmitted(storeClient));
        ModSafety.Try("Barter.OnAdmitted", () => Barter.OnAdmitted(storeClient));
        ModSafety.Try("Feuds.OnAdmitted", () => Feuds.OnAdmitted(storeClient));
        ModSafety.Try("Gossip.OnAdmitted", () => Gossip.OnAdmitted(storeClient));
        ModSafety.Try("Referrals.OnAdmitted", () => Referrals.OnAdmitted(storeClient));
        ModSafety.Try("Bulletins.OnAdmitted", () => Bulletins.OnAdmitted(storeClient));
        ModSafety.Try("GrudgePrice.OnAdmitted", () => GrudgePrice.OnAdmitted(storeClient));
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class AftermathDayPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(PlayerStore __instance)
    {
        ModSafety.Try("AftermathDayPatch.Postfix", () => Aftermath.OnDayStart(__instance));
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientManager), "ComputeInspectionCooldownRange")]
public static class AftermathInspectionCadencePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ref int min, ref int max)
    {
        int shift = 0;
        ModSafety.Try("AftermathInspectionCadencePatch.Postfix", () =>
        {
            shift = Aftermath.InspectionShift();
        });

        if (shift == 0)
        {
            return;
        }

        int newMin = Math.Max(1, min - shift);
        int newMax = Math.Max(newMin + 1, max - shift);
        min = newMin;
        max = newMax;
    }
}
