using System;
using System.Collections.Generic;
using System.Linq;

// Favours between you and people (1.2.0).
//
// Give someone something, keep a promise to them or sign their paper, and
// they owe you one: ask them (AskAround) and they'll speak for you to everyone
// they know, tell Security you broke no order, or warn you before the next.
// Have someone talk to a friend of theirs for you, and you owe them: within
// days they come to collect. Money, no service for a rival, or a lie to
// Security. Pay and you're even. Refuse and people hear you don't.
public sealed class Shun
{
    public string For;      // who asked
    public string Who;      // who you said you wouldn't serve
    public int Until;
}

public static class Favours
{
    private static readonly Random Rng = ModRandom.New();
    public static bool On { get { return Features.Enabled("favours"); } }

    private static Person Get(string id)
    {
        Person p;
        return id != null && People.State.All.TryGetValue(id, out p) ? p : null;
    }

    // ----- keeping count ---------------------------------------------------------

    public static void Earn(Person p)
    {
        if (On && p != null && !p.Unique && !Kin.Theirs(p))
        {
            p.Owes = Math.Min(2, p.Owes + 1);
        }
    }

    // They did something for you. Even if they owed you; otherwise they'll be back about it.
    public static bool Spend(Person p)
    {
        p.Owes--;
        if (p.Owes >= 0)
        {
            return true;
        }

        p.Owes = -1;
        p.CollectDay = People.Today() + 3 + Rng.Next(5);
        return false;
    }

    // ----- calling one in ---------------------------------------------------------

    private static int OrderCharge()
    {
        SecData sec = PlayerStore.Instance != null ? PlayerStore.Instance.secData : null;
        int i = sec != null ? sec.crimeTypes.IndexOf(Bulletins.Crime) : -1;
        return i >= 0 ? sec.crimeAmount[i] : 0;
    }

    // What they could do for you, as answers under "What do you need?".
    public static void Offer(Dialogue what, StoreClient c, Person p, Action back)
    {
        Action<string, string, string, Action> add = (icon, mine, theirs, act) =>
        {
            Dialogue d = new Dialogue().SetText("PLAYER", mine);
            d.NextDialogue().SetText(c.displayName, theirs).SetEndAction(back);
            PleaTalk.AddOption(what, icon, mine, d, () =>
            {
                p.AskedAbout = People.Today();
                p.Owes = Math.Max(0, p.Owes - 1);
                act();
            });
        };

        add("ok", Tr.T("Tell people I'm all right."), Tr.T("Consider it done. Everyone I know will hear it."), () => Praise(p));
        if (OrderCharge() > 0)
        {
            add("question", Tr.T("Tell Security I broke no order."), Tr.T("I was here all day and saw nothing. That's what I'll say."), Clear);
        }

        if (Features.Enabled("bulletins") && Features.OrdersPercent > 0 && !Bulletins.Active() && !Bulletins.State.Warned)
        {
            add("question", Tr.T("Warn me before Security's next order."), Tr.T("I hear things before they go up on the wall. You'll know a day ahead."), () => Bulletins.State.Warned = true);
        }

        string no = Tr.T("Never mind.");
        PleaTalk.AddOption(what, "cancel", no, new Dialogue().SetText("PLAYER", no).SetEndAction(back), () => { });
    }

    private static void Praise(Person p)
    {
        int told = 0;
        foreach (Link l in Kin.LinksOf(p))
        {
            Person q = Get(l.To);
            if (q == null || q.Fate != People.Alive || q.Unique || q.Grudge || l.Kind == "rival" || Kin.Theirs(q) || Infection.Taken(q))
            {
                continue;
            }

            q.Heard = Math.Max(q.Heard, 2);
            q.HeardWhat = "fair";
            q.HeardOf = p.Name;
            q.HeardFrom = p.Name;
            q.HeardTold = false;
            told++;
        }

        Referrals.Spark(p, "trust");
        Notice.Log(told == 0 ? string.Format(Tr.T("{0} speaks well of you to anyone who'll listen."), p.Name)
            : told == 1 ? string.Format(Tr.T("{0} put in a good word for you with someone close."), p.Name) : string.Format(Tr.T("{0} put in a good word for you with {1} people."), p.Name, told), Notice.Good);
    }

    private static void Clear()
    {
        SecData sec = PlayerStore.Instance.secData;
        int i = sec.crimeTypes.IndexOf(Bulletins.Crime);
        if (i < 0)
        {
            return;
        }

        int off = Math.Min(120, sec.crimeAmount[i]);
        sec.crimeAmount[i] -= off;
        Notice.Log(string.Format(Tr.T("Someone told Security you broke no order. {0} comes off your file."), off), Notice.Good);
    }

    // ----- when you owe them --------------------------------------------------------

    public static void OnGenerate(StoreClientManager m)
    {
        int today = People.Today();
        Person p = !On || m == null ? null : People.State.All.Values.FirstOrDefault(q => q.Owes < 0 && q.CollectDay >= 0 && today >= q.CollectDay && q.LastDay < today
            && q.Fate == People.Alive && !q.OffScreen && !Infection.Taken(q) && !string.IsNullOrEmpty(q.Sprite));
        if (p != null)
        {
            p.CollectDay = today + 3;   // back later if you never got to them
            m.AddClient(Collect(p));
        }
    }

    private static Person Rival(Person p)
    {
        return Kin.LinksOf(p).Where(l => l.Kind == "rival" || l.Kind == "ex").Select(l => Get(l.To))
            .FirstOrDefault(q => q != null && q.Fate == People.Alive && !q.OffScreen && !q.Unique && q.Visits > 0);
    }

