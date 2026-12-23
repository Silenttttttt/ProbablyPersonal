using System.Linq;
using System;
using System.Collections.Generic;

// Augs as an infection that takes over real people.
//
// When the game turns a queued customer into a disguised aug, the person
// behind that customer is taken over: from then on they are an aug. They walk
// in wearing their own face with the green aug implant by the ear the game uses, and
// the game's aug systems (tells, scanner, threatening, shooting) apply to them.
//
// Each morning it spreads along the people the infected know: family and
// partners most, friends and crew less, anyone else they know a little, and
// sometimes it jumps to someone with no tie at all (another tree). The longer
// someone has been taken, the stronger they are. An infected person who is
// dead or in holding spreads nothing. One you let walk out spreads harder for
// a few days.
//
// The player never sees a list. The information dealer and Wild pass on who
// has been "acting strange" (mostly right, sometimes not), and the paper
// notices when it grows. Story characters are never taken.
public static class Infection
{
    private static readonly Random Rng = ModRandom.New();

    // Aug visits this mod adds (a taken person walking in) on top of the
    // game's own. Letting one walk out raises the game's aug presence by half
    // the usual amount: the infection matters without doubling how fast the
    // run ends for a player who has not learned the tells yet.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, object> MadeByUs =
        new System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, object>();

    public static bool IsOurs(StoreClient c)
    {
        object mark;
        return c != null && MadeByUs.TryGetValue(c, out mark);
    }

    // A hidden takeover looks human to Security's field check: their verdict
    // at the counter is manslaughter, and the morgue autopsy finds the
    // implants days later. Unless you can prove it then and there: you
    // scanned them, or an Aug Scanner in your shop backs your word.
    public static bool GoesToMorgue(StoreClient c)
    {
        return IsOurs(c) && FieldScanUnsure(c);
    }

    // A clean field scan proves nothing while takeovers walk around: Security
    // can't tell a person from a hidden aug at the counter, so it says so for
    // everyone, and the morgue rules. Certain only with a real scan (yours
    // before the shot, or your own scanner on the body), or for the game's
    // visibly augmented augs.
    public static bool FieldScanUnsure(StoreClient c)
    {
        return c != null && !c.isAugScanned && !(c.isAug && !IsOurs(c)) && Active() && !OwnsScanner() && Features.On("MorgueVerdictPatch");
    }

    // A taken person wears their own face with the implant chip showing:
    // anyone looking (you, Security, their family) can see it, even though
    // only the morgue can prove it (1.0.101).
    public static bool ChipShowing(StoreClient c)
    {
        return c != null && !string.IsNullOrEmpty(c.spriteName) && c.spriteName.EndsWith("_aug", StringComparison.Ordinal);
    }

    public static int AutopsyDay()
    {
        return People.Today() + 2 + Rng.Next(4);
    }

