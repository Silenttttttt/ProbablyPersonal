using System.Collections.Generic;

// The game picks many lines at random from a pool (a scavenger's greeting is
// one of ten), with nothing stopping the next visitor from saying the very
// same thing ("One man's trash is another man's treasure, eh?" twice in a
// row). Each pool now remembers the line it gave last, and the next pick from
// it moves on to another one. Pools are told apart by their lines, since the
// game keeps copies of the same pool in several places. (The game only ever
// reads these pools with a random index, never by walking through them.)
[HarmonyLib.HarmonyPatch(typeof(LocalizedLines), "get_Item")]
public static class LineRepeatPatch
{
    private static readonly Dictionary<string, int> Last = new Dictionary<string, int>();

    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(LocalizedLines __instance, ref int index)
    {
        if (__instance == null || __instance.Count < 2 || index < 0 || index >= __instance.Count)
        {
            return;
        }

        string pool = __instance.KeyAt(0) + "|" + __instance.Count;
        int last;
        if (Last.TryGetValue(pool, out last) && last == index)
        {
            index = (index + 1) % __instance.Count;
        }

        Last[pool] = index;
    }
}
