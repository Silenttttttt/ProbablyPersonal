using System;
using System.Collections.Generic;
using System.Linq;

// The people behind an order (1.2.0).
//
// While a Security order is up, an officer may come by to ask whether you'll
// keep to it: give your word (worth more kept, and dearer broken), pay for an
// exception (nobody else may sell it, so it pays), or give them a name. And
// someone from the corridor may come round with a paper against it: sign,
// say you can't, or tell Security who's collecting names.
public static class OrderVisits
{
    private static readonly Random Rng = ModRandom.New();
    private static BulletinState S { get { return Bulletins.State; } }

    private static bool On { get { return Bulletins.Active() && Features.Enabled("order_visits"); } }

    // Decided when the order is posted.
    public static void Plan(int today)
    {
        S.OfficerDay = Rng.Next(100) < 45 ? today : -1;
        S.PaperDay = Rng.Next(100) < 40 ? Math.Min(S.Until, today + (S.OfficerDay == today ? 1 : 0)) : -1;
        if (S.PaperDay == S.OfficerDay)
        {
            S.PaperDay = -1;    // one of them a day
        }
    }

    public static void OnGenerate(StoreClientManager m)
    {
        if (!On || m == null)
        {
            return;
        }

        if (S.OfficerDay == People.Today())
        {
            S.OfficerDay = -1;
            m.AddClient(Officer());
        }

        if (S.PaperDay == People.Today())
        {
            S.PaperDay = -1;
            Person p = Signer();
            if (p != null)
            {
                m.AddClient(Paper(p));
            }
        }
    }

    public static Dialogue Says(string player, string client)
    {
        Dialogue d = new Dialogue();
        d.SetText("PLAYER", player).NextDialogue().SetText("CLIENT", client).SetEndAction(() => DialogUIManager.Instance.CurrentClientLeave());
        return d;
    }

    // ----- the officer ----------------------------------------------------------

    public static StoreClient Officer()
    {
        StoreClient c = new StoreClient
        {
            identifier = "md_order_officer",
            displayName = LocHelper.GetLocalizedClientName("name_security_officer"),
            spriteName = SpriteDict.GetRandomSecSpriteName(),
            clientFaction = StoreClient.FACTION_SECURITY,
            clientIntent = StoreClient.ClientIntent.DIALOGUE
        };
        Dialogue ask = c.mainDialogue.SetText("CLIENT", Tr.T("Shopkeeper. You've seen the order.") + " " + Bulletins.Text(S.Rule))
            .NextDialogue().SetText("CLIENT", Tr.T("Can I put you down as keeping to it?"));
        PleaTalk.ClearView(ask);
        string yes = Tr.T("Put me down. You have my word."), later = Tr.T("I've read it. That's all.");
        PleaTalk.AddOption(ask, "ok", yes, Says(yes, Tr.T("Good. We'll remember it. Either way.")), () =>
        {
            S.Pledged = true;
            S.PledgedAt = S.Reported;
        });
        int standing = Bulletins.Standing, price = Price();
        if (S.Rule != "water_tested" && standing > -20)
        {
            string buy = string.Format(Tr.T("What would an exception cost? ({0}₵)"), price);
            PleaTalk.AddOption(ask, "coin", buy, Says(buy, Tr.T("There's a form. There's a fee. Now it says you're allowed. Keep it to yourself.")), () =>
            {
                Aftermath.TakeCash(price);
                S.Exempt = true;
                Notice.Post(Tr.T("You're exempt from this order."), string.Format(Tr.T("You paid Security {0}₵ for an exception. Until the order ends you may sell what other shops can't, and people will pay extra for it."), price), Notice.Good);
            }, () => PlayerStore.Instance != null && PlayerStore.Instance.playerCash >= price);
        }

        Person who = Suspect();
        if (who != null && PleaTalk.MaxChoices() >= 4)
        {
            string name = string.Format(Tr.T("{0} isn't keeping to it."), who.Name);
            PleaTalk.AddOption(ask, "question", name, Says(name, Tr.T("Is that so. We look after people who help us.")), () => Name(who));
        }

        PleaTalk.AddOption(ask, "cancel", later, Says(later, Tr.T("Reading it is the easy part.")), () => { });
        c.CompleteSecClient();
        c.dismissable = true;
        return c;
    }

    private static int Price()
    {
        return Severity.Scale(Bulletins.Standing >= 30 ? 60 : 110);
    }

    // Someone you could name: from the wrong side of the law, or someone with
    // a grudge against you. Never a regular.
    private static Person Suspect()
    {
        int today = People.Today();
        List<Person> pool = People.State.All.Values.Where(q => q.Fate == People.Alive && !q.OffScreen && !q.Unique && !q.Needed && !Kin.Theirs(q) && !Infection.Taken(q) && q.GoodTrades < 6
            && q.LastDay >= 0 && q.LastDay < today && today - q.LastDay <= 20 && (q.Faction == "FACTION_BLACK_MARKET" || (q.Grudge && q.Faction == StoreClient.FACTION_LOWER))).ToList();
        return pool.Count > 0 ? pool[Rng.Next(pool.Count)] : null;
    }

