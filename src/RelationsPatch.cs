using System.Linq;
using System;
using System.Collections.Generic;

// Relations: the people in the registry know each other.
//
// Every named walk-in can be tied to others already on the station: family,
// a partner, a friend, someone they work with, a rival, or a debt. Named
// faction figures collect followers the same way. What happens to one person
// travels along those ties:
//
//   kill or arrest someone  -> family, partner, friends and crew hold it
//                              against you; some come to settle it in person
//                           -> their rivals, and people who owed them money,
//                              think better of you
//   become someone's trusted regular -> the people close to them warm to you
//
// One hop only. Chains still form on their own: shoot the brother who came
// for his sister and his own friends are next.

public sealed class Link
{
    public string To;
    public string Kind;
    public string Role;   // family/partner/ex: what To is to its owner (sibling, parent, child, cousin, married, dating)
}

public static class Kin
{
    private static readonly Random Rng = ModRandom.New();

    public static List<Link> LinksOf(Person p)
    {
        return p.Links ?? (p.Links = new List<Link>());
    }

    // What the player has been told. A tie is known once the walk-in banner
    // named it, news of it reached you (a death, a gift, corridor talk) or
    // someone told you about it; only known ties show on the People tab.
    public static string TieKey(string a, string b)
    {
        return string.CompareOrdinal(a, b) < 0 ? a + "|" + b : b + "|" + a;
    }

    public static void Reveal(Person a, Person b)
    {
        if (a != null && b != null && a.Id != null && b.Id != null)
        {
            People.State.KnownTies.Add(TieKey(a.Id, b.Id));
        }
    }

    // Something you'll only read about in the morning report: the tie is
    // known once the report is in front of you, not before.
    public static void RevealLater(Person a, Person b)
    {
        if (a != null && b != null && a.Id != null && b.Id != null)
        {
            People.State.PendingTies.Add(TieKey(a.Id, b.Id));
        }
    }

    public static void RevealPending()
    {
        if (People.State.PendingTies == null)
        {
            People.State.PendingTies = new HashSet<string>();
            return;
        }

        People.State.KnownTies.UnionWith(People.State.PendingTies);
        People.State.PendingTies.Clear();
    }

    public static bool Known(Person a, Person b)
    {
        return a != null && b != null && a.Id != null && b.Id != null && People.State.KnownTies.Contains(TieKey(a.Id, b.Id));
    }

    // Saves from before ties were tracked: what the walk-in banner would have
    // named for everyone you have met.
    public static void BackfillKnown()
    {
        if (People.State.KnownVersion > 0)
        {
            return;
        }

        People.State.KnownVersion = 1;
        foreach (Person p in People.State.All.Values.ToList())
        {
            if (p.Visits <= 0 || p.OffScreen)
            {
                continue;
            }

            int shown = 0;
            foreach (Link link in LinksOf(p))
            {
                Person q;
                if (shown < 2 && link.To != null && People.State.All.TryGetValue(link.To, out q))
                {
                    Reveal(p, q);
                    shown++;
                }
            }
        }
    }

    // What q is to p, short, for a bracket after q's name: "her mother",
    // "his friend", "their crewmate".
    public static string Relation(Person p, Link l, Person q)
    {
        string what = RelWord(l, q);
        return what == null ? null : string.Format(Tr.T("{0}'s {1}"), Names.First(p.Name), what);
    }

    // The bare word: "mother", "friend", "crewmate".
    public static string RelWord(Link l, Person q)
    {
        if (l == null || q == null)
        {
            return null;
        }

        string what = RoleName(l, q);
        if (what == null)
        {
            switch (l.Kind)
            {
                case "friend": what = Tr.T("friend"); break;
                case "crew": what = Tr.T("crewmate"); break;
                case "follows": what = Tr.T("boss"); break;
                case "leads": what = Tr.T("follower"); break;
                case "rival": what = Tr.T("rival"); break;
                default: return null;
            }
        }

        return what;
    }

    // "Gisela Moretti (Zofia's sister)": who they are to someone else, for the
    // report. Their name alone when no tie is known.
    public static string Tagged(Person p, string otherName)
    {
        if (p == null)
        {
            return "";
        }

        Person other = string.IsNullOrEmpty(otherName) ? null : People.State.All.Values.FirstOrDefault(q => q.Name == otherName);
        Link l = other == null ? null : LinksOf(other).FirstOrDefault(x => x.To == p.Id);
        string role = l == null ? null : RoleName(l, p);
        if (role == null && l != null)
        {
            role = l.Kind == "friend" ? Tr.T("friend") : l.Kind == "crew" ? Tr.T("crewmate") : l.Kind == "partner" ? Tr.T("partner") : l.Kind == "family" ? Tr.T("relative") : null;
        }

        return role == null ? p.Name : p.Name + " (" + string.Format(Tr.T("{0}'s {1}"), Names.First(otherName), role) + ")";
    }

    private static string Phrase(string kind)
    {
        switch (kind)
        {
            case "family": return Tr.T("family of {0}");
            case "partner": return Tr.T("partner of {0}");
            case "friend": return Tr.T("friend of {0}");
            case "crew": return Tr.T("works with {0}");
            case "follows": return Tr.T("follows {0}");
            case "leads": return Tr.T("looks after {0}");
            case "rival": return Tr.T("rival of {0}");
            case "owes": return Tr.T("owes money to {0}");
            case "owed": return Tr.T("is owed money by {0}");
            case "ex": return Tr.T("ex-partner of {0}");
            default: return Tr.T("knows {0}");
        }
    }

    // Each morning: whoever blames you for a death and is due comes to the
    // counter, as themselves.
    public static void BloodVisits()
    {
        int today = People.Today();
        foreach (Person q in People.State.All.Values.Where(x => x.BloodDay >= 0 && today >= x.BloodDay).ToList())
        {
            q.BloodDay = -1;
            if (q.Fate == People.Alive && !string.IsNullOrEmpty(q.BloodFor) && !q.Settled)
            {
                if (q.OffScreen)
                {
                    Referrals.Blood(q);
                    continue;
                }

                FakeTrade.Bring(q, false);
            }
        }
    }

    // Someone now has it in for someone else (a killing, a beating).
    public static void Feud(Person a, Person b)
    {
        if (a != null && b != null && a.Id != b.Id)
        {
            LinksOf(a).RemoveAll(l => l.To == b.Id && l.Kind != "family");
            LinksOf(b).RemoveAll(l => l.To == a.Id && l.Kind != "family");
            Connect(a, b, "rival");
            Reveal(a, b);
        }
    }

