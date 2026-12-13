// The night report repeated a line word for word when the same thing
// happened twice ("One of your contacts has informed you that an Aug has
// visited your store yesterday." once per aug that left alive). A line
// already in tonight's report is not added again.
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "AddNightLog", new[] { typeof(string), typeof(string) })]
public static class NightLogDedupeColorPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(PlayerStore __instance, string log, string hexColor)
    {
        if (__instance == null || __instance.nightLogs == null || log == null || hexColor == null)
        {
            return true;
        }

        string line = "<color=#" + hexColor.TrimStart('#') + ">" + log + "</color>";
        return !__instance.nightLogs.Contains(line);
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "AddNightLog", new[] { typeof(string) })]
public static class NightLogDedupePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(PlayerStore __instance, string log)
    {
        return __instance == null || __instance.nightLogs == null || log == null || !__instance.nightLogs.Contains(log);
    }
}
