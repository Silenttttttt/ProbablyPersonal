using System;
using System.Collections.Generic;
using HarmonyLib;

// Mod entry point. Same pattern as the reference mod UnlockOrganDealerMod:
// OnEnable/OnDisable drive a Harmony instance keyed by the mod id.
public class MoreConsequencesMod : IMod
{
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

    public void OnEnable()
    {
        // Feature switches first: Apply skips the patches of features turned off.
        ModSafety.Try("Features.Define", Features.Define);
        ModPatches.Apply();
        ModSafety.Try("Faces.DefineSettings", Faces.DefineSettings);
        ModSafety.Try("MonitorSetting.Define", MonitorSetting.Define);
        ModSafety.Try("AugUpgrades.Define", AugUpgrades.Define);
        ModSafety.Try("GameText.AddToMenu", GameText.AddToMenu);

        // See ModDataPersistence.cs: a brand new game never runs through
        // PlayerStore.LoadGame(), so this mod's static in-memory dictionaries
        // need an explicit reset on ModHook.OnNewGameStarted (a real, public,
        // non-Harmony mod event) or they could carry over a previous save's
        // data within the same running game process.
        ModHook.OnNewGameStarted += ModDataPersistence.ResetInMemoryState;
        ModHook.OnCreateTooltipLate += Bulletins.Tooltip;

        // Testing channel (idle unless debug.on exists in the mod's data folder).
        ModSafety.Try("DebugChannel.Start", DebugChannel.Start);

        // Self-test, from the game's own debug panel.
        ModSafety.Try("SelfTest.Register", () => ModHelper.AddDebugFunction("local.silent.moreconsequences", "Probably Personal", "Run self-test", () => ModSafety.Try("SelfTest.Run", () => SelfTest.Run())));

        // Wild's Network "Favors" tab.
        ModSafety.Try("ShopMarks.Register", ShopMarks.Register);
        ModSafety.Try("Wild.Register", Wild.Register);
        ModSafety.Try("Supplier.Register", Supplier.Register);
        ModSafety.Try("MoreEvents.Register", () => { if (Features.Enabled("more_events")) MoreEvents.Register(); });
        ModSafety.Try("ArtCheck.Register", ArtCheck.Register);

        // Extra faces, in case the sprite dictionary was built before the mod loaded.
        ModSafety.Try("Faces.AddTo", () => Faces.AddTo(SpriteDict.Instance));
    }

    public void OnDisable()
    {
        ModHook.OnNewGameStarted -= ModDataPersistence.ResetInMemoryState;
        ModHook.OnCreateTooltipLate -= Bulletins.Tooltip;
        ModSafety.Try("Wild.Unregister", Wild.Unregister);
        ModSafety.Try("Supplier.Unregister", Supplier.Unregister);
        ModSafety.Try("MoreEvents.Unregister", MoreEvents.Unregister);
        ModSafety.Try("ArtCheck.Unregister", ArtCheck.Unregister);
        ModSafety.Try("DebugChannel.Stop", DebugChannel.Stop);
        ModSafety.Try("SelfTest.Unregister", () => ModHelper.RemoveDebugFunctions("local.silent.moreconsequences"));

        ModPatches.Remove();
    }
}

// Every patch is applied on its own, so a clash with another mod costs one
// feature instead of the whole mod.
//
// The game's loader applies a mod's patches with one PatchAll: if any single
// patch throws (another mod already rewrote that method, a game update renamed
// it), it removes them all and the mod shows "Init failed". So every patch
// class here has Prepare() { return ModPatches.Open; }: the loader's pass
// applies nothing, then Apply() patches class by class, logs any that fail and
// carries on. The owner id is the loader's own ("mod.<ID>"), so the game still
// knows these patches are ours and removes them when the mod is turned off.
public static class ModPatches
{
    public const string Owner = "mod.local.silent.moreconsequences";
    public static bool Open;
    public static readonly List<string> Failed = new List<string>();
    private static Harmony _harmony;

    public static void Apply()
    {
        if (_harmony != null)
        {
            return;
        }

        _harmony = new Harmony(Owner);
        Open = true;
        Failed.Clear();
        int classes = 0;
        int off = 0;
        foreach (Type t in AccessTools.GetTypesFromAssembly(typeof(ModPatches).Assembly))
        {
            try
            {
                // Inside the try: a patch aimed at a class this game version
                // doesn't have yet fails here, and only that patch is skipped.
                if (HarmonyMethodExtensions.GetFromType(t).Count == 0)
                {
                    continue;
                }

                // Its feature is switched off in the mod's settings.
                if (!Features.On(t.Name))
                {
                    off++;
                    continue;
                }

                _harmony.CreateClassProcessor(t).Patch();
                classes++;
            }
            catch (Exception ex)
            {
                Failed.Add(t.Name);
                Exception inner = ex.InnerException ?? ex;
                UnityEngine.Debug.LogWarning("[MoreConsequences] " + t.Name + " could not be applied (another mod, or this game version, changed what it patches); that feature is off, the rest of the mod runs. " + inner.GetType().Name + ": " + inner.Message);
            }
        }

        UnityEngine.Debug.Log("[MoreConsequences] applied " + classes + " patch classes" + (off > 0 ? ", " + off + " off in settings (" + Features.Off() + ")" : "") + (Failed.Count > 0 ? ", " + Failed.Count + " skipped: " + string.Join(", ", Failed.ToArray()) : ""));
    }

    public static void Remove()
    {
        Open = false;
        if (_harmony != null)
        {
            _harmony.UnpatchAll(Owner);
            _harmony = null;
        }
    }
}
