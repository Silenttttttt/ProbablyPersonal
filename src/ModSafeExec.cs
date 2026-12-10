using System;

// Harm-reduction pass: centralized Harmony-patch exception safety.
//
// Before this file existed, every Prefix/Postfix across all 6 feature files
// ran with zero exception handling. That's a real risk, not a theoretical
// one: depending on how this game's bundled Harmony/HarmonyX build reacts to
// an uncaught exception from a patch method, a bug in e.g.
// ViolenceConsequencesPatch could abort the rest of that patch pipeline *and*
// the original method call for that invocation - i.e. a bug in this mod's
// reputation-penalty code could make StoreUIManager.Shoot()/ShootSurvivor()
// itself stop working correctly for that frame, not just silently skip this
// mod's own feature. Every patch now routes its real logic through Try/
// TryGet below instead of running bare in the Prefix/Postfix body, so a bug
// in this mod can only ever no-op this mod's own feature for that call, never
// break the base-game method it's attached to.
//
// Logging: ModLog is the real, public, mod-facing
// logging wrapper - a small class with a public constructor that takes the
// exact ModManifest IMod.Init(ModManifest manifest) already hands this mod,
// and whose Log/Warning/Error instance methods forward to
// UnityEngine.Debug.Log/LogWarning/LogError (itself public and safe to call
// from a mod). Note there is also a *different*, internal-to-Assembly-CSharp
// static class literally named `Debug` (
// `.class private auto ansi abstract sealed beforefieldinit Debug`) that the
// game's own code uses everywhere - but it is declared `private` at the top
// level, which in C#/IL terms means assembly-internal, so it is NOT
// accessible from this mod's own assembly. ModLog is the sanctioned
// equivalent for mods. ModSafety.Init(ModLog) is called once, from
// MoreConsequencesMod.Init (see MoreConsequencesMod.cs); until that happens -
// or if it never does, for whatever reason - LogError falls back to calling
// UnityEngine.Debug.LogError directly so an early exception still ends up
// somewhere visible instead of vanishing silently.
public static class ModSafety
{
    private static ModLog _log;

    public static void Init(ModLog log)
    {
        _log = log;
    }

    // Use for void Prefix/Postfix bodies (no bool return, no ref/out params
    // in the risky part). Swallows any exception after logging it.
    public static void Try(string context, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            LogError(context, ex);
        }
    }

    // Use for bool-returning Prefix bodies. HarmonyLib treats a Prefix
    // returning false as "skip the original method entirely" - so on our own
    // bug, `fallback` should almost always be `true`: fail open and let the
    // original, already-shipped, already-tested game method run unmodified
    // rather than accidentally skipping it because this mod broke.
    public static bool TryGet(string context, Func<bool> func, bool fallback)
    {
        try
        {
            return func();
        }
        catch (Exception ex)
        {
            LogError(context, ex);
            return fallback;
        }
    }

    private static void LogError(string context, Exception ex)
    {
        string message = "[MoreConsequences] " + context + " threw and was suppressed: " + ex;

        if (_log != null)
        {
            try
            {
                _log.Error(message);
                return;
            }
            catch
            {
                // Fall through to the raw Unity logger below.
            }
        }

        try
        {
            UnityEngine.Debug.LogError(message);
        }
        catch
        {
            // Truly last resort - logging itself must never throw back into
            // a Harmony patch.
        }
    }
}
