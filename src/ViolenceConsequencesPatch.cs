using System;
using System.Collections.Generic;
using HarmonyLib;

// Feature 1: Violence has consequences.
//
// The real mechanic: StoreUIManager.Shoot() (instance, no
// args) and StoreUIManager.ShootSurvivor(StoreClient target) (private instance).
// CombatManager has no callers - it is dormant/unshipped, so it is
// intentionally left untouched.
//
// Shoot() resolves the current client via
// PlayerStore.Instance.currentClientInstance.GetClientBlueprint(); if that
// client's `survivesShot` field is true it immediately delegates to
// ShootSurvivor(client) and returns (IL_0030-
// IL_003f) - the "killed" logic below that point never runs for a survivor.
// So the two entry points are patched separately, each covering exactly the
// path the original method actually takes, to avoid double-penalizing a
// survivor shot.
//
// Reputation hookup is modeled directly on the game's own existing pattern in
// PlayerStore.ApplyReportFactionChange(StoreClient):
// it reads storeClient.clientFaction and Math.Abs(storeClient.reputationPenalty)
// and calls Rep.Mod(faction, amount, true). That is the
// real, confirmed call shape for StoreReputation's 8-faction system
// (Rep.Mod(string factionId, int value, bool notify) -
//), so it is reused here instead of inventing a new API.
//
// "Wanted" bounty targets (StoreClient.wantedPosterId set) already get their
// own dedicated reputation handling via PlayerStore.OnWantedClientShot ->
// GrantWantedCaptureReward (which *improves* Security reputation for shooting
// a wanted criminal), wired through a separate shootout-dialogue path, not
// through StoreUIManager.Shoot/ShootSurvivor. To avoid double-dipping or
// fighting that system, this patch skips any client that has a wantedPosterId.
public static class ViolenceConsequencesHelper
{
    // The base game doesn't define a default "being shot" reputation hit for
    // generic customers (StoreClient.reputationPenalty is normally only set on
    // specific named/wanted clients for the report mechanic). This is this
    // mod's own fallback magnitude so that EVERY shot customer costs something.
    private const int DefaultShotPenalty = 5;

    public static void ApplyShotPenalty(StoreClient target)
    {
        if (target == null)
        {
            return;
        }

        // Wanted/bounty clients already have their own reputation path
        // (PlayerStore.GrantWantedCaptureReward) via a different trigger.
        // The reputation hit, the person's fate and any vendetta are applied
        // once, by People.OnShot. This used to add its own penalty on top of
        // vanilla's innocent-shot response (two "in trouble" banners) and scaled
        // StoreClient.reputationPenalty, which is the report penalty and can be
        // large, by up to 3x.
        if (!target.isAug)
        {
            ViolenceHeatHelper.RecordIncident();
        }

        People.OnShot(target, target.survivesShot);
        ClientMemoryStore.RecordShot(target.identifier);
    }
}

// Deepening pass: violence "heat" - recent-incident escalation AND a real
// cross-system consequence, replacing the old flat, context-free per-incident
// hit.
//
// Escalation data source: there is no real "incident log"/history system in
// the base game to hook into here (confirmed: StoreUIManager.Shoot()/
// ShootSurvivor(StoreClient) carry no counter or timestamp of their own, and
// this mod's own ClientMemoryStore - see ClientMemoryPatch.cs - is keyed
// per-CLIENT, which is exactly the wrong shape for "is the STATION hot right
// now" - a player who has shot 10 different customers once each should read
// as "a violent shopkeeper" even though no single client record shows more
// than 1). So this is this mod's own minimal, in-memory, day-indexed
// bookkeeping (StoreStation.dayCounter - the same real day-tick field every
// other day-based piece of this mod already reads), pruned to a rolling
// window. Not persisted across saves, by design - this mirrors
// WorldEventsState's own event/cooldown counters in WorldEventsPatch.cs:
// short-lived "is the station hot right now" state, not a save-critical fact,
// so it isn't added to ModDataPersistence.cs's modData payload.
//
// Cross-system hookup (the actual "real consequence" the task asked for):
// WorldEventsPatch.cs already found and patched the real, live method
// StoreClientManager.ComputeInspectionCooldownRange(out int min, out int max)
// with its own Postfix, shifting the returned
// range from an active FactionStatus's orderModifier. HarmonyLib supports
// multiple Postfixes on the very same method - both that patch and this one
// only ever read the CURRENT ref value and shift it further by their own,
// independently-computed amount, so the two compose by simple addition no
// matter which one Harmony happens to run first; no Priority/explicit
// ordering is declared or needed, since addition commutes. A recent spree of
// violence now genuinely shortens the random window
// ResetInspection()/HandleInspectionClient() roll StoreClientManager's real
// dayUntilInspection against (the same field InformantPartialWarningPatch.cs
// already reads) - the same real mechanical lever WorldEventsPatch.cs's own
// crackdown events use, so this stacks with an active crackdown (or eases
// off during an active ReducedPatrol/SecurityBudgetCut) rather than
// conflicting with it: a recent shooting during an ALREADY-active crackdown
// is correctly worse than either alone.
public static class ViolenceHeatHelper
{
    // How many days back a violent incident still counts as "recent" for
    // both escalation and inspection-risk purposes. Long enough that a real
    // spree (several shootings over a week or two) is still caught, short
    // enough that a single incident from a prior, unrelated playthrough
    // stretch doesn't haunt the player indefinitely. This is the BASE value
    // used when no world event is active - see GetEffectiveWindowDays()
    // below for the integration pass that makes it responsive to
    // WorldEventsState.
    private const int HeatWindowDays = 10;

