using System;
using System.Collections.Generic;

// People you broke the law with talk when Security has them.
//
// Sell someone contraband, buy contraband or stolen goods from them, or hold
// them at gunpoint, and it's on record with them (Person.DealtContra,
// BoughtHot, HeldUp). When they end up in Security holding (your report, a
// feud, anything), Security questions them the next morning. Someone with a
// grudge or no reason to protect you is likely to give your name; a regular
// who trusts you rarely does, a loyal one almost never. What they give goes
// on your Security file, and the ones who keep quiet are remembered for it.
public static class SellOut
{
    private static readonly Random Rng = ModRandom.New();

    public static bool On { get { return Features.Enabled("sell_out"); } }

    public static void OnTrade(Person p, bool playerSold, GameItem item, int value)
    {
        if (p == null || item == null || value <= 0)
        {
            return;
        }

        bool contraband = ContrabandHelper.IsContraband(item);
        if (playerSold && contraband)
        {
            p.DealtContra += value;
        }
        else if (!playerSold && (contraband || StolenHelper.IsStolenItem(item)))
        {
            p.BoughtHot += value;
        }
    }

    public static bool Dirty(Person p)
    {
        return p != null && (p.DealtContra > 0 || p.BoughtHot > 0 || p.HeldUp > 0);
    }

    // Out of 100: will they give you up?
    public static int Chance(Person p)
    {
        int c;
        if (p.Grudge || p.HeldUp > 0)
        {
            c = 65;
        }
        else if (p.GoodTrades >= 6)
        {
            c = p.Trait == "loyal" ? 4 : 12;
        }
        else if (p.GoodTrades >= 2)
        {
            c = p.Trait == "loyal" ? 12 : 28;
        }
        else
        {
            c = 40;
        }

        int weight = (p.DealtContra + p.BoughtHot) / 60 + 4 * p.HeldUp;
        return Math.Min(90, c + Math.Min(20, weight));
    }

    public static void OnDayStart()
    {
        if (!On || People.State == null || People.State.All == null)
        {
            return;
        }

        int today = People.Today();
        foreach (Person p in new List<Person>(People.State.All.Values))
        {
            if (p == null || p.Fate != People.Jailed || p.QuestionedDay == p.FateDay || !Dirty(p) || today - p.FateDay > 3)
            {
                continue;
            }

            p.QuestionedDay = p.FateDay;
            Question(p, Rng.Next(100) < Chance(p));
        }
    }

    public static void Question(Person p, bool talks)
    {
        string who = People.Describe(p);
        if (!talks)
        {
            Notice.Log(who + Pron.Fill(p, Tr.T(" was questioned in Security holding about who {they} deal{s} with, and kept your name out of it.")), Notice.Good);
            People.AddTrust(p, 1.0);
            return;
        }

        PlayerStore store = PlayerStore.Instance;
        if (store == null || store.secData == null)
        {
            return;
        }

        List<string> told = new List<string>();
        if (p.DealtContra > 0)
        {
            store.secData.CommitCrime("CONTRABAND_TRAFFICKING", Severity.Scale(Math.Min(400, 40 + p.DealtContra / 2)));
            told.Add(Tr.T("you sold {them} contraband"));
        }

        if (p.BoughtHot > 0)
        {
            store.secData.CommitCrime("FENCING", Severity.Scale(Math.Min(400, 40 + p.BoughtHot / 2)));
            told.Add(Tr.T("you bought hot goods from {them}"));
        }

        if (p.HeldUp > 0)
        {
            store.secData.CommitCrime(Gunpoint.Threatening, Severity.Scale(Math.Min(400, 60 * p.HeldUp)));
            told.Add(p.HeldUp == 1 ? Tr.T("you held {them} at gunpoint") : Tr.T("you held {them} at gunpoint more than once"));
        }

        p.DealtContra = 0;
        p.BoughtHot = 0;
        p.HeldUp = 0;
        Aftermath.AddInspectionPressure(4);
        string list = told.Count == 1 ? told[0] : string.Join(", ", told.GetRange(0, told.Count - 1).ToArray()) + Tr.T(" and ") + told[told.Count - 1];
        RunTally.Inc("sold_out");
        News.Add(Tr.T("Detainee names a shopkeeper"), Tr.T("A Lower Levels resident in Security holding has named the shop that dealt with them. Investigators say a file is open."), 2);
        Notice.Post(p.Name + Tr.T(" gave Security your name."),
            who + Pron.Fill(p, Tr.T(" was questioned in Security holding and told them ") + list + Tr.T(". It's on your file now, and inspections come sooner.")),
            Notice.Bad);
        Gunpoint.SentenceWarning();
    }

    // Debug: sellout <name> [talk|quiet]
    public static string Debug(string rest)
    {
        string[] a = (rest ?? "").Trim().Split(' ');
        Person p = null;
        foreach (Person q in People.State.All.Values)
        {
            if (q != null && q.Name != null && q.Name.IndexOf(a[0], StringComparison.OrdinalIgnoreCase) >= 0)
            {
                p = q;
                break;
            }
        }

        if (p == null)
        {
            return "no such person";
        }

        if (!Dirty(p))
        {
            p.DealtContra = 120;
            p.BoughtHot = 80;
        }

        string s = p.Name + ": dealt " + p.DealtContra + ", bought " + p.BoughtHot + ", held up " + p.HeldUp + ", trust " + p.GoodTrades + ", grudge " + p.Grudge + ", chance " + Chance(p) + "%";
        int before = PlayerStore.Instance.secData.GetTotalCrimeValue();
        Question(p, a.Length < 2 ? Rng.Next(100) < Chance(p) : a[1] == "talk");
        return s + " -> record " + before + " -> " + PlayerStore.Instance.secData.GetTotalCrimeValue();
    }
}