    // "sister of", "husband of"; the plain phrase for other ties. `who` is the
    // person being described, `kind` and `role` their tie as seen from them.
    private static string RolePhrase(string kind, string role, Person who, string other)
    {
        string name = RoleName(new Link { Kind = kind, Role = role }, who);
        return string.Format(name != null ? Tr.T("{0} of {1}").Replace("{0}", name).Replace("{1}", "{0}") : Phrase(kind), other);
    }

    private static string Inverse(string kind)
    {
        switch (kind)
        {
            case "owes": return "owed";
            case "owed": return "owes";
            case "follows": return "leads";
            case "leads": return "follows";
            default: return kind;
        }
    }

    // The living people close to them: who hears what you said to them.
    public static List<Person> Close(Person p)
    {
        List<Person> close = new List<Person>();
        foreach (Link link in LinksOf(p))
        {
            Person q;
            if (IsClose(link.Kind) && People.State.All.TryGetValue(link.To, out q) && q.Fate == People.Alive)
            {
                close.Add(q);
            }
        }

        return close;
    }

    public static bool IsClose(string kind)
    {
        return kind == "family" || kind == "partner" || kind == "friend" || kind == "crew" || kind == "follows" || kind == "leads";
    }

    // A wanted figure arrives with a crew: one or two of their faction's walk-ins
    // run with them, so what happens to the boss reaches those people.
    public static void GiveCrew(Person boss)
    {
        if (boss == null || LinksOf(boss).Count > 0)
        {
            return;
        }

        List<Person> pool = new List<Person>();
        foreach (Person q in People.State.All.Values)
        {
            if (!q.Unique && q.Fate == People.Alive && !q.OffScreen && q.Faction == boss.Faction && LinksOf(q).Count < 4)
            {
                pool.Add(q);
            }
        }

        int n = Math.Min(pool.Count, 1 + Rng.Next(2));
        for (int i = 0; i < n; i++)
        {
            Person q = pool[Rng.Next(pool.Count)];
            pool.Remove(q);
            Connect(q, boss, "crew");
        }
    }

    // Another mod's character belongs to that mod's story: no relatives,
    // friends or rivals made up for them (1.0.97).
    public static bool Theirs(Person p)
    {
        return p != null && !string.IsNullOrEmpty(p.FromMod);
    }

    private static string Connect(Person a, Person b, string kind, string role = null)
    {
        if (Theirs(a) || Theirs(b))
        {
            return null;
        }

        foreach (Link existing in LinksOf(a))
        {
            if (existing.To == b.Id)
            {
                return existing.Role;
            }
        }

        role = role ?? RandomRole(kind);
        // One mother and one father at most: a second parent of the same
        // gender (or a third parent) becomes a cousin instead.
        if (kind == "family" && ((role == "parent" && !ParentSlotFree(a, b)) || (role == "child" && !ParentSlotFree(b, a))))
        {
            role = "cousin";
        }

        LinksOf(a).Add(new Link { To = b.Id, Kind = kind, Role = role });
        LinksOf(b).Add(new Link { To = a.Id, Kind = Inverse(kind), Role = InverseRole(role) });
        return role;
    }

    // Family and partners are someone in particular: a sister, a father, a
    // husband, a girlfriend.
    private static string RandomRole(string kind)
    {
        int roll = Rng.Next(100);
        switch (kind)
        {
            case "family": return roll < 40 ? "sibling" : roll < 60 ? "parent" : roll < 80 ? "child" : "cousin";
            case "partner":
            case "ex": return roll < 50 ? "married" : "dating";
            default: return null;
        }
    }

    private static string InverseRole(string role)
    {
        return role == "parent" ? "child" : role == "child" ? "parent" : role;
    }

    // Could `parent` be one more parent of `child`?
    private static bool ParentSlotFree(Person child, Person parent)
    {
        int g = People.GenderOf(parent);
        int count = 0;
        foreach (Link l in LinksOf(child))
        {
            Person q;
            if (l.Kind != "family" || l.Role != "parent" || l.To == parent.Id || !People.State.All.TryGetValue(l.To, out q))
            {
                continue;
            }

            count++;
            if (g != 0 && People.GenderOf(q) == g)
            {
                return false;
            }
        }

        return count < 2;
    }

    // Saves where someone got two fathers (roles were rolled per tie): the
    // extra parents become cousins, the same from both sides.
    private static void FixParents()
    {
        // One side of a family or partner tie with no role (Brigid's "family"
        // link to her daughter): take it from the other side.
        foreach (Person p in People.State.All.Values)
        {
            foreach (Link l in LinksOf(p))
            {
                Person q;
                if (l.Role != null || RandomRole(l.Kind) == null || l.To == null || !People.State.All.TryGetValue(l.To, out q))
                {
                    continue;
                }

                Link back = LinksOf(q).FirstOrDefault(b => b.To == p.Id && b.Role != null);
                l.Role = back != null ? InverseRole(back.Role) : RandomRole(l.Kind);
            }
        }

        foreach (Person p in People.State.All.Values)
        {
            List<Link> parents = new List<Link>();
            foreach (Link l in LinksOf(p))
            {
                if (l.Kind == "family" && l.Role == "parent" && l.To != null && People.State.All.ContainsKey(l.To))
                {
                    parents.Add(l);
                }
            }

            HashSet<int> genders = new HashSet<int>();
            int kept = 0;
            foreach (Link l in parents)
            {
                int g = People.GenderOf(People.State.All[l.To]);
                if (kept < 2 && (g == 0 || genders.Add(g)))
                {
                    kept++;
                    continue;
                }

                l.Role = "cousin";
                foreach (Link back in LinksOf(People.State.All[l.To]))
                {
                    if (back.To == p.Id && back.Kind == "family")
                    {
                        back.Role = "cousin";
                    }
                }
            }
        }
    }

    // Saves from before ties had roles: give each one, the same from both sides.
    public static void BackfillRoles()
    {
        if (People.State.RoleVersion >= 3)
        {
            return;
        }

        bool fresh = People.State.RoleVersion == 0;
        People.State.RoleVersion = 3;
        foreach (Person p in fresh ? People.State.All.Values : Enumerable.Empty<Person>())
        {
            foreach (Link l in LinksOf(p))
            {
                Person q;
                if (l.Role != null || l.To == null || RandomRole(l.Kind) == null || !People.State.All.TryGetValue(l.To, out q))
                {
                    continue;
                }

                l.Role = RandomRole(l.Kind);
                foreach (Link back in LinksOf(q))
                {
                    if (back.To == p.Id && back.Kind == Inverse(l.Kind))
                    {
                        back.Role = InverseRole(l.Role);
                    }
                }
            }
        }

        FixParents();
    }

