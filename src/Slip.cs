using System;
using System.Collections.Generic;
using Newtonsoft.Json;

// A paper slip on the counter, the same kind the game hands you after a
// report: proof of money that changed hands. Double-click it to read it.
//
// The game saves every inventory but the front counter, where slips land, and
// it saves each morning right after the morning's slips are handed out (the
// bulletin, a citation, debts collected overnight). Loading that save lost
// them. So today's slips are kept in the mod's save, and a load puts them
// back on the counter (1.0.93).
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

    // After a load the counter is empty: put today's slips back.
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

        int day = Day();
        foreach (Kept k in saved)
        {
            if (k != null && k.Day == day && Place(k.Title, k.Body))
            {
                today.Add(k);
            }
        }
    }

    public static void Reset()
    {
        today = new List<Kept>();
        open = null;
        openDay = -1;
        openParts.Clear();
    }

    // "Day 26" style stamp for the slip body.
    public static string Dated(string body)
    {
        StoreStation station = StoreStation.Instance;
        return (station != null ? Tr.T("Day ") + station.dayCounter + "\n\n" : "") + body;
    }
}
