using System;
using System.Collections.Generic;
using HarmonyLib;
using Newtonsoft.Json;

// Feature (integration pass): real, evidence-based wiring between the three
// newest systems (ExpeditionCombatPatch.cs's expeditions, ChemistryDepthExpansionPatch.cs/
// ChemBatchConsequencePatch.cs's chem depth, NpcScheduleHelper.cs's NPC schedules) and the
// mod's existing core systems (ClientMemoryStore, ViolenceHeatHelper, WorldEventsState,
// StoreReputation) - the same "cross-reference the real call chain before wiring anything"
// discipline ViolenceConsequencesPatch.cs/WorldEventsPatch.cs's own v5.0 pass already used.
//
// This file is additive only: nothing in the other mod files is edited for it. Every hook
// below is either a brand new Harmony patch on a real game method, or a new Harmony patch on
// another mod file's own public static method (Harmony can patch any method regardless of
// which file declares it).
//
// ============================================================================
// FIVE OPPORTUNITIES - WHAT WAS FOUND, WHAT WAS BUILT, WHAT WAS DECLINED
// ============================================================================
//
// (1) CRAFTED GOODS AS EXPEDITION SUPPLIES - BUILT.
//   `ExpeditionHelper.GetExpeditionBackpack(string hirelingId)` reads whatever single
//   `GameItem` is sitting in body-storage slot 4 of the
//   hireling's real "expedition_box" item - the exact same real API
//   ExpeditionCombatPatch.cs's own `CheckDispatches` already reads to decide "is this hireling
//   stocked, should they be sent". Confirmed `ExpeditionData.CreateExpedition(Hireling,
//   ExpeditionLocation)` has exactly ONE real caller in the entire
//   assembly+mod combination - `ExpeditionCombatHelper.CheckDispatches` - so a Prefix on it is
//   a safe, deterministic, once-per-dispatch hook. Two of this mod's own new high-grade chem
//   products (ChemistryDepthExpansionPatch.cs's real, confirmed item ids) are wired in as real
//   consumable supplies, read and consumed at the moment of dispatch:
//     - "mc_pink_alt_injector_lab" (Lab-Grade Nomore Injector - built on the real
//       `ConsumableHelper.InitNarcoticRelief` base, a relief/medical framing) heals the
//       hireling (`Hireling.Heal(int32)`, real, public, confirmed) by a flat amount right
//       before departure - a field medkit administered before a dangerous run.
//     - "mc_caffeine_pill_lab" (Lab-Grade Caffeine Pill - a real stimulant) grants a flat,
//       bounded bonus to `ExpeditionPoi.successChance` (a real, public int32 field - confirmed
//       directly read by the real, live `Expedition.VisitPOI` via `RNG.Roll(int32
//       successChance)`) for every vanilla Scavenge-type POI visited
//       for the rest of that one expedition.
//   Both are consumed via the real, generic, already-ubiquitous `GameItem.Destroy()` API (not
//   a hand-rolled removal) the moment they're read, so stocking either requires buying/making
//   it again for the next trip - a genuine cost, not a one-time unlock.
//   Honesty note: `ExpeditionCombatPatch.cs`'s own header comment says the stocked backpack
//   item is "consumed as the real cost of the trip", but its own `CheckDispatches` code never
//   actually removes it - any OTHER
//   item placed there is untouched by this file and keeps behaving exactly as before (still
//   never consumed by the existing flow); only these two specific mod-added ids are
//   additionally, independently consumed by this file's own Prefix, which is a purely additive
//   behavior change scoped to ids this file itself introduced.
//   Baseline data point used for tuning: all three real vanilla Scavenge POIs
//   (junk_pile/fresh_scrap_pile/scrap_pile) ship with the exact
//   same successChance = 0x55 = 85. +8 (StimulantSuccessChanceBonus below) roughly halves the
//   real 15% failure chance to ~7% - measurable, not risk-eliminating.
//
// (2) EXPEDITION OUTCOMES -> REPUTATION/HEAT - BUILT, reusing ViolenceHeatHelper's real public
//   surface rather than duplicating its logic.
//   Confirmed: today, a violent Combat-POI encounter (ExpeditionCombatPatch.cs's own
//   ResolveCombatPoi) touches nothing outside the Expedition/Hireling objects themselves - no
//   StoreReputation, no ViolenceHeatHelper call anywhere. A Postfix on `Expedition.VisitPOI`
//   (coexisting safely with ExpeditionCombatVisitPoiPatch's own Prefix on the same real method
//   - Harmony runs Postfixes unconditionally, even when an earlier Prefix skipped the original
//   body, which is exactly what happens for a Combat-type POI) checks, only for the Combat-type
//   POI and only when the returning hireling is left `IsInjured()` (the real, confirmed
//   `health <= 50` threshold) - i.e. only a violent encounter that actually
//   went badly, not a clean win - and calls the real, already-public
//   `ViolenceHeatHelper.RecordIncident()` directly. This is a measured, honest tie: a hireling
//   working for the player's own shop coming back badly hurt from a violent encounter
//   plausibly becomes known/gossiped about the same way a shooting does, and it reaches back
//   into the SAME real mechanical lever (`StoreClientManager.ComputeInspectionCooldownRange`,
//   already shifted by ViolenceHeatHelper/WorldEventsState/ChemBatchRiskHelper) rather than a
//   new, parallel reputation mechanic. No direct `StoreReputation.ModReputation` call is added
//   here - there is no real faction tied to an off-station scavenger-camp fight (no
//   `wantedPosterId`, no `clientFaction` - those only exist on in-shop `StoreClient`s), so
//   inventing one would be a guess, not a confirmed mechanic.
//
// (3) HIRELINGS AS PERSISTENT, MEMORABLE CHARACTERS - BUILT.
//   `Hireling.id` IS a genuine persistent identifier -
//   but `HirelingListUnique` defines
//   exactly ONE hireling factory, `Juan()`, with a fixed literal id "hireling_juan", and
//   `ExpeditionData.MintHireling` (the only way a Hireling is ever added to
//   `ExpeditionData.hirelings`) is itself only ever called once, from
//   `ExpeditionData.UnlockExpedition()` (gated on `!isExpeditionUnlocked`, so at most once per
//   save) - there are no other `Hireling` constructor or `MintHireling` call
//   sites. So there is exactly one real, persistent hireling in the entire shipped game: Juan,
//   id "hireling_juan", who cycles through Available/OnExpedition/Injured/Complete for the rest
//   of the playthrough and is never replaced or regenerated. That is real persistence, just
//   narrower than "a roster of hirelings" - built for the one real character that exists,
//   generalized by key (`Hireling.id`) so it costs nothing extra if a future patch ever adds a
//   second hireling factory.
//   Why not reuse `ClientMemoryStore`: the `StoreClient` wrapper used for the hireling's
//   shop-counter dialogue
//   (`StoreClientListSpec.CreateHirelingClient`/`CreateHirelingClientReturn`) hardcodes `StoreClient.identifier` to the literal string "hireling" (ready)
//   or "hireling_return" (returned) - NOT `hireling.id`. `ClientMemoryStore` is keyed off
//   `StoreClient.identifier` (confirmed in ClientMemoryPatch.cs's own hooks), so reusing it
//   here would silently bucket every hireling's dialogue interaction under one shared generic
//   key, never the individual's own real id - exactly backwards for "per-individual" memory.
//   Built instead: a small, dedicated, `Hireling.id`-keyed record (same flat-public-field JSON
//   shape `ClientMemoryRecord`/`NpcScheduleState` already use and already proven to round-trip
//   through `JsonConvert`/`PlayerStore.ModData()` with zero extra attributes) tracking real
//   outcomes read directly off the `Hireling` instance itself, never through the StoreClient
//   wrapper:
//     - `Hireling.OnExpeditionReported()` is the real, confirmed moment an
//       expedition concludes and the player collects the result (called from the real
//       "hireling_return" dialogue's end action) - a Postfix here increments
//       ExpeditionsCompleted, and - reading the same real `IsInjured()` check used for (2)
//       above - NearDeathCount if they came back hurt.
//     - A veteran (many completed trips, few near-deaths) takes measurably LESS incoming
//       damage on future trips; a shell-shocked one (near-deaths) takes measurably MORE - both
//       expressed as a bounded multiplier on the real `Hireling.Damage(int32)` call (shared by
//       BOTH the new Combat POI's fight loop AND the vanilla `ExpeditionAccident` system, so
//       this is a genuine across-the-board trait, not combat-only).
//   Deliberately NOT built: a cheaper/pricier "hire cost". `Hireling.baseCost` is set but
//   NEVER READ anywhere - no UI, no trade flow, nothing charges
//   against it. There is no real payment step in `CreateHirelingClient`/`HandleExpeditionClient`
//   to make cheaper or pricier - wiring baseCost up would be inventing a transaction that
//   doesn't exist, not deepening a real one, so this half of opportunity (3) is honestly
//   skipped. Likewise, `Hireling.courage` (a real field) has zero reads anywhere in the shipped
//   IL - confirmed dead data, not touched here either.
//
// (4) WORLD EVENTS <-> EXPEDITIONS - BUILT, reusing WorldEventsState's existing, already-shared
//   harsh/lenient classification verbatim (same `orderModifier >= 0 == harsh` convention
//   ViolenceHeatHelper/DialogueVariationHelper already use - never reinvented).
//   A harsh active event (MartialLaw, SecurityCrackdown, EmergencyLockdown, etc.) plausibly
//   means more patrols/attention even out at the Dumping Grounds, and a lenient one
//   (ReducedPatrol, SecurityBudgetCut) plausibly means less. Wired as two small, additive/
//   multiplicative modifiers, same philosophy as every other WorldEventsState hookup in this
//   mod (a nudge, never a hard gate/block):
//     - A flat shift to vanilla `ExpeditionPoi.successChance` (same real field/lever as
//       opportunity (1)'s stimulant bonus - the two compose by simple addition before being
//       clamped, same reasoning ChemBatchRiskHelper/ViolenceHeatHelper/WorldEventsPatch.cs
//       already give for composing on `ComputeInspectionCooldownRange`).
//     - A modest multiplier on incoming `Hireling.Damage`, composing MULTIPLICATIVELY with
//       opportunity (3)'s veteran/shell-shock multiplier (consistent with this mod's own
//       existing multiplicative-composition idiom, e.g. `NpcScheduleHelper.GetWeightMultiplier`).
//
// (5) CRAFTED GOODS <-> WORLD EVENTS (MARKET REACTIVITY) - INVESTIGATED AND HONESTLY DECLINED.
//   Read `StoreReputation.OnItemTraded`'s own real body in full to
//   find every real multiplier already applied to a trade's value: `StoreClient.
//   GetTradeRepMultiplier`, `StolenHelper.GetStolenItemTradingRepBonus`,
//   `ContrabandHelper.GetContrabandLevelInInt` (static per-item contraband tier), a hardcoded
//   0.66x/1.2x for "FACTION_LOWER_LEVEL"/"FACTION_UPPER_LEVEL" faction-id strings, and a 1.33x
//   `StartingPerk.IsDiplomatic` bonus. None of these read `FactionStatus`/`WorldEventsState` at
//   all. `FactionStatus` itself (FactionStatusList's real factory output, see WorldEventsPatch.cs)
//   has exactly three numeric fields - strengthModifier/orderModifier/happinessModifier - none
//   of which is a price/demand lever. The only other "dynamic price" mechanism found anywhere
//   in the IL, `BarterHelper.GetVendorOverrallSellMultiplier(GameCharacterItem, GameItem)`
//, reads a per-item tag (`TRADER_PRICE_SELL_MULTIPLIER_TAG`) set on a
//   `GameCharacterItem`-based vendor - confirmed, by grepping every call site, to be used
//   ONLY from within `BarterHelper` itself, never from the real shop trade flow this mod's
//   products actually sell through. Conclusion: there is no real, confirmed price/demand field
//   anywhere that a world event could plausibly drive - building one would mean inventing a
//   parallel economy system with no shipped data behind it. Declined rather than forced.
// Flat-public-field shape, matching ClientMemoryRecord/NpcScheduleState's own proven
// round-trip-through-JSON convention (see class comment above for why this is its OWN
// dictionary, keyed by the real Hireling.id, rather than a reuse of ClientMemoryStore).
public sealed class CrossIntegrationHirelingRecord
{
    public int ExpeditionsCompleted;
    public int NearDeathCount;
}

