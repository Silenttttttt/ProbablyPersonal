using System.Collections.Generic;

// The game picks many lines at random from a pool (a scavenger's greeting is
// one of ten), with nothing stopping the next visitor from saying the very
// same thing ("One man's trash is another man's treasure, eh?" twice in a
// row). Each pool now remembers the line it gave last, and the next pick from
// it moves on to another one. Pools are told apart by their lines, since the
// game keeps copies of the same pool in several places.
// Only the Dialogue pools: those are always read with a random index. The
// Mechanic and UI ones are read by position (the water grades: Pure,
// High-Quality, Basewater... asking for Basewater twice in a row returned
// Ghostwater the second time, and water buyers refused good water).
[HarmonyLib.HarmonyPatch(typeof(LocalizedLines), "get_Item")]
public static class LineRepeatPatch
{
    private static readonly Dictionary<string, int> Last = new Dictionary<string, int>();
    private static readonly System.Reflection.FieldInfo TableField = HarmonyLib.AccessTools.Field(typeof(LocalizedLines), "table");

    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(LocalizedLines __instance, ref int index)
    {
        if (__instance == null || __instance.Count < 2 || index < 0 || index >= __instance.Count || TableField == null || (TableField.GetValue(__instance) as string) != "Dialogue")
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
