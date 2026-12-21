using System;
using System.Collections.Generic;
using System.Linq;

// The story characters know each other. The game's own lines say so (Grandpa
// Cheng fed Sawyer as a boy, Sawyer's crew hunts the Butcher, Joe Wild sent
// Caulson and works with Dr. Jackson, Georgio carried Serpico's letter), and
// the mod's night shift adds its own: Sergeant Mercer is Leroy's father and
// the cadet Serpico's sergeant, Billy fixed pipes under Chief Engineer Nellis
// and has a daughter in the Upper Levels.
// A tie forms once both people are in the registry (met, or written in as
// someone off screen), so this runs on load and every morning. Anyone still
// without a single tie gets someone in their life.
public static class CastTies
{
    public const string BillyDaughter = "o:cast:billy_daughter";
    public const string EleanorMother = "o:cast:eleanor_mother";
    public const string SerpicoSister = "o:cast:serpico_sister";

    // a, b, kind, what b is to a (family/partner only)
    private static readonly string[][] Pairs =
    {
        new[] { "sarge", "leroy", "family", "child" },
        new[] { "sarge", "serpico", "rival", null },
        new[] { "sarge", "officer lun", "crew", null },
        new[] { "billy", "nellis", "crew", null },
        new[] { "sawyer", "cheng", "friend", null },
        new[] { "sawyer", "butcher", "rival", null },
        new[] { "joe wild", "jackson", "crew", null },
        new[] { "joe wild", "caulson", "friend", null },
        new[] { "joe wild", "cheng", "friend", null },
        new[] { "georgio", "serpico", "friend", null },
        new[] { "odin", "lafleur", "crew", null },
    };

    public static Person Find(string who)
    {
        if (who == "sarge")
        {
            Person s;
            return People.State.All.TryGetValue("o:sarge", out s) ? s : null;
        }

        if (who == "billy")
        {
            return BillyStory.Him();
        }

        Person p;
        if (People.State.All.TryGetValue("u:" + who, out p))
        {
            return p;
        }

        return People.State.All.Values.FirstOrDefault(q => q.Unique && q.Name != null
            && (q.Name.Equals(who, StringComparison.OrdinalIgnoreCase)
                || q.Name.IndexOf(who, StringComparison.OrdinalIgnoreCase) >= 0 && who.Length >= 4));
    }

    // Leroy walks in as a Security inspector, which the registry skips: he
    // gets a record of his own (off screen until he does walk in), so his
    // father, his arrest and his return have someone to attach to.
    public static Person Leroy(bool walkedIn)
    {
        Person p;
        if (!People.State.All.TryGetValue("u:leroy", out p))
        {
            p = new Person { Id = "u:leroy", Archetype = "wanted9", Name = "Leroy", Role = "Leroy", Faction = "FACTION_LOWER_LEVEL", Unique = true, Trait = "connected", Sprite = "wanted9", OffScreen = true };
            People.State.All[p.Id] = p;
        }

        if (walkedIn && p.OffScreen)
        {
            p.OffScreen = false;
            p.Visits = Math.Max(1, p.Visits);
            p.FirstDay = p.FirstDay < 0 ? People.Today() : p.FirstDay;
        }

        return p;
    }

    public static void Apply()
    {
        if (People.State == null || People.State.All == null)
        {
            return;
        }

        if (!Features.Enabled("story_ties"))
        {
            EveryoneHasSomeone();
            return;
        }

        // Mercer talks about his boy: Leroy exists once Mercer does.
        if (Find("sarge") != null)
        {
            Leroy(false);
        }

        foreach (string[] t in Pairs)
        {
            Person a = Find(t[0]);
            Person b = Find(t[1]);
            if (a != null && b != null)
            {
                Kin.Tie(a, b, t[2], t[3]);
            }
        }

        // Billy and his sergeant, once he has the job.
        if (BillyStory.S.Hired)
        {
            Person billy = Find("billy");
            Person sarge = Find("sarge");
            if (billy != null && sarge != null)
            {
                Kin.Tie(billy, sarge, "crew");
            }
        }

        Offscreen("billy", BillyDaughter, "Ada Lorne", true, "FACTION_UPPER_LEVEL", "child");
        Offscreen("eleanor", EleanorMother, "Vera Hale", true, "FACTION_UPPER_LEVEL", "parent");
        Offscreen("serpico", SerpicoSister, "Lena Serpico", true, "FACTION_LOWER_LEVEL", "sibling");
        ModSafety.Try("CastTies.Eleanor", SyncEleanorMother);
        ModSafety.Try("CastTies.Comrades", Comrades);

        EveryoneHasSomeone();
    }

    // Everyone: at least one person in their life.
    private static void EveryoneHasSomeone()
    {
        foreach (Person p in People.State.All.Values.ToList())
        {
            // Another mod's characters: their mod writes who is in their life.
            if (p.OffScreen || p.Fate == People.Dead || BillyStory.IsHim(p) || Kin.Theirs(p) || (p.Visits <= 0 && !p.Unique))
            {
                continue;
            }

            if (Kin.LinksOf(p).Count == 0 && !Kin.EnsureSomeone(p))
            {
                break;
            }
        }
    }