public static class CrossIntegrationHirelingReliabilityStore
{
    public static readonly Dictionary<string, CrossIntegrationHirelingRecord> Records =
        new Dictionary<string, CrossIntegrationHirelingRecord>();

    // Veteran side: bounded, diminishing-returns curve (same hyperbolic shape
    // ClientMemoryPatch.cs's own GoodTradeBonus and NpcScheduleHelper's Memory pattern already
    // use, reused here for consistency rather than inventing a third curve shape). At
    // ExpeditionsCompleted == VeteranHalfLife the reduction is exactly half of
    // VeteranDamageReductionCap; it climbs ever more slowly after that and never exceeds the
    // cap.
    private const double VeteranDamageReductionCap = 0.25;
    private const double VeteranHalfLife = 5.0;

    // Shell-shock side: deliberately a HIGHER cap and a SHORTER half-life than the veteran
    // side - a near-death experience is rarer and more severe than an ordinary completed trip,
    // so it should matter faster and hit harder. Same "the penalty side is steeper than the
    // reward side" idiom ClientMemoryBiasPatch/ViolenceHeatHelper already establish elsewhere
    // in this mod (e.g. ClientMemoryBiasPatch's -90% shot penalty vs. +20% loyalty cap).
    private const double ShellShockDamageIncreaseCap = 0.35;
    private const double ShellShockHalfLife = 2.0;