    public static bool OwnsScanner()
    {
        bool owns = false;
        ModSafety.Try("Infection.OwnsScanner", () => owns = ScannerCount() > 0);
        return owns;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static int ScannerCount()
    {
        return EmporiumEntry.Instance != null ? EmporiumEntry.Instance.GetAllOwnedItemsByTag("AUG_SCANNER_TAG").Count : 0;
    }

    // Augs only exist once the game has introduced them and handed you the
    // shotgun, and stop when Security declares the all-clear. A shotgun Security
    // is holding for now still counts: the augs don't leave because it's gone.
    public static bool Active()
    {
        PlayerStore store = PlayerStore.Instance;
        return store != null && store.isAugIntroduced && (store.isShootingUnlocked || Confiscation.State.Confiscated) && !store.isAugEnded;
    }

    public static bool Taken(Person p)
    {
        return p != null && p.AugDay >= 0 && p.Fate == People.Alive;
    }

    private static bool Eligible(Person p)
    {
        // Only people who have been to your shop at least once: anyone else
        // is a takeover you could never find.
        return p != null && !People.Protected(p) && p.Fate == People.Alive && p.AugDay < 0 && p.Visits > 0 && !Character(p);
    }

    // Someone the game draws with a portrait of their own (the Merchant, the
    // cartel's handler, the courier...): a scheduled character, not a face
    // from the crowd. Taking them over sent the Sunday Merchant in early,
    // twitching like an aug, and shooting him was manslaughter (1.0.95).
    // Older saves can have such a character filed with a crowd face, so the
    // recurring visits themselves count too.
    private static readonly HashSet<string> Scheduled = new HashSet<string>
    {
        "merchant", "shadyMerchant", "cartelIntro", "cartelSec", "cartelSecSnitched", "cartelHandlerCheckin", "cartelHandlerWeekly"
    };

    public static bool Character(Person p)
    {
        if (p == null)
        {
            return false;
        }

        if (!string.IsNullOrEmpty(p.Sprite) && p.Sprite.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9') == p.Sprite)
        {
            return true;
        }

        if (!string.IsNullOrEmpty(p.Archetype) && Scheduled.Contains(p.Archetype))
        {
            return true;
        }

        string id = p.Id ?? "";
        foreach (string s in Scheduled)
        {
            if (id.StartsWith("g:" + s + "#", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    // A tracked customer is being queued with person p behind them.
    public static void OnAdmit(StoreClient c, Person p)
    {
        if (c == null || p == null || p.Unique || !Active())
        {
            return;
        }

        int today = People.Today();

        // The game picked this customer to be an aug: the person is taken.
        if (c.isAug && p.AugDay < 0 && !Character(p))
        {
            p.AugDay = today;
        }

        if (!Taken(p))
        {
            return;
        }

        if (!c.isAug)
        {
            int tier = Math.Min(3, 1 + (today - p.AugDay) / 7);
            AugHelper.MakeDisguisedAug(c, tier);
            object mark;
            if (!MadeByUs.TryGetValue(c, out mark))
            {
                MadeByUs.Add(c, new object());
            }
        }

        // Their own face, taken over.
        string augFace = Faces.AugKey(p.Sprite);
        if (augFace != null)
        {
            c.spriteName = augFace;
        }
        else if (!string.IsNullOrEmpty(p.Sprite))
        {
            c.spriteName = p.Sprite;
        }

        c.displayName = p.Name;
        c.realName = p.Name;
        AddTell(c, p);
        ModSafety.Try("Teach.takeover", () => FieldManualHelper.Teach("takeover", Tr.T("Something about ") + p.Name + Tr.T(" is off today.")));
    }

    // Killed in the store. Whether the people close to them blame you depends
    // on whether anyone could see it was no longer them.
    public static void OnAugShot(StoreClient c, Person p, bool survived)
    {
        if (p == null || survived)
        {
            return;
        }

        int today = People.Today();
        bool wasTaken = p.AugDay >= 0;
        p.AugDay = Math.Max(p.AugDay, today);
        p.Fate = People.Dead;
        p.FateDay = today;
        People.Record(today, p, c, "killed", false);

        // Did the people who knew them see it too? The game's own augs are
        // visibly augmented, so anyone can tell. A hidden takeover only shows
        // in the tells: the longer someone has been taken, the more people
        // around them noticed it too (50% on the first day, +8% a day, up to
        // 90%). The game's Aug Scanner, if you have one, settles it outright.
        int days = wasTaken ? Math.Max(0, today - p.AugDay) : 0;
        bool hidden = IsOurs(c);
        bool morgue = GoesToMorgue(c);
        bool exposed = c.isAugScanned || !hidden || ChipShowing(c) || Rng.Next(100) < Math.Min(90, 50 + 8 * days);
        // One less aug on the station, whatever Security rules today: the
        // presence drops now, not when the morgue reports.
        if (hidden && !p.AugDropped && PlayerStore.Instance != null)
        {
            p.AugDropped = true;
            PlayerStore.Instance.augPresence = Math.Max(0, PlayerStore.Instance.augPresence - Difficulty.Rules.augKillPresenceDrop);
        }

        if (morgue)
        {
            // Security ruled it manslaughter; the autopsy settles it.
            p.AugMorgue = true;
            // With the chip in plain sight the morgue only has to confirm it.
            // (checked in the night step, before the day turns: today = tomorrow's report)
            p.AugTruthDay = ChipShowing(c) ? today : today + 2 + Rng.Next(4);
            if (exposed)
            {
                // The people who knew them saw the change: they don't blame
                // you, but nothing is proven yet.
                foreach (Link link in p.Links ?? new List<Link>())
                {
                    Person q;
                    if (People.State.All.TryGetValue(link.To, out q) && q.Fate == People.Alive && (link.Kind == "family" || link.Kind == "partner" || link.Kind == "friend"))
                    {
                        q.GoodTrades += 1;
                    }
                }

                Notice.Log(Tr.T("The people who knew ") + p.Name + Pron.Fill(p, Tr.T(" aren't angry with you. They say {they} hadn't been right for a while.")), Notice.Neutral);
            }
            else
            {
                Kin.OnFate(p, "killed");
            }

            return;
        }

        if (exposed)
        {
            // The family learns the truth: grief, not a grudge.
            foreach (Link link in p.Links ?? new List<Link>())
            {
                Person q;
                if (People.State.All.TryGetValue(link.To, out q) && q.Fate == People.Alive && (link.Kind == "family" || link.Kind == "partner" || link.Kind == "friend"))
                {
                    q.GoodTrades += 2;
                }
            }

            Rep.Mod(p.Faction ?? "FACTION_LOWER_LEVEL", 1, false);
            int gone = wasTaken ? Math.Max(1, today - p.AugDay) : 0;
            News.Add(Tr.T("Aug put down at corridor shop"), Tr.T("A Lower Levels shopkeeper shot an aug wearing the face of ") + p.Name + Tr.T(". The family says the real ") + p.Name + Tr.T(" had been gone for ") + (gone == 0 ? Tr.T("a while") : gone == 1 ? Tr.T("a day") : gone + Tr.T(" days")) + Pron.Fill(p, Tr.T(". \"Whatever came home was not {them}.\"")), 3);
            Notice.Log(p.Name + Pron.Fill(p, Tr.T(" was an aug, and the people who knew {them} ")) + (c.isAugScanned ? Tr.T("saw the scan.") : hidden ? Tr.T("had already noticed the change, and the implants confirmed it.") : Tr.T("could see what it was.")) + Tr.T(" They are grieving, not angry with you."), Notice.Good);
            return;
        }

        // Nobody could tell: to them, you shot their family. Not for good:
        // the body goes to the morgue, and the implants are found there.
        Kin.OnFate(p, "killed");
        p.AugTruthDay = today + 2 + Rng.Next(4);
        Notice.Log(Tr.T("Nobody outside your store saw what ") + p.Name + Tr.T(" had become. To the people who knew ") + Pron.Fill(p, "{them}") + Tr.T(", you shot an innocent. If they come to you, you can tell them what it was. An Aug Scanner proves it on the spot."), Notice.Bad);
    }

    // The truth about a taken person you shot comes out: the people who
    // blamed you learn it was no longer them.
    public static void RevealTruth(Person dead, bool toldByYou)
    {
        if (dead == null || dead.AugTruthDay < 0)
        {
            return;
        }

        // A family that believes you doesn't clear you with Security: the
        // autopsy date stands until the morgue reports.
        bool autopsy = !toldByYou && dead.AugMorgue;
        if (!(toldByYou && dead.AugMorgue))
        {
            dead.AugTruthDay = -1;
        }

        string killed = "you killed " + dead.Name;
        List<string> eased = new List<string>();
        foreach (Person q in People.State.All.Values)
        {
            if (q.Fate != People.Alive)
            {
                continue;
            }

            bool blood = q.BloodFor == dead.Name;
            bool grudge = q.GrudgeWhy != null && q.GrudgeWhy.StartsWith(killed, StringComparison.Ordinal);
            if (!blood && !grudge)
            {
                continue;
            }

            if (blood)
            {
                q.BloodFor = null;
                q.BloodDay = -1;
                q.Settled = true;
                q.MournUntil = -1;
                q.ReckonStance = null;
            }

            if (grudge)
            {
                q.Grudge = false;
                q.GrudgeWhy = null;
            }

            q.GoodTrades += 1;
            eased.Add(q.Name);
        }

        PlayerStore store = PlayerStore.Instance;
        bool withdrawn = false;
        if (dead.AugCharged > 0 && store != null && store.secData != null)
        {
            int i = store.secData.crimeTypes.IndexOf("MANSLAUGHTER");
            if (i >= 0)
            {
                store.secData.crimeAmount[i] = Math.Max(0, store.secData.crimeAmount[i] - dead.AugCharged);
                withdrawn = true;
            }

            dead.AugCharged = 0;
        }

        string cleared = "";
        if (autopsy)
        {
            dead.AugMorgue = false;
            cleared = ClearedByAutopsy(dead);
        }

        if (!toldByYou)
        {
            News.Add(Tr.T("Corridor shooting victim was an aug"), Tr.T("The morgue found aug implants in ") + dead.Name + Tr.T(", shot at a Lower Levels shop last week. The family says ") + Pron.Fill(dead, Tr.T("{they} had not been right for a while.")), 3);
        }

        Notice.Log((toldByYou ? Tr.T("They believed you: ") : Tr.T("The morgue found the implants: ")) + dead.Name + Pron.Fill(dead, Tr.T(" was an aug when you shot {them}."))
            + (eased.Count > 0 ? " " + string.Join(", ", eased.ToArray()) + Tr.T(" no longer blame you.") : "")
            + (withdrawn ? Tr.T(" Security dropped the manslaughter statements.") : "") + cleared, Notice.Good);
    }

    // The autopsy clears you with Security: the manslaughter charge goes,
    // the standing the killing cost you comes back, the aug bounty is paid,
    // and a confiscated shotgun is returned. Returns the notice's tail.
    private static string ClearedByAutopsy(Person dead)
    {
        string tail = "";
        ModSafety.Try("Infection.ClearedByAutopsy", () =>
        {
            PlayerStore store = PlayerStore.Instance;
            if (store == null)
            {
                return;
            }

            // The witness's statement goes with the charge.
            Witnesses.CloseKill(dead.AugSecCharge);
            if (dead.AugSecCharge > 0 && store.secData != null)
            {
                int i = store.secData.crimeTypes.IndexOf("MANSLAUGHTER");
                if (i >= 0)
                {
                    store.secData.crimeAmount[i] = Math.Max(0, store.secData.crimeAmount[i] - dead.AugSecCharge);
                }
            }

            dead.AugSecCharge = 0;
            Confiscation.ForgetKill(dead.FateDay);
            RunTally.Inc("autopsy_cleared");
            int bounty = Bounty();
            store.ModCash(bounty);
            UndoKillStanding();
            if (!dead.AugDropped)
            {
                dead.AugDropped = true;
                store.augPresence = Math.Max(0, store.augPresence - Difficulty.Rules.augKillPresenceDrop);
            }
            tail = Tr.T(" Security dropped the manslaughter charge and paid the aug bounty: +") + bounty + "₵."
                + (Confiscation.State.Confiscated ? Tr.T(" An officer is bringing your shotgun back.") : "");
            if (Confiscation.State.Confiscated)
            {
                Confiscation.ClearedByAutopsy();
            }
        });
        return tail;
    }

    // The game's own aug bounty (AugHelper.OnGoodKill), without the slip.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static int Bounty()
    {
        int days = StoreStation.Instance.dayCounter - PlayerStore.GetAugIntroducedDay();
        int amount = Math.Max(100, Math.Min(250, 100 + days));
        amount = StartingPerkContent.HandleReportRewardConvict(amount);
        amount = StartingPerkContent.HandleReportRewardModelCitizen(amount);
        if (StartingPerk.IsAugMenace())
        {
            amount = (int)Math.Round(amount * 1.25);
        }

        RunStats.OnAugShot();
        return amount;
    }

    // What the game's manslaughter verdict took (AugHelper.CleanupKill), given back.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void UndoKillStanding()
    {
        StoreReputation.ModRevReputation(10);
        StoreReputation.ModBMReputation(10);
        // A Lower Levels gain also pays Wild favor in the game; the verdict's
        // loss took none, so giving it back must not either.
        int favor = PlayerStore.Instance.wildFavor;
        StoreReputation.ModLLReputation(15);
        PlayerStore.Instance.wildFavor = favor;
        StoreReputation.ModSecReputation(15);
    }

    // Saves from before 1.0.42: a taken person shot unseen stayed an
    // innocent for good. Anyone still blamed for one gets the morgue too.
    public static void OnLoaded()
    {
        int today = People.Today();
        foreach (Person p in People.State.All.Values)
        {
            // Saves where a character was taken over get them back.
            if (Taken(p) && Character(p))
            {
                p.AugDay = -1;
                continue;
            }

            if (p.Fate != People.Dead || p.AugDay < 0 || p.AugTruthDay >= 0)
            {
                continue;
            }

            string killed = "you killed " + p.Name;
            bool blamed = People.State.All.Values.Any(q => q.Fate == People.Alive
                && (q.BloodFor == p.Name || (q.GrudgeWhy != null && q.GrudgeWhy.StartsWith(killed, StringComparison.Ordinal))));
            if (blamed)
            {
                p.AugTruthDay = Math.Max(today + 1, p.FateDay + 2 + Rng.Next(4));
            }
        }
    }

    // Each morning: truths whose day has come.
    public static void RevealDue()
    {
        int today = People.Today();
        foreach (Person p in new List<Person>(People.State.All.Values))
        {
            if (p.AugTruthDay >= 0 && today >= p.AugTruthDay)
            {
                RevealTruth(p, false);
            }

            if (p.MorgueDay >= 0 && today >= p.MorgueDay)
            {
                p.MorgueDay = -1;
                p.MorgueCharge = 0;
                Notice.Log(Tr.T("The morgue finished with ") + p.Name + Pron.Fill(p, Tr.T(": no implants. {They} {were} exactly who {they} said. The manslaughter charge stands.")), Notice.Bad);
            }
        }
    }

    // Turned in: held, and spreading nothing, until Security lets them go.
    public static void OnAugReported(StoreClient c, Person p)
    {
        // Got away before Security arrived: still out there, still them.
        if (p == null || (AugReport.Client == c && !AugReport.Caught))
        {
            return;
        }

        int today = People.Today();
        p.AugDay = Math.Max(0, p.AugDay < 0 ? today : p.AugDay);
        p.Fate = People.Jailed;
        p.FateDay = today;
        p.ReleaseDay = today + 21;
        People.Record(today, p, c, "arrested", false);
        Notice.Log(p.Name + Pron.Fill(p, Tr.T(" is in Security holding as an aug. Whatever came in with {them} stays in the cell, for now.")), Notice.Good);
    }

    // What the thing wearing them says. Taken people get one line wrong about
    // the people in their life.
    public static void AddTell(StoreClient c, Person p)
    {
        if (c == null || c.mainDialogue == null || p == null || Rng.Next(100) >= 65)
        {
            return;
        }

        Dialogue last = c.mainDialogue;
        int guard = 0;
        while (last.nextDialogue != null && guard++ < 60)
        {
            last = last.nextDialogue;
        }

        if (last.choices != null && last.choices.Count > 0)
        {
            return;
        }

        string line = null;
        foreach (Link link in p.Links ?? new List<Link>())
        {
            Person q;
            if (!People.State.All.TryGetValue(link.To, out q))
            {
                continue;
            }

            string first = q.Name.IndexOf(' ') > 0 ? q.Name.Substring(0, q.Name.IndexOf(' ')) : q.Name;
            if (Taken(q))
            {
                string[] both =
                new[] {
                    Tr.T("You should meet ") + first + ". " + first + Tr.T(" is... better now. Like me."),
                    first + Tr.T(" and I talk every night now. We don't need words for it."),
                    first + Tr.T(" sends regards. ") + first + Tr.T(" is very happy. We are all very happy.")
                };
                line = both[Rng.Next(both.Length)];
                break;
            }

            if (link.Kind == "family" || link.Kind == "partner")
            {
                line = q.Fate == People.Dead
                    ? Tr.T("Have you seen ") + first + Tr.T("? No. That's right. ") + first + Tr.T(" is gone. I forget these things now.")
                    : (link.Kind == "partner" ? Tr.T("My partner, ") : Tr.T("My family, ")) + first + Tr.T("... asks why I don't sleep anymore. I don't need to.");
                break;
            }
        }

        if (line == null)
        {
            string[] generic =
            new[] {
                Tr.T("I used to come here, didn't I. I remember the shelves. I remember being... someone who wanted things."),
                Tr.T("Funny. My hands don't shake anymore."),
                Tr.T("Everyone on my deck is so tired. They'll feel better soon."),
                Tr.T("I don't need to sleep. Did you know you don't need to either?"),
                Tr.T("You have a nice shop. It would be nicer with fewer... worries."),
                Tr.T("The light in here is very bright. I can see everything now."),
                Tr.T("My name? It's on my card. Yes. That's my name."),
                Tr.T("I'm the same as before. Everybody keeps asking. I'm the same."),
                Tr.T("We should talk more. All of us. Together."),
                Tr.T("Food tastes of nothing now. It's very efficient."),
                Tr.T("Your eyes are tired. I could fix that."),
                Tr.T("I remember what I liked to buy. I'll buy it. That is what I'd do.")
            };
            line = generic[Rng.Next(generic.Length)];
        }

        last.NextDialogue().SetText(c.displayName, line);
    }

    // Shot, arrested, or let go: who they were matters to the spread.
    public static void OnLeftAlive(StoreClient c)
    {
        if (AugReport.Client == c && AugReport.Caught)
        {
            return;
        }

        Person p = People.Of(c);
        if (Taken(p))
        {
            p.AugBoostUntil = People.Today() + 3;
        }
    }

    private static int Chance(string kind)
    {
        switch (kind)
        {
            case "family":
            case "partner":
                return 20;
            case "friend":
            case "crew":
                return 12;
            case "follows":
            case "leads":
                return 10;
            default:
                return 4;
        }
    }

    public const int MaxTaken = 8;

    // The taken come to your shop: each day up to two who haven't been in
    // since they were taken (or in the last week) join the line.
    public static void BringTaken(StoreClientManager manager)
    {
        if (!Active() || manager == null)
        {
            return;
        }

        int today = People.Today();
        List<Person> due = People.State.All.Values
            .Where(p => Taken(p) && !string.IsNullOrEmpty(p.Archetype) && today - p.AugDay >= 1 && (p.LastDay < p.AugDay || today - p.LastDay >= 6))
            .OrderBy(p => p.AugDay).Take(2).ToList();
        foreach (Person p in due)
        {
            bool already = manager.clientStack.Any(q => q != null && q.identifier == p.Archetype && q.spriteName != null && (q.spriteName == p.Sprite || q.spriteName == Faces.AugKey(p.Sprite)));
            if (!already)
            {
                FakeTrade.Bring(p, false);
            }
        }
    }

    // How far the augs have spread is never shown as a number: the corridor
    // talks about it more and more (TalkPatch), the paper runs a story each
    // time it gets worse, and the morning report passes on what people say.
    // When it eases off, people say that too.
    private static readonly int[] Bands = { 20, 35, 50, 65, 80, 90, 95 };

    public static void Alerts()
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null)
        {
            return;
        }

        int now = store.augPresence;
        int band = 0;
        foreach (int b in Bands)
        {
            if (now >= b)
            {
                band = b;
            }
        }

        AftermathState st = Aftermath.State;
        int was = st.AugAlertBand;
        // Saves from before 1.0.89 kept the old steps (50/70/85/95).
        if (was > 0 && Array.IndexOf(Bands, was) < 0)
        {
            was = Bands.Where(b => b <= was).DefaultIfEmpty(0).Max();
        }

        // Falling back under a step only counts once it is clearly under, so
        // a reading that hovers at a step doesn't flip the story every day.
        if (band < was && now > was - 5)
        {
            band = was;
        }

        st.AugAlertBand = band;
        if (band == was)
        {
            return;
        }

        if (band < was)
        {
            // Better than it was: one story, one line, whichever band it fell to.
            News.Add(Tr.T("Fewer aug sightings"), Tr.T("Security reports fewer sightings this week. Shopkeepers who scan and refuse to serve augs are credited with holding the line."), 2);
            Notice.Log(Tr.T("People in the corridor say it's been quieter: fewer neighbours \"not themselves\" this week."), Notice.Good);
            return;
        }

        bool ends = Difficulty.Rules.augGameOverAtFullPresence || StartingPerk.IsAugMenace();
        switch (band)
        {
            case 20:
                News.Add(Tr.T("Neighbours \"not themselves\""), Tr.T("Residents report relatives who smile wrong and forget old jokes. Security asks shops to scan before they serve: every aug that walks out takes someone else, every one stopped is one fewer."), 3);
                Notice.Log(Tr.T("A few customers mentioned someone they know acting strange lately."), Notice.Neutral);
                break;
            case 35:
                News.Add(Tr.T("Aug sightings climb"), Tr.T("More reports of augs wearing familiar faces on the Lower Levels. Security says shops that let them walk are making it worse."), 3);
                Notice.Log(Tr.T("The aug talk is spreading in the corridor. People look at each other a beat too long."), Notice.Neutral);
                break;
            case 50:
                News.Add(Tr.T("Aug sightings double"), Tr.T("Security admits it is losing count of the augs on the Lower Levels. Shopkeepers are asked to scan before they serve."), 3);
                Notice.Log(Tr.T("Everyone at the counter has an aug story now, and some of them are about people you know."), Notice.Neutral);
                break;
            case 65:
                News.Add(Tr.T("Stairwells locked against augs"), Tr.T("Whole blocks are bolting their doors at night. Families are turning away their own relatives at the threshold."), 4);
                Notice.Log(Tr.T("People are locking stairwells and checking each other's eyes. The corridor is afraid."), Notice.Bad);
                break;
            case 80:
                News.Add(Tr.T("Augs walk the corridors"), ends
                    ? Tr.T("Security calls the aug situation critical. Officers say privately that if the augs stop hiding, the station falls in a night.")
                    : Tr.T("Security calls the aug situation critical. Patrols are doubled and still losing ground."), 5);
                Notice.Log(Tr.T("Customers whisper that the augs barely bother hiding anymore. Every one that walks out of a shop brings it closer."), Notice.Bad);
                break;
            case 90:
                News.Add(Tr.T("Station on the brink"), ends
                    ? Tr.T("Sources inside Security say the station could fall within days. Every aug left walking brings the day they stop hiding closer.")
                    : Tr.T("Sources inside Security say whole decks are lost. Every aug left walking makes it worse."), 5);
                Notice.Log(Tr.T("The corridor has gone quiet. Nobody trusts anybody, and people talk about the augs as if they've already won."), Notice.Bad);
                break;
            default:
                News.Add(Tr.T("The augs are nearly in control"), ends
                    ? Tr.T("Security is preparing to seal the decks. If the augs come out of hiding now, there will be nothing left to seal.")
                    : Tr.T("Security is sealing decks one by one. Nobody knows who is still themselves."), 5);
                Notice.Log(ends
                    ? Tr.T("People say it could happen any night now: the augs stop pretending, and the station is theirs.")
                    : Tr.T("People say the augs hardly pretend anymore."), Notice.Bad);
                break;
        }
    }

    // Each morning.
    public static void Spread()
    {
        if (!Active())
        {
            return;
        }

        int today = People.Today();
        List<Person> taken = new List<Person>();
        List<Person> pool = new List<Person>();
        foreach (Person p in People.State.All.Values)
        {
            if (Taken(p))
            {
                taken.Add(p);
            }
            else if (Eligible(p))
            {
                pool.Add(p);
            }
        }

        Alerts();
        ModSafety.Try("AugUpgrades.Morning", AugUpgrades.Morning);
        if (taken.Count == 0)
        {
            return;
        }

        // It spreads slowly, and stops while enough of them are already out
        // there: a takeover you can't reach isn't a fair fight.
        if (taken.Count >= MaxTaken)
        {
            return;
        }

        int newly = 0;
        int most = today <= taken.Max(t => t.AugBoostUntil) ? 2 : 1;
        foreach (Person p in taken)
        {
            if (newly >= most)
            {
                break;
            }

            int boost = today <= p.AugBoostUntil ? 2 : 1;
            if (p.Links != null)
            {
                foreach (Link link in p.Links)
                {
                    Person q;
                    if (!People.State.All.TryGetValue(link.To, out q) || !Eligible(q))
                    {
                        continue;
                    }

                    if (newly < most && Rng.Next(100) < Chance(link.Kind) * boost)
                    {
                        q.AugDay = today;
                        newly++;
                    }
                }
            }

            // Now and then it reaches someone with no tie to them at all.
            if (newly < most && pool.Count > 0 && Rng.Next(100) < 3 * boost)
            {
                Person q = pool[Rng.Next(pool.Count)];
                if (Eligible(q))
                {
                    q.AugDay = today;
                    newly++;
                }
            }
        }

        int total = taken.Count + newly;
        if (newly > 0 && (total == 3 || total == 6 || total == 10 || total == 15))
        {
            News.Add(Tr.T("Residents report relatives \"not themselves\""),
                Tr.T("Several Lower Levels families have come to Security saying a husband, a sister, a friend is suddenly not the person they knew. Security says it has no comment on augmentation rumours."),
                3);
        }
    }

    // Rumours for the information dealer and Wild: mostly true, never a list.
    public static List<string> Rumours()
    {
        List<string> lines = new List<string>();
        List<Person> known = new List<Person>();
        List<Person> clean = new List<Person>();
        foreach (Person p in People.State.All.Values)
        {
            if (p.Unique || p.Fate != People.Alive || p.OffScreen)
            {
                continue;
            }

            if (p.AugDay >= 0)
            {
                known.Add(p);
            }
            else if (p.Visits > 0)
            {
                clean.Add(p);
            }
        }

        List<string> strange = new List<string>();
        foreach (Person p in known)
        {
            if (strange.Count >= 2 || Rng.Next(100) >= 60)
            {
                continue;
            }

            strange.Add(p.Name);
        }

        if (strange.Count == 1)
        {
            lines.Add(strange[0] + Tr.T(" has been acting strange lately. People who know them say they are not the same."));
        }
        else if (strange.Count > 1)
        {
            lines.Add(string.Join(Tr.T(" and "), strange.ToArray()) + Tr.T(" have been acting strange lately. People who know them say they are not the same."));
        }

        // Paranoia spreads too.
        if (clean.Count > 0 && known.Count > 0 && Rng.Next(100) < 30)
        {
            Person p = clean[Rng.Next(clean.Count)];
            lines.Add(Tr.T("Someone swears ") + p.Name + Tr.T(" has changed. Could be nothing."));
        }

        if (known.Count >= 3)
        {
            lines.Add(Tr.T("Whatever is taking people over is moving through families. Watch the relatives of anyone who turned."));
        }

        return lines;
    }
}

[HarmonyLib.HarmonyPatch(typeof(AugHelper), "OnAugLeftAlive")]
public static class InfectionLeftAlivePatch
{
    public static bool Prepare()
    {
        return ModPatches.Open && HarmonyLib.AccessTools.Method(typeof(AugHelper), "OnAugLeftAlive") != null;
    }

    public static void Prefix(out int __state)
    {
        int before = PlayerStore.Instance != null ? PlayerStore.Instance.augPresence : 0;
        __state = before;
        ModSafety.Try("InfectionLeftAlivePatch.Prefix", () =>
        {
            PlayerStore store = PlayerStore.Instance;
            if (store != null && store.currentClientInstance != null)
            {
                Infection.OnLeftAlive(store.currentClientInstance.GetClientBlueprint());
            }
        });
    }

    public static void Postfix(int __state)
    {
        ModSafety.Try("InfectionLeftAlivePatch.Postfix", () =>
        {
            PlayerStore store = PlayerStore.Instance;
            StoreClient c = store != null && store.currentClientInstance != null ? store.currentClientInstance.GetClientBlueprint() : null;
            int rise = store != null ? store.augPresence - __state : 0;
            if (rise > 0 && Infection.IsOurs(c))
            {
                store.augPresence -= rise / 2;
            }
        });
    }
}

// The game's "seizure" tell (an aug shaking sideways at the counter) reads as
// a screen glitch at full strength. Same speed, about 40% of the movement:
// still visible if you look, no longer jarring.
[HarmonyLib.HarmonyPatch(typeof(StoreClientMono), "PlayIdleForCurrentClient")]
public static class AugShakePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(IdleAnimator ___idleAnimator)
    {
        ModSafety.Try("AugShakePatch.Postfix", () =>
        {
            if (___idleAnimator != null && ___idleAnimator.axis == UnityEngine.Vector3.right && ___idleAnimator.amplitude > 0.02f && ___idleAnimator.amplitude < 0.05f)
            {
                ___idleAnimator.amplitude = 0.014f;
            }
        });
    }
}

// Security's verdict at the counter: a hidden takeover passes their field
// check as human (manslaughter), unless you scanned it or own a scanner.
[HarmonyLib.HarmonyPatch(typeof(AugHelper), "GetShootResult")]
public static class MorgueVerdictPatch
{
    public static bool Prepare()
    {
        return ModPatches.Open && HarmonyLib.AccessTools.Method(typeof(AugHelper), "GetShootResult") != null;
    }

    public static void Postfix(ref int __result)
    {
        int result = __result;
        ModSafety.Try("MorgueVerdictPatch.Postfix", () =>
        {
            StoreClientInstance shot = AugHelper.GetShotClient();
            if (result == 0 && shot != null && Infection.GoesToMorgue(shot.GetClientBlueprint()))
            {
                result = 1;
            }
        });
        __result = result;
    }
}

// The manslaughter Security books for that verdict, so the autopsy can drop it.
[HarmonyLib.HarmonyPatch(typeof(AugHelper), "CleanupKill")]
public static class MorgueChargePatch
{
    public static bool Prepare()
    {
        return ModPatches.Open && HarmonyLib.AccessTools.Method(typeof(AugHelper), "CleanupKill") != null;
    }

    private static int Manslaughter()
    {
        PlayerStore store = PlayerStore.Instance;
        int i = store != null && store.secData != null ? store.secData.crimeTypes.IndexOf("MANSLAUGHTER") : -1;
        return i >= 0 ? store.secData.crimeAmount[i] : 0;
    }

    public static void Prefix(out int __state)
    {
        int before = 0;
        ModSafety.Try("MorgueChargePatch.Prefix", () => before = Manslaughter());
        __state = before;
    }

    public static void Postfix(int __state)
    {
        ModSafety.Try("MorgueChargePatch.Postfix", () =>
        {
            StoreClientInstance shot = AugHelper.GetShotClient();
            Person p = shot != null ? People.Of(shot.GetClientBlueprint()) : null;
            if (p != null && p.AugMorgue)
            {
                p.AugSecCharge += Math.Max(0, Manslaughter() - __state);
            }
            else if (p != null && shot != null && Infection.FieldScanUnsure(shot.GetClientBlueprint()))
            {
                // A person: the autopsy only confirms it.
                p.MorgueDay = Infection.AutopsyDay();
                p.MorgueCharge += Math.Max(0, Manslaughter() - __state);
            }
        });
    }
}