    // What `to` is to the owner of a family or partner link, in words:
    // "sister", "husband", "ex-girlfriend". Null for other kinds of tie.
    public static string RoleName(Link l, Person to)
    {
        int g = People.GenderOf(to);
        string role = l == null ? null : l.Role;
        switch (l == null ? null : l.Kind)
        {
            case "family":
                switch (role)
                {
                    case "sibling": return g > 0 ? Tr.T("sister") : g < 0 ? Tr.T("brother") : Tr.T("sibling");
                    case "parent": return g > 0 ? Tr.T("mother") : g < 0 ? Tr.T("father") : Tr.T("parent");
                    case "child": return g > 0 ? Tr.T("daughter") : g < 0 ? Tr.T("son") : Tr.T("child");
                    case "cousin": return Tr.T("cousin");
                    default: return Tr.T("family");
                }

            case "partner":
                return role == "married" ? (g > 0 ? Tr.T("wife") : g < 0 ? Tr.T("husband") : Tr.T("spouse")) : (g > 0 ? Tr.T("girlfriend") : g < 0 ? Tr.T("boyfriend") : Tr.T("partner"));
            case "ex":
                return role == "married" ? (g > 0 ? Tr.T("ex-wife") : g < 0 ? Tr.T("ex-husband") : Tr.T("ex")) : (g > 0 ? Tr.T("ex-girlfriend") : g < 0 ? Tr.T("ex-boyfriend") : Tr.T("ex"));
            default: return null;
        }
    }

    private static string LastName(string name)
    {
        int space = name.LastIndexOf(' ');
        return space > 0 ? name.Substring(space + 1) : name;
    }

    // A new face arrives on the station already tied to people who are here.
    public static void OnCreated(Person p)
    {
        // Billy has nobody: that's his story.
        if (BillyStory.IsHim(p))
        {
            return;
        }

        if (TryBecomeMentioned(p))
        {
            return;
        }

        MaybeMention(p);
        List<Person> sameFaction = new List<Person>();
        List<Person> others = new List<Person>();
        List<Person> figures = new List<Person>();

        foreach (Person q in People.State.All.Values)
        {
            if (q.Id == p.Id || q.Fate == People.Dead || q.OffScreen || LinksOf(q).Count >= 4 || BillyStory.IsHim(q))
            {
                continue;
            }

            if (q.Unique)
            {
                if (!Theirs(q) && q.Faction == p.Faction && !string.IsNullOrEmpty(q.Faction) && q.Name != q.Role)
                {
                    figures.Add(q);
                }

                continue;
            }

            if (q.Faction == p.Faction)
            {
                sameFaction.Add(q);
            }
            else
            {
                others.Add(q);
            }
        }

        if (sameFaction.Count > 0 && Rng.Next(100) < 35)
        {
            Person q = sameFaction[Rng.Next(sameFaction.Count)];
            int roll = Rng.Next(100);
            if (roll < 25)
            {
                int space = p.Name.LastIndexOf(' ');
                if (space > 0)
                {
                    p.Name = p.Name.Substring(0, space + 1) + LastName(q.Name);
                }

                Connect(p, q, "family");
            }
            else if (roll < 40)
            {
                // Most married couples share a name.
                if (Connect(p, q, "partner") == "married" && Rng.Next(100) < 60)
                {
                    int space = p.Name.LastIndexOf(' ');
                    if (space > 0)
                    {
                        p.Name = p.Name.Substring(0, space + 1) + LastName(q.Name);
                    }
                }
            }
            else if (roll < 65)
            {
                Connect(p, q, "friend");
            }
            else if (roll < 85)
            {
                Connect(p, q, "crew");
            }
            else
            {
                Connect(p, q, "rival");
            }
        }

        if (others.Count > 0 && Rng.Next(100) < 15)
        {
            Person q = others[Rng.Next(others.Count)];
            int roll = Rng.Next(100);
            Connect(p, q, roll < 40 ? "rival" : (roll < 70 ? "owes" : (roll < 85 ? "owed" : "friend")));
        }

        if (figures.Count > 0 && Rng.Next(100) < 20)
        {
            Connect(p, figures[Rng.Next(figures.Count)], "follows");
        }

        // Nobody is alone on the station: someone in their life, at least.
        if (LinksOf(p).Count == 0)
        {
            MaybeMention(p, true);
        }
    }

    // A tie the story writes (CastTies), not a random one.
    public static string Tie(Person a, Person b, string kind, string role = null)
    {
        return a == null || b == null || a.Id == b.Id ? null : Connect(a, b, kind, role);
    }

    // Someone with no ties at all gets one person in their life (older saves,
    // story figures). Returns false when the station is full of mentions.
    public static bool EnsureSomeone(Person p)
    {
        if (p == null || LinksOf(p).Count > 0)
        {
            return true;
        }

        MaybeMention(p, true);
        return LinksOf(p).Count > 0;
    }

    // ----- people you have not met yet -----------------------------------

    private static int _seq;

    // Most people arrive with someone in their life you have never seen: a
    // sister, an ex, a crewmate, someone they owe. Those people exist in the
    // registry off-screen and may walk in one day as themselves.
    private static Person MaybeMention(Person p, bool always = false, bool close = false)
    {
        if (Theirs(p))
        {
            return null;
        }

        if (!always && Rng.Next(100) >= 50)
        {
            return null;
        }

        int off = 0;
        foreach (Person q in People.State.All.Values)
        {
            if (q.OffScreen)
            {
                off++;
            }
        }

        if (off >= 160)
        {
            return null;
        }

        int roll = Rng.Next(100);
        string kind = roll < 30 ? "family" : roll < 45 ? "partner" : roll < 55 ? "ex" : roll < 70 ? "friend" : roll < 82 ? "crew" : roll < 92 ? "rival" : "owes";
        // Story figures go by one name or a title ("The Butcher"): no made-up
        // relatives sharing it, just someone they know.
        if (p.Unique)
        {
            kind = roll < 45 ? "friend" : roll < 75 ? "crew" : "rival";
        }

        if (close && !IsClose(kind))
        {
            kind = roll % 2 == 0 ? "friend" : "family";
        }

        string surname = kind == "family" ? LastName(p.Name) : null;
        Person m = new Person
        {
            Id = "o:" + People.Today() + ":" + (++_seq) + ":" + Rng.Next(100000),
            Name = People.RandomName(Rng.Next(2) == 0, surname),
            Role = "",
            Faction = kind == "rival" || kind == "owes" ? null : p.Faction,
            OffScreen = true
        };
        People.State.All[m.Id] = m;
        Connect(p, m, kind);
        return m;
    }

    // Someone close to them you haven't heard of yet (Referrals).
    public static Person MentionClose(Person p)
    {
        return LinksOf(p).Count < 6 ? MaybeMention(p, true, true) : null;
    }

