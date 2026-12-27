using System;
using System.Collections.Generic;
using System.Linq;

// Asking people around (1.2.0).
//
// Someone who has dealt with you a few times gets an "Ask" button on the
// tablet, beside the sale. Once every few days they'll answer one thing:
//
//   what people are saying about you    a name and what they tell others
//   whether they'd talk to someone      for you: a grudge, or bad word they
//                                       believe; it costs you a favour with
//                                       the one who asks, and may not work
//   who has something to sell           they send someone who does
//   what Security is up to              is anyone in plain clothes about,
//                                       is an order coming
public sealed class GoodWord
{
    public string By;
    public string To;
    public int Due;
}

public static class AskAround
{
    private const int Every = 5;    // days before the same person will be asked again
    private static readonly Random Rng = ModRandom.New();

    public static bool On { get { return Features.Enabled("ask_around"); } }

    // The button shows for anyone who knows you well enough; greyed out while
    // it's too soon to ask them again.
    public static bool Shows(StoreClient c)
    {
        Person p = People.Of(c);
        return On && p != null && !p.Unique && !p.Grudge && p.GoodTrades >= 2 && !c.isSecurity && !Kin.Theirs(p) && !Aftermath.IsPlea(c.identifier);
    }

    public static bool Ready(StoreClient c)
    {
        Person p = People.Of(c);
        return p != null && People.Today() - p.AskedAbout >= Every;
    }

    public static void Start(StoreClient c)
    {
        Person p = People.Of(c);
        if (!Shows(c) || !Ready(c) || DialogUIManager.Instance == null)
        {
            return;
        }

        Dialogue ask = Menu(c, p);
        if (ask.choices.Count > 1)
        {
            DialogUIManager.Instance.StartDialogue(ask, forcedStart: true);
        }
    }

    private static Dialogue Menu(StoreClient c, Person p)
    {
        Dialogue ask = new Dialogue().SetText(c.displayName, Tr.T("Ask. I can't promise I know."));
        PleaTalk.ClearView(ask);
        // Back to the sale once they've answered.
        Action back = () => ModSafety.Try("AskAround.Back", () =>
        {
            PlayerStore store = PlayerStore.Instance;
            if (store != null && store.currentClientInstance != null && store.currentClientInstance.GetClientBlueprint() == c)
            {
                NegociationUIManager.Instance.OpenUI();
            }
        });
        int room = PleaTalk.MaxChoices() - 1;
        // Someone taken hears nothing any more, whatever you ask.
        bool taken = c.isAug || Infection.Taken(p);
        Action<string, string, Func<string>> add = (icon, mine, answer) =>
        {
            if (room-- <= 0)
            {
                return;
            }

            Dialogue d = new Dialogue().SetText("PLAYER", mine);
            Dialogue r = d.NextDialogue().SetText(c.displayName, "...");
            r.SetEndAction(back);
            PleaTalk.AddOption(ask, icon, mine, d, () =>
            {
                p.AskedAbout = People.Today();
                r.SetText(c.displayName, taken ? Tr.T("People say many things. They will say fewer.") : answer());
            });
        };

        if (SecurityNews())
        {
            add("question", Tr.T("What's Security up to?"), Security);
        }

        add("question", Tr.T("What are people saying about me?"), () => Talk(p));
        if (Favours.On && p.Owes > 0 && !taken && room-- > 0)
        {
            string mine = Tr.T("You owe me one.");
            Dialogue d = new Dialogue().SetText("PLAYER", mine);
            Favours.Offer(d.NextDialogue().SetText(c.displayName, Tr.T("I do. What do you need?")), c, p, back);
            PleaTalk.AddOption(ask, "ok", mine, d, () => { });
        }

        // Not while you still owe them for the last time.
        Person x = p.Owes < 0 ? null : Troubled(p);
        if (x != null)
        {
            add("ok", string.Format(Tr.T("Would you talk to {0} for me?"), Names.First(x.Name)), () => Promise(p, x));
        }

        Person m = Referrals.Someone(p);
        if (m != null)
        {
            add("coin", Tr.T("Know anyone with something to sell?"), () => Referrals.SendSeller(p, m));
        }

        string no = Tr.T("Never mind.");
        PleaTalk.AddOption(ask, "cancel", no, new Dialogue().SetText("PLAYER", no).SetEndAction(back), () => { });
        return ask;
    }

    // ----- what's being said -------------------------------------------------

