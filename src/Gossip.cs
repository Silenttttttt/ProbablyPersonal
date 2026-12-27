using System;
using System.Collections.Generic;
using System.Linq;

// What people tell each other about you (1.1.0).
//
// Everyone's opinion of you came from what you did to them, or from a few set
// moments (a gift, a promise, a death). Now people with a strong opinion talk
// at home and at work, and whoever listens may think differently of you:
//
//   who says it    family and partners are believed, coworkers less; a rival
//                  has the opposite effect
//   who hears it   the trusting believe anything, the sharp judge for
//                  themselves, and nobody who trusts you turns on hearsay
//   how far        whoever was convinced passes it on, weaker each time
//
// Hearsay moves what they spend and whether they'd report you. It is only
// talk: deal well with someone and what they heard against you wears off.
public static class Gossip
{
    public const int Most = 3;
    private static readonly Random Rng = ModRandom.New();

    public static bool On { get { return Features.Enabled("gossip"); } }

    private static bool Talks(Person p, int today)
    {
        return p.Fate == People.Alive && !p.OffScreen && !p.Unique && !Kin.Theirs(p) && !Infection.Taken(p) && p.LastDay >= 0 && today - p.LastDay <= 14;
    }

    // What they'd say about you: 3 to -3, 0 for nothing worth telling.
    public static int Opinion(Person p)
    {
        if (p.Grudge)
        {
            return -3;
        }

        if (p.GoodTrades >= 6)
        {
            return 3;
        }

        // You lied to their face, or squeezed them more than you helped them.
        if (p.CaughtLying > 0 || p.Squeezed > p.Favoured + p.GoodTrades)
        {
            return -2;
        }

        if (p.GoodTrades >= 3)
        {
            return 1;
        }

        // Second hand: only what they were convinced of, and weaker.
        return p.Heard >= 2 ? p.Heard - 1 : p.Heard <= -2 ? p.Heard + 1 : 0;
    }

    public static void Night()
    {
        if (!On)
        {
            return;
        }

        int today = People.Today();
        foreach (Person p in People.State.All.Values.Where(q => Talks(q, today)).ToList())
        {
            int says = Opinion(p);
            // Something that just happened is what they talk about.
            if (says != 0 && Rng.Next(100) < (today - p.LastDay <= 2 ? 45 : 8))
            {
                List<Link> links = Kin.LinksOf(p).Where(l => l.Kind != "ex" && l.Kind != "owes" && l.Kind != "owed").ToList();
                Person q;
                if (links.Count > 0)
                {
                    Link l = links[Rng.Next(links.Count)];
                    if (People.State.All.TryGetValue(l.To, out q))
                    {
                        Tell(p, q, l.Kind, says);
                        Leak(p, q, says);
                    }
                }
            }
        }

        ModSafety.Try("Gossip.Build", () => Build(today));
    }

    // ----- what the talk leads to -------------------------------------------

    private static ReferralState S { get { return Referrals.State; } }

    // Someone you sold contraband to turned on you, and told someone: that
    // someone may not keep it to themselves.
    private static void Leak(Person p, Person q, int says)
    {
        if (says > -3 || p.DealtContra <= 0 || q.Heard > -2 || q.Faction == "FACTION_BLACK_MARKET" || q.Faction == "FACTION_REVOLUTION" || q.Faction == "FACTION_CARTEL"
            || People.Today() - S.TalkDay < 8 || Rng.Next(100) >= Severity.Against(35))
        {
            return;
        }

        S.TalkDay = People.Today();
        PlayerStore store = PlayerStore.Instance;
        if (store != null && store.secData != null && !Notice.Muted)
        {
            store.secData.CommitCrime("CONTRABAND_TRAFFICKING", Severity.Scale(Math.Min(200, 30 + p.DealtContra / 4)));
        }

        Aftermath.AddInspectionPressure(3);
        Kin.RevealLater(p, q);
        Notice.Log(string.Format(Tr.T("{0} told {1} what you sell under the counter, and {1} told Security. It's on your file, and an inspection may come sooner."), p.Name, q.Name), Notice.Bad);
    }