    public static CrossIntegrationHirelingRecord GetOrCreate(string hirelingId)
    {
        CrossIntegrationHirelingRecord record;
        if (!Records.TryGetValue(hirelingId, out record))
        {
            record = new CrossIntegrationHirelingRecord();
            Records[hirelingId] = record;
        }
        return record;
    }

    public static void RecordOutcome(Hireling hireling)
    {
        if (hireling == null || string.IsNullOrEmpty(hireling.id))
        {
            return;
        }

        CrossIntegrationHirelingRecord record = GetOrCreate(hireling.id);
        record.ExpeditionsCompleted++;

        // Read the same real IsInjured() (health <= 50) threshold opportunity (2) above
        // already uses - called here BEFORE OnExpeditionReported's own later
        // UpdateInjuredStatus() call changes `status` (this is a Postfix, so the whole
        // original method, including that call, has already run by the time we get here, but
        // `health` itself is never touched by either method - only `status` is - so this read
        // stays accurate regardless of Postfix-vs-during-method timing).
        if (hireling.IsInjured())
        {
            record.NearDeathCount++;
        }
    }

    // Combined, bounded damage multiplier for one hireling - applied directly to incoming
    // `Hireling.Damage(int32)` calls (see CrossIntegrationHirelingDamagePatch below). Returns
    // 1.0 (no effect) for an id with no recorded history yet, so a brand-new hireling behaves
    // exactly as the unmodified game would.
    public static double GetDamageMultiplier(string hirelingId)
    {
        if (string.IsNullOrEmpty(hirelingId))
        {
            return 1.0;
        }

        CrossIntegrationHirelingRecord record;
        if (!Records.TryGetValue(hirelingId, out record))
        {
            return 1.0;
        }

        double veteranMultiplier = 1.0 - (VeteranDamageReductionCap * record.ExpeditionsCompleted /
            (record.ExpeditionsCompleted + VeteranHalfLife));

        double shellShockMultiplier = 1.0 + (ShellShockDamageIncreaseCap * record.NearDeathCount /
            (record.NearDeathCount + ShellShockHalfLife));

        return veteranMultiplier * shellShockMultiplier;
    }
}

