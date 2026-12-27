using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

// How people find you (1.1.0).
//
// The station has as many people as it has faces. They used to come almost
// all at once: nearly every early customer was someone new, and by day 30
// there was nobody left to meet. Now new people come at a pace (a crowd in
// the first ten days, then about one a day), and most of them come because
// someone you know sent them:
//
//   you win someone's trust, give them something, keep your word, or serve
//   them when Security says not to -> someone in their life comes within days,
//   says who sent them, and starts out trusting you a little
//   someone holds a grudge -> their people stay away, or come warned
//   how you treat the one they sent goes back to the one who sent them
//
// The people sent are the ones you had only heard of (Kin's off-screen
// people), under the name you heard. Past the pace, someone you already know
// who does that job comes instead of a stranger.
public sealed class Sending
{
    public string From;
    public string To;
    public string Why;      // trust, gift, kept, served, asked, warned; blood: about someone you killed
    public int Due;
    public bool Seller;     // you asked for someone with something to sell
}

public sealed class ReferralState
{
    public List<Sending> Due = new List<Sending>();
    public List<GoodWord> Words = new List<GoodWord>();   // people talking to someone for you (AskAround)
    public List<Shun> Shuns = new List<Shun>();            // people you said you wouldn't serve (Favours)
    public double Budget;       // strangers who may still walk in
    public int BudgetDay = -1;
    public int LastAsk = -100;  // day a regular last asked to send someone
    // What the talk about you led to (Gossip).
    public int TalkDay = -100;  // day of the last one
    public string Avoid;        // the faction whose people keep away
    public int AvoidUntil = -1;
    public int AvoidWon;        // of theirs you treated well since
    public int RushUntil = -1;  // everyone wants to see the shop
}

public static class Referrals
{
    private const string SaveKey = "MoreConsequences.Referrals";
    public const int CrowdDays = 10;
    private const double CrowdPerDay = 5;
    private const int Regular = 6;      // GoodTrades of someone who trusts you
    private const int Patience = 12;    // days past due before they give up on coming
    private static readonly Random Rng = ModRandom.New();
    public static ReferralState State = new ReferralState();

    public static bool On { get { return Features.Enabled("referrals"); } }

    public static void Save(Dictionary<string, string> d) { d[SaveKey] = JsonConvert.SerializeObject(State); }

    public static void Load(Dictionary<string, string> d)
    {
        State = new ReferralState();
        string json;
        if (d.TryGetValue(SaveKey, out json) && !string.IsNullOrEmpty(json))
        {
            State = JsonConvert.DeserializeObject<ReferralState>(json) ?? new ReferralState();
        }

        State.Due = State.Due ?? new List<Sending>();
        State.Words = State.Words ?? new List<GoodWord>();
        State.Shuns = State.Shuns ?? new List<Shun>();
    }

    public static void Reset() { State = new ReferralState(); }

    private static Person Get(string id)
    {
        Person p;
        return id != null && People.State.All.TryGetValue(id, out p) ? p : null;
    }

    // ----- the pace ------------------------------------------------------

    // People who trust you make the shop somewhere to go; grudges keep
    // strangers away.
    public static double Mood()
    {
        int trust = 0, grudge = 0;
        foreach (Person p in People.State.All.Values)
        {
            if (p.Fate != People.Alive || p.OffScreen || p.Unique)
            {
                continue;
            }

            if (p.Grudge) grudge++;
            else if (p.GoodTrades >= Regular) trust++;
        }

        return Math.Max(0.5, Math.Min(1.5, 1.0 + 0.04 * trust - 0.06 * grudge));
    }

    public static void OnDay()
    {
        int today = People.Today();
        if (!On || State.BudgetDay == today)
        {
            return;
        }

        double rate = Features.NewPeoplePercent / 100.0;
        if (State.BudgetDay < 0)
        {
            // A new game opens to a crowd; a save from before this has met its own already.
            State.Budget = today <= 2 ? 8 * rate : 1;
        }

        bool crowd = today <= CrowdDays;
        State.Budget = Math.Min(State.Budget + (crowd ? CrowdPerDay : Mood()) * rate, (crowd ? 4 * CrowdPerDay : 3) * Math.Max(1, rate));
        State.BudgetDay = today;
        State.Due.RemoveAll(s => today > s.Due + Patience || (!Waiting(Get(s.To)) && !Returns(Get(s.To))));
        ModSafety.Try("Referrals.BringBack", () => BringBack(today));
        foreach (Person p in People.State.All.Values.ToList())
        {
            if (p.OffScreen || p.Fate != People.Alive || p.LastDay < 0 || today - p.LastDay > Patience)
            {
                continue;
            }

            if (Rng.Next(100) < (p.Grudge ? 2 : p.GoodTrades >= Regular ? 7 : p.GoodTrades >= 2 ? 3 : 0))
            {
                Spark(p, p.Grudge ? "warned" : "trust");
            }
        }
    }