    // Enough people saying the same thing: their part of the station starts
    // to keep away, or everyone wants to see the shop.
    private static void Build(int today)
    {
        if (S.Avoid != null && today > S.AvoidUntil)
        {
            S.Avoid = null;
            Notice.Log(Tr.T("People have found something else to talk about. Customers who kept away are coming back."), Notice.Neutral);
        }

        if (today - S.TalkDay < 14 || today < 8)
        {
            return;
        }

        List<Person> around = People.State.All.Values.Where(p => Talks(p, today)).ToList();
        foreach (IGrouping<string, Person> g in around.Where(p => !string.IsNullOrEmpty(p.Faction) && p.Faction != "NONE" && p.Faction != StoreClient.FACTION_SECURITY).GroupBy(p => p.Faction))
        {
            int all = g.Count(), bad = g.Count(p => Opinion(p) < 0 || p.Heard < 0), good = g.Count(p => Opinion(p) > 0 || p.Heard > 0);
            if (all < 6)
            {
                continue;
            }

            if (bad >= 4 && bad * 100 / all >= 35 && bad > good && Rng.Next(100) < 10)
            {
                S.TalkDay = today;
                S.Avoid = g.Key;
                S.AvoidUntil = today + 3;
                S.AvoidWon = 0;
                Notice.Post(string.Format(Tr.T("{0}: people are being told to keep away from your shop."), People.RepName(g.Key)),
                    string.Format(Tr.T("Too many people in {0} have the same story about you. Strangers from there will mostly keep away until day {1}, unless a few of their own come out saying otherwise."), People.RepName(g.Key), S.AvoidUntil), Notice.Bad);
                News.Add(Tr.T("\"Don't shop there\""), Tr.T("A Lower Levels shopkeeper is the talk of the corridors, and not in a good way. Several residents say they are taking their business elsewhere."), 2);
                return;
            }

            if (good >= 5 && good * 100 / all >= 35 && good > 2 * bad && Rng.Next(100) < 8)
            {
                S.TalkDay = today;
                S.RushUntil = today + 2;
                S.Budget += 4;
                Notice.Post(Tr.T("Everyone's talking about your shop."), Tr.T("Your regulars have been telling everyone. For a few days more new faces come by, and they come to spend."), Notice.Good);
                News.Add(Tr.T("The shop people recommend"), Tr.T("Ask around the lower corridors where to buy and you'll hear one name more than any other. Residents say the owner treats people right."), 2);
                return;
            }
        }
    }

    // While their people avoid the shop, strangers from there mostly don't come.
    public static bool KeepsAway(StoreClient c, Person p)
    {
        return On && S.Avoid != null && People.Today() <= S.AvoidUntil && p != null && !p.Unique && p.Faction == S.Avoid && p.Visits <= 1 && p.SentBy == null && p.GoodTrades < 2
            && string.IsNullOrEmpty(p.BloodFor) && Rng.Next(100) < 60;
    }

    // One of theirs went home happy: enough of those and the story turns.
    private static void SpeakUp(Person p)
    {
        if (S.Avoid == null || p.Faction != S.Avoid || People.Today() > S.AvoidUntil || ++S.AvoidWon < 3)
        {
            return;
        }

        S.Avoid = null;
        Notice.Post(string.Format(Tr.T("{0} spoke up for you."), p.Name), string.Format(Tr.T("{0} told people what your shop is really like, and others said the same. Nobody is keeping away any more."), p.Name), Notice.Good);
    }

    // Two people who disagree about you, and won't let it go.
    private static void FallOut(Person p, Person q, string kind)
    {
        if ((kind == "friend" || kind == "crew") && Rng.Next(100) < 20)
        {
            Kin.Feud(p, q);
            Kin.RevealLater(p, q);
            Notice.Log(string.Format(Tr.T("{0} and {1} have fallen out over you: {1} wouldn't hear a word against your shop."), p.Name, q.Name), Notice.Neutral);
        }
    }

    // How likely this listener is to believe that teller, 0-100.
    public static int Believes(Person q, string kind)
    {
        int odds = kind == "family" || kind == "partner" ? 75 : kind == "friend" ? 60 : 40;
        return Math.Max(5, Math.Min(95, odds + (q.Trait == "gullible" ? 20 : q.Trait == "sharp" ? -30 : 0)));
    }

    public static string Tell(Person p, Person q, string kind, int says)
    {
        if (q.Fate != People.Alive || q.Unique || q.Grudge || Kin.Theirs(q) || Infection.Taken(q))
        {
            return "not listening";
        }

        if (kind == "rival")
        {
            // Whoever their rival hates can't be all bad.
            says = -Math.Sign(says);
        }

        if (says < 0 && q.GoodTrades >= 6)
        {
            // They know you better than that, and say so.
            if (p.Grudge && !Killing(p) && Rng.Next(100) < 25)
            {
                p.Grudge = false;
                p.GrudgeWhy = null;
                Kin.RevealLater(p, q);
                Notice.Log(string.Format(Tr.T("{0} was running you down to {1}, who wouldn't have it. {0} is letting the grudge go."), p.Name, q.Name), Notice.Good);
                return "defended you";
            }

            FallOut(p, q, kind);
            return "trusts you more than them";
        }

        if (Rng.Next(100) >= Believes(q, kind))
        {
            return "didn't believe it";
        }

        int heard = says > 0 ? Math.Max(q.Heard, Math.Min(Most, says)) : Math.Min(q.Heard, Math.Max(-Most, says));
        // Good and bad word cancel out before either wins.
        heard = q.Heard * says < 0 ? q.Heard + Math.Sign(says) : heard;
        if (heard == q.Heard)
        {
            return "knew already";
        }

        q.Heard = heard;
        q.HeardFrom = p.Name;
        q.HeardTold = false;
        return "now " + heard;
    }

