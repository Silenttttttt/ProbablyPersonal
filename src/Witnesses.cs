using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

// Crimes have witnesses, and Wild's fixer works on the witnesses.
//
// The game's Wild Fixer took 15-25% plus a flat 50-400 off every crime on your
// file each night, so even a manslaughter charge was gone in days. Now:
//  - Shoot a person at the counter and whoever comes in next sees the body:
//    they are Security's witness for that killing.
//  - A customer who reports contraband you sold them is the witness for it.
//  - Each night the fixer visits up to one witness per tier (1-3). Leaned on,
//    a witness may withdraw their statement: most of that crime comes off
//    your file, and they don't forget who sent the visitor. A witness who
//    won't scare tells Security someone threatened them.
//  - Crimes nobody witnessed the fixer clears as in the game (1.0.77).
public sealed class WitnessCase
{
    public string PersonId;
    public string Name;
    public string Crime;
    public int Amount;
    public int Day;
    public int State;   // 0 open, 1 withdrew, 2 refused
}

public sealed class WitnessState
{
    public List<WitnessCase> Cases = new List<WitnessCase>();
    public int PendingKill;      // manslaughter just booked: the next customer sees it
    public int PendingKillDay = -1;
}

public static class Witnesses
{
    private const string SaveKey = "MoreConsequences.Witnesses";
    private static readonly Random Rng = ModRandom.New();
    public static WitnessState S = new WitnessState();

    public static bool On { get { return Features.Enabled("witnesses"); } }

    public static void Save(Dictionary<string, string> d) { d[SaveKey] = JsonConvert.SerializeObject(S); }

    public static void Load(Dictionary<string, string> d)
    {
        S = new WitnessState();
        string json;
        if (d != null && d.TryGetValue(SaveKey, out json) && !string.IsNullOrEmpty(json))
        {
            WitnessState r = JsonConvert.DeserializeObject<WitnessState>(json);
            if (r != null)
            {
                S = r;
            }
        }
    }

    public static void Reset() { S = new WitnessState(); }

    private static int Amount(string crime)
    {
        SecData sec = PlayerStore.Instance != null ? PlayerStore.Instance.secData : null;
        int i = sec != null ? sec.crimeTypes.IndexOf(crime) : -1;
        return i >= 0 ? sec.crimeAmount[i] : 0;
    }

    private static void Reduce(string crime, int by)
    {
        SecData sec = PlayerStore.Instance.secData;
        int i = sec.crimeTypes.IndexOf(crime);
        if (i >= 0)
        {
            sec.crimeAmount[i] = Math.Max(0, sec.crimeAmount[i] - by);
        }
    }

    public static void Add(Person p, string crime, int amount)
    {
        if (!On || p == null || amount <= 0)
        {
            return;
        }

        S.Cases.Add(new WitnessCase { PersonId = p.Id, Name = p.Name, Crime = crime, Amount = amount, Day = People.Today() });
        if (S.Cases.Count > 40)
        {
            S.Cases.RemoveAt(0);
        }
    }

    // ---- the killing ----

    public static void OnKillBooked(int manslaughter)
    {
        if (On && manslaughter > 0)
        {
            S.PendingKill += manslaughter;
            S.PendingKillDay = People.Today();
        }
    }

    public static void OnArrived()
    {
        if (!On || S.PendingKill <= 0)
        {
            return;
        }

        if (S.PendingKillDay != People.Today())
        {
            S.PendingKill = 0;
            return;
        }

        PlayerStore store = PlayerStore.Instance;
        StoreClient c = store != null && store.currentClientInstance != null ? store.currentClientInstance.GetClientBlueprint() : null;
        Person p = People.Of(c);
        if (p == null || p.Fate != People.Alive || c.isAug)
        {
            return;
        }

        int amount = S.PendingKill;
        S.PendingKill = 0;
        Add(p, "MANSLAUGHTER", amount);
        Notice.Log(p.Name + Pron.Fill(p, Tr.T(" walked in right after the shooting and saw the body. {They}'ll be Security's witness.")), Notice.Bad);
    }

    // The autopsy cleared you: that killing's witness has nothing left to say.
    public static void CloseKill(int amount)
    {
        WitnessCase k = S.Cases.FirstOrDefault(x => x.State == 0 && x.Crime == "MANSLAUGHTER" && x.Amount == amount)
            ?? S.Cases.LastOrDefault(x => x.State == 0 && x.Crime == "MANSLAUGHTER");
        if (k != null)
        {
            k.State = 1;
        }

        if (S.PendingKill > 0)
        {
            S.PendingKill = 0;
        }
    }

    // ---- the fixer ----

    public static int Open(string crime)
    {
        return S.Cases.Where(k => k.State == 0 && k.Crime == crime).Sum(k => k.Amount);
    }