    public static StoreClient Collect(Person p, string kind = null)
    {
        StoreClient c = OrderVisits.Visitor(p, "md_favour");
        Person rival = Rival(p);
        // Never more than you have: with an empty till they ask for something else.
        int cash = PlayerStore.Instance != null ? PlayerStore.Instance.playerCash : 0;
        int sum = Math.Min(cash, Severity.Scale(40 + 10 * Rng.Next(5)));
        kind = kind ?? (rival != null && Rng.Next(2) == 0 ? "shun" : sum < 20 || Rng.Next(2) == 0 ? "lie" : "money");
        string ask = kind == "shun" ? string.Format(Pron.Apply(People.GenderOf(rival), Tr.T("{0} comes in here. For the next few days, don't serve {them}. For me.")), rival.Name)
            : kind == "lie" ? Tr.T("If Security asks, I was here all of yesterday. You remember me well.")
            : string.Format(Tr.T("I'm short this week. {0}₵, and we're even."), sum);
        Dialogue d = c.mainDialogue.SetText(p.Name, Tr.T("I did you a favour. I'm here about mine.")).NextDialogue().SetText(p.Name, ask);
        PleaTalk.ClearView(d);
        string yes = kind == "money" ? string.Format(Tr.T("Fair's fair. ({0}₵)"), sum) : Tr.T("Fair's fair. Consider it done."), no = Tr.T("Not this time.");
        PleaTalk.AddOption(d, kind == "money" ? "coin" : "ok", yes, OrderVisits.Says(yes, Tr.T("Then we're even. Pleasure.")), () => Pay(p, kind, sum, rival),
            () => kind != "money" || PlayerStore.Instance != null && PlayerStore.Instance.playerCash >= sum);
        PleaTalk.AddOption(d, "cancel", no, OrderVisits.Says(no, Tr.T("So that's how it is. I'll remember, and so will others.")), () => Refuse(p));
        c.CompleteClientCreation();
        return c;
    }

    private static void Pay(Person p, string kind, int sum, Person rival)
    {
        p.Owes = 0;
        p.CollectDay = -1;
        People.AddTrust(p, 1.0);
        switch (kind)
        {
            case "money":
                Aftermath.TakeCash(sum);
                Notice.Log(string.Format(Tr.T("You paid {0} back for the favour: {1}₵. You're even."), p.Name, sum), Notice.Neutral);
                break;
            case "shun":
                Referrals.State.Shuns.Add(new Shun { For = p.Id, Who = rival.Id, Until = People.Today() + 5 });
                Notice.Post(string.Format(Tr.T("Don't serve {0} until day {1}."), rival.Name, People.Today() + 5),
                    string.Format(Tr.T("You told {0} you wouldn't trade with {1} until day {2}. Do it anyway and {0} will hear."), p.Name, rival.Name, People.Today() + 5), Notice.Neutral);
                break;
            case "lie":
                bool caught = Rng.Next(100) < Severity.Against(25);
                Notice.Log(caught ? string.Format(Tr.T("You covered for {0}, and Security didn't believe a word. Security standing -3."), p.Name)
                    : string.Format(Tr.T("You covered for {0} with Security. They bought it. You're even."), p.Name), caught ? Notice.Bad : Notice.Neutral);
                if (caught)
                {
                    Rep.Mod(StoreClient.FACTION_SECURITY, -3);
                }

                break;
        }
    }

    private static void Refuse(Person p)
    {
        p.Owes = 0;
        p.CollectDay = -1;
        p.GoodTrades = Math.Max(0, p.GoodTrades - 2);
        People.Hate(p, "you owed them a favour and wouldn't pay");
        Notice.Log(string.Format(Tr.T("You owed {0} a favour and wouldn't pay. {0} is telling people."), p.Name), Notice.Bad);
    }

    // You traded with someone.
    public static void OnTrade(Person who)
    {
        Shun s = who == null || !On ? null : Referrals.State.Shuns.Find(x => x.Who == who.Id && People.Today() <= x.Until);
        if (s == null)
        {
            return;
        }

        Referrals.State.Shuns.Remove(s);
        Person p = Get(s.For);
        if (p != null && p.Fate == People.Alive)
        {
            p.GoodTrades = Math.Max(0, p.GoodTrades - 3);
            Notice.Post(string.Format(Tr.T("You told {0} you wouldn't serve {1}."), p.Name, who.Name), string.Format(Tr.T("You traded with {1} after telling {0} you wouldn't. {0} heard, and trusts you less."), p.Name, who.Name), Notice.Bad);
        }
    }

    public static void Night()
    {
        int today = People.Today();
        foreach (Shun s in Referrals.State.Shuns.Where(x => today > x.Until).ToList())
        {
            Referrals.State.Shuns.Remove(s);
            Person p = Get(s.For), who = Get(s.Who);
            if (p != null && who != null && p.Fate == People.Alive)
            {
                People.AddTrust(p, 1.0);
                Notice.Log(string.Format(Tr.T("You kept your word to {0} about {1}."), p.Name, who.Name), Notice.Good);
            }
        }
    }

    public static string Card(Person p)
    {
        if (!On || p.Owes == 0)
        {
            return null;
        }

        return p.Owes > 0 ? Tr.T("Owes you a favour.") : Pron.Apply(People.GenderOf(p), Tr.T("You owe {them} a favour."));
    }
}