// Opportunity (4): world-events coupling for expeditions. Reads the exact same real
// WorldEventsState.ActiveStatus/orderModifier WorldEventsPatch.cs itself already exposes as a
// public static property - no new dependency plumbing, no reinvented classification.
public static class CrossIntegrationWorldEventsHelper
{
    // Deliberately modest - this is a secondary, atmospheric coupling between two already-
    // independent systems (same "modest multiplier, never a dominant swing" reasoning
    // ViolenceHeatHelper's own class comment gives for its 1.5x/0.6x window multipliers).
    private const int HarshSuccessChanceShift = -6;
    private const int LenientSuccessChanceShift = 6;
    private const double HarshDamageMultiplier = 1.15;
    private const double LenientDamageMultiplier = 0.9;

    public static int GetSuccessChanceShift()
    {
        FactionStatus active = WorldEventsState.ActiveStatus;
        if (active == null)
        {
            return 0;
        }

        return active.orderModifier >= 0 ? HarshSuccessChanceShift : LenientSuccessChanceShift;
    }

    public static double GetDamageMultiplier()
    {
        FactionStatus active = WorldEventsState.ActiveStatus;
        if (active == null)
        {
            return 1.0;
        }

        return active.orderModifier >= 0 ? HarshDamageMultiplier : LenientDamageMultiplier;
    }
}