    // Written characters (Billy's daughter, Leroy) only walk in as themselves.
    public static bool Written(Person q)
    {
        return q.Unique || (q.Id != null && q.Id.StartsWith("o:cast:", StringComparison.Ordinal));
    }

    // Who the next new walk-in turns out to be, when someone sent them.
    public static Person Expected;

    // How likely someone you've heard of is to be the next to come: the
    // better you stand with the people who know them, the likelier. Nobody
    // sends their sister to a shop they hate.
    private static int Pull(Person m)
    {
        int pull = 1;
        foreach (Link link in LinksOf(m))
        {
            Person q;
            if (!IsClose(link.Kind) || !People.State.All.TryGetValue(link.To, out q) || q.Fate == People.Dead)
            {
                continue;
            }

            if (q.Grudge && string.IsNullOrEmpty(m.BloodFor))
            {
                return 0;
            }

            pull += q.GoodTrades >= 6 ? 6 : q.GoodTrades >= 2 ? 2 : 0;
        }

        return pull;
    }

    // Someone this newcomer could be: heard of, same people, the gender the
    // name says, picked by who knows them.
    private static Person Heard(Person p)
    {
        if (Rng.Next(100) >= (Referrals.On ? 60 : 30))
        {
            return null;
        }

        int gender = People.GenderOf(p);
        List<Person> pool = People.State.All.Values.Where(q => q.OffScreen && q.Fate == People.Alive && !Written(q) && !Referrals.Expecting(q)
            && (q.Faction == null || q.Faction == p.Faction) && LinksOf(q).Count > 0 && People.NameGender(q.Name) == gender).ToList();
        List<int> pull = pool.Select(q => Referrals.On ? Pull(q) : 1).ToList();
        int total = pull.Sum();
        if (total <= 0)
        {
            return null;
        }

        int at = Rng.Next(total), i = 0;
        while ((at -= pull[i]) >= 0)
        {
            i++;
        }

        return pool[i];
    }

    // A new walk-in sometimes turns out to be someone already mentioned: the
    // brother of the man you shot, the partner of your regular.
    private static bool TryBecomeMentioned(Person p)
    {
        if (Theirs(p))
        {
            return false;
        }

        Person m = Expected ?? Heard(p);
        if (m == null)
        {
            return false;
        }

        // They come under the name you heard.
        p.Name = m.Name;
        foreach (Link link in LinksOf(m))
        {
            Person other;
            if (!People.State.All.TryGetValue(link.To, out other))
            {
                continue;
            }

            foreach (Link back in LinksOf(other))
            {
                if (back.To == m.Id)
                {
                    back.To = p.Id;
                }
            }

            LinksOf(p).Add(new Link { To = other.Id, Kind = link.Kind, Role = link.Role });
            if (Known(m, other))
            {
                Reveal(p, other);
            }
        }

        if (!string.IsNullOrEmpty(m.BloodFor))
        {
            p.BloodFor = m.BloodFor;
            p.Fury = m.Fury;
        }

        p.Heard = m.Heard;
        p.HeardFrom = m.HeardFrom;
        p.HeardWhat = m.HeardWhat;
        p.HeardOf = m.HeardOf;

        if (!string.IsNullOrEmpty(m.FavorFor))
        {
            p.FavorFor = m.FavorFor;
        }

        p.Grudge = p.Grudge || m.Grudge;
        p.GrudgeWhy = p.GrudgeWhy ?? m.GrudgeWhy;
        People.State.All.Remove(m.Id);
        if (Expected == null)
        {
            Referrals.Came(p);
        }

        return true;
    }

    // ----- lives go on without you ---------------------------------------

    // Each morning, maybe one thing changes between people you know of.
    public static void Drift()
    {
        if (Rng.Next(100) >= 35)
        {
            return;
        }

        List<Person> met = new List<Person>();
        foreach (Person q in People.State.All.Values)
        {
            if (!q.OffScreen && q.Fate == People.Alive && q.Visits > 0)
            {
                met.Add(q);
            }
        }

        if (met.Count == 0)
        {
            return;
        }

        Person a = met[Rng.Next(met.Count)];
        List<Link> links = LinksOf(a);

        // Two people you know who have nothing to do with each other may meet.
        if (links.Count == 0 || Rng.Next(100) < 30)
        {
            Person b = met[Rng.Next(met.Count)];
            if (b.Id == a.Id || LinksOf(b).Count >= 5)
            {
                return;
            }

            foreach (Link l in links)
            {
                if (l.To == b.Id)
                {
                    return;
                }
            }

            int r = Rng.Next(100);
            string kind = a.Faction == b.Faction ? (r < 40 ? "partner" : r < 75 ? "friend" : "rival") : (r < 50 ? "rival" : r < 80 ? "owes" : "friend");
            Connect(a, b, kind);
            Notice.Log(Tr.T("Corridor talk: ") + a.Name + " " + (kind == "partner" ? Tr.T("and ") + b.Name + Tr.T(" are seeing each other.") : kind == "friend" ? Tr.T("and ") + b.Name + Tr.T(" have become friends.") : kind == "owes" ? Tr.T("borrowed money from ") + b.Name + "." : Tr.T("and ") + b.Name + Tr.T(" can't stand each other.")), Notice.Neutral);
            return;
        }

        Link link = links[Rng.Next(links.Count)];
        Person o;
        if (!People.State.All.TryGetValue(link.To, out o) || o.Fate != People.Alive)
        {
            return;
        }

        string next = null;
        string line = null;
        switch (link.Kind)
        {
            case "partner":
                if (Rng.Next(100) < 50) { next = "ex"; line = a.Name + Tr.T(" and ") + o.Name + Tr.T(" split up."); }
                break;
            case "friend":
                if (Rng.Next(100) < 40) { next = "rival"; line = a.Name + Tr.T(" and ") + o.Name + Tr.T(" had a falling-out."); }
                break;
            case "rival":
                if (Rng.Next(100) < 35) { next = "friend"; line = a.Name + Tr.T(" and ") + o.Name + Tr.T(" buried the hatchet."); }
                break;
            case "ex":
                if (Rng.Next(100) < 20) { next = "partner"; line = a.Name + Tr.T(" and ") + o.Name + Tr.T(" are back together."); }
                break;
            case "owes":
            case "owed":
                if (Rng.Next(100) < 50) { next = ""; line = a.Name + Tr.T(" and ") + o.Name + Tr.T(" settled their debt."); }
                break;
        }

        if (next == null)
        {
            return;
        }

        links.Remove(link);
        LinksOf(o).RemoveAll(l => l.To == a.Id);
        if (next.Length > 0)
        {
            Connect(a, o, next);
        }

        Reveal(a, o);
        Notice.Log(Tr.T("Corridor talk: ") + line, Notice.Neutral);
    }

