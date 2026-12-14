// The game writes "From: <mod>" into the dialogue log for every customer a
// mod adds. The mod's visitors are the station's own people (and many are
// the game's own characters it sends: Grandpa Cheng, the food bank buyer),
// so the line breaks the scene. Customers other mods add keep theirs.
[HarmonyLib.HarmonyPatch(typeof(ModSourceHelper), "RecordClientSource")]
public static class ModSourceTagPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(StoreClient client)
    {
        return client == null || client.sourceModId != "local.silent.moreconsequences";
    }
}