    // Returns false to skip the game's own blanket clean-up.
    public static bool OnFixer()
    {
        if (!On || PlayerStore.Instance == null || PlayerStore.Instance.secData == null)
        {
            return true;
        }

        int tier = Math.Max(1, Math.Min(3, NetworkUpgrade.GetWildFixerTier()));

        // Witnesses who are gone can't be reached; their statements stand.
        foreach (WitnessCase k in S.Cases.Where(k => k.State == 0))
        {
            Person p;
            if (!People.State.All.TryGetValue(k.PersonId ?? "", out p) || p.Fate == People.Dead)
            {
                k.State = 2;
            }
        }

        // One visit per witness (heaviest first, one per tier), and one
        // outcome for everything they saw: before 1.0.77 each statement got
        // its own roll, so the same person could withdraw one and report the
        // threat over the other on the same night.
        var visits = S.Cases.Where(k => k.State == 0 && Amount(k.Crime) > 0)
            .GroupBy(k => k.PersonId)
            .OrderByDescending(g => g.Sum(k => k.Amount))
            .Take(tier)
            .ToList();
        foreach (var g in visits)
        {
            Person p = People.State.All[g.Key];
            string name = g.First().Name;
            int chance = 45 + 15 * tier;
            if (p.Grudge)
            {
                chance -= 20;
            }

            if (p.GoodTrades >= 6)
            {
                chance += 10;
            }

            if (Rng.Next(100) < chance)
            {
                foreach (WitnessCase k in g)
                {
                    k.State = 1;
                    Reduce(k.Crime, Math.Min(Amount(k.Crime), (int)Math.Round(k.Amount * 0.8)));
                }

                string what = string.Join(", ", g.Select(k => CrimeName(k.Crime)).Distinct().ToArray());
                People.Hate(p, "Wild's people leaned on them for you");
                Notice.Log(string.Format(Tr.T("Wild's people paid {0} a visit. {0} withdrew the statement about the {1}."), name, what), Notice.Good);
                RunTally.Inc("witness_withdrew");
                News.Add(Tr.T("Witness withdraws statement"), Tr.T("A witness in a Lower Levels case has withdrawn their statement without explanation. Investigators would not say whether anyone had spoken to them."), 2);
            }
            else
            {
                foreach (WitnessCase k in g)
                {
                    k.State = 2;
                }

                PlayerStore.Instance.secData.CommitCrime(Gunpoint.WitnessIntimidation, Severity.Scale(80));
                Aftermath.AddInspectionPressure(3);
                People.Hate(p, "Wild's people tried to scare them off");
                Notice.Log(string.Format(Tr.T("Wild's people leaned on {0}, who wouldn't scare and told Security someone threatened them. Witness intimidation is on your file now."), name), Notice.Bad);
                RunTally.Inc("witness_refused");
                News.Add(Tr.T("Witness reports threats"), name + Pron.Fill(p, Tr.T(", a witness in a Lower Levels case, told Security that men came to {their} door to change {their} story. The complaint has been added to the file.")), 2);
            }
        }

        // What nobody saw is paperwork, and the fixer makes paperwork go
        // away as in the game: its percent and flat amount off each crime
        // (Fixers 3: 25% + 400). Only what an open witness backs stays.
        // (Before 1.0.77 it was 5-9% a night, so Fixers barely did anything
        // to, say, Operating without a License.)
        SecData sec = PlayerStore.Instance.secData;
        float pct = NetworkUpgradeList.WILD_FIXER_PERCENT[tier - 1] / 100f;
        int flat = NetworkUpgradeList.WILD_FIXER_FLAT[tier - 1];
        for (int i = 0; i < sec.crimeAmount.Count; i++)
        {
            int unwitnessed = Math.Max(0, sec.crimeAmount[i] - Open(sec.crimeTypes[i]));
            int cut = Math.Min(unwitnessed, (int)(unwitnessed * pct) + flat);
            sec.crimeAmount[i] = Math.Max(0, sec.crimeAmount[i] - cut);
        }

        return false;
    }

    private static string CrimeName(string crime)
    {
        switch (crime)
        {
            case "MANSLAUGHTER": return Tr.T("killing");
            case "CONTRABAND_TRAFFICKING": case "DRUG_TRAFFICKING": case "WEAPON_TRAFFICKING": case "CARD_TRAFFICKING": return Tr.T("contraband");
            case "FENCING": return Tr.T("stolen goods");
            case Gunpoint.ArmedRobbery: return Tr.T("robbery");
            case Gunpoint.Threatening: return Tr.T("threats");
            default: return Tr.T("crime");
        }
    }

    public static string Debug()
    {
        return "pending kill " + S.PendingKill + "; " + string.Join("; ", S.Cases.Select(k => k.Name + " " + k.Crime + " " + k.Amount + " s" + k.State).ToArray());
    }
}

[HarmonyLib.HarmonyPatch(typeof(SecData), "OnFixerUsed")]
public static class WitnessFixerPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix()
    {
        return ModSafety.TryGet("WitnessFixerPatch.Prefix", Witnesses.OnFixer, true);
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreUIManager), "OnNextClientArrived")]
public static class WitnessArrivePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("WitnessArrivePatch.Postfix", Witnesses.OnArrived);
    }
}

// The manslaughter Security books for a shot customer: the next one in sees it.
[HarmonyLib.HarmonyPatch(typeof(AugHelper), "CleanupKill")]
public static class WitnessKillPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    private static int Manslaughter()
    {
        PlayerStore store = PlayerStore.Instance;
        int i = store != null && store.secData != null ? store.secData.crimeTypes.IndexOf("MANSLAUGHTER") : -1;
        return i >= 0 ? store.secData.crimeAmount[i] : 0;
    }

    public static void Prefix(out int __state)
    {
        int before = 0;
        ModSafety.Try("WitnessKillPatch.Prefix", () => before = Manslaughter());
        __state = before;
    }

    public static void Postfix(int __state)
    {
        ModSafety.Try("WitnessKillPatch.Postfix", () => Witnesses.OnKillBooked(Manslaughter() - __state));
    }
}
