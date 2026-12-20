using System;
using System.Collections.Generic;
using System.Linq;

// Upgrades against the augs (1.0.91), in Wild's network beside the game's own.
// The game has none: only the scanner, the shotgun and (with the mod) calling
// Security. They show once the augs have appeared in the run.
//   - Corridor ears: Wild's people tell you, some mornings, who you know has
//     been taken, so you can scan them before you serve them.
//   - Aug hotline: Security comes for an aug you call in faster (it gets away
//     less often) and doesn't bill you for the call-out.
//   - Neighbourhood watch (after the ears): the regulars who trust you watch
//     their own stairwells. Each night the augs lose a little ground, more the
//     more people trust you.
public static class AugUpgrades
{
    public const string Ears = "MC_AUG_EARS";
    public const string Hotline = "MC_AUG_HOTLINE";
    public const string Watch = "MC_AUG_WATCH";
    private static readonly Random Rng = ModRandom.New();

    public static bool On { get { return Features.Enabled("aug_upgrades"); } }

    public static bool Has(string id)
    {
        return On && ModHelper.IsNetworkUpgradeUnlocked(id);
    }

    public static bool Ours(string id)
    {
        return id == Ears || id == Hotline || id == Watch;
    }

    public static void Define()
    {
        Register(Ears, 450, "Informant",
            () => Tr.T("Corridor ears"),
            () => Tr.T("Wild's people listen at stairwells and noodle bars. Some mornings they'll tell you who you know hasn't been themselves lately, so you can scan them before you serve them."),
            null);
        Register(Hotline, 350, "Service",
            () => Tr.T("Aug hotline"),
            () => string.Format(Tr.T("Wild gets you a direct line to the Security squad that hunts augs. When you call one in, they come faster (it gets away less often) and they don't bill you the {0} credit call-out."), AugReport.CallOutFee),
            null);
        Register(Watch, 700, "Favor",
            () => Tr.T("Neighbourhood watch"),
            () => Tr.T("Wild helps the regulars who trust you organise: they watch their own stairwells and turn away relatives who aren't themselves. Every night the augs lose a little ground, more the more people trust you."),
            new[] { Ears });
    }

    // ModHelper.AddNetworkUpgrade ends by reading PlayerStore.Instance, which
    // at mod load (no run yet) builds a PlayerStore that throws halfway. With
    // no store yet, add the definition the same way minus that step: the
    // game copies it into the run's shop on a new game or a load
    // (InitUpgradeDict / AddMissingAfterLoad).
    private static void Register(string id, int cost, string subtitle, Func<string> title, Func<string> desc, string[] prerequisites)
    {
        if (HarmonyLib.AccessTools.Field(typeof(PlayerStore), "instance").GetValue(null) != null)
        {
            ModHelper.AddNetworkUpgrade(Wild.ModId, id, cost, subtitle, title, desc, null, prerequisites: prerequisites);
            return;
        }

        NetworkUpgrade u = new NetworkUpgrade(id)
        {
            cost = cost,
            subtitle = subtitle,
            tab = "",
            source = Wild.ModId,
            state = 1,
            titleProvider = title,
            descriptionProvider = desc
        };
        if (prerequisites != null)
        {
            u.prerequisite.AddRange(prerequisites);
        }

        List<NetworkUpgrade> defs = (List<NetworkUpgrade>)HarmonyLib.AccessTools.Field(typeof(NetworkUpgrade), "modDefinitions").GetValue(null);
        defs.RemoveAll(d => d.id == id);
        defs.Add(u);
        NetworkUpgradeList.UnlockActions.Remove(id);
        NetworkUpgrade.InvalidateDefinitions();
    }

    // Regulars who trust you, still themselves.
    public static int Trusting()
    {
        return People.State.All.Values.Count(p => p.Fate == People.Alive && !p.Unique && !p.Grudge && p.Shot == 0 && p.GoodTrades >= 6 && !Infection.Taken(p));
    }

    // Each morning, while the augs are about (Infection.Spread).
    public static void Morning()
    {
        if (!On)
        {
            return;
        }

        PlayerStore store = PlayerStore.Instance;
        int today = People.Today();
        if (Has(Watch) && store != null && store.augPresence > 0)
        {
            int trusting = Trusting();
            int drop = trusting >= 10 ? 2 : trusting >= 4 ? 1 : 0;
            if (drop > 0)
            {
                store.augPresence = Math.Max(0, store.augPresence - drop);
                if (Rng.Next(100) < 30)
                {
                    Notice.Log(drop > 1
                        ? Tr.T("Your regulars' watch turned away two who weren't themselves last night. The corridor breathes a little easier.")
                        : Tr.T("Your regulars' watch turned someone away at a stairwell last night."), Notice.Good);
                }
            }
        }

        if (Has(Ears) && Rng.Next(100) < 70)
        {
            List<Person> told = People.State.All.Values
                .Where(p => Infection.Taken(p) && p.EarsDay < 0 && p.Visits > 0)
                .OrderBy(p => p.AugDay).ToList();
            if (told.Count > 0)
            {
                Person p = told[0];
                p.EarsDay = today;
                Notice.Log(string.Format(Pron.Fill(p, Tr.T("Wild's people say {0} hasn't been the same since about day {1}. Scan {them} before you serve {them}.")), p.Name, p.AugDay), Notice.Bad);
            }
        }
    }

    // The hotline: Security comes faster.
    public static int CatchPercent(int normal)
    {
        return Has(Hotline) ? Math.Min(95, normal + 15) : normal;
    }

    public static int CallOutFee(int normal)
    {
        return Has(Hotline) ? 0 : normal;
    }
}

// Hidden until the augs have appeared in this run (and while the feature is off).
[HarmonyLib.HarmonyPatch(typeof(NetworkUpgrade), "IsHiddenForRun")]
public static class AugUpgradesHiddenPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(string id, ref bool __result)
    {
        if (__result || !AugUpgrades.Ours(id))
        {
            return;
        }

        PlayerStore store = PlayerStore.Instance;
        __result = !AugUpgrades.On || store == null || !store.isAugIntroduced;
    }
}
