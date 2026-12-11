using System;
using System.Collections.Generic;

// Tourists: the game builds them with a random Lower Levels face, no faction
// and no name, and the People system skipped them (not dismissable). They now
// arrive from off-station: mostly Upper-style travellers, some backpackers in
// scav gear, with the tourist faction, a real name, small talk and memory like
// everyone else.
public static class Tourists
{
    private static readonly Random Rng = ModRandom.New();

    private static readonly HashSet<string> Ids = new HashSet<string>
    {
        "cluelessTouristBuyer", "touristJunkSouvenirBuyer", "touristWeaponSouvenirBuyer"
    };

    public static bool Is(StoreClient c)
    {
        return c != null && c.identifier != null && Ids.Contains(c.identifier);
    }

    public static void Dress(StoreClient c)
    {
        if (c == null)
        {
            return;
        }

        if (string.IsNullOrEmpty(c.clientFaction))
        {
            c.clientFaction = "FACTION_TOURIST";
        }

        // A visitor from off-station never wears the face of someone who
        // lives here: faces are how the People system knows who is who.
        HashSet<string> locals = new HashSet<string>();
        foreach (Person p in People.State.All.Values)
        {
            if (!string.IsNullOrEmpty(p.Sprite) && (p.Archetype == null || !Ids.Contains(p.Archetype)))
            {
                locals.Add(p.Sprite);
            }
        }

        for (int tries = 0; tries < 12; tries++)
        {
            string s = Pick();
            if (!string.IsNullOrEmpty(s) && !locals.Contains(s))
            {
                c.spriteName = s;
                return;
            }
        }

        // Every face is taken: an Upper-style one is at least plausible.
        string upper = Rng.Next(2) == 0 ? SpriteDict.GetRandomUpperFemaleSpriteName() : SpriteDict.GetRandomUpperMaleSpriteName();
        if (!string.IsNullOrEmpty(upper))
        {
            c.spriteName = upper;
        }
    }

    private static string Pick()
    {
        bool female = Rng.Next(2) == 0;
        int roll = Rng.Next(100);
        string sprite;
        if (roll < 60)
        {
            sprite = female ? SpriteDict.GetRandomUpperFemaleSpriteName() : SpriteDict.GetRandomUpperMaleSpriteName();
        }
        else if (roll < 85)
        {
            sprite = SpriteDict.GetRandomScavSpriteName();
        }
        else
        {
            sprite = female ? SpriteDict.GetRandomLowerFemaleSpriteName() : SpriteDict.GetRandomLowerMaleSpriteName();
        }

        return sprite;
    }
}

[HarmonyLib.HarmonyPatch]
public static class TouristDressPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        foreach (string name in new[] { "CreateCluelessTouristBuyer", "CreateTouristJunkSouvenirBuyer", "CreateTouristWeaponSouvenirBuyer" })
        {
            System.Reflection.MethodInfo m = HarmonyLib.AccessTools.Method(typeof(StoreClientList), name);
            if (m != null)
            {
                yield return m;
            }
        }
    }

    public static void Postfix(StoreClient __result)
    {
        ModSafety.Try("TouristDressPatch.Postfix", () => Tourists.Dress(__result));
    }
}
