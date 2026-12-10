using HarmonyLib;

// Mod entry point. Same pattern as the reference mod UnlockOrganDealerMod:
// OnEnable/OnDisable drive a Harmony instance keyed by the mod id.
public class MoreConsequencesMod : IMod
{
    private Harmony _harmony;

    // IMod.Init signature: `void Init(ModManifest manifest)`.
    //
    // This is the one place IMod hands us the real
    // ModManifest, which ModLog's public constructor needs - so this is also
    // the one place we can build a proper
    // ModLog and give it to ModSafety (see ModSafeExec.cs), which every
    // patch's wrapped logic logs through from here on.
    public void Init(ModManifest manifest)
    {
        ModSafety.Init(new ModLog(manifest));
    }

    private static bool LoaderPatched()
    {
        System.Reflection.MethodBase probe = AccessTools.Method(typeof(PlayerStore), "BeginDay");
        Patches info = probe != null ? Harmony.GetPatchInfo(probe) : null;
        return info != null && info.Owners.Contains("mod.local.silent.moreconsequences");
    }

    public void OnEnable()
    {
        // The game's mod loader already applies every [HarmonyPatch] in this
        // assembly (as "mod.<ID>") before calling OnEnable. Patching again
        // here ran every patch twice: double reports, double trust, double
        // daily rolls. Only patch ourselves if the loader's patches are not
        // there (an older loader, or re-enabled after it removed them).
        if (!LoaderPatched())
        {
            _harmony = new Harmony("local.silent.moreconsequences");
            _harmony.PatchAll(typeof(MoreConsequencesMod).Assembly);
        }

        // See ModDataPersistence.cs: a brand new game never runs through
        // PlayerStore.LoadGame(), so this mod's static in-memory dictionaries
        // need an explicit reset on ModHook.OnNewGameStarted (a real, public,
        // non-Harmony mod event) or they could carry over a previous save's
        // data within the same running game process.
        ModHook.OnNewGameStarted += ModDataPersistence.ResetInMemoryState;

        // Testing channel (idle unless debug.on exists in the mod's data folder).
        ModSafety.Try("DebugChannel.Start", DebugChannel.Start);

        // Self-test, from the game's own debug panel.
        ModSafety.Try("SelfTest.Register", () => ModHelper.AddDebugFunction("local.silent.moreconsequences", "Probably Personal", "Run self-test", () => ModSafety.Try("SelfTest.Run", () => SelfTest.Run())));

        // Wild's Network "Favors" tab.
        ModSafety.Try("Wild.Register", Wild.Register);

        // Extra faces, in case the sprite dictionary was built before the mod loaded.
        ModSafety.Try("Faces.AddTo", () => Faces.AddTo(SpriteDict.Instance));
    }

    public void OnDisable()
    {
        ModHook.OnNewGameStarted -= ModDataPersistence.ResetInMemoryState;
        ModSafety.Try("Wild.Unregister", Wild.Unregister);
        ModSafety.Try("DebugChannel.Stop", DebugChannel.Stop);
        ModSafety.Try("SelfTest.Unregister", () => ModHelper.RemoveDebugFunctions("local.silent.moreconsequences"));

        if (_harmony != null)
        {
            _harmony.UnpatchAll("local.silent.moreconsequences");
            _harmony = null;
        }
    }
}
