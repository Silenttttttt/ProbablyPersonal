// One ending at a time. Each morning the game checks every game-over threat on
// its own, so a shop hated by both the Lower Levels and the Revolution got the
// lynch mob at the counter and an armed Revolution bomb on it the same morning,
// and both endings played. When an ending is already at the counter, the
// bombing waits.
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "SetupRevBombing")]
public static class OneEndingPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(PlayerStore __instance)
    {
        return ModSafety.TryGet("OneEndingPatch.Prefix", () =>
        {
            StoreClientInstance at = __instance != null ? __instance.currentClientInstance : null;
            StoreClient c = at != null ? at.GetClientBlueprint() : null;
            string id = c != null ? c.identifier ?? "" : "";
            return !(id.StartsWith("morning") || id == "cartelRetired");
        }, true);
    }
}