    // Their grudge is over someone you killed: never talked away.
    public static bool Killing(Person p)
    {
        return p.GrudgeWhy != null && p.GrudgeWhy.StartsWith("you killed", StringComparison.Ordinal);
    }

    // At the counter: what they heard shows in what they brought to spend.
    public static void OnAdmitted(StoreClient c)
    {
        Person p = People.Of(c);
        if (!On || p == null || (p.Heard == 0 && People.Today() > S.RushUntil) || p.Grudge || p.Unique || c.isAug || Aftermath.IsPlea(c.identifier) || !c.useClientBudget || c.GetBudget() <= 0)
        {
            return;
        }

        c.OverrideBudget((int)Math.Round(c.GetBudget() * (1.0 + 0.06 * p.Heard + (People.Today() <= S.RushUntil ? 0.15 : 0))));
    }

    // A deal that went well: what they were told matters less than what they saw.
    public static void OnTrustUp(Person p)
    {
        if (!On || p == null)
        {
            return;
        }

        if (p.HeardGoodDay != People.Today())
        {
            p.HeardGoodDay = People.Today();
            SpeakUp(p);
        }
        else
        {
            return;     // one good visit a day counts, not every item
        }

        if (p.Heard >= 0)
        {
            return;
        }

        p.Heard++;
        if (p.Heard == 0)
        {
            Notice.Log(string.Format(Tr.T("{0} had heard bad things about you from {1}, and has stopped believing them."), p.Name, p.HeardFrom), Notice.Good);
        }
    }

    private static readonly string[] Good = Tr.L(new[] {
        "{kin} speaks well of you. That counts for something.",
        "I've been hearing good things. {kin} won't stop talking about this place."
    });

    private static readonly string[] Bad = Tr.L(new[] {
        "{kin} told me about you. I'll be counting my change.",
        "I've heard things about this shop. {kin} had plenty to say."
    });

    // Said once, the first time they come in after hearing it.
    public static string Opener(Person p)
    {
        if (!On || p.Heard == 0 || p.HeardTold || string.IsNullOrEmpty(p.HeardFrom))
        {
            return null;
        }

        p.HeardTold = true;
        Person from = People.State.All.Values.FirstOrDefault(q => q.Name == p.HeardFrom);
        Kin.Reveal(p, from);
        string[] pool = p.Heard > 0 ? Good : Bad;
        return pool[Rng.Next(pool.Length)].Replace("{kin}", Names.First(p.HeardFrom));
    }

    public static string Card(Person p)
    {
        // Only what they've let on.
        return !On || p.Heard == 0 || !p.HeardTold || string.IsNullOrEmpty(p.HeardFrom) ? null
            : string.Format(p.Heard > 0 ? Tr.T("Heard good things about you from {0}.") : Tr.T("Heard bad things about you from {0}."), p.HeardFrom);
    }

    // Debug: gossip | gossip night | gossip <teller>|<listener>|<opinion>
    public static string Debug(string rest)
    {
        string[] a = (rest ?? "").Split('|');
        if (a[0] == "build")
        {
            S.TalkDay = -100;
            Build(People.Today());
        }
        else if (a[0] == "avoid")
        {
            S.Avoid = "FACTION_LOWER_LEVEL"; S.AvoidUntil = People.Today() + 3; S.AvoidWon = 0;
        }
        else if (a[0] == "night")
        {
            Night();
        }
        else if (a.Length == 3)
        {
            Person p = People.State.All.Values.FirstOrDefault(x => x.Name == a[0]), q = People.State.All.Values.FirstOrDefault(x => x.Name == a[1]);
            Link l = p == null || q == null ? null : Kin.LinksOf(p).Find(x => x.To == q.Id);
            return l == null ? "no tie" : l.Kind + ", believes " + Believes(q, l.Kind) + "%: " + Tell(p, q, l.Kind, int.Parse(a[2]));
        }

        List<Person> heard = People.State.All.Values.Where(p => p.Heard != 0).ToList();
        return "avoid " + S.Avoid + " until " + S.AvoidUntil + " won " + S.AvoidWon + ", rush until " + S.RushUntil + ", talk day " + S.TalkDay + "; " + heard.Count + " heard about you: " + string.Join("; ", heard.Take(12).Select(p => p.Name + " " + p.Heard + " from " + p.HeardFrom + (p.OffScreen ? " (unmet)" : "")).ToArray());
    }
}
