using System;
using System.Collections.Generic;
using Newtonsoft.Json;

// A paper slip on the counter, the same kind the game hands you after a
// report: proof of money that changed hands. Double-click it to read it.
//
// Until 102-Rev2 the game saved every inventory but the front counter, where
// slips land, and it saves each morning right after the morning's slips are
// handed out (the bulletin, a citation, debts collected overnight). Loading
// that save lost them. So today's slips are kept in the mod's save, and a
// load puts back whichever didn't come back with it (1.0.93, 1.0.108).
public static class Slip
{
    public class Kept
    {
        public int Day;
        public string Title;
        public string Body;
    }

    private const string SaveKey = "MoreConsequences.Slips";
    private static List<Kept> today = new List<Kept>();

    public static void Give(string title, string body)
    {
        if (Place(title, body))
        {
            int day = Day();
            today.RemoveAll(k => k.Day != day);
            today.Add(new Kept { Day = day, Title = title, Body = body });
        }
    }

    // Slips from the same day join while the first is still on the counter:
    // one paper with a heading per part, so there's nothing to switch between
    // (the game shows one slip at a time).
    private static GameItem open;
    private static int openDay = -1;
    private static readonly List<Kept> openParts = new List<Kept>();

    private static bool Place(string title, string body)
    {
        return ModSafety.TryGet("Slip.Give", () =>
        {
            PlayerStore store = PlayerStore.Instance;
            if (store == null)
            {
                return false;
            }

            int day = Day();
            if (open != null && openDay == day && OnCounter(open))
            {
                openParts.Add(new Kept { Day = day, Title = title, Body = body });
                Write(open);
                return true;
            }

            GameItem slip = ModHelper.SpawnItem("slip");
            if (slip == null)
            {
                return false;
            }

            openParts.Clear();
            openParts.Add(new Kept { Day = day, Title = title, Body = body });
            Write(slip);
            store.AddDirectSellingItemToTable(slip, true);
            open = slip;
            openDay = day;
            return true;
        }, false);
    }

    private static bool OnCounter(GameItem item)
    {
        EmporiumEntry e = EmporiumEntry.Instance;
        return item != null && e != null && e.frontInvinvElement != null && e.frontInvinvElement.childItems.Contains(item);
    }

    private static void Write(GameItem slip)
    {
        string title = openParts[0].Title;
        string body = openParts[0].Body;
        if (openParts.Count > 1)
        {
            title = Tr.T("Today's papers");
            string stamp = Dated("");
            List<string> parts = new List<string>();
            foreach (Kept k in openParts)
            {
                string b = k.Body ?? "";
                if (stamp.Length > 0 && b.StartsWith(stamp, StringComparison.Ordinal))
                {
                    b = b.Substring(stamp.Length);
                }

                parts.Add(k.Title.ToUpperInvariant() + "\n" + b);
            }

            body = stamp + string.Join("\n\n", parts.ToArray());
        }

        slip.ModifyTag("SLIP_TITLE", s => s.Enable().SetString(title), false);
        slip.ModifyTag("SLIP_BODY", s => s.Enable().SetString(body), false);
    }

    private static int Day()
    {
        StoreStation station = StoreStation.Instance;
        return station != null ? station.dayCounter : -1;
    }

    public static bool HasToday(string title)
    {
        int day = Day();
        return today.Exists(k => k.Day == day && k.Title == title);
    }

    public static void Save(Dictionary<string, string> modData)
    {
        int day = Day();
        today.RemoveAll(k => k.Day != day);
        modData[SaveKey] = JsonConvert.SerializeObject(today);
    }

    // After a load: put back today's slips that didn't come back with it.
    public static void Load(Dictionary<string, string> modData)
    {
        Reset();
        string json;
        List<Kept> saved = modData.TryGetValue(SaveKey, out json) && !string.IsNullOrEmpty(json)
            ? JsonConvert.DeserializeObject<List<Kept>>(json)
            : null;
        if (saved == null)
        {
            return;
        }

        // Only what isn't already here: a slip moved to the inventory was
        // always saved with it, and since 102-Rev2 the game saves the counter
        // too, so putting everything back doubled them (1.0.108).
        List<GameItem> held = Held();
        int day = Day();
        foreach (Kept k in saved)
        {
            if (k == null || k.Day != day)
            {
                continue;
            }

            GameItem found = held.Find(g => Says(g, k));
            if (found != null)
            {
                today.Add(k);
                if (OnCounter(found))
                {
                    // Later slips today join it, as before the load.
                    open = found;
                    openDay = day;
                    if (!openParts.Exists(o => o.Title == k.Title && o.Body == k.Body))
                    {
                        openParts.Add(k);
                    }
                }
            }
            else if (Place(k.Title, k.Body))
            {
                today.Add(k);
            }
        }
    }

