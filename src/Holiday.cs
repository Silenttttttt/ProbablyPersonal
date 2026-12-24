using System;
using System.Collections.Generic;

// The holidays on the station (1.0.104), with the game's 102-Rev2 Christmas.
// Santa (Georgio) collects for the poor of the Lower Levels and pays you in
// gifts. What you gave gets talked about: generous, a token, nothing, or
// goods with false labels (the drive's sorters find what you passed off as
// something it isn't, and the people who got it know where it came from).
// During the season people talk about the holidays, and about your shop's
// decorations if you put some up.
public static class Holiday
{
    private static int _fakes;

    private static readonly string[] Season = Tr.L(new[] {
        "Lights in the corridor again. Somebody always steals the red ones.",
        "My kid asked what we're getting this year. I said air. Air is a gift down here.",
        "The station feels almost kind this time of year. Almost.",
        "Did you see the old man in the red suit going door to door? Strangest thing."
    });

    private static readonly string[] Decorated = Tr.L(new[] {
        "Look at you, all lit up. It's nice. Feels like somebody cares down here.",
        "The lights are a nice touch. First shop on this level that looks like it's waiting for someone.",
        "You decorated! My little one would love this."
    });

    private static readonly string[] Generous = Tr.L(new[] {
        "The holiday drive: half of it came from your shop, they say. My neighbour got medicine out of it.",
        "People on my deck say you gave a lot to the holiday drive. That gets remembered down here.",
        "Santa told everyone your shop gave the most. Thank you. I mean it."
    });

    private static readonly string[] Token = Tr.L(new[] {
        "Heard you gave something to the holiday drive. Every bit counts down here.",
        "You put something in Santa's sack, they say. Kind of you."
    });

    private static readonly string[] Nothing = Tr.L(new[] {
        "Santa came by your shop too, didn't he? Folks say he left with empty hands.",
        "Nothing for the holiday drive? Times are hard, I know. For everyone."
    });

    private static readonly string[] Dishonest = Tr.L(new[] {
        "The holiday drive handed out things with false labels. From your shop, people say. For the poor, at Christmas.",
        "My cousin got something from the drive that wasn't what it said it was. Your name came up.",
        "Passing off junk on the poor at Christmas. People won't forget that one."
    });

    private static bool Lower(Person p)
    {
        return p != null && p.Faction == StoreClient.FACTION_LOWER;
    }

    public static void OnArrived()
    {
        _fakes = 0;
    }

    // Before the game exposes an item's hidden labels: was any of them false?
    public static void OnDonated(GameItem item)
    {
        if (item == null)
        {
            return;
        }

        List<GameItem> all = item.FindAllChildItems() ?? new List<GameItem>();
        all.Add(item);
        foreach (GameItem g in all)
        {
            if (g == null || g.itemFeatures == null)
            {
                continue;
            }

            foreach (ItemFeature f in g.itemFeatures)
            {
                if (f == null || f.isDisabled || f.IsExposed())
                {
                    continue;
                }

                bool hidden = f.useCondition ? f.realCondition != null && f.fakeCondition != null && !f.IsFeatureMatch() : f.isExposable && !f.IsFeatureMatch();
                if (hidden)
                {
                    _fakes++;
                    return;
                }
            }
        }
    }

    public static void OnFinished(int value)
    {
        PeopleState s = People.State;
        if (s == null)
        {
            return;
        }

        s.XmasGiven = Math.Max(0, value);
        s.XmasFakes = _fakes;
        s.XmasDay = People.Today();
        if (_fakes > 0)
        {
            Rep.Mod(StoreClient.FACTION_LOWER, -2 * Math.Min(3, _fakes));
            News.Add(Tr.T("Bad goods in the holiday drive"), Tr.T("Families on the Lower Levels say some of what the holiday drive handed out was not what its label said. One shop's donations are being talked about."), 3);
            Notice.Log(Tr.T("Santa's sorters found false labels on what you donated. The Lower Levels will hear where it came from."), Notice.Bad);
        }
        else if (value >= 400)
        {
            News.Add(Tr.T("Holiday drive reaches the Lower Levels"), Tr.T("A man in a red suit handed out food and medicine on the lower decks. Most of it, residents say, came from a single shop."), 3);
            Notice.Log(Tr.T("What you gave to Santa's drive is being talked about on the Lower Levels."), Notice.Good);
        }
    }

    // What a customer might say about the holidays: (weight, lines).
    public static List<KeyValuePair<int, string[]>> Talk(Person p)
    {
        List<KeyValuePair<int, string[]>> o = new List<KeyValuePair<int, string[]>>();
        PeopleState s = People.State;
        if (!Features.Enabled("holiday") || s == null)
        {
            return o;
        }

        bool lower = Lower(p);
        if (s.XmasDay >= 0 && People.Today() - s.XmasDay <= 10)
        {
            if (s.XmasFakes > 0)
            {
                o.Add(new KeyValuePair<int, string[]>(lower ? 45 : 20, Dishonest));
            }
            else if (s.XmasGiven >= 150)
            {
                o.Add(new KeyValuePair<int, string[]>(lower ? 30 : 15, Generous));
            }
            else if (s.XmasGiven > 0)
            {
                o.Add(new KeyValuePair<int, string[]>(10, Token));
            }
            else if (lower)
            {
                o.Add(new KeyValuePair<int, string[]>(20, Nothing));
            }
        }

        bool season = false;
        ModSafety.Try("Holiday.Season", () => season = XmasHelper.IsSeason());
        if (season)
        {
            o.Add(new KeyValuePair<int, string[]>(8, Season));
            if (DecoratedNow())
            {
                o.Add(new KeyValuePair<int, string[]>(14, Decorated));
            }
        }

        return o;
    }

    private static bool DecoratedNow()
    {
        foreach (StoreDecorationHelper.Slot slot in StoreDecorationHelper.Slots)
        {
            StoreDecorationDefinition d = StoreDecorationHelper.GetActive(slot.id);
            if (d != null && d.theme == StoreDecorationHelper.THEME_XMAS)
            {
                return true;
            }
        }

        return false;
    }
}

[HarmonyLib.HarmonyPatch(typeof(XmasHelper), "OnSantaArrived")]
public static class HolidayArrivedPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("Holiday.OnArrived", Holiday.OnArrived);
    }
}

[HarmonyLib.HarmonyPatch(typeof(XmasHelper), "TakeDonation")]
public static class HolidayDonationPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(GameItem item)
    {
        ModSafety.Try("Holiday.OnDonated", () => Holiday.OnDonated(item));
    }
}

[HarmonyLib.HarmonyPatch(typeof(XmasHelper), "OnSantaDonationsFinished")]
public static class HolidayFinishedPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(int donatedValue)
    {
        ModSafety.Try("Holiday.OnFinished", () => Holiday.OnFinished(donatedValue));
    }
}