    // May a stranger walk in, or is it someone you know this time?
    public static bool StrangerMay()
    {
        return !On || State.Budget >= 1;
    }

    // Well past the pace: people who were in yesterday come again before
    // anyone new does.
    public static bool Crowded { get { return On && State.Budget < -1; } }

    // Someone you'd heard of walked in on their own: word from a friend of
    // theirs who likes you is what brought them.
    public static void Came(Person p)
    {
        Person from = !On || p.Grudge || !string.IsNullOrEmpty(p.BloodFor) ? null : Kin.Close(p).Where(q => !q.Unique && !q.Grudge && q.GoodTrades >= 2 && !Infection.Taken(q)).OrderByDescending(q => q.GoodTrades).FirstOrDefault();
        if (from != null)
        {
            Credit(p, from, "trust");
        }
    }

    private static void Credit(Person p, Person from, string why)
    {
        p.SentBy = from.Id;
        p.SentWhy = why;
        p.SentDay = People.Today();
        from.Sent++;
        Kin.Reveal(p, from);
        if (why != "warned" && !p.Grudge)
        {
            p.GoodTrades += why == "asked" || from.GoodTrades >= 10 ? 2 : 1;
        }
    }

    public static void Met()
    {
        if (On)
        {
            State.Budget = Math.Max(-5, State.Budget - 1);
        }
    }

    // ----- sending someone -----------------------------------------------

    private static bool Waiting(Person m)
    {
        return m != null && m.OffScreen && m.Fate == People.Alive && !Kin.Written(m);
    }

    public static bool Expecting(Person m)
    {
        return State.Due.Exists(s => s.To == m.Id);
    }

    // Someone in their life you have only heard of; when the station has no
    // face left for them, someone you've met who hasn't been in for a while.
    private static Person Candidate(Person from, bool unmet)
    {
        if (!People.FaceLeft(from))
        {
            List<Person> met = unmet ? new List<Person>() : Kin.Close(from).Where(m => Returns(m) && !Expecting(m)).ToList();
            return met.Count > 0 ? met[Rng.Next(met.Count)] : null;
        }

        List<Person> known = Kin.Close(from).Where(m => Waiting(m) && !Expecting(m)).ToList();
        return known.Count > 0 ? known[Rng.Next(known.Count)] : Kin.MentionClose(from);
    }

    private static bool Returns(Person m)
    {
        return m != null && !m.OffScreen && !m.Unique && m.Fate == People.Alive && !m.Grudge && string.IsNullOrEmpty(m.BloodFor) && !Kin.Theirs(m)
            && m.Visits > 0 && People.Today() - m.LastDay >= 8;
    }

    // People you've met who are back on someone's word come on their day, as
    // themselves.
    private static void BringBack(int today)
    {
        foreach (Sending s in State.Due.Where(x => today >= x.Due && Get(x.To) != null && !Get(x.To).OffScreen).ToList())
        {
            State.Due.Remove(s);
            Person p = Get(s.To), from = Get(s.From);
            if (from != null && Returns(p) && (Notice.Muted || FakeTrade.Bring(p, false) != null))
            {
                Credit(p, from, s.Why);
                p.SentTold = false;
            }
        }
    }

    public static bool Spark(Person from, string why, int pct = 100)
    {
        if (!On || from == null || from.Unique || from.OffScreen || from.Fate != People.Alive || Kin.Theirs(from) || Infection.Taken(from)
            || from.NoSendUntil > People.Today() || State.Due.Count >= 5 || State.Due.Exists(s => s.From == from.Id) || Rng.Next(100) >= pct)
        {
            return false;
        }

        return Send(from, Candidate(from, false), why, false);
    }

