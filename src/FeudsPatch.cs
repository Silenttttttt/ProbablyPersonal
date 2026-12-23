using System;
using System.Collections.Generic;
using System.Linq;

// People settle things between themselves. Someone with a rival (or someone
// who is owed money) sometimes asks at the counter for a weapon to deal with
// them; sell one and over the next nights they may go after that person. A
// killing makes the paper, the killer is usually caught, the victim's people
// turn on the killer, and some of them find out where the weapon came from.
// Without a weapon from you, feuds still flare now and then: a beating, a
// fight that sends someone to the clinic. You hear about it the way anyone
// would, in the morning report or the paper.
public static class Feuds
{
    private static readonly Random Rng = ModRandom.New();
    public static bool ForceNext; // debug: the next person with a foe asks, and acts that night

    private static IEnumerable<Person> Foes(Person p)
    {
        foreach (Link l in p.Links ?? new List<Link>())
        {
            Person q;
            if (l != null && (l.Kind == "rival" || l.Kind == "owed") && l.To != null
                && People.State.All.TryGetValue(l.To, out q) && q.Fate == People.Alive && q.Id != p.Id && !People.Protected(q))
            {
                yield return q;
            }
        }
    }

    private static string First(Person p)
    {
        return Names.First(p.Name ?? "");
    }

    // ----- at the counter -------------------------------------------------

    // Someone here for work (the lottery representative selling tickets, Billy
    // on his story visits) doesn't shop for a weapon to settle a grudge.
    private static bool OnTheJob(StoreClient c)
    {
        return c.identifier == "lotteryRep" || BillyStory.IsBilly(c);
    }

    public static void OnAdmitted(StoreClient c)
    {
        Person p = People.Of(c);
        if (c == null || p == null || c.isAug || p.Unique || p.Fate != People.Alive || c.mainDialogue == null
            // Only someone who came to buy: a seller delivering a batch
            // (a chemist, a junker) asking for a weapon on top came out of nowhere.
            || c.clientIntent != StoreClient.ClientIntent.BUY || c.isOfferWholesale
            || p.FeudAskDay == People.Today() || p.ArmedDay >= 0 && People.Today() - p.ArmedDay < 7
            || OnTheJob(c) || (c.useClientBudget && c.GetBudget() <= 0))
        {
            return;
        }

        List<Person> foes = Foes(p).ToList();
        if (foes.Count == 0 || (!ForceNext && Rng.Next(100) >= 25))
        {
            return;
        }

        Person foe = foes[Rng.Next(foes.Count)];
        p.FeudAskDay = People.Today();
        p.FeudWith = foe.Id;
        foreach (string tag in new[] { "WEAPON", "FIREARM" })
        {
            if (!c.clientBuyingTagList.Contains(tag))
            {
                c.clientBuyingTagList.Add(tag);
            }
        }

        bool money = (p.Links ?? new List<Link>()).Any(l => l.To == foe.Id && l.Kind == "owed");
        string them = foe.Name;
        string[] asks = money
            ? new[]
            {
                them + Tr.T(" owes me and keeps laughing about it. I need something that stops the laughing."),
                Tr.T("I lent ") + them + Tr.T(" money. I'm done asking nicely. Got anything with an edge? Or a trigger?"),
                them + Tr.T(" won't pay. Maybe ") + Pron.Fill(foe, "{they}") + Tr.T("'ll pay attention to the right tool. You sell those?"),
                Tr.T("If you had a blade, or something louder, I'd take it. ") + them + Tr.T(" and I need to talk about what ") + Pron.Fill(foe, Tr.T("{they} owe{s}")) + Tr.T(" me.")
            }
            : new[]
            {
                them + Tr.T(" has been making my life hell. If you've got something that'd make ") + Pron.Fill(foe, "{them}") + Tr.T(" think twice, I'm buying."),
                Tr.T("You know ") + them + Tr.T("? Then you know why I need a weapon."),
                Tr.T("I want something that ends arguments. Mine is with ") + them + ".",
                Tr.T("Don't ask what it's for. ...Fine. It's for ") + them + Tr.T(". Got anything?"),
                Tr.T("Every time I walk past ") + them + ", " + Pron.Fill(foe, Tr.T("{they} start{s}")) + Tr.T(" something. Not anymore. What have you got that cuts or shoots?")
            };
        Say(c, asks[Rng.Next(asks.Length)]);
        // They said it out loud: now you know about the two of them.
        Kin.Reveal(p, foe);
    }

    private static void Say(StoreClient c, string text)
    {
        Dialogue at = c.mainDialogue;
        int guard = 0;
        while (at.nextDialogue != null && (at.choices == null || at.choices.Count == 0) && guard++ < 3)
        {
            at = at.nextDialogue;
        }

        if (at.choices != null && at.choices.Count > 0)
        {
            return;
        }

        Dialogue line = new Dialogue();
        line.SetText(c.displayName, text);
        line.nextDialogue = at.nextDialogue;
        at.nextDialogue = line;
    }

    public static void OnSold(StoreClient c, GameItem item)
    {
        Person p = People.Of(c);
        List<string> types = item != null ? item.GetGameItemType() : null;
        if (p == null || types == null || string.IsNullOrEmpty(p.FeudWith) || p.FeudAskDay != People.Today()
            || !(types.Contains("WEAPON") || types.Contains("FIREARM")))
        {
            return;
        }

        p.ArmedDay = People.Today();
        p.ArmedGun = p.ArmedGun || types.Contains("FIREARM");
    }

    // ----- overnight --------------------------------------------------------