// Opportunity (1): crafted-goods-as-supplies. Two real, confirmed item ids from
// ChemistryDepthExpansionPatch.cs's own BaseDefs table, reused by literal copy (same reasoning
// ExpeditionCombatPatch.cs's own RevivedShipPartIds set already gives for a literal cross-file
// id list rather than a load-order-fragile direct reference to another concurrently-edited
// file).
public static class CrossIntegrationSupplyHelper
{
    private const string FieldMedkitItemId = "mc_pink_alt_injector_lab";
    private const string StimulantItemId = "mc_caffeine_pill_lab";

    // Flat heal, not a percentage - roughly 2-3x a single real ExpeditionAccident hit (5-8
    // damage) or ~2 real enemy hits from ExpeditionCombatPatch.cs's own
    // combat loop (6-12 damage) - a meaningful cushion, not a full heal-to-max.
    private const int FieldMedkitHealAmount = 25;

    // See the class-level comment at the top of this file for the baseline data point (all 3
    // real vanilla POIs ship with successChance = 85) this is tuned against.
    private const int StimulantSuccessChanceBonus = 8;

    // Reference-keyed (not by hireling.id) - deliberately scoped to "this specific Hireling
    // object's current/most recent expedition", cleared the moment that expedition is
    // reported. Safe even if a future patch ever adds a second real hireling, since each
    // instance gets its own independent entry.
    private static readonly HashSet<Hireling> StimulantActive = new HashSet<Hireling>();

    // Called from a Prefix on ExpeditionData.CreateExpedition - the one real, confirmed-sole
    // call site for actually starting a trip (see class comment above). Reads the exact same
    // real ExpeditionHelper.GetExpeditionBackpack(string) the existing dispatch-trigger check
    // already reads, so this never needs a second, independent read of game state.
    public static void TryConsumeSupplies(Hireling hireling)
    {
        if (hireling == null || string.IsNullOrEmpty(hireling.id))
        {
            return;
        }

        GameItem stocked = ExpeditionHelper.GetExpeditionBackpack(hireling.id);
        if (stocked == null || string.IsNullOrEmpty(stocked.identifier))
        {
            return;
        }

        if (stocked.identifier == FieldMedkitItemId)
        {
            hireling.Heal(FieldMedkitHealAmount);
            stocked.Destroy();

            StoreUIManager ui = StoreUIManager.Instance;
            if (ui != null)
            {
                ui.Notify(
                    hireling.displayName + " Field-Dosed",
                    "You administer the lab-grade injector before they leave - they'll be in better shape out there.");
            }

            return;
        }

        if (stocked.identifier == StimulantItemId)
        {
            StimulantActive.Add(hireling);
            stocked.Destroy();

            StoreUIManager ui = StoreUIManager.Instance;
            if (ui != null)
            {
                ui.Notify(
                    hireling.displayName + " Stocked Up",
                    "A dose of lab-grade stimulant before departure - they'll keep their eyes open out there.");
            }
        }
    }

