using HarmonyLib;

// Feature 2: Informant/inspection warning should scale down, not vanish.
//
// Target method:
// PlayerStore.HandleInspectionEarlyWarning() (public instance, no args).
// Its original body:
//   1. if (!StoreService.GetInspectionEarlyWarningService().unlocked) return;
//   2. if (StoreReputation.IsPerkUnlocked("SEC_VIP")) return;   <-- full bypass
//   3. if (!storeClientManager.IsInspectionCountdownActive()) return;
//   4. if (!service.isUsing) return;
//   5. depending on storeClientManager.dayUntilInspection (3/2/1 days left)
//      call NightLog.InspectionWarningIn2Days() / InspectionWarningTomorrow()
//      / InspectionWarningImminent().
//
// Step 2 is the "informant" bypass the task describes: once the player has
// unlocked the "SEC_VIP" perk, the method returns immediately and the player
// gets ZERO advance warning days, instead of the full 3/2/1-day lead-up.
// (ContrabandHelper.StartInspection was also reviewed; its own "full bypass"
// is NetworkUpgrade.IsSecGraceUnlocked(), a *different* perk that waives the
// post-inspection fine/seizure outcome entirely - that is a separate, much
// larger mechanic and is left untouched here, since the task specifically
// calls out the early-warning vanish-vs-scale-down behavior.)
//
// This patch replaces the full bypass with a partial one: an informant-holder
// still gets the final "inspection is imminent" (1 day left) warning, but not
// the earlier 3-day/2-day heads up - i.e. real, reduced risk instead of none.
// Harm-reduction pass: the real logic now lives in RunPrefix and is called
// through ModSafety.TryGet (see ModSafeExec.cs) with `fallback: true` - i.e.
// if this mod's own gating logic throws, Harmony is told to run the
// original, unmodified HandleInspectionEarlyWarning() instead of silently
// returning false and skipping every inspection warning outright.
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "HandleInspectionEarlyWarning")]
public static class InformantPartialWarningPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(PlayerStore __instance)
    {
        return ModSafety.TryGet("InformantPartialWarningPatch.Prefix", () => RunPrefix(__instance), true);
    }

    private static bool RunPrefix(PlayerStore __instance)
    {
        StoreService service = StoreService.GetInspectionEarlyWarningService();
        if (service == null || !service.unlocked)
        {
            // Service not unlocked at all - let the original method run (it
            // will just no-op itself at the same check).
            return true;
        }

        if (!StoreReputation.IsPerkUnlocked("SEC_VIP"))
        {
            // No informant perk - original behavior (full 3/2/1-day warnings)
            // is unchanged.
            return true;
        }

        // Informant perk is active: don't let the original method's full
        // early-return skip every warning. Replicate the rest of its real
        // gating (countdown active / service actually in use) but only ever
        // surface the final, 1-day "imminent" warning - a real, reduced risk
        // instead of a fully suppressed one.
        if (__instance.storeClientManager == null || !__instance.storeClientManager.IsInspectionCountdownActive())
        {
            return false;
        }

        if (!service.isUsing)
        {
            return false;
        }

        if (__instance.storeClientManager.dayUntilInspection == 1)
        {
            NightLog.InspectionWarningImminent();
        }

        // Skip the original method entirely - it would otherwise just return
        // immediately because of the SEC_VIP check.
        return false;
    }
}