    private static bool Send(Person from, Person to, string why, bool seller)
    {
        if (to == null)
        {
            return false;
        }

        State.Due.Add(new Sending { From = from.Id, To = to.Id, Why = why, Seller = seller, Due = People.Today() + 1 + Rng.Next(why == "asked" ? 2 : 4) });
        return true;
    }

    // Kin of someone you killed whom you had only heard of: they come on
    // their day too, and face you about it (Kin.Arrival).
    public static void Blood(Person q)
    {
        Person dead = !On || !Waiting(q) || State.Due.Exists(s => s.To == q.Id) ? null : People.State.All.Values.FirstOrDefault(d => d.Name == q.BloodFor);
        if (dead != null)
        {
            State.Due.Add(new Sending { From = dead.Id, To = q.Id, Why = "blood", Due = People.Today() });
        }
    }

    // AskAround: someone they could send who has something to sell.
    public static Person Someone(Person p)
    {
        return !On || p.NoSendUntil > People.Today() || State.Due.Exists(s => s.From == p.Id) ? null : Candidate(p, true);
    }

    public static string SendSeller(Person p, Person m)
    {
        Kin.Reveal(p, m);
        Send(p, m, "asked", true);
        return string.Format(Tr.T("My {0} {1} might. I'll say to come by and bring it along."), Kin.RelWord(Kin.LinksOf(p).Find(l => l.To == m.Id), m), Names.First(m.Name));
    }

    // Who, of the people on their way, this customer could be: same faction,
    // the right gender for the name you heard, and here to sell if you asked.
    public static Sending Match(StoreClient c, int gender)
    {
        if (!On || gender == 0 || c.isAug || !c.dismissable)
        {
            return null;
        }

        int today = People.Today();
        bool sells = c.clientIntent == StoreClient.ClientIntent.SELL || c.clientIntent == StoreClient.ClientIntent.SELLNBUY;
        return State.Due.Find(s =>
        {
            Person m = Get(s.To);
            return today >= s.Due && Waiting(m) && Get(s.From) != null && People.NameGender(m.Name) == gender
                && (string.IsNullOrEmpty(m.Faction) || m.Faction == c.clientFaction) && (!s.Seller || sells || today > s.Due + 5);
        });
    }

    public static void Arrived(Person p, Sending s)
    {
        State.Due.Remove(s);
        Met();
        Person from = Get(s.From);
        if (from != null && s.Why != "blood")
        {
            Credit(p, from, s.Why);
        }
    }

    // ----- what comes back to the one who sent them ------------------------

    // They came, and they're glad they did.
    public static void OnTrustUp(Person p)
    {
        Person from = p == null || p.SentTold || p.Grudge || p.GoodTrades < 3 || p.LastDay == p.SentDay && p.TrustToday < 1 ? null : Get(p.SentBy);
        if (from == null || !On)
        {
            return;
        }

        p.SentTold = true;
        if (from.Fate != People.Alive)
        {
            return;
        }

        if (from.Grudge)
        {
            if (!Gossip.Killing(from))
            {
                from.Grudge = false;
                from.GrudgeWhy = null;
                Notice.Log(string.Format(Tr.T("{0} told {1} you're not what they say. {1} is letting the grudge go."), p.Name, from.Name), Notice.Good);
            }

            return;
        }

        People.AddTrust(from, 1.0);
        from.SentNews = "good";
        from.SentNewsOf = p.Name;
        Notice.Log(string.Format(Pron.Apply(People.GenderOf(p), Tr.T("{0} thanked {1} for sending {them} to your shop. {1} trusts you more for it.")), p.Name, from.Name), Notice.Good);
    }

    // They came on someone's word, and you gave them a reason to hate you.
    public static void OnWronged(Person p)
    {
        Person from = p == null || p.SentBy == null || p.SentWhy == "warned" ? null : Get(p.SentBy);
        if (from == null || !On || from.Fate != People.Alive || from.SentNewsOf == p.Name && from.SentNews == "bad")
        {
            return;
        }

        p.SentTold = true;
        from.GoodTrades = Math.Max(0, from.GoodTrades - (p.SentWhy == "asked" ? 3 : 2));
        from.NoSendUntil = People.Today() + 20;
        from.SentNews = "bad";
        from.SentNewsOf = p.Name;
        State.Due.RemoveAll(s => s.From == from.Id);
        Notice.Log(string.Format(Tr.T("{0} sent {1} to you, and heard how that went. {0} trusts you less, and won't send anyone for a while."), from.Name, p.Name), Notice.Bad);
    }

