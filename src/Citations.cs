using System;
using System.Collections.Generic;
using System.Linq;

// Citations (1.0.72).
//
// The game adds to your Security file silently: you only see the total on
// the file. Now every night that something was added, a citation slip lands
// on the counter listing what went on the file that day, crime by crime.
// Three or more offences in one day and Security fines you on the spot: a
// fifth of what was added (25 to 200 credits) comes out of the till, and the
// same amount comes off the file. Paid or not, you see what they have.
public static class Citations
{
    private struct Entry
    {
        public string Crime;
        public int Amount;
    }

    private static readonly List<Entry> Today = new List<Entry>();
    private static bool _fining;

    public static void Record(string crime, int amount)
    {
        if (_fining || amount <= 0 || string.IsNullOrEmpty(crime))
        {
            return;
        }

        Today.Add(new Entry { Crime = crime, Amount = amount });
    }

    public static void Reset()
    {
        Today.Clear();
    }

    public static void OnDayStart()
    {
        if (Today.Count == 0)
        {
            return;
        }

        PlayerStore store = PlayerStore.Instance;
        SecData sec = store != null ? store.secData : null;
        List<Entry> entries = new List<Entry>(Today);
        Today.Clear();
        if (sec == null || !Features.Enabled("citations"))
        {
            return;
        }

        int offences = entries.Count;
        int total = entries.Sum(e => e.Amount);
        List<string> lines = new List<string>();
        int cases = 0;
        int pending = MorgueHold.Enabled() ? MorgueHold.PendingCharge(out cases) : 0;
        foreach (var g in entries.GroupBy(e => e.Crime).OrderByDescending(g => g.Sum(e => e.Amount)))
        {
            int n = g.Count();
            lines.Add("- " + sec.GetCrimeString(g.Key) + ": " + g.Sum(e => e.Amount) + "₵" + (n > 1 ? " (x" + n + ")" : "")
                + (g.Key == "MANSLAUGHTER" && pending > 0 ? Tr.T(", awaiting autopsy") : ""));
        }

        string body = Tr.T("Added to your Security file yesterday:") + "\n" + string.Join("\n", lines.ToArray()) + "\n\n" + Tr.T("Total: ") + total + "₵.";
        if (offences >= 3)
        {
            int fine = Math.Max(25, Math.Min(200, total / 5));
            int paid = Math.Max(0, Math.Min(fine, store.playerCash));
            if (paid > 0)
            {
                store.ModCash(-paid);
                RunTally.Inc("fines", paid);
                Settle(sec, entries, paid);
                body += "\n\n" + Tr.T("Three or more offences in one day: fined ") + paid + Tr.T("₵, taken from the till. The same amount comes off your file.");
                if (paid >= 100)
                {
                    News.Add(Tr.T("Corridor shop fined"), Tr.T("Security fined a Lower Levels shop ") + paid + Tr.T(" credits on the spot after several offences in a single day."), 2);
                }

                Notice.Log(Tr.T("Security fined you ") + paid + Tr.T("₵ for yesterday's offences. See the citation on the counter."), Notice.Bad);
            }
            else
            {
                body += "\n\n" + Tr.T("Three or more offences in one day. You couldn't pay the fine, so nothing comes off your file.");
            }
        }

        RunTally.Inc("citations");
        Slip.Give(Tr.T("Security citation"), Slip.Dated(body));
    }

    // The fine comes off the crimes it was for, largest first.
    private static void Settle(SecData sec, List<Entry> entries, int amount)
    {
        _fining = true;
        try
        {
            foreach (var g in entries.GroupBy(e => e.Crime).OrderByDescending(g => g.Sum(e => e.Amount)))
            {
                if (amount <= 0)
                {
                    break;
                }

                int i = sec.crimeTypes.IndexOf(g.Key);
                if (i < 0)
                {
                    continue;
                }

                int take = Math.Min(amount, Math.Min(g.Sum(e => e.Amount), sec.crimeAmount[i]));
                sec.crimeAmount[i] -= take;
                amount -= take;
            }
        }
        finally
        {
            _fining = false;
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(SecData), "CommitCrime")]
public static class CitationsCrimePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(SecData __instance, string crimeID, out int __state)
    {
        int before = 0;
        ModSafety.Try("CitationsCrimePatch.Prefix", () =>
        {
            int i = __instance.crimeTypes.IndexOf(crimeID);
            before = i >= 0 ? __instance.crimeAmount[i] : 0;
        });
        __state = before;
    }

    public static void Postfix(SecData __instance, string crimeID, int __state)
    {
        ModSafety.Try("CitationsCrimePatch.Postfix", () =>
        {
            int i = __instance.crimeTypes.IndexOf(crimeID);
            if (i >= 0)
            {
                Citations.Record(crimeID, __instance.crimeAmount[i] - __state);
            }
        });
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class CitationsDayPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("Citations.OnDayStart", Citations.OnDayStart);
    }
}