    // Whoever the story drove to the Revolution (Leroy turned down, Serpico's
    // leak, Eleanor after her mother) ends up in the same cell: comrades, and
    // Odin's people.
    private static void Comrades()
    {
        List<Person> rev = new List<Person>();
        if (NightShift.St.LeroyStage == 3)
        {
            Add(rev, Find("leroy"));
        }

        if (NightShift.SerpicoState() == 5)
        {
            Add(rev, Find("serpico"));
        }

        int choice, day;
        EleanorChoice(out choice, out day);
        if (choice == 2)
        {
            Add(rev, Find("eleanor"));
        }

        Person odin = Find("odin");
        for (int i = 0; i < rev.Count; i++)
        {
            for (int j = i + 1; j < rev.Count; j++)
            {
                Kin.Tie(rev[i], rev[j], "crew");
            }

            if (odin != null && odin.Fate != People.Dead)
            {
                Kin.Tie(rev[i], odin, "follows");
            }
        }
    }

    private static void Add(List<Person> list, Person p)
    {
        if (p != null && p.Fate != People.Dead)
        {
            list.Add(p);
        }
    }

    // Eleanor's mother follows Eleanor's story: in prison, freed into exile
    // when the drive goes back, dead the morning the leak is printed.
    private static void SyncEleanorMother()
    {
        Person m;
        if (!People.State.All.TryGetValue(EleanorMother, out m) || m.Fate == People.Dead)
        {
            return;
        }

        int choice, day;
        EleanorChoice(out choice, out day);
        if (choice == 2 && People.Today() >= day + 1)
        {
            m.Fate = People.Dead;
            m.FateDay = day + 1;
            m.Role = Tr.T("Died in her cell");
        }
        else if (choice == 1)
        {
            m.Role = Tr.T("Exiled to the Lower Levels");
            m.Faction = "FACTION_LOWER_LEVEL";
        }
        else if (string.IsNullOrEmpty(m.Role))
        {
            m.Role = Tr.T("In prison in the Upper Levels");
        }
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void EleanorChoice(out int choice, out int day)
    {
        StoreClientData d = PlayerStore.GetStoreClientData();
        choice = d != null ? d.eleanorDriveChoice : 0;
        day = d != null ? d.eleanorChoiceDay : 0;
    }

    // Someone the story names who has not walked in (yet).
    private static void Offscreen(string owner, string id, string name, bool female, string faction, string role)
    {
        Person o = Find(owner);
        if (o == null)
        {
            return;
        }

        Person m;
        if (!People.State.All.TryGetValue(id, out m))
        {
            m = new Person { Id = id, Name = name, Role = "", Faction = faction, OffScreen = true, Trait = "loyal" };
            People.State.All[id] = m;
        }

        Kin.Tie(o, m, "family", role);
    }

    // Someone at the counter just told you about it.
    public static void Reveal(string a, string b)
    {
        Person x = a.StartsWith("o:") || a.StartsWith("u:") ? Get(a) : Find(a);
        Person y = b.StartsWith("o:") || b.StartsWith("u:") ? Get(b) : Find(b);
        if (x != null && y != null)
        {
            Kin.Reveal(x, y);
        }
    }

    private static Person Get(string id)
    {
        Person p;
        return People.State.All.TryGetValue(id, out p) ? p : null;
    }

    // Billy's own ties are written, never drawn at random.
    public static bool IsBillyTie(string to)
    {
        if (to == null)
        {
            return false;
        }

        if (to == BillyDaughter || to == "o:sarge")
        {
            return true;
        }

        Person n = Find("nellis");
        return n != null && n.Id == to;
    }
}

// Chief Engineer Nellis, on his old pipe-fitter.
[HarmonyLib.HarmonyPatch]
public static class NellisBillyPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        foreach (string name in new[] { "Nellis2", "Nellis3", "Nellis4" })
        {
            System.Reflection.MethodBase m = HarmonyLib.AccessTools.Method(typeof(StoreClientUniqueList), name);
            if (m != null)
            {
                yield return m;
            }
        }
    }

    public static void Postfix(StoreClient __result)
    {
        ModSafety.Try("NellisBillyPatch", () =>
        {
            string line = Line();
            if (__result == null || __result.mainDialogue == null || line == null)
            {
                return;
            }

            CastTies.Reveal("billy", "nellis");
            NightShift.AfterFirst(__result, __result.mainDialogue.title, line);
        });
    }

    private static string Line()
    {
        Person billy = BillyStory.Him();
        if (billy == null)
        {
            return null;
        }

        BillyState s = BillyStory.S;
        if (billy.Fate == People.Dead)
        {
            return Tr.T("They found Billy in the Deck 4 vents. Best pipe-fitter I ever had. I couldn't keep him on.");
        }

        if (s.Stage == BillyStory.StageScav || (s.Stage == BillyStory.StageDone && !s.Hired && s.DrifterFed >= 2))
        {
            return Tr.T("Billy's running the vents with a scav crew, I hear. Tell him the Deck 4 valves still stick.");
        }

        if (s.Hired && !s.Caught && !s.Named)
        {
            return Tr.T("Heard Billy got into Security. Thirty years fixing pipes, and now he guards doors. Still, he's eating.");
        }

        return Tr.T("If an old man named Billy comes by, feed him for me. He fixed this station for thirty years. I couldn't stop them selling his contract.");
    }
}