    // How hard a death hits someone tied to the dead: family and partners
    // most, friends less, people they only worked with least. Robbing the
    // dead first makes it worse; a loyal sort takes it harder, a trusting
    // one a little easier.
    public static int Fury(string kind, Person q, Person dead)
    {
        int f = kind == "family" || kind == "partner" ? 3 : kind == "friend" ? 2 : 1;
        if (dead != null && dead.GrudgeWhy != null && dead.GrudgeWhy.Contains("gunpoint"))
        {
            f++;
        }

        if (q.Trait == "loyal")
        {
            f++;
        }
        else if (q.Trait == "gullible")
        {
            f--;
        }

        return Math.Max(1, Math.Min(4, f));
    }

    // What happened to p reaches everyone tied to them.
    public static void OnFate(Person p, string what)
    {
        if (p == null)
        {
            return;
        }

        bool killed = what == "killed";
        foreach (Link link in LinksOf(p))
        {
            Person q;
            if (!People.State.All.TryGetValue(link.To, out q) || q.Fate == People.Dead)
            {
                continue;
            }

            // link.Kind reads "p <kind> q"; from q's side it is the inverse.
            string theirs = Inverse(link.Kind);
            string tie = q.Name + " (" + RolePhrase(theirs, link.Role, q, p.Name) + ")";
            RevealLater(p, q);

            if (IsClose(link.Kind))
            {
                bool distant = link.Kind == "friend" || link.Kind == "crew" || link.Kind == "follows" || link.Kind == "leads";
                if (!killed && distant && Rng.Next(100) < 50)
                {
                    continue;
                }

                int fury = killed ? Fury(link.Kind, q, p) : 0;
                if (killed && fury <= 1 && Rng.Next(100) < 40)
                {
                    // A work tie, not robbed: shaken, but it isn't theirs to answer.
                    Notice.Log(tie + Pron.Fill(p, Tr.T(" heard what happened to {them}, and keeps out of it.")), Notice.Neutral);
                    continue;
                }

                People.Hate(q, killed ? "you killed " + p.Name : what == "arrested" ? "you had " + p.Name + " arrested" : "they blame you for what happened to " + p.Name);
                if (killed && fury == 2 && Rng.Next(100) >= 55 + (q.Trait == "loyal" ? 20 : 0) - (q.Trait == "gullible" ? 20 : 0))
                {
                    // Angry enough to keep away, not to come and face you.
                    q.MournUntil = Math.Max(q.MournUntil, People.Today() + 8 + Rng.Next(7));
                    Notice.Log(tie + Pron.Fill(p, Tr.T(" blames you for {their} death and is keeping away from your shop.")), Notice.Bad);
                }
                else if (killed && fury <= 1)
                {
                    Notice.Log(tie + Pron.Fill(p, Tr.T(" heard it was you who killed {them},")) + Tr.T(" and will deal with you coldly from now on."), Notice.Bad);
                }
                else if (killed)
                {
                    q.BloodFor = p.Name;
                    q.Fury = fury;
                    q.Settled = false;
                    q.BloodDay = People.Today() + (fury >= 3 ? 1 + Rng.Next(3) : 2 + Rng.Next(4));
                    Notice.Log(tie + Pron.Fill(p, Tr.T(" knows who killed {them}. Expect a visit.")), Notice.Bad);

                    // A crime figure answers for their own people with more
                    // than a visit.
                    if (q.Unique && link.Kind == "follows" && !string.IsNullOrEmpty(q.Faction) && q.Faction != StoreClient.FACTION_SECURITY
                        && !People.State.RetaliationDay.ContainsKey(q.Faction))
                    {
                        People.State.RetaliationDay[q.Faction] = People.Today() + 1 + Rng.Next(3);
                        Notice.Log(Tagged(q, p.Name) + Tr.T(" will not let ") + p.Name + Tr.T("'s death go. Expect ") + Pron.Fill(q, "{their}") + Tr.T(" people at the storefront."), Notice.Bad);
                    }
                }
                else if (what == "died")
                {
                    Notice.Log(tie + Pron.Fill(p, Tr.T(" knows what {they} bought from you,")) + Tr.T(" and will deal with you coldly from now on."), Notice.Bad);
                }
                else
                {
                    Notice.Log(tie + Pron.Fill(p, Tr.T(" heard you had {them} arrested,")) + Tr.T(" and will deal with you coldly from now on."), Notice.Bad);
                }
            }
            else if ((link.Kind == "rival" || link.Kind == "owed") && what != "died")
            {
                // q was p's rival, or q owed p money: either way q is better off.
                q.GoodTrades += 4;
                q.FavorFor = p.Name;
                Notice.Log(tie + Pron.Fill(p, Tr.T(" is better off with {them} gone,")) + Tr.T(" and knows who to thank."), Notice.Good);
            }
            else if (link.Kind == "owes" && killed)
            {
                // p owed q money that will now never be paid.
                People.Hate(q, "you killed " + p.Name + ", who owed them money");
                Notice.Log(tie + Tr.T(" will never see that money now, and blames you."), Notice.Bad);
            }
        }
    }

    // Becoming someone's trusted regular is noticed by the people close to them.
    public static void OnTrusted(Person p)
    {
        foreach (Link link in LinksOf(p))
        {
            Person q;
            if (IsClose(link.Kind) && People.State.All.TryGetValue(link.To, out q) && q.Fate == People.Alive && !q.Grudge)
            {
                q.GoodTrades += 2;
            }
        }

        Referrals.Spark(p, "trust");
        if (LinksOf(p).Count > 0)
        {
            Notice.Log(p.Name + Pron.Fill(p, Tr.T(" trusts you now and says so to the people close to {them}.")), Notice.Good);
        }
    }

    // A gift to someone in need reaches their family and friends.
    public static void OnGift(Person p)
    {
        p.Helped = true;
        Favours.Earn(p);
        Referrals.Spark(p, "gift", 70);
        List<string> names = new List<string>();
        foreach (Link link in LinksOf(p))
        {
            Person q;
            if (IsClose(link.Kind) && People.State.All.TryGetValue(link.To, out q) && q.Fate != People.Dead)
            {
                q.GoodTrades += 3;
                q.Grudge = false;
                names.Add(Tagged(q, p.Name));
                RevealLater(p, q);
            }
        }

        if (names.Count > 0)
        {
            Notice.Log(News.JoinNames(names) + Tr.T(" heard what you did for ") + p.Name + Tr.T(", and think better of you for it."), Notice.Good);
        }
    }

    // Called when a person is about to be queued. Returns false when they
    // don't come in to trade: they wrecked the counter over a death, or
    // they're still mourning one you caused. The first visit after a killing
    // is a reckoning: they say their piece and leave without trading.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, object> Reckonings = new System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, object>();