    // The loudest story going round that they could have heard: bad news first.
    private static string Talk(Person p)
    {
        int today = People.Today();
        List<string> mine = Kin.LinksOf(p).Select(l => l.To).ToList();
        var stories = People.State.All.Values
            .Where(q => q != p && q.Fate == People.Alive && !q.OffScreen && !q.Unique && !Infection.Taken(q) && today - q.LastDay <= 20 && (q.Faction == p.Faction || mine.Contains(q.Id)))
            .Select(q => { string of; string deed = Gossip.Story(q, out of); return new { Who = q, Deed = deed, Of = of, Weight = Gossip.Opinion(q) }; })
            .Where(s => s.Deed != null && s.Weight != 0 && s.Of != p.Name)
            .OrderBy(s => s.Weight).ThenByDescending(s => s.Who.LastDay).ToList();
        if (stories.Count == 0)
        {
            return Tr.T("Nothing worth repeating. Down here that's a good sign.");
        }

        // Bad news first, but not the story the last one you asked told you.
        var fresh = stories.Where(s => today - s.Who.ToldDay > 6).ToList();
        fresh = fresh.Count > 0 ? fresh : stories;
        var pick = fresh[0].Weight < 0 && Rng.Next(3) > 0 ? fresh[0] : fresh[Rng.Next(fresh.Count)];
        pick.Who.ToldDay = today;
        pick.Who.HeardTold = pick.Who.HeardTold || pick.Who.Heard != 0;
        int bad = stories.Count(s => s.Weight < 0), good = stories.Count - bad;
        string more = pick.Weight < 0 && bad > 2 ? " " + Tr.T("And they're not the only one.") : pick.Weight > 0 && good > 4 && good > 2 * bad ? " " + Tr.T("Most people speak well of you, mind.") : "";
        return string.Format(pick.Weight < 0 ? Tr.T("{0} is telling people {1}.") : Tr.T("{0} speaks up for you. Says {1}."), pick.Who.Name, Gossip.Tells(pick.Who)) + more;
    }

    // ----- a word for you ------------------------------------------------------

    // Someone in their life who has something against you that talk can mend.
    private static Person Troubled(Person p)
    {
        return Kin.LinksOf(p).Select(l => { Person q; return People.State.All.TryGetValue(l.To, out q) ? q : null; })
            .Where(q => q != null && q.Fate == People.Alive && !q.Unique && !Infection.Taken(q) && string.IsNullOrEmpty(q.BloodFor)
                && (q.Grudge && !Gossip.Killing(q) || !q.Grudge && q.Heard < 0 && q.HeardTold) && !Referrals.State.Words.Exists(w => w.To == q.Id))
            .OrderByDescending(q => q.Grudge).FirstOrDefault();
    }

    private static string Promise(Person p, Person x)
    {
        Referrals.State.Words.Add(new GoodWord { By = p.Id, To = x.Id, Due = People.Today() + 1 });
        Kin.Reveal(p, x);
        if (!Favours.On)
        {
            p.GoodTrades = Math.Max(0, p.GoodTrades - 1);
            return Tr.T("I can try. You'll owe me for this one.");
        }

        return Favours.Spend(p) ? Tr.T("I can try. I owed you one, so we're even.") : Tr.T("I can try. You'll owe me for this one.");
    }

    public static int Odds(Person by, Person to)
    {
        Link l = Kin.LinksOf(by).Find(k => k.To == to.Id);
        int odds = 30 + 5 * Math.Min(8, by.GoodTrades) + (l == null ? 0 : l.Kind == "family" || l.Kind == "partner" ? 15 : l.Kind == "friend" ? 10 : l.Kind == "rival" || l.Kind == "ex" ? -20 : 0);
        string of;
        string deed = to.Grudge ? Gossip.Story(to, out of) : null;
        odds += !to.Grudge ? 20 : deed == "robbed" ? -20 : deed == "cheated" || deed == "ratted" ? -10 : 0;
        odds += to.Trait == "gullible" ? 15 : to.Trait == "sharp" ? -10 : 0;
        return Severity.For(Math.Max(5, Math.Min(90, odds)));
    }

    public static void Night()
    {
        int today = People.Today();
        foreach (GoodWord w in Referrals.State.Words.Where(x => today >= x.Due).ToList())
        {
            Referrals.State.Words.Remove(w);
            Person by, to;
            if (!People.State.All.TryGetValue(w.By, out by) || !People.State.All.TryGetValue(w.To, out to) || by.Fate != People.Alive || to.Fate != People.Alive || Gossip.Killing(to))
            {
                continue;
            }

            if (Rng.Next(100) >= Odds(by, to))
            {
                Notice.Log(string.Format(Tr.T("{0} spoke to {1} for you. {1} wouldn't hear it."), by.Name, to.Name), Notice.Neutral);
                continue;
            }

            bool grudge = to.Grudge;
            to.Grudge = false;
            to.GrudgeWhy = null;
            to.Heard = 0;
            Notice.Log(string.Format(grudge ? Tr.T("{0} spoke to {1} for you. {1} is letting the grudge go.") : Tr.T("{0} spoke to {1} for you. {1} is ready to forget what they heard."), by.Name, to.Name), Notice.Good);
        }
    }

