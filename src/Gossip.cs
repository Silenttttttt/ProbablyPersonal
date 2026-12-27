using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

// What people tell each other about you (1.1.0; what exactly, 1.2.0).
//
// Everyone's opinion of you came from what you did to them, or from a few set
// moments (a gift, a promise, a death). Now people with something to tell talk
// at home and at work, and whoever listens may think differently of you:
//
//   what is said   the thing itself, with a name: you held Cyrus at gunpoint,
//                  you helped Nadia for nothing
//   who says it    family and partners are believed, coworkers less; a rival
//                  has the opposite effect
//   who hears it   the same story is good news to one and bad to another (the
//                  black market likes a shop that sells what others won't);
//                  the trusting believe anything, the sharp judge for
//                  themselves, and nobody who trusts you turns on hearsay
//   how far        whoever was convinced passes it on, weaker each time
//
// Hearsay moves what they spend, how closely they check your goods and
// whether they'd report you. It is only talk: deal well with someone and what
// they heard against you wears off.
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

    // ----- what there is to tell ----------------------------------------------

    // The one thing this person would tell about you, and who it happened to.
    // null: nothing worth telling.
    public static string Story(Person p, out string of)
    {
        of = p.Name;
        if (p.Grudge)
        {
            string why = p.GrudgeWhy ?? "";
            Match m = Regex.Match(why, "^you killed (.+?)(, who owed them money)?$");
            if (m.Success)
            {
                of = m.Groups[1].Value;
                return "killed";
            }

            m = Regex.Match(why, "^you had (.+) arrested$");
            if (m.Success)
            {
                of = m.Groups[1].Value;
                return "ratted";
            }

            m = Regex.Match(why, "^you pulled a gun on (.+?)( when .+)?$");
            if (m.Success)
            {
                of = m.Groups[1].Value;
                return "robbed";
            }

            return why.Contains("gunpoint") || why.Contains("shotgun") ? "robbed"
                : why.Contains("bad goods") || why.Contains("lied") || why.Contains("fake medicine") ? "cheated"
                : why.Contains("owed them a favour") ? "debt"
                : why.Contains("promised") ? "broke"
                : why.Contains("Not my problem") ? "cold"
                : why.Contains("to Security") || why.Contains("Security on them") ? "ratted"
                : why.Contains("squeezed") || why.Contains("overcharged") || why.Contains("price") ? "squeezed" : "wronged";
        }

        if (p.CaughtLying > 0)
        {
            return "cheated";
        }

        if (p.Squeezed > p.Favoured + p.GoodTrades)
        {
            return "squeezed";
        }

        if (p.Helped)
        {
            return "helped";
        }

        if (p.PleaWord == "kept")
        {
            return "kept";
        }

        if (p.SignedFor)
        {
            return "signed";
        }

        if (p.ServedOrder)
        {
            return "served";
        }

        if (p.DealtContra > 0 && Outlaws(p.Faction))
        {
            return "contra";
        }

        if (p.GoodTrades >= 3)
        {
            return "fair";
        }

        // Second hand: only what they were convinced of.
        if (Math.Abs(p.Heard) >= 2 && p.HeardWhat != null)
        {
            of = p.HeardOf;
            return p.HeardWhat;
        }

        return null;
    }

    // The people Security is after: they judge you the other way round, and tell Security nothing.
    public static bool Outlaws(string faction)
    {
        return faction == "FACTION_BLACK_MARKET" || faction == "FACTION_REVOLUTION" || faction == "FACTION_CARTEL";
    }

    // What this listener makes of it, 3 to -3.
    public static int Judge(Person q, string deed)
    {
        bool outlaw = Outlaws(q.Faction), upper = q.Faction == StoreClient.FACTION_UPPER || q.Faction == StoreClient.FACTION_SECURITY;
        switch (deed)
        {
            case "killed": return -3;
            case "robbed": return outlaw ? -1 : -3;
            case "cheated": return q.Trait == "sharp" ? -3 : -2;
            case "broke": return -2;
            case "cold": return outlaw || upper ? 0 : q.Trait == "broke" ? -2 : -1;
            case "ratted": return outlaw ? -3 : upper ? 2 : -2;
            case "squeezed": return q.Trait == "flush" ? 0 : q.Trait == "broke" ? -2 : -1;
            case "debt":
            case "wronged": return -2;
            case "helped": return upper ? 1 : 3;
            case "kept": return 2;
            case "signed":
            case "served": return outlaw ? 3 : upper ? -2 : 2;
            case "contra": return outlaw ? 3 : upper ? -3 : 0;
            case "fair": return 1;
            default: return 0;
        }
    }

    // As told by somebody else: "Nadia says you held Cyrus at gunpoint".
    public static string Did(string deed, string of)
    {
        string t;
        switch (deed)
        {
            case "killed": t = Tr.T("you killed {0}"); break;
            case "robbed": t = Tr.T("you held {0} at gunpoint"); break;
            case "cheated": t = Tr.T("you cheated {0}"); break;
            case "broke": t = Tr.T("you broke a promise to {0}"); break;
            case "cold": t = Tr.T("you turned {0} away"); break;
            case "ratted": t = Tr.T("you gave {0} up to Security"); break;
            case "squeezed": t = Tr.T("you squeezed {0} on price"); break;
            case "debt": t = Tr.T("you owed {0} a favour and wouldn't pay"); break;
            case "helped": t = Tr.T("you helped {0} and asked for nothing"); break;
            case "kept": t = Tr.T("you kept your word to {0}"); break;
            case "served": t = Tr.T("you served {0} against Security's order"); break;
            case "signed": t = Tr.T("you signed {0}'s paper against Security's order"); break;
            case "contra": t = Tr.T("you sell {0} what nobody else will"); break;
            case "fair": t = Tr.T("you're fair with {0}"); break;
            default: t = Tr.T("you wronged {0}"); break;
        }

        return string.Format(t, of);
    }

    // What this person tells others, in words: their own story by the reason on
    // their record ("you held them at gunpoint and took their money").
    public static string Tells(Person p)
    {
        string of, deed = Story(p, out of);
        if (deed == null)
        {
            return null;
        }

        bool own = of == p.Name, english = Tr.Language != null && Tr.Language.StartsWith("en", StringComparison.Ordinal);
        if (own && p.Grudge && !string.IsNullOrEmpty(p.GrudgeWhy))
        {
            string why = People.WhyText(p.GrudgeWhy, false);
            return english ? Pron.Apply(People.GenderOf(p), Regex.Replace(why, @"\b(them|their|they)\b", "{$1}")) : why;
        }

        return Did(deed, own && english ? Pron.Apply(People.GenderOf(p), "{them}") : of);
    }

    private static string Heard(string deed, bool good)
    {
        switch (deed)
        {
            case "killed": return Tr.T("Heard {of} died at this counter. I'll be quick, and I'm not carrying much.");
            case "robbed": return Tr.T("Heard you held {of} at gunpoint. Most of my money stayed home.");
            case "cheated": return Tr.T("Heard you cheated {of}. I check everything twice.");
            case "broke": return Tr.T("Heard you promised {of} help and forgot about it.");
            case "cold": return Tr.T("Heard you turned {of} away when it mattered.");
            case "ratted": return good ? Tr.T("Heard you turned {of} in. Good. Someone has to.") : Tr.T("Heard you gave {of} to Security. So I'll say as little as I can.");
            case "squeezed": return Tr.T("Heard you squeezed {of} on price. Don't try it with me.");
            case "debt": return Tr.T("Heard you owed {of} a favour and wouldn't pay. So don't ask me for one.");
            case "helped": return Tr.T("Heard you helped {of} for nothing. People remember that.");
            case "kept": return Tr.T("Heard you kept your word to {of}. That's rare down here.");
            case "served": return good ? Tr.T("Heard you served {of} when Security said no. That's my kind of shop.") : Tr.T("Heard you sold to {of} against orders. Careful who's watching.");
            case "signed": return good ? Tr.T("Heard you signed {of}'s paper. Not everyone would.") : Tr.T("Heard you signed {of}'s paper. Security reads those, you know.");
            case "contra": return good ? Tr.T("Heard you had what {of} couldn't find anywhere else.") : Tr.T("Heard what {of} buys here. I'd rather not know.");
            case "fair": return Tr.T("Heard you're fair with {of}. Let's see.");
            default: return Tr.T("Heard about you and {of}. I'm only here because I have to be.");
        }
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
            string of;
            // Something that just happened is what they talk about.
            if (Story(p, out of) != null && Rng.Next(100) < (today - p.LastDay <= 2 ? 45 : 8))
            {
                List<Link> links = Kin.LinksOf(p).Where(l => l.Kind != "ex" && l.Kind != "owes" && l.Kind != "owed").ToList();
                Person q;
                if (links.Count > 0)
                {
                    Link l = links[Rng.Next(links.Count)];
                    if (People.State.All.TryGetValue(l.To, out q))
                    {
                        Tell(p, q, l.Kind);
                        Leak(p, q);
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
    private static void Leak(Person p, Person q)
    {
        if (!p.Grudge || p.DealtContra <= 0 || q.Heard > -2 || Outlaws(q.Faction)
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

    // Someone tells someone. Returns what came of it, for the debug line and the self-test.
    public static string Tell(Person p, Person q, string kind)
    {
        string of, deed = Story(p, out of);
        if (deed == null || of == q.Name)
        {
            return "nothing to tell";
        }

        int says = Judge(q, deed);
        // Second hand, it has lost some of its edge.
        if (!p.Grudge && p.HeardWhat == deed && p.HeardOf == of)
        {
            says -= Math.Sign(says);
        }

        if (q.Fate != People.Alive || q.Unique || q.Grudge || Kin.Theirs(q) || Infection.Taken(q))
        {
            return "not listening";
        }

        if (kind == "rival")
        {
            // Whoever their rival hates can't be all bad.
            says = -Math.Sign(says);
        }

        if (says == 0)
        {
            return "shrugged";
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
        if (heard * says <= 0)
        {
            return "now " + heard + ", in two minds";   // what they knew before still weighs more
        }

        q.HeardWhat = deed;
        q.HeardOf = of;
        q.HeardFrom = p.Name;
        q.HeardTold = false;
        return "now " + heard;
    }

    // Their grudge is over someone you killed: never talked away.
    public static bool Killing(Person p)
    {
        return p.GrudgeWhy != null && p.GrudgeWhy.StartsWith("you killed", StringComparison.Ordinal);
    }

    // At the counter: what they heard shows in what they brought to spend and
    // how closely they look at what you sell.
    public static void OnAdmitted(StoreClient c)
    {
        Person p = People.Of(c);
        bool rush = People.Today() <= S.RushUntil;
        if (!On || p == null || (p.Heard == 0 && !rush) || p.Grudge || p.Unique || c.isAug || Aftermath.IsPlea(c.identifier))
        {
            return;
        }

        double spend = 1.0 + 0.06 * p.Heard + (rush ? 0.15 : 0);
        if (p.Heard < 0)
        {
            spend -= p.HeardWhat == "robbed" || p.HeardWhat == "killed" ? 0.15 : 0;
            if (p.HeardWhat == "cheated")
            {
                c.CanExposeChem = true;
                c.alwaysFeedback = true;
                c.refusesHazardousWaterLabel = true;
            }
        }
        else if (p.HeardWhat == "contra")
        {
            spend += 0.15;
        }

        if (c.useClientBudget && c.GetBudget() > 0)
        {
            c.OverrideBudget((int)Math.Round(c.GetBudget() * spend));
        }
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

    // Said once, the first time they come in after hearing it.
    public static string Opener(Person p)
    {
        if (!On || p.Heard == 0 || p.HeardTold || p.HeardWhat == null || string.IsNullOrEmpty(p.HeardFrom))
        {
            return null;
        }

        p.HeardTold = true;
        Person from = People.State.All.Values.FirstOrDefault(q => q.Name == p.HeardFrom);
        Kin.Reveal(p, from);
        // A rival's word turned around: they side with you, or against you, because of who said it.
        bool good = p.Heard > 0, turned = Judge(p, p.HeardWhat) > 0 != good;
        string line = (turned ? good ? Tr.T("Heard you and {kin} don't get along. Neither do we.") : Tr.T("Heard you're thick with {kin}. That's no recommendation.") : Heard(p.HeardWhat, good)).Replace("{kin}", Names.First(p.HeardFrom)).Replace("{of}", Names.First(p.HeardOf ?? p.HeardFrom));
        return turned || p.HeardOf == p.HeardFrom ? line : line + " " + Tr.T("{kin} told me.").Replace("{kin}", Names.First(p.HeardFrom));
    }

    public static string Card(Person p)
    {
        // Only what they've let on.
        return !On || p.Heard == 0 || !p.HeardTold || p.HeardWhat == null || string.IsNullOrEmpty(p.HeardFrom) ? null
            : string.Format(Tr.T("Heard from {0} that {1}."), p.HeardFrom, Did(p.HeardWhat, p.HeardOf ?? p.HeardFrom));
    }

    // Over the People page: your name on the station, from what you've been
    // told or seen for yourself.
    public static string Summary()
    {
        if (!On)
        {
            return null;
        }

        int today = People.Today();
        List<Person> known = People.State.All.Values.Where(p => p.Fate == People.Alive && !p.OffScreen && !p.Unique && p.Visits > 0).ToList();
        int good = known.Count(p => !p.Grudge && (p.GoodTrades >= 6 || p.Heard > 0 && p.HeardTold)), bad = known.Count(p => p.Grudge || p.Heard < 0 && p.HeardTold);
        if (good + bad == 0)
        {
            return Tr.T("Word on you: nobody has much to say yet.");
        }

        string line = string.Format(Tr.T("Word on you: {0} speak well of you, {1} badly."), good, bad);
        if (S.Avoid != null && today <= S.AvoidUntil)
        {
            return line + " " + string.Format(Tr.T("{0}: strangers keep away until day {1}."), People.RepName(S.Avoid), S.AvoidUntil);
        }

        if (today <= S.RushUntil)
        {
            return line + " " + Tr.T("Everyone wants to see the shop.");
        }

        Person loud = known.Where(p => p.Grudge && today - p.LastDay <= 20).OrderByDescending(p => p.LastDay).FirstOrDefault();
        if (loud == null)
        {
            return line;
        }

        return line + " " + string.Format(Tr.T("{0} is telling people {1}."), loud.Name, Tells(loud));
    }

    // Debug: gossip | gossip night | gossip <teller>|<listener>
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
        else if (a.Length == 2)
        {
            Person p = People.State.All.Values.FirstOrDefault(x => x.Name == a[0]), q = People.State.All.Values.FirstOrDefault(x => x.Name == a[1]);
            Link l = p == null || q == null ? null : Kin.LinksOf(p).Find(x => x.To == q.Id);
            return l == null ? "no tie" : l.Kind + ", believes " + Believes(q, l.Kind) + "%: " + Tell(p, q, l.Kind);
        }

        List<Person> heard = People.State.All.Values.Where(p => p.Heard != 0).ToList();
        return "avoid " + S.Avoid + " until " + S.AvoidUntil + " won " + S.AvoidWon + ", rush until " + S.RushUntil + ", talk day " + S.TalkDay + "; " + heard.Count + " heard about you: " + string.Join("; ", heard.Take(12).Select(p => p.Name + " " + p.Heard + " (" + Did(p.HeardWhat, p.HeardOf) + ") from " + p.HeardFrom + (p.OffScreen ? " (unmet)" : "")).ToArray());
    }
}