    private static void Name(Person who)
    {
        int today = People.Today();
        who.Fate = People.Jailed;
        who.FateDay = today;
        who.ReleaseDay = today + 5 + Rng.Next(5);
        People.Hate(who, "you reported them to Security");
        Kin.OnFate(who, "arrested");
        Street.Named();
        Rep.Mod(StoreClient.FACTION_SECURITY, 2);
        S.Favours = Math.Min(2, S.Favours + 1);
        Notice.Post(string.Format(Tr.T("Security took {0} in."), who.Name),
            string.Format(Tr.T("You gave Security {0}'s name over the order. {0} will be held for about {1} days. Security standing +2, and they'll let a breach of yours go. The street heard who talked."), who.Name, who.ReleaseDay - today), Notice.Neutral);
    }

    // ----- the paper -----------------------------------------------------------------

    private static Person Signer()
    {
        List<Person> pool = People.State.All.Values.Where(q => q.Fate == People.Alive && !q.OffScreen && !q.Unique && !q.Grudge && !Kin.Theirs(q) && !Infection.Taken(q) && q.Faction == StoreClient.FACTION_LOWER
            && q.Visits > 0 && !string.IsNullOrEmpty(q.Sprite) && Faces.Exists(q.Sprite) && q.LastDay < People.Today()).ToList();
        List<Person> known = pool.Where(q => q.GoodTrades >= 2).ToList();
        pool = known.Count > 0 ? known : pool;
        return pool.Count > 0 ? pool[Rng.Next(pool.Count)] : null;
    }

    // Someone you know at the counter to talk, not to trade.
    public static StoreClient Visitor(Person p, string id)
    {
        StoreClient c = new StoreClient();
        c.identifier = id;
        c.clientFaction = p.Faction;
        StoreClientFactionSetup.InitLowerLevelCitizen(c);
        c.clientFaction = p.Faction;
        c.clientIntent = StoreClient.ClientIntent.DIALOGUE;
        c.dismissable = true;
        c.spriteName = p.Sprite;
        c.displayName = p.Name;
        c.realName = p.Name;
        People.Pin(c, p);
        p.LastDay = People.Today();
        return c;
    }

    public static StoreClient Paper(Person p)
    {
        StoreClient c = Visitor(p, "md_order_paper");
        Dialogue ask = c.mainDialogue.SetText(p.Name, Tr.T("I'm not here to buy. Some of us are going round with a paper about Security's order."))
            .NextDialogue().SetText(p.Name, Tr.T("Enough names from enough shops and they have to look at it again. Will you sign?"));
        PleaTalk.ClearView(ask);
        string yes = Tr.T("Give me the pen."), no = Tr.T("I can't put my name on that."), tell = Tr.T("Security will hear about this.");
        PleaTalk.AddOption(ask, "ok", yes, Says(yes, Tr.T("Good. People will hear you signed.")), () =>
        {
            S.Signed = true;
            Rep.Mod(StoreClient.FACTION_LOWER, 2);
            Rep.Mod(StoreClient.FACTION_SECURITY, -2);
            People.AddTrust(p, 1.0);
            p.SignedFor = true;
            Favours.Earn(p);
            Referrals.Spark(p, "served", 40);
            Notice.Post(Tr.T("You signed against the order."), string.Format(Tr.T("You put your name on {0}'s paper against Security's order. Lower Levels +2, Security -2. If enough shops signed, the order may be withdrawn."), p.Name), Notice.Neutral);
        });
        PleaTalk.AddOption(ask, "cancel", no, Says(no, Tr.T("I understand. More than you'd think.")), () => { });
        PleaTalk.AddOption(ask, "question", tell, Says(tell, Tr.T("...I thought better of you. We all did.")), () =>
        {
            Rep.Mod(StoreClient.FACTION_SECURITY, 2);
            Rep.Mod(StoreClient.FACTION_LOWER, -3);
            People.Hate(p, "you reported them to Security");
            Street.Named();
            Notice.Post(string.Format(Tr.T("You told Security about {0}'s paper."), p.Name), string.Format(Tr.T("You told Security who was collecting names against their order. Security +2, Lower Levels -3. {0} won't forget it."), p.Name), Notice.Bad);
        });
        c.CompleteClientCreation();
        return c;
    }

    // Each morning of a signed order: did enough shops sign?
    public static bool Withdrawn()
    {
        if (!S.Signed || Rng.Next(100) >= 45)
        {
            return false;
        }

        Notice.Log(Tr.T("Security has withdrawn its order: too many names on the paper, yours among them."), Notice.Good);
        News.Add(Tr.T("Security withdraws order"), Tr.T("Station Security has withdrawn its latest order for Lower Levels traders after a petition signed by shopkeepers across the corridors. A spokesman called it a scheduled review."), 2);
        return true;
    }
}