    public static int GetSuccessChanceBonus(Hireling hireling)
    {
        return hireling != null && StimulantActive.Contains(hireling) ? StimulantSuccessChanceBonus : 0;
    }

    // Called once the expedition concludes (Hireling.OnExpeditionReported Postfix) so a stale
    // bonus never silently carries into a future, unrelated trip.
    public static void ClearForHireling(Hireling hireling)
    {
        if (hireling != null)
        {
            StimulantActive.Remove(hireling);
        }
    }
}

// Combines opportunity (3)'s per-hireling multiplier with opportunity (4)'s world-events
// multiplier for the one real, shared lever both ultimately affect: incoming Hireling.Damage.
public static class CrossIntegrationDamageMultiplierHelper
{
    // Safety bound only - neither source multiplier alone can reach these extremes (veteran
    // floor is 0.75, shell-shock ceiling is 1.35, world-events range is 0.9-1.15), but the
    // product of several factors is clamped here defensively so a future tuning change to any
    // one of them can never produce an absurd combined swing.
    private const double MinCombinedMultiplier = 0.5;
    private const double MaxCombinedMultiplier = 1.75;

    public static double GetCombinedMultiplier(Hireling hireling)
    {
        string id = hireling != null ? hireling.id : null;
        double veteranAndShock = CrossIntegrationHirelingReliabilityStore.GetDamageMultiplier(id);
        double worldEvents = CrossIntegrationWorldEventsHelper.GetDamageMultiplier();

        double combined = veteranAndShock * worldEvents;
        if (combined < MinCombinedMultiplier)
        {
            combined = MinCombinedMultiplier;
        }
        else if (combined > MaxCombinedMultiplier)
        {
            combined = MaxCombinedMultiplier;
        }

        return combined;
    }
}

// Applies opportunities (1) [stimulant] + (4) [world events] to the real, live
// ExpeditionPoi.successChance field BEFORE the original VisitPOI reads it via RNG.Roll - a
// reference-type field mutation, so no `ref` parameter trick is needed (unlike the ref-struct
// cases elsewhere in this mod). Deliberately skips Combat-type POIs entirely (poi.poiType ==
// Combat is always our own scav-camp POI, which hardcodes successChance=100 and resolves
// through ExpeditionCombatHelper.ResolveCombatPoi's own separate accuracy/damage math, not this
// field) - no interaction, no ordering dependency, with ExpeditionCombatVisitPoiPatch's own
// Prefix on this same method.
[HarmonyLib.HarmonyPatch(typeof(Expedition), "VisitPOI")]
public static class CrossIntegrationVisitPoiSuccessChancePatch
{
    private const int MinSuccessChance = 5;
    private const int MaxSuccessChance = 95;

    public static void Prefix(Expedition __instance, ExpeditionPoi poi)
    {
        ModSafety.Try("CrossIntegrationVisitPoiSuccessChancePatch.Prefix", () =>
        {
            if (poi == null || poi.poiType == ExpeditionPoi.ExpeditionPoiType.Combat || __instance == null)
            {
                return;
            }

            int shift = CrossIntegrationSupplyHelper.GetSuccessChanceBonus(__instance.hireling)
                + CrossIntegrationWorldEventsHelper.GetSuccessChanceShift();

            if (shift == 0)
            {
                return;
            }

            int adjusted = poi.successChance + shift;
            if (adjusted < MinSuccessChance)
            {
                adjusted = MinSuccessChance;
            }
            else if (adjusted > MaxSuccessChance)
            {
                adjusted = MaxSuccessChance;
            }

            poi.successChance = adjusted;
        });
    }
}