    // Throw away a kind of slip from earlier days, wherever it was left (the
    // counter, the inventory, a shelf): a day's order means nothing the next
    // day. On a slip that joined several papers only that part goes.
    // body: a phrase only that kind of slip has.
    public static int RemoveOld(string title, string body)
    {
        int day = Day(), gone = 0;
        string head = title.ToUpperInvariant() + "\n";
        foreach (GameItem g in Held())
        {
            string t = Tag(g, "SLIP_TITLE"), b = Tag(g, "SLIP_BODY");
            if (b == null || b.IndexOf(body, StringComparison.Ordinal) < 0 || b.StartsWith(DayLabel(day) + "\n", StringComparison.Ordinal)
                || b.StartsWith(Tr.T("Day ") + day + "\n", StringComparison.Ordinal)) // slips written before 1.3.2
            {
                continue;
            }

            int at = b.IndexOf(head, StringComparison.Ordinal);
            if (t == title || at < 0)
            {
                ModSafety.Try("Slip.RemoveOld", () => g.Destroy());
                gone++;
                continue;
            }

            // Its part runs to the next part's heading (or the end).
            int next = NextHeading(b, at + head.Length);
            string rest = (b.Substring(0, at) + (next < 0 ? "" : b.Substring(next))).TrimEnd('\n');
            ModSafety.Try("Slip.RemoveOld", () => g.ModifyTag("SLIP_BODY", x => x.Enable().SetString(rest), false));
            gone++;
        }

        if (gone > 0)
        {
            today.RemoveAll(k => k.Title == title && k.Day != day);
        }

        return gone;
    }

    // Where the next "HEADING\n" line of a joined slip starts, or -1.
    private static int NextHeading(string b, int from)
    {
        int i = from;
        while ((i = b.IndexOf("\n\n", i, StringComparison.Ordinal)) >= 0)
        {
            int start = i + 2, end = b.IndexOf('\n', start);
            if (end > start)
            {
                string line = b.Substring(start, end - start);
                if (line.Length > 1 && line == line.ToUpperInvariant() && line != line.ToLowerInvariant())
                {
                    return start;
                }
            }

            i = start;
        }

        return -1;
    }

    private static string Tag(GameItem g, string tag)
    {
        string v = null;
        ModSafety.Try("Slip.Tag", () => v = g.IsTag(tag) ? g.GetTagReadonly(tag).GetString() : null);
        return v;
    }

    private static List<GameItem> Held()
    {
        List<GameItem> all = null;
        ModSafety.Try("Slip.Held", () => all = EmporiumEntry.Instance != null ? EmporiumEntry.Instance.GetAllItems() : null);
        return (all ?? new List<GameItem>()).FindAll(g => g != null && g.identifier == "slip");
    }

    // This slip (alone, or joined into today's papers) carries that part.
    private static bool Says(GameItem slip, Kept k)
    {
        string text = null;
        ModSafety.Try("Slip.Says", () => text = slip.IsTag("SLIP_BODY") ? slip.GetTagReadonly("SLIP_BODY").GetString() : null);
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(k.Body))
        {
            return false;
        }

        string stamp = Dated("");
        string body = stamp.Length > 0 && k.Body.StartsWith(stamp, StringComparison.Ordinal) ? k.Body.Substring(stamp.Length) : k.Body;
        return text.Contains(body);
    }

    public static void Reset()
    {
        today = new List<Kept>();
        open = null;
        openDay = -1;
        openParts.Clear();
    }

    public static string DayLabel(int day)
    {
        return string.Format(Tr.T("Day {0}"), day);
    }

    // "Day 26" style stamp for the slip body.
    public static string Dated(string body)
    {
        StoreStation station = StoreStation.Instance;
        return (station != null ? DayLabel(station.dayCounter) + "\n\n" : "") + body;
    }
}