    public static bool Reckoning(StoreClient c)
    {
        object o;
        return c != null && Reckonings.TryGetValue(c, out o);
    }

    public static bool Arrival(Person p, StoreClient c)
    {
        if (string.IsNullOrEmpty(p.BloodFor))
        {
            return true;
        }

        int today = People.Today();
        if (p.Settled)
        {
            // A killing isn't forgiven: the grudge stays for good. What you
            // said only changes how long they keep away.
            return today >= p.MournUntil;
        }

        bool returning = p.MournUntil >= 0; // threw out of the shop last time
        p.Settled = true;
        p.MournUntil = today + 14;
        PlayerStore store = PlayerStore.Instance;
        int fury = p.Fury > 0 ? p.Fury : 2;
        if (store != null && (returning || Rng.Next(100) < Severity.Against(10 + 10 * fury)))
        {
            int cost = Aftermath.TakeCash(60 + Rng.Next(100));
            Notice.Post(p.Name + Tr.T(" came for ") + p.BloodFor + Tr.T(" and wrecked the counter."),
                Tagged(p, p.BloodFor) + Tr.T(" walked in, said ") + p.BloodFor + Tr.T("'s name, and smashed up the counter before leaving: ") + (cost > 0 ? cost + Tr.T(" credits of damage. ") : Tr.T("there was nothing in the till to pay for it. ")) + Pron.Fill(p, Tr.T("{They} won't come in to trade for a long while.")),
                Notice.Bad);
            News.Add(Tr.T("Scene at corridor shop"), Tr.T("A relative of ") + p.BloodFor + Tr.T(", who died in a Lower Levels shop, returned there yesterday and tore the counter apart. Nobody called Security."), 2);
            return false;
        }

        if (c != null)
        {
            Reckon(p, c);
        }

        Notice.Toast(Tagged(p, p.BloodFor) + Tr.T(" came to face you about ") + p.BloodFor + ".");
        return true;
    }

    // Their visit is only words: the dead person's name, who they were to
    // them, and that they won't trade with you.
    private static void Reckon(Person p, StoreClient c)
    {
        Person dead = People.State.All.Values.FirstOrDefault(q => q.Name == p.BloodFor);
        Link link = dead == null ? null : LinksOf(p).FirstOrDefault(l => l.To == dead.Id);
        string rel = link != null && dead != null ? RelWord(link, dead) : null;
        string first = Names.First(p.BloodFor);
        string[][] sets =
        {
            new[] { string.Format(Tr.T("You killed my {0}, {1}."), rel ?? Tr.T("friend"), first), Tr.T("I wanted to see the face of the one who did it."), Tr.T("I'm not here to buy and I'm not here to sell. Just so you remember me.") },
            new[] { string.Format(Tr.T("{0} was my {1}."), first, rel ?? Tr.T("friend")), Tr.T("{They} came in here to trade and never came home."), Tr.T("I won't take a credit from you. Not ever.") },
            new[] { string.Format(Tr.T("Do you know who I am? {0}'s {1}."), first, rel ?? Tr.T("friend")), Tr.T("You put {them} down at this counter."), Tr.T("Look at me. That's all I came for.") },
        };
        string[] lines = sets[Rng.Next(sets.Length)];
        Dialogue d = new Dialogue();
        Dialogue at = d;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = dead != null ? Pron.Fill(dead, lines[i]) : Pron.Apply(0, lines[i]);
            at = i == 0 ? at.SetText(c.displayName, line) : at.NextDialogue().SetText(c.displayName, line);
        }