    // ----- what they say ---------------------------------------------------

    private static readonly string[] ByTrust = Tr.L(new[] {
        "{kin} sent me. Says you're straight with people.",
        "My {rel} {kin} buys here. Said I should too.",
        "You're the one {kin} talks about. Thought I'd see for myself."
    });

    private static readonly string[] ByGift = Tr.L(new[] {
        "{kin} told me what you did for {them}. I wanted to see who does that.",
        "You helped {kin} when nobody else would. That's why I'm here."
    });

    private static readonly string[] ByServed = Tr.L(new[] {
        "{kin} says you don't let Security tell you who gets served.",
        "{kin} said this is the counter to come to when Security shuts the others."
    });

    private static readonly string[] ByAsked = Tr.L(new[] {
        "I'm {me}. {kin} said you'd be expecting me.",
        "{kin} said you told {them} to send me over. So here I am."
    });

    private static readonly string[] ByWarned = Tr.L(new[] {
        "{kin} told me not to come here. I make up my own mind.",
        "I've heard about you from {kin}. None of it good. Let's see."
    });

    private static readonly string[] WentWell = Tr.L(new[] {
        "{kin} came back happy. Thanks for looking after {them}.",
        "I hear you treated {kin} well. I'll remember that."
    });

    private static readonly string[] WentBadly = Tr.L(new[] {
        "I sent {kin} to you. I vouched for you. Never again.",
        "{kin} told me what happened here. I felt like a fool for sending {them}."
    });

    private static string Said(string[] pool, string kin, Person p, string rel)
    {
        string line = pool[Rng.Next(pool.Length)].Replace("{kin}", Names.First(kin ?? "")).Replace("{me}", Names.First(p.Name)).Replace("{rel}", rel);
        return Pron.Apply(People.NameGender(kin), line);
    }

    // What they open with, when it's about someone sending someone.
    public static string Opener(Person p)
    {
        if (!On)
        {
            return null;
        }

        Person from = Get(p.SentBy);
        if (from != null && p.SentDay == People.Today())
        {
            Link tie = Kin.LinksOf(p).Find(l => l.To == from.Id);
            string rel = tie == null ? null : Kin.RelWord(tie, from);
            string[] pool = p.SentWhy == "gift" || p.SentWhy == "kept" ? ByGift : p.SentWhy == "served" ? ByServed : p.SentWhy == "asked" ? ByAsked : p.SentWhy == "warned" ? ByWarned : ByTrust;
            return Said(rel == null && pool == ByTrust ? new[] { pool[0] } : pool, from.Name, p, rel ?? "");
        }

        if (p.SentNews != null)
        {
            string line = Said(p.SentNews == "good" ? WentWell : WentBadly, p.SentNewsOf, p, "");
            p.SentNews = null;
            return line;
        }

        return null;
    }

    // Their card on the People tab.
    public static void Card(Person p, List<string> lines)
    {
        Person from = Get(p.SentBy);
        if (from != null)
        {
            lines.Add(string.Format(Pron.Apply(People.GenderOf(p), p.SentWhy == "warned" ? Tr.T("{0} warned {them} about you (day {1}).") : Tr.T("{0} sent {them} to you (day {1}).")), from.Name, p.SentDay));
        }

        if (p.Sent > 0)
        {
            lines.Add(p.Sent == 1 ? Tr.T("Has sent you 1 person.") : string.Format(Tr.T("Has sent you {0} people."), p.Sent));
        }

        Sending s = State.Due.Find(x => x.To == p.Id && x.Why == "asked");
        if (s != null && Get(s.From) != null)
        {
            lines.Add(string.Format(Pron.Apply(People.GenderOf(p), Tr.T("{0} is sending {them} your way.")), Get(s.From).Name));
        }
    }

    // ----- "All right if I send them here?" --------------------------------

    public static bool ForceAsk;    // debug