// Opportunity (2): a Combat-type POI that leaves the hireling injured feeds the real, shared
// ViolenceHeatHelper incident tracker - reused directly, never duplicated. Runs as a Postfix,
// which Harmony guarantees executes even when ExpeditionCombatVisitPoiPatch's own Prefix (on
// this same method) returned false and skipped the original body - exactly what happens for
// every Combat-type POI, since that is the only poiType the original VisitPOI never had real
// behavior for in the first place.
[HarmonyLib.HarmonyPatch(typeof(Expedition), "VisitPOI")]
public static class CrossIntegrationVisitPoiViolenceHeatPatch
{
    public static void Postfix(Expedition __instance, ExpeditionPoi poi)
    {
        ModSafety.Try("CrossIntegrationVisitPoiViolenceHeatPatch.Postfix", () =>
        {
            if (poi == null || poi.poiType != ExpeditionPoi.ExpeditionPoiType.Combat || __instance == null)
            {
                return;
            }

            Hireling hireling = __instance.hireling;
            if (hireling != null && hireling.IsInjured())
            {
                ViolenceHeatHelper.RecordIncident();
            }
        });
    }
}

// Opportunity (1): consumes a stocked field medkit/stimulant at the one real, confirmed-sole
// dispatch trigger (see class comment at top of file).
[HarmonyLib.HarmonyPatch(typeof(ExpeditionData), "CreateExpedition")]
public static class CrossIntegrationCreateExpeditionSupplyPatch
{
    public static void Prefix(Hireling hireling)
    {
        ModSafety.Try("CrossIntegrationCreateExpeditionSupplyPatch.Prefix", () =>
            CrossIntegrationSupplyHelper.TryConsumeSupplies(hireling));
    }
}

// Opportunities (3) + (1) cleanup: records the real completed-trip/near-death outcome the
// moment the player actually collects the expedition's report (the real, confirmed
// OnExpeditionReported trigger - see class comment), and clears any still-active stimulant
// bonus for this hireling so it never silently bleeds into an unrelated future trip.
[HarmonyLib.HarmonyPatch(typeof(Hireling), "OnExpeditionReported")]
public static class CrossIntegrationHirelingReportedPatch
{
    public static void Postfix(Hireling __instance)
    {
        ModSafety.Try("CrossIntegrationHirelingReportedPatch.Postfix", () =>
        {
            CrossIntegrationHirelingReliabilityStore.RecordOutcome(__instance);
            CrossIntegrationSupplyHelper.ClearForHireling(__instance);
        });
    }
}

// Opportunities (3) + (4): the combined incoming-damage multiplier, applied to the one real,
// shared Hireling.Damage(int32) call - used by BOTH the vanilla ExpeditionAccident system AND
// ExpeditionCombatHelper.ResolveCombatPoi's own combat loop (confirmed: these are the only two
// real call sites for this method in the entire assembly+mod combination), so a veteran/shell-
// shocked hireling's edge is genuinely across-the-board, not combat-only.
//
// `ref int damage` on a parameter the real method does NOT declare as ref/out is the same
// established Harmony idiom this mod's own ViolenceHeatInspectionCadencePatch/
// WorldEventsInspectionCadencePatch/ChemBatchRiskInspectionCadencePatch already use for `ref
// int min, ref int max` against ComputeInspectionCooldownRange's real `out` parameters - the
// risky part (reading WorldEventsState/the reliability store) is computed into a plain local
// first via ModSafety.Try, and only the subsequent arithmetic (which can't meaningfully throw)
// runs outside the try/catch, same split those three patches already use.
[HarmonyLib.HarmonyPatch(typeof(Hireling), "Damage")]
public static class CrossIntegrationHirelingDamagePatch
{
    public static void Prefix(Hireling __instance, ref int damage)
    {
        double multiplier = 1.0;
        ModSafety.Try("CrossIntegrationHirelingDamagePatch.Prefix", () =>
        {
            multiplier = CrossIntegrationDamageMultiplierHelper.GetCombinedMultiplier(__instance);
        });

        if (damage <= 0 || multiplier == 1.0)
        {
            return;
        }

        int scaled = (int)Math.Round(damage * multiplier);
        damage = scaled < 1 ? 1 : scaled;
    }
}