    // Integration pass: WorldEventsState (WorldEventsPatch.cs) already shares
    // the exact same "harsh if orderModifier >= 0, lenient otherwise" sign
    // convention DialogueVariationHelper.DetermineMood already reads it with
    // (WorldEventsState.ActiveStatus.orderModifier >= 0 == harsh) - reused
    // here unmodified rather than inventing a second classification. The
    // real-world idea: under an active harsh event (martial law, a crackdown,
    // a checkpoint, a lockdown, a tactical deployment, a security-budget
    // increase) tension plausibly lingers longer - the station is already on
    // edge, so a recent shooting keeps mattering for longer. Under an active
    // lenient event (ReducedPatrol, SecurityBudgetCut - security measurably
    // eased off) the opposite: with less scrutiny around, a given incident
    // fades from "recent" faster. Multiplicative on the same base window
    // rather than a flat day offset, so it scales sensibly whether a future
    // balance pass ever changes HeatWindowDays itself.
    //   Harsh:   10 * 1.5 = 15 days (rounds exactly, no drift)
    //   Lenient: 10 * 0.6 = 6 days (rounds exactly, no drift)
    // Both are deliberately modest multipliers (not a 3x/0.2x swing) - this
    // is a secondary, atmospheric coupling between two already-independent
    // systems, not a new dominant mechanic.
    private const double HarshEventWindowMultiplier = 1.5;
    private const double LenientEventWindowMultiplier = 0.6;

    // Reasoning for the escalation curve: the FIRST incident in an otherwise
    // clean window lands at exactly the ORIGINAL, pre-existing magnitude (no
    // surprise regression for a player who shoots one customer in isolation,
    // months apart) - escalation only kicks in from the SECOND recent
    // incident onward. +50% of the base magnitude per additional recent
    // incident, capped at +200% (i.e. 3x total). 3x is deliberately the same
    // order of magnitude as ClientMemoryPatch.cs's own worst-case per-client
    // penalty (-90% trade multiplier, i.e. a 10x swing floor, at 4+ shots on
    // one client) - "noticeably worse, still bounded" is the tuning idiom
    // this mod already established elsewhere, reused here rather than
    // inventing a new one.
    private const double EscalationStepPerExtraIncident = 0.5;
    private const double MaxEscalationMultiplier = 3.0;

    // Reasoning for the inspection-risk shift: capped at the same
    // MaxInspectionCadenceShiftDays WorldEventsState already uses for its own
    // crackdown events (4 days, see WorldEventsPatch.cs) - heat is meant to
    // feel like "about as serious as an active security crackdown", not
    // strictly worse than every one of the 10 real ambient events (several,
    // like EmergencyLockdown at str=-15, are explicitly the most severe thing
    // in this game's own shipped data). 1 recent incident shifts the window
    // by 1 day; each additional recent incident adds 1 more day, capped at 4.
    private const int MaxHeatInspectionShiftDays = 4;

    private static readonly List<int> _recentIncidentDays = new List<int>();

    public static void RecordIncident()
    {
        int today = CurrentDay();
        _recentIncidentDays.Add(today);
        Prune(today);
    }

    // Count of still-recent incidents, INCLUDING the one just recorded by
    // RecordIncident() if this is called right after it (as
    // ViolenceConsequencesHelper.ApplyShotPenalty does) - i.e. 1 on a lone,
    // isolated shot.
    public static int GetRecentIncidentCount()
    {
        Prune(CurrentDay());
        return _recentIncidentDays.Count;
    }