    public static void OnAdmitted(StoreClient c)
    {
        Person p = People.Of(c);
        int today = People.Today();
        if (!On || p == null || p.Unique || p.Grudge || p.OffScreen || p.Fate != People.Alive || c.isAug || Infection.Taken(p) || Kin.Theirs(p)
            || c.mainDialogue == null || Aftermath.IsPlea(c.identifier) || p.FeudAskDay == today || p.SentDay == today || PleaTalk.MaxChoices() < 3
            || State.Due.Exists(s => s.From == p.Id))
        {
            return;
        }

        if (!ForceAsk && (p.GoodTrades < Regular || p.NoSendUntil > today || today - State.LastAsk < 4 || today - p.AskedDay < 15 || Rng.Next(100) >= 30))
        {
            return;
        }

        Dialogue at = c.mainDialogue;
        int guard = 0;
        while (at.nextDialogue != null && guard++ < 40)
        {
            if (at.choices != null && at.choices.Count > 0) return;
            at = at.nextDialogue;
        }

        Person m = at.choices != null && at.choices.Count > 0 ? null : Candidate(p, true);
        if (m == null)
        {
            return;
        }

        ForceAsk = false;
        State.LastAsk = today;
        p.AskedDay = today;
        Kin.Reveal(p, m);
        Link tie = Kin.LinksOf(p).Find(l => l.To == m.Id);
        string rel = Kin.RelWord(tie, m);
        string who = Names.First(m.Name);
        string[] asks =
        {
            string.Format(Pron.Apply(People.GenderOf(m), Tr.T("My {0} {1} needs a shop {they} can trust. All right if I send {them} here?")), rel, who),
            string.Format(Pron.Apply(People.GenderOf(m), Tr.T("I told my {0} {1} about you. All right if I send {them} by?")), rel, who)
        };

        // Whatever their last line did when it finished (open the trade) now
        // happens after your answer.
        Action end = at.endAction;
        float delay = at.endActionDelay;
        at.endAction = null;
        Dialogue ask = new Dialogue();
        ask.SetText(c.displayName, asks[Rng.Next(asks.Length)]);
        PleaTalk.ClearView(ask);
        at.nextDialogue = ask;
        Func<string, string, Dialogue> reply = (mine, theirs) =>
        {
            Dialogue d = new Dialogue();
            d.SetText("PLAYER", mine);
            Dialogue r = d.NextDialogue().SetText(c.displayName, theirs);
            r.endAction = end;
            r.endActionDelay = delay;
            return d;
        };
        string yes = Pron.Apply(People.GenderOf(m), Tr.T("Send {them} over.")), sell = Tr.T("Only if there's something to sell."), no = Tr.T("Not right now.");
        PleaTalk.AddOption(ask, "ok", yes, reply(yes, string.Format(Tr.T("I will. Look after {0} for me."), who)), () => Send(p, m, "asked", false));
        PleaTalk.AddOption(ask, "question", sell, reply(sell, string.Format(Tr.T("{0} always has something. I'll say to bring it along."), who)), () => Send(p, m, "asked", true));
        PleaTalk.AddOption(ask, "cancel", no, reply(no, Tr.T("Fair enough. Another time.")), () => { });
    }

    // ----- debug -----------------------------------------------------------

    public static string Debug(string rest)
    {
        string[] a = (rest ?? "").Trim().Split(new[] { ' ' }, 2);
        Person p = a.Length > 1 ? People.State.All.Values.FirstOrDefault(q => q.Name == a[1]) : null;
        switch (a[0])
        {
            case "fresh": People.State.All.Clear(); State = new ReferralState { Budget = 8, BudgetDay = People.Today() }; break; // nobody met yet (in memory)
            case "ask": ForceAsk = true; break;
            case "due": State.Due.ForEach(s => s.Due = People.Today()); break;
            case "budget": double.TryParse(a[1], out State.Budget); break;
            case "wrong": People.Hate(p, "you held them at gunpoint"); break;
            case "please": if (p != null) { p.GoodTrades = 3; OnTrustUp(p); } break;
            case "trust": case "gift": case "kept": case "served": case "warned": Spark(p, a[0]); break;
        }

        return string.Format("budget {0:0.0}, mood {1:0.00}, on their way: {2}", State.Budget, Mood(), string.Join("; ", State.Due.Select(s =>
            (Get(s.To) != null ? Get(s.To).Name + " (" + Get(s.To).Faction + ")" : "?") + " from " + (Get(s.From) != null ? Get(s.From).Name : "?") + ", " + s.Why + (s.Seller ? " selling" : "") + ", day " + s.Due).ToArray()));
    }
}