// Per-save persistence for CrossIntegrationHirelingReliabilityStore.Records - same real,
// confirmed PlayerStore.ModData()/SaveGame-Prefix/LoadGame-Postfix pattern ModDataPersistence.cs
// and NpcScheduleHelper.cs's own NpcSchedulePersistence already establish and prove correct,
// replicated independently here (a third independent set of Prefix/Postfix patches on the same
// two real methods - Harmony supports multiple patches per method, already used this way
// throughout this mod) rather than editing either existing file.
public static class CrossIntegrationPersistence
{
    private const string HirelingReliabilityKey = "MoreConsequences.HirelingReliability";

    public static void BeforeSave(PlayerStore store)
    {
        if (store == null)
        {
            return;
        }

        Dictionary<string, string> modData = store.ModData();
        if (modData == null)
        {
            return;
        }

        modData[HirelingReliabilityKey] =
            JsonConvert.SerializeObject(CrossIntegrationHirelingReliabilityStore.Records);
    }

    public static void AfterLoad(PlayerStore store)
    {
        if (store == null)
        {
            return;
        }

        Dictionary<string, string> modData = store.ModData();
        if (modData == null)
        {
            return;
        }

        CrossIntegrationHirelingReliabilityStore.Records.Clear();
        string json;
        if (modData.TryGetValue(HirelingReliabilityKey, out json) && !string.IsNullOrEmpty(json))
        {
            Dictionary<string, CrossIntegrationHirelingRecord> restored =
                JsonConvert.DeserializeObject<Dictionary<string, CrossIntegrationHirelingRecord>>(json);
            if (restored != null)
            {
                foreach (KeyValuePair<string, CrossIntegrationHirelingRecord> entry in restored)
                {
                    CrossIntegrationHirelingReliabilityStore.Records[entry.Key] = entry.Value;
                }
            }
        }
    }

    // Matches ModHook.OnNewGameStarted's Action<string> signature directly (same real event
    // ModDataPersistence.cs/NpcScheduleHelper.cs already document/use).
    public static void Reset(string runId)
    {
        CrossIntegrationHirelingReliabilityStore.Records.Clear();
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "SaveGame")]
public static class CrossIntegrationSaveGamePatch
{
    public static void Prefix(PlayerStore __instance)
    {
        ModSafety.Try("CrossIntegrationSaveGamePatch.Prefix", () => CrossIntegrationPersistence.BeforeSave(__instance));
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "LoadGame")]
public static class CrossIntegrationLoadGamePatch
{
    public static void Postfix(PlayerStore __instance)
    {
        ModSafety.Try("CrossIntegrationLoadGamePatch.Postfix", () => CrossIntegrationPersistence.AfterLoad(__instance));
    }
}

// Same one-time-subscribe-via-guarded-Prefix bootstrap shape NpcScheduleHelper.cs's own
// NpcScheduleNewGameBootstrapPatch already uses for the same real event, applied independently
// here so a brand-new save doesn't inherit a previous save's reliability history within the
// same running game process.
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class CrossIntegrationNewGameBootstrapPatch
{
    private static bool _subscribed;

    public static void Prefix()
    {
        if (_subscribed)
        {
            return;
        }

        _subscribed = true;
        ModHook.OnNewGameStarted += CrossIntegrationPersistence.Reset;
    }
}