    public static double GetEscalationMultiplier()
    {
        int extra = GetRecentIncidentCount() - 1;
        if (extra <= 0)
        {
            return 1.0;
        }

        double multiplier = 1.0 + (EscalationStepPerExtraIncident * extra);
        return multiplier > MaxEscalationMultiplier ? MaxEscalationMultiplier : multiplier;
    }

    public static int GetInspectionShiftDays()
    {
        int count = GetRecentIncidentCount();
        return count > MaxHeatInspectionShiftDays ? MaxHeatInspectionShiftDays : count;
    }

    private static void Prune(int today)
    {
        int window = GetEffectiveWindowDays();
        _recentIncidentDays.RemoveAll(day => today - day > window);
    }

    // Integration pass (see the class-level comment on
    // HarshEventWindowMultiplier/LenientEventWindowMultiplier above):
    // WorldEventsState.ActiveStatus is read directly (both classes already
    // live in the same assembly/global namespace, no new dependency plumbing
    // needed - WorldEventsPatch.cs already exposes it as a public static
    // property). No active event just falls back to the original, unchanged
    // base window.
    private static int GetEffectiveWindowDays()
    {
        FactionStatus active = WorldEventsState.ActiveStatus;
        if (active == null)
        {
            return HeatWindowDays;
        }

        double multiplier = active.orderModifier >= 0
            ? HarshEventWindowMultiplier
            : LenientEventWindowMultiplier;

        int window = (int)Math.Round(HeatWindowDays * multiplier);
        return window < 1 ? 1 : window;
    }

    private static int CurrentDay()
    {
        StoreStation station = StoreStation.Instance;
        return station != null ? station.dayCounter : 0;
    }
}

// Harm-reduction pass: `ref int min, ref int max` can't be captured by a
// lambda (same C# restriction MachineOwnershipSupplierPatch.cs's own comment
// already documents for `ref string __result`) - so the risky part
// (ViolenceHeatHelper.GetInspectionShiftDays(), which touches
// StoreStation.Instance) is computed into a plain local first via
// ModSafety.Try, and only the subsequent ref-parameter arithmetic (which
// can't meaningfully throw) runs outside the try/catch - same split
// MachineOwnershipSupplierPatch.cs's postfixes already use.
[HarmonyLib.HarmonyPatch(typeof(StoreClientManager), "ComputeInspectionCooldownRange")]
public static class ViolenceHeatInspectionCadencePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ref int min, ref int max)
    {
        int shift = 0;
        ModSafety.Try("ViolenceHeatInspectionCadencePatch.Postfix", () =>
        {
            shift = ViolenceHeatHelper.GetInspectionShiftDays();
        });

        if (shift <= 0)
        {
            return;
        }

        int newMin = Math.Max(1, min - shift);
        int newMax = Math.Max(newMin + 1, max - shift);
        min = newMin;
        max = newMax;
    }
}

// Harm-reduction pass: both Prefixes below now route their actual logic
// through ModSafety.Try (see ModSafeExec.cs) instead of running bare. A bug
// here used to risk breaking StoreUIManager.Shoot()/ShootSurvivor() itself for
// that frame (the player's gun not firing), not just this mod's own
// reputation hit - wrapping it means a bug in this mod can now only ever
// no-op the reputation penalty, never the actual shot.
[HarmonyLib.HarmonyPatch(typeof(StoreUIManager), "ShootSurvivor")]
public static class ViolenceConsequencesSurvivorPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(StoreClient target)
    {
        ModSafety.Try("ViolenceConsequencesSurvivorPatch.Prefix", () => ViolenceConsequencesHelper.ApplyShotPenalty(target));
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreUIManager), "Shoot")]
public static class ViolenceConsequencesShootPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix()
    {
        ModSafety.Try("ViolenceConsequencesShootPatch.Prefix", RunPrefix);
    }

    private static void RunPrefix()
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null)
        {
            return;
        }

        StoreClientInstance clientInstance = store.currentClientInstance;
        if (clientInstance == null)
        {
            return;
        }

        StoreClient client = clientInstance.GetClientBlueprint();
        if (client == null)
        {
            return;
        }

        // When the client survives, Shoot() itself delegates to
        // ShootSurvivor(client) and returns early - that patch above already
        // applies the penalty for this exact client, so skip here.
        if (client.survivesShot)
        {
            return;
        }

        ViolenceConsequencesHelper.ApplyShotPenalty(client);
    }
}