    // ----- Security --------------------------------------------------------------

    private static bool SecurityNews()
    {
        BulletinState s = Bulletins.State;
        return Bulletins.Active() || (Features.Enabled("bulletins") && Features.OrdersPercent > 0 && s.Next != null);
    }

    private static string Security()
    {
        BulletinState s = Bulletins.State;
        if (!Bulletins.Active())
        {
            return string.Format(Tr.T("There's an order coming, tomorrow or the day after. I've seen the draft. {0} {1}"), Bulletins.Text(s.Next), Bulletins.Because(s.Next, s.NextWhy));
        }

        if (!s.Check)
        {
            return Tr.T("Nobody in plain clothes this time, from what I hear. Just the order.");
        }

        if (s.Checked)
        {
            return Tr.T("They had someone going round in plain clothes. They've been and gone.");
        }

        s.Tipped = true;
        return Tr.T("There's someone in plain clothes going round. A new face, asks about the rules. Sell strangers nothing you shouldn't.");
    }

    public static string Debug(string rest)
    {
        StoreClient c = PlayerStore.Instance != null && PlayerStore.Instance.currentClientInstance != null ? PlayerStore.Instance.currentClientInstance.GetClientBlueprint() : null;
        Person p = People.Of(c);
        if (rest == "night")
        {
            Night();
        }
        else if (rest != null && rest.StartsWith("word "))
        {
            string[] n = rest.Substring(5).Split('|');
            Referrals.State.Words.Add(new GoodWord { By = People.State.All.Values.First(q => q.Name == n[0]).Id, To = People.State.All.Values.First(q => q.Name == n[1]).Id, Due = 0 });
        }
        else if (rest == "owes" && p != null)
        {
            p.Owes = 1;
        }
        else if (rest == "trust" && p != null)
        {
            p.GoodTrades = 7;
            p.AskedAbout = -100;
        }
        else if (c != null)
        {
            Start(c);
        }

        return "shows " + Shows(c) + ", ready " + Ready(c) + ", words " + string.Join("; ", Referrals.State.Words.Select(w => w.By + " to " + w.To + " day " + w.Due).ToArray());
    }
}

// The button, right of the game's own (the wholesale layout has no room for it).
public static class AskButton
{
    public static void Add(NegotiationTabletFrame frame, TabletButton primary, TabletButton secondary, StoreClient c, bool locked)
    {
        if (frame == null || primary == null || secondary != null || !AskAround.Shows(c))
        {
            return;
        }

        TabletButton ask = TabletUI.BigButton(frame, frame.buttonHost, 425f, 0f, Tr.T("Ask"), () => ModSafety.Try("AskAround.Start", () => AskAround.Start(c)), 110f);
        ask.SetInteractable(!locked && AskAround.Ready(c));
    }
}

[HarmonyLib.HarmonyPatch(typeof(NegociationUIManager), "BuildBuying")]
public static class AskBuyingPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient storeClient, bool locked, NegotiationTabletFrame ___frame, TabletButton ___primaryButton, TabletButton ___secondaryButton)
    {
        ModSafety.Try("AskBuyingPatch", () => AskButton.Add(___frame, ___primaryButton, ___secondaryButton, storeClient, locked));
    }
}

[HarmonyLib.HarmonyPatch(typeof(NegociationUIManager), "BuildSelling")]
public static class AskSellingPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient storeClient, bool locked, NegotiationTabletFrame ___frame, TabletButton ___primaryButton, TabletButton ___secondaryButton)
    {
        ModSafety.Try("AskSellingPatch", () => AskButton.Add(___frame, ___primaryButton, ___secondaryButton, storeClient, locked));
    }
}

// The tablet only redraws when something on it changed; whether they can be
// asked is one of those things.
[HarmonyLib.HarmonyPatch(typeof(NegociationUIManager), "BuildSignature")]
public static class AskRedrawPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient storeClient, ref string __result)
    {
        if (ModSafety.TryGet("AskRedrawPatch", () => AskAround.Shows(storeClient) && AskAround.Ready(storeClient), false))
        {
            __result += "|ask";
        }
    }
}