    public static void Night()
    {
        int today = People.Today();
        foreach (Person p in People.State.All.Values.Where(q => q.ArmedDay >= 0).ToList())
        {
            Person foe;
            if (p.Fate != People.Alive || string.IsNullOrEmpty(p.FeudWith) || !People.State.All.TryGetValue(p.FeudWith, out foe) || foe.Fate != People.Alive || People.Protected(foe) || today - p.ArmedDay > 6)
            {
                Disarm(p);
                continue;
            }

            if (ForceNext || Rng.Next(100) < (p.ArmedGun ? 35 : 22))
            {
                Clash(p, foe, true, ForceNext ? 100 : p.ArmedGun ? 60 : 30);
                Disarm(p);
                ForceNext = false;
            }
        }

        // Feuds flare without your help too, now and then.
        if (Rng.Next(100) < 6)
        {
            List<Person> angry = People.State.All.Values.Where(q => q.Fate == People.Alive && !People.Protected(q) && q.Visits > 0 && Foes(q).Any()).ToList();
            if (angry.Count > 0)
            {
                Person a = angry[Rng.Next(angry.Count)];
                List<Person> foes = Foes(a).ToList();
                Clash(a, foes[Rng.Next(foes.Count)], false, 8);
            }
        }
    }

    private static void Disarm(Person p)
    {
        p.ArmedDay = -1;
        p.ArmedGun = false;
        p.FeudWith = null;
    }

    private static void Clash(Person a, Person b, bool armedByYou, int lethal)
    {
        int today = People.Today();
        Kin.Reveal(a, b);
        string weapon = armedByYou ? (a.ArmedGun ? Tr.T("a gun") : Tr.T("a blade")) : Tr.T("bare hands");
        if (Rng.Next(100) >= lethal)
        {
            string[] hurt =
            new[] {
                a.Name + Tr.T(" and ") + b.Name + Tr.T(" finally went at each other. ") + b.Name + Tr.T(" is at the clinic."),
                a.Name + Tr.T(" caught up with ") + b.Name + Tr.T(" in a stairwell. ") + First(b) + Tr.T(" will live, but won't forget it."),
                Tr.T("A fight on the corridor: ") + a.Name + Tr.T(" put ") + b.Name + Tr.T(" in the clinic."),
                b.Name + Tr.T(" got the worst of it when ") + a.Name + Tr.T(" came looking. Nobody called Security.")
            };
            Notice.Log(Tr.T("Corridor talk: ") + hurt[Rng.Next(hurt.Length)] + (armedByYou ? " " + First(a) + Tr.T(" had ") + weapon + Tr.T(" from your shop.") : ""), armedByYou ? Notice.Bad : Notice.Neutral);
            if (armedByYou && Rng.Next(100) < 40) People.Hate(b, First(a) + " hurt them with a weapon from your shop");
            return;
        }

        b.Fate = People.Dead;
        b.FateDay = today;
        Ledger(today, b, "killed by " + a.Name);
        bool caught = Rng.Next(100) < 70;
        if (caught)
        {
            a.Fate = People.Jailed;
            a.FateDay = today;
            a.ReleaseDay = today + 14 + Rng.Next(15);
            Ledger(today, a, "arrested for killing " + b.Name);
        }

        News.Add(Tr.T("Killed over a feud"),
            b.Name + Tr.T(" was found dead on the Lower Levels. Neighbours say ") + a.Name + Tr.T(" had been after ") + Pron.Fill(b, "{them}") + Tr.T(" for weeks")
            + (armedByYou ? Tr.T(", and came with ") + weapon + Tr.T(" bought at a corridor shop") : "") + ". "
            + (caught ? a.Name + Tr.T(" is in Security holding.") : Tr.T("Security has not made an arrest.")), 3);
        Notice.Log(b.Name + Tr.T(" was killed by ") + a.Name + (armedByYou ? Tr.T(", with ") + weapon + Tr.T(" from your shop") : "") + ". " + (caught ? First(a) + Tr.T(" is in holding.") : First(a) + Tr.T(" is still out there.")), Notice.Bad);

        // The victim's people turn on the killer, and some find out where the
        // weapon came from.
        List<string> blame = new List<string>();
        foreach (Link l in b.Links ?? new List<Link>())
        {
            Person q;
            if (l == null || l.To == null || l.To == a.Id || !People.State.All.TryGetValue(l.To, out q) || q.Fate != People.Alive
                || !(l.Kind == "family" || l.Kind == "partner" || l.Kind == "friend" || l.Kind == "crew"))
            {
                continue;
            }

            Kin.Feud(q, a);
            if (armedByYou && Rng.Next(100) < 50)
            {
                People.Hate(q, "the weapon that killed " + b.Name + " came from your shop");
                blame.Add(q.Name);
            }
        }

        if (blame.Count > 0)
        {
            Notice.Log(News.JoinNames(blame) + (blame.Count == 1 ? Tr.T(" knows") : Tr.T(" know")) + Tr.T(" where the weapon that killed ") + b.Name + Tr.T(" came from."), Notice.Bad);
        }
    }

    private static void Ledger(int day, Person p, string kind)
    {
        People.State.Ledger.Add(new FateEvent { Day = day, Name = p.Name, Role = p.Role, Faction = p.Faction, Kind = kind, Figure = p.Unique });
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreReputation), "OnItemTraded")]
public static class FeudsTradePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient storeClient, bool isPlayerSold, GameItem gameItem)
    {
        if (isPlayerSold)
        {
            ModSafety.Try("Feuds.OnSold", () => Feuds.OnSold(storeClient, gameItem));
        }
    }
}