        AddReckoningChoices(p, dead, at);
        c.mainDialogue = d;
        c.clientIntent = StoreClient.ClientIntent.UNDEFINED;
        Reckonings.Add(c, new object());
    }

    // What you say back decides what they do next. Every answer ends with
    // them leaving.
    // Enough that it means something: 300, more for someone with standing.
    private static int BloodMoneyFor(Person dead)
    {
        return Severity.Scale(dead != null && (dead.Trait == "connected" || dead.Trait == "flush") ? 450 : 300);
    }

    // The family goes to Security: a statement adds to your manslaughter
    // record and brings the next inspection sooner. Money, a believed story or
    // an accepted apology keeps them away from Security.
    private static void Testify(Person p, string first)
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null || store.secData == null)
        {
            return;
        }

        int charge = Severity.Scale(150);
        store.secData.CommitCrime("MANSLAUGHTER", charge);
        Person dead = People.State.All.Values.FirstOrDefault(q => q.Name == p.BloodFor);
        if (dead != null && dead.AugTruthDay >= 0)
        {
            dead.AugCharged += charge;
        }

        Aftermath.AddInspectionPressure(Severity.Scale(5));
        Notice.Log(Tagged(p, p.BloodFor) + Tr.T(" gave Security a statement about ") + first + Tr.T("'s death. Your manslaughter record grows, and inspections come sooner."), Notice.Bad);
        Gunpoint.SentenceWarning();
    }

    // The shotgun came up while they faced you about a death.
    // Percent chance they stand there and dare you: the angrier, the likelier.
    public static int DareOdds(Person p)
    {
        int fury = p.Fury > 0 ? p.Fury : 2;
        int n = 10 + 18 * fury;
        if (p.Trait == "loyal") n += 10;
        if (p.Trait == "gullible") n -= 10;
        return Math.Max(5, Math.Min(90, n));
    }

    public static string DeadFirst(Person p)
    {
        return Names.First(p.BloodFor ?? "");
    }

    private static void GunTold(Person p, string first)
    {
        foreach (Person q in Close(p))
        {
            if (q.Name != p.BloodFor)
            {
                People.Hate(q, "you pulled a gun on " + p.Name + " when " + Pron.Fill(p, "{they}") + " came about " + first);
                RevealLater(p, q);
            }
        }

        News.Add(Tr.T("Shopkeeper pulls gun on mourner"), Tr.T("A Lower Levels shopkeeper held a shotgun on the relative of a customer who died at the same counter."), 2);
    }

    // They backed down: they won't come about it again, but the deck hears.
    public static void Cowed(Person p)
    {
        string first = DeadFirst(p);
        p.ReckonStance = "cowed";
        p.Settled = true;
        p.MournUntil = People.Today() + 21;
        bool talks = Rng.Next(100) < Severity.Against(30);
        Rep.Mod(StoreClient.FACTION_LOWER, -2, false);
        GunTold(p, first);
        if (talks)
        {
            Testify(p, first);
        }

        Notice.Post(p.Name + Tr.T(" backed down. Lower Levels reputation -2."), string.Format(Tr.T("{0} backed down from the shotgun and won't come about {1} again."), Tagged(p, p.BloodFor), first) + " " + (talks ? Pron.Fill(p, Tr.T("{They} went to Security anyway, the moment {they} were out the door.")) : Pron.Fill(p, Tr.T("{They} kept away from Security, out of fear."))) + Tr.T(" The corridor heard you pulled a gun on a grieving family: Lower Levels reputation -2."), Notice.Bad);
    }

    // They dared you, or ran: straight to Security, and they're back.
    public static void Defied(Person p, bool ran)
    {
        string first = DeadFirst(p);
        p.ReckonStance = "gun";
        Rep.Mod(StoreClient.FACTION_LOWER, -3, false);
        GunTold(p, first);
        Testify(p, first);
        if (ran)
        {
            p.Settled = true;
            p.MournUntil = People.Today() + 21;
        }
        else
        {
            p.Settled = false;
            p.BloodDay = People.Today() + 2 + Rng.Next(4);
        }

        Notice.Post(p.Name + (ran ? Tr.T(" ran to Security. Lower Levels reputation -3.") : Tr.T(" called your bluff. Lower Levels reputation -3.")),
            Tagged(p, p.BloodFor) + (ran ? string.Format(Tr.T(" ran from the shotgun straight to Security, and told everyone on the way how you answer for {0} (Lower Levels reputation -3)."), first)
                : string.Format(Pron.Fill(p, Tr.T(" stared down the shotgun over {0}, went to Security, and {they}'ll be back. Lower Levels reputation -3.")), first)), Notice.Bad);
    }

    private static void AddReckoningChoices(Person p, Person dead, Dialogue ask)
    {
        string first = Names.First(p.BloodFor);
        int bloodMoney = BloodMoneyFor(dead);
        Func<string, string> they = t => dead != null ? Pron.Fill(dead, t) : Pron.Apply(0, t);
        Action leave = () => DialogUIManager.Instance.CurrentClientLeave();
        Func<string, string, Dialogue> reply = (mine, theirs) =>
        {
            Dialogue d = new Dialogue();
            d.SetText("PLAYER", mine).NextDialogue().SetText("CLIENT", theirs).SetEndAction(leave);
            return d;
        };

        // What actually happened, and who they are, decide how it lands.
        bool robbedFirst = dead != null && dead.GrudgeWhy != null && dead.GrudgeWhy.Contains("gunpoint");
        int moneyOdds = p.Trait == "broke" ? 80 : p.Trait == "flush" ? 20 : 55;
        if (robbedFirst)
        {
            moneyOdds /= 3; // money from the one who robbed and then shot them
        }

        int lieOdds = robbedFirst ? 0 : p.Trait == "sharp" ? 15 : 35; // the corridor heard about the hold-up
        // Family takes it hardest; someone they only worked with, easiest.
        int fury = p.Fury > 0 ? p.Fury : 2;
        moneyOdds = Math.Max(0, Math.Min(95, moneyOdds + (2 - fury) * 12));
        bool takesMoney = Rng.Next(100) < moneyOdds;
        bool believes = Rng.Next(100) < lieOdds;
        string money = Tr.T("Take this, for ") + first + ". (" + bloodMoney + "₵)";
        string drew = they(Tr.T("{They} drew on me first."));
        // An apology lands only if it can be believed: not from someone who
        // robbed them first, harder with each other body at this counter.
        int otherKills = Confiscation.State != null ? Math.Max(0, Confiscation.State.Kills.Count(day => People.Today() - day <= 14) - 1) : 0;
        int sorryOdds = robbedFirst ? 0 : Severity.For(Math.Max(0, (p.Trait == "gullible" ? 60 : p.Trait == "sharp" ? 20 : 40) - 15 * otherKills + (2 - fury) * 15));
        bool acceptsSorry = Rng.Next(100) < sorryOdds;
        PleaTalk.AddOption(ask, "ok", Tr.T("I'm sorry."),
            reply(Tr.T("I'm sorry."), acceptsSorry ? Tr.T("Sorry. You say it like it weighs something. ...I won't come back for more.") : Tr.T("Sorry? ") + (robbedFirst ? Tr.T("You robbed ") + they("{them}") + Tr.T(" first. ") : "") + Tr.T("Keep it. I'm going to Security.")),
            () =>
            {
                if (acceptsSorry)
                {
                    p.ReckonStance = "sorry";
                    Notice.Post(p.Name + Tr.T(" won't come back for more."), Tr.T("You told ") + Tagged(p, p.BloodFor) + Tr.T(" you were sorry about ") + first + Tr.T(". It mended nothing, but ") + Pron.Fill(p, Tr.T("{they} won't come back for more. {They} won't forgive you either.")), Notice.Neutral);
                    return;
                }

                p.ReckonStance = "out";
                p.Settled = false;
                p.BloodDay = People.Today() + 5 + Rng.Next(6);
                Testify(p, first);
                Notice.Post(p.Name + Tr.T(" didn't believe you."), Tagged(p, p.BloodFor) + Tr.T(" didn't believe you were sorry about ") + first + (robbedFirst ? Tr.T(": you'd robbed ") + they("{them}") + Tr.T(" before you shot ") + they("{them}") : "") + ". " + Pron.Fill(p, Tr.T("{They} went to Security, and {they}'ll be back.")), Notice.Bad);
            });

        if (PlayerStore.Instance != null && PlayerStore.Instance.playerCash >= bloodMoney)
        {
            PleaTalk.AddOption(ask, "coin", money,
                reply(money, takesMoney ? Tr.T("...For the burial. Not for you.") : Tr.T("Keep your money. I didn't come to sell ") + they("{them}") + Tr.T(" to you.")),
                () =>
                {
                    if (!takesMoney)
                    {
                        p.ReckonStance = "refused";
                        Notice.Post(p.Name + Tr.T(" threw your money back."), Tagged(p, p.BloodFor) + Tr.T(" threw your money back") + (robbedFirst ? Tr.T(": you'd robbed ") + first + Tr.T(" before you shot ") + they("{them}") + "." : ".") + " " + Pron.Fill(p, Tr.T("{They} won't deal with you for a couple of weeks.")), Notice.Bad);
                        return;
                    }

                    if (PlayerStore.Instance == null || PlayerStore.Instance.playerCash < bloodMoney)
                    {
                        p.ReckonStance = "refused";
                        Notice.Post(Tr.T("You didn't have the money."), Tagged(p, p.BloodFor) + Tr.T(" watched you count out less than you offered for ") + first + Tr.T(", and left."), Notice.Bad);
                        return;
                    }

                    p.ReckonStance = "paid";
                    Aftermath.TakeCash(bloodMoney);
                    p.MournUntil = People.Today() + 5;
                    Notice.Post(p.Name + Tr.T(" took the money. -") + bloodMoney + "₵", Tagged(p, p.BloodFor) + Tr.T(" took ") + bloodMoney + Tr.T(" credits for ") + first + Tr.T("'s burial. ") + Pron.Fill(p, Tr.T("{They} still won't forgive you, but {they}'ll trade again in a few days.")), Notice.Neutral);
                },
                () => PlayerStore.Instance != null && PlayerStore.Instance.playerCash >= bloodMoney);
        }

        if (dead != null && dead.AugTruthDay >= 0)
        {
            // It was not them any more, and the longer it had them, the more
            // the family saw it too.
            int days = Math.Max(0, dead.FateDay - dead.AugDay);
            bool sees = Rng.Next(100) < Math.Min(85, 40 + 8 * days);
            string augLine = they(Tr.T("That wasn't {them} any more. It was an aug wearing {their} face."));
            PleaTalk.AddOption(ask, "question", augLine,
                reply(augLine, sees ? they(Tr.T("...The way {they} talked, at the end. The nights {they} didn't sleep. ...I think I knew.")) : Tr.T("Don't you dare. ") + they(Tr.T("{They} were tired, that's all."))),
                () =>
                {
                    if (sees)
                    {
                        p.ReckonStance = "believed";
                        Infection.RevealTruth(dead, true);
                        return;
                    }

                    p.ReckonStance = "out";
                    p.Settled = false;
                    p.BloodDay = Math.Max(p.BloodDay, dead.AugTruthDay + 1);
                    Notice.Post(p.Name + Tr.T(" won't hear it."), Tagged(p, p.BloodFor) + Tr.T(" won't believe ") + first + Tr.T(" was an aug. Not yet."), Notice.Neutral);
                });
        }
        else if (PleaTalk.MaxChoices() >= 4)
        {
            PleaTalk.AddOption(ask, "question", drew,
                reply(drew, believes ? Tr.T("...Maybe. I'll ask around. If you're lying, I'll know.") : Tr.T("Liar. Everyone on this deck is going to hear what you are.")),
                () =>
                {
                    p.ReckonStance = believes ? "believed" : "caught";
                    if (believes)
                    {
                        Notice.Post(p.Name + Tr.T(" half believes you, for now."), Tagged(p, p.BloodFor) + Tr.T(" half believes ") + first + Tr.T(" drew on you. ") + Pron.Fill(p, Tr.T("{They}'ll ask around.")), Notice.Neutral);
                    }
                    else
                    {
                        Rep.Mod(StoreClient.FACTION_LOWER, -2, false);
                        Testify(p, first);
                        Notice.Post(p.Name + Tr.T(" caught your lie. Lower Levels reputation -2."), Tagged(p, p.BloodFor) + Tr.T(" didn't believe ") + first + Tr.T(" drew on you") + (robbedFirst ? Tr.T(": everyone heard you'd held ") + they("{them}") + Tr.T(" at gunpoint first") : "") + ". " + Pron.Fill(p, Tr.T("Now the whole corridor hears it from {them}: Lower Levels reputation -2.")), Notice.Bad);
                    }
                });
        }

        PleaTalk.AddOption(ask, "cancel", Tr.T("Get out of my shop."),
            reply(Tr.T("Get out of my shop."), Tr.T("I'm going. You'll see me again.")),
            () =>
            {
                Rep.Mod(StoreClient.FACTION_LOWER, -2, false);
                p.ReckonStance = "out";
                Testify(p, first);
                p.Settled = false; // back to settle it properly
                List<string> told = new List<string>();
                foreach (Person q in Close(p))
                {
                    if (dead == null || q.Id != dead.Id)
                    {
                        People.Hate(q, "you threw " + p.Name + " out when " + Pron.Fill(p, "{they}") + " came about " + first);
                        RevealLater(p, q);
                        told.Add(Tagged(q, p.Name));
                    }
                }
                p.BloodDay = People.Today() + 3 + Rng.Next(5);
                Notice.Post(p.Name + Tr.T(" will be back. Lower Levels reputation -2."), Tr.T("You threw ") + Tagged(p, p.BloodFor) + Tr.T(" out. ") + Pron.Fill(p, Tr.T("{They} told the corridor how you treat the families of the dead (Lower Levels reputation -2), and {they}'ll be back.")) + (told.Count > 0 ? " " + News.JoinNames(told) + (told.Count == 1 ? Tr.T(" has") : Tr.T(" have")) + Tr.T(" turned on you too.") : ""), Notice.Bad);
            });
    }

    // Short line for the walk-in banner.
    public static string Summary(Person p)
    {
        List<string> parts = new List<string>();
        foreach (Link link in LinksOf(p))
        {
            Person q;
            if (parts.Count >= 2 || !People.State.All.TryGetValue(link.To, out q))
            {
                continue;
            }

            string state = q.Fate == People.Dead ? Tr.T(" (dead)") : (q.Fate == People.Jailed ? Tr.T(" (in holding)") : "");
            parts.Add(RolePhrase(link.Kind, InverseRole(link.Role), p, q.Name) + state);
            Reveal(p, q);
        }

        if (!string.IsNullOrEmpty(p.FavorFor))
        {
            parts.Add(Tr.T("glad ") + p.FavorFor + Tr.T(" is gone"));
        }

        return parts.Count == 0 ? "" : " " + People.Capital(News.JoinNames(parts)) + ".";
    }

    // Lines for the Information Dealer: who is tied to whom around the
    // people the player has hurt or helped.
    public static List<string> DealerLines()
    {
        List<string> lines = new List<string>();
        foreach (Person p in People.State.All.Values)
        {
            if (lines.Count >= 4)
            {
                break;
            }

            if (p.Fate == People.Alive && !string.IsNullOrEmpty(p.BloodFor) && !p.Settled)
            {
                lines.Add(p.Name + Tr.T(" has not come to see you yet about ") + p.BloodFor + ". " + Pron.Fill(p, Tr.T("{They} will.")));
            }
        }

        foreach (Person p in People.State.All.Values)
        {
            if (lines.Count >= 6)
            {
                break;
            }

            if (p.Unique && p.Fate == People.Alive && p.Name != p.Role)
            {
                List<string> names = new List<string>();
                foreach (Link link in LinksOf(p))
                {
                    Person q;
                    if (link.Kind == "leads" && People.State.All.TryGetValue(link.To, out q) && q.Fate == People.Alive)
                    {
                        names.Add(q.Name);
                        Reveal(p, q);
                    }
                }

                if (names.Count > 0)
                {
                    lines.Add(Tr.T("Touch ") + p.Name + Tr.T(" and you answer to ") + News.JoinNames(names) + ".");
                }
            }
        }

        return lines;
    }
}
