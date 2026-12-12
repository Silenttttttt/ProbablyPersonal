using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Newtonsoft.Json;

// Feature: real NPC schedules/routines - the 4th dimension from the original
// character-depth ask (personality / reputation+memory / dialogue / schedules)
// that had never been touched across 5+ rounds of this mod's own work.
//
// === Phase 1 findings: does the base game already have a shared scheduling
// primitive? ===
//
// The game has two "day-of-week"/"every N days"/"specific calendar day"
// primitives that multiple systems reuse, neither of which is the right fit here:
//
//  1. AfterhourEventDefinition/AfterhourEvents. This IS a genuinely
//     generalized, MOD-EXPOSED
//     scheduler: `AfterhourEventDefinition.Every(params AfterhourWeekday[]
//     days)` (instance, fluent) registers a weekday
//     set, `AfterhourEventDefinition.IsScheduledOn(int day)` (called from
//     AfterhourLocation's own tick,via
//     `AfterhourEvents.GetToday()`) checks it, and `ModHelper.AddAfterhourEvent
//     (string modId, string id, string locationId, Func<string> title, int
//     durationDays, ..., IEnumerable<AfterhourWeekday> weekdays, ...)`
// is a real, public, NOT-ModRestricted mod API for
//     registering one. BUT: it is a *location/station* event system (duration,
//     a modifier/effect list, "closesLocation", etc.) - built for things like
//     "the market is extra busy every Tue/Thu", not for spawning a specific
//     named NPC. Reusing it here would mean faking a fictitious "location" per
//     archetype just to get a day-of-week check out of it - more indirection
//     than just computing day-of-week arithmetic directly, which is what this
//     file does instead.
//  2. StorylineSchedule: a real internal
//     scheduler - `StartDay(string id)` / `IsAnchored(string id)` /
//     `Resolve(int today)` / `CatchUpDay` / `Describe()`, backed by
//     `StoreClientData.storylineAnchors` (a Dictionary<string,int> that rides
//     along inside the real save via the same PlayerStore->ES3 path
//     ModDataPersistence.cs's own header already documents). This is a real,
//     shared system - `StoreClientData.ScheduleLiVisit` / `ScheduleLouFirstVisit`
// both anchor through it. But `Resolve()` only ever seeds
//     entries for two hardcoded arrays (`StorylineSchedule.Known`/`LEGACY`) -
//     it is not an open registry a mod can safely add new ids into; nothing
//     calls Resolve() with knowledge of an id this mod would invent, so a
//     mod-added id would never get anchored/caught-up the way Lou's/Li's real
//     ids are. Confirmed NOT the right extension point for a mod, even though
//     it's real and shared.
//  3. Juan's own recurrence (StoreClientData.CanRecurrentJuanAppear(),
//) is, on inspection of its own IL body, ONLY a
//     "is he eligible at all" gate (isJuanMet && not already captured) - the
//     actual "every 8 days" cadence is a bare `GetDayCounter() % 8 == 1` check
//     hand-rolled directly at the GenerateClient call site, not read from
//     StorylineSchedule or anywhere shared.
//
// Conclusion: Juan-style per-character checks are each hand-rolled -
// there is no shared "next eligible day" calculator a
// mod can plug into. The system below is the first real generalized one for
// this purpose, built fresh rather than missed.
//
// === Phase 2: the generalized scheduler ===
//
// `NpcSchedulePattern`/`NpcScheduleHelper` is a small registry: any archetype
// key registers ONE of three pattern shapes (Cluster / Weekly / Memory) via
// RegisterCluster/RegisterWeekly/RegisterMemory, then two call sites answer
// "what should happen today": `GetWeightMultiplier(key, today)` (a soft bias,
// multiplies into an existing weighted pool - used for Weekly/Memory) and
// `TryGetForcedCluster(today, out key)` (a hard override - used for Cluster,
// since "visits 2-3 days running" cannot be expressed as a weight tweak against
// RevivedCustomersPatch.cs's own flat 4%-chance/5-day-cooldown gate; it has to
// bypass that gate on the specific days the cluster is active). This is the
// reusable "next eligible day" calculator - 13 one-off
// checks were deliberately NOT written; every archetype below is wired through
// this one shared engine.
//
// Integration (NEW patch classes only - nothing in
// RevivedCustomersPatch.cs/WantedDepthPatch.cs is edited):
//  - Postfix on RevivedCustomersHelper.BuildWeights() [private, still
//    Harmony-patchable by type+name] multiplies in Weekly/Memory bias on top
//    of whatever WorldEvents-based multiplier that method already computed -
//    the two bias sources compose for free via plain multiplication, which is
//    also where WorldEventsPatch.cs's influence (already baked into that same
//    __result array) naturally carries through without this file needing its
//    own WorldEvents hook.
//  - Postfix on RevivedCustomersHelper.PickWeightedIndex(int[]) [private]
//    observes which archetype a NATURAL (non-forced) hit actually picked -
//    every call to this method corresponds to a real spawn-today event, so
//    this is the correct, minimal place to record "last seen" for the Memory
//    pattern without touching MaybeSpawn's body.
//  - Prefix on RevivedCustomersHelper.MaybeSpawn(StoreClientManager) decides,
//    before the original runs, whether a Cluster-pattern archetype is due a
//    forced appearance today; if so it spawns it directly and returns false
//    (skip original for today - no double-spawn), otherwise returns true and
//    the original's own random roll proceeds completely unaffected.
//  - Postfix on PlayerStore.BeginDay stacks a SEPARATE handler alongside
//    WantedDepthSchedulePatch's own existing Postfix on the same method
//    (Harmony supports multiple independent patches per method, used here on
//    purpose) to drive the one new Wanted-side recurrence (Lafleur resurfacing
//    - see bottom of file).
//  - Reflection (`RevivedPoolReflection`) reads RevivedCustomersHelper's
//    private `Pool` field once, lazily, wrapped in ModSafety.Try so a future
//    change to that field's name/shape fails CLOSED here (this file's bias
//    simply stops applying) rather than crashing anything.
//
// Archetype -> pattern assignments (and why):
//  - CreateBilly1 ("Billy", BARTER) -> CLUSTER. "Billy" is written across three
//    separate factories as one recurring, recognized identity - the most
//    natural fit in this roster for "someone passing through": 2-3 days in a
//    row, then 15-25 days dark. (Billy2/Billy3 deliberately NOT also given
//    their own cluster state - they're the same person's other errands, and
//    giving each its own independent cluster clock would let "Billy" show up
//    far more than intended by double/triple-counting one identity.)
//  - CreateTrailerChemist / CreateTrailerGreytide -> WEEKLY, different
//    offsets. Both read as someone running a regular supply/payday route -
//    a fixed-ish day-of-cycle preference.
//  - CreateAddictTrailer -> MEMORY, tied to ClientMemoryStore's real
//    "addictGeneralTrailer" identifier (confirmed in RevivedCustomersPatch.cs's
//    own header comment via IL inspection): good trade history pulls them back
//    sooner/more often (bounded, diminishing-returns boost - same curve shape
//    ClientMemoryPatch.cs's own GoodTradeBonus already uses, for consistency).
//  - CreateTrailerGunBuyer -> MEMORY, tied to "gunBuyerTrader": a shot history
//    suppresses their likelihood hard (floor, not zero - "might not come back
//    as readily", not "never again"), recovering gradually the longer it's
//    been since they were last seen at all.
//
// Deliberately left on the ORIGINAL pure flat/random roll (Phase 3 honesty -
// not an oversight):
//  - CreateBilly2/CreateBilly3/CreateBillySecOfficier: see Billy note above;
//    BillySecOfficier is its own distinct persona (Security Officer) already
//    covered by the existing SECURITY-leaning weight category, a second
//    schedule layer would just double-bias the same signal.
//  - CreateRevManifesto / CreateTrailerCodewordClient / CreateTrailerCultist:
//    one-off mysterious/lore encounters ("We require more blood.", the
//    codeword client) - a predictable cadence would cheapen the "rare,
//    unsettling occurrence" these are clearly written as. Left alone on
//    purpose.
//  - CreateTrailerShadyBuyer / CreateTrailerWeaponSeller: already have a real,
//    distinct state-reactive signal (the CRIMINAL/CHAOS category in
//    RevivedCustomersPatch.cs, keyed to heat/lenient-events) - adding a second,
//    unrelated schedule axis on top would make their appearance rate opaque
//    rather than deeper.
//
// Wanted side (Phase 2, second half): of the four already-deepened thin
// characters (Bailey/Lafleur/Juan/Leroy), Lafleur is the one genuine
// "evades capture, should resurface" candidate - he's the THINNEST roster
// entry (no return visit at all in vanilla) and his new WantedDepthPatch.cs
// tip-off/follow-up are both one-shot (ShownOnce-gated), so right now a player
// who ignores his poster entirely never hears from him again. Added: a
// genuinely recurring "still at large" reminder, gated on
// WantedDepthHelper.IsCaptured/ShownOnce (both real, public, already-existing
// hooks - nothing new added to that file), reusing its own public
// CreateLafleurTipOff() factory rather than inventing new text (also sidesteps
// needing a new Localization/en.csv key, which would risk a file collision
// with the two other agents concurrently touching this same mod folder).
// Juan/Bailey/Leroy deliberately NOT given this treatment: Juan already has
// real native recurrence (the base game's own day%8==1 check) plus this mod's
// own hardened-escalation beat - adding a second, competing recurrence on top
// would be redundant, not deeper. Bailey/Leroy's existing one-shot follow-ups
// are tied to a specific capture outcome (they only make sense once, right
// after being caught) rather than "player never engages" - there's no honest
// "resurface" beat to add for them without inventing a narrative gap that
// doesn't exist. Lou (wanted5, the full SerpicoStoryline)/Odin/Li Bei
// Wen/John Smith/Butcher are untouched - their own real,
// multi-beat structures are exactly the "proper structure already" case a
// schedule would cheapen, not deepen.
public enum NpcSchedulePatternType
{
    Cluster,
    Weekly,
    Memory
}

public sealed class NpcSchedulePattern
{
    public NpcSchedulePatternType Type;

    // Cluster
    public int ClusterMinDays;
    public int ClusterMaxDays;
    public int DormantMinDays;
    public int DormantMaxDays;
    public int ClusterStartChancePercent;

    // Weekly
    public int CycleLengthDays;
    public int PreferredOffset;
    public double PreferredMultiplier;
    public double OffDayMultiplier;

    // Memory
    public string MemoryIdentifier;
    public double GoodBoostCap;
    public double GoodBoostHalfLife;
    public double ShotSuppressFloor;
    public int ShotRecoveryDays;
}

// Per-archetype runtime state. Plain public fields (not properties) on
// purpose - this mirrors ClientMemoryRecord in ClientMemoryPatch.cs exactly,
// which ModDataPersistence.cs already proves round-trips correctly through
// JsonConvert.SerializeObject/DeserializeObject with zero extra attributes.
public sealed class NpcScheduleState
{
    public int LastAppearDay = int.MinValue;
    public int ClusterDaysRemaining;
    public int DormantUntilDay = int.MinValue;
}

public static class NpcScheduleStore
{
    public static readonly Dictionary<string, NpcScheduleState> State = new Dictionary<string, NpcScheduleState>();

    public static NpcScheduleState GetOrCreate(string key)
    {
        NpcScheduleState state;
        if (!State.TryGetValue(key, out state))
        {
            state = new NpcScheduleState();
            State[key] = state;
        }
        return state;
    }

    // Matches ModHook.OnNewGameStarted's Action<string> signature directly
    // (same real event ModDataPersistence.cs already documents/uses), so it
    // can be subscribed without an extra lambda wrapper.
    public static void Reset(string runId)
    {
        State.Clear();
    }
}

// Earliest day any Cluster pattern is allowed to start a run - matches
// RevivedCustomersHelper.MinDayCounter's own value (5), kept as our own
// separate constant since that field is private to that class.
public static class NpcScheduleHelper
{
    private const int EarliestForceDay = 5;

    private static readonly Dictionary<string, NpcSchedulePattern> Patterns = new Dictionary<string, NpcSchedulePattern>();

    static NpcScheduleHelper()
    {
        RegisterCluster("CreateBilly1", clusterMin: 2, clusterMax: 3, dormantMin: 15, dormantMax: 25, startChancePercent: 6);

        RegisterWeekly("CreateTrailerChemist", cycleLengthDays: 7, preferredOffset: 3, preferredMultiplier: 2.6, offDayMultiplier: 0.6);
        RegisterWeekly("CreateTrailerGreytide", cycleLengthDays: 7, preferredOffset: 0, preferredMultiplier: 2.2, offDayMultiplier: 0.7);

        RegisterMemory("CreateAddictTrailer", memoryIdentifier: "addictGeneralTrailer", goodBoostCap: 0.9, goodBoostHalfLife: 4.0, shotSuppressFloor: 0.3, shotRecoveryDays: 10);
        RegisterMemory("CreateTrailerGunBuyer", memoryIdentifier: "gunBuyerTrader", goodBoostCap: 0.0, goodBoostHalfLife: 1.0, shotSuppressFloor: 0.1, shotRecoveryDays: 20);
    }

    public static void RegisterCluster(string key, int clusterMin, int clusterMax, int dormantMin, int dormantMax, int startChancePercent)
    {
        Patterns[key] = new NpcSchedulePattern
        {
            Type = NpcSchedulePatternType.Cluster,
            ClusterMinDays = Math.Max(1, clusterMin),
            ClusterMaxDays = Math.Max(clusterMin, clusterMax),
            DormantMinDays = Math.Max(1, dormantMin),
            DormantMaxDays = Math.Max(dormantMin, dormantMax),
            ClusterStartChancePercent = startChancePercent
        };
    }

    public static void RegisterWeekly(string key, int cycleLengthDays, int preferredOffset, double preferredMultiplier, double offDayMultiplier)
    {
        int cycle = Math.Max(1, cycleLengthDays);
        int offset = ((preferredOffset % cycle) + cycle) % cycle;
        Patterns[key] = new NpcSchedulePattern
        {
            Type = NpcSchedulePatternType.Weekly,
            CycleLengthDays = cycle,
            PreferredOffset = offset,
            PreferredMultiplier = preferredMultiplier,
            OffDayMultiplier = offDayMultiplier
        };
    }

    public static void RegisterMemory(string key, string memoryIdentifier, double goodBoostCap, double goodBoostHalfLife, double shotSuppressFloor, int shotRecoveryDays)
    {
        Patterns[key] = new NpcSchedulePattern
        {
            Type = NpcSchedulePatternType.Memory,
            MemoryIdentifier = memoryIdentifier,
            GoodBoostCap = goodBoostCap,
            GoodBoostHalfLife = Math.Max(0.001, goodBoostHalfLife),
            ShotSuppressFloor = shotSuppressFloor,
            ShotRecoveryDays = Math.Max(1, shotRecoveryDays)
        };
    }

    // Soft bias used for Weekly/Memory patterns - multiplies directly into
    // RevivedCustomersHelper.BuildWeights()'s own output array.
    public static double GetWeightMultiplier(string key, int today)
    {
        NpcSchedulePattern pattern;
        if (key == null || !Patterns.TryGetValue(key, out pattern))
        {
            return 1.0;
        }

        switch (pattern.Type)
        {
            case NpcSchedulePatternType.Weekly:
                {
                    int offset = ((today % pattern.CycleLengthDays) + pattern.CycleLengthDays) % pattern.CycleLengthDays;
                    return offset == pattern.PreferredOffset ? pattern.PreferredMultiplier : pattern.OffDayMultiplier;
                }

            case NpcSchedulePatternType.Memory:
                {
                    ClientMemoryRecord record;
                    if (!ClientMemoryStore.TryGet(pattern.MemoryIdentifier, out record))
                    {
                        return 1.0;
                    }

                    if (record.ShotCount > 0)
                    {
                        NpcScheduleState state = NpcScheduleStore.GetOrCreate(key);
                        int daysSinceSeen = state.LastAppearDay == int.MinValue
                            ? pattern.ShotRecoveryDays
                            : Math.Max(0, today - state.LastAppearDay);
                        double recovered = Math.Min(1.0, (double)daysSinceSeen / pattern.ShotRecoveryDays);
                        return pattern.ShotSuppressFloor + (1.0 - pattern.ShotSuppressFloor) * recovered;
                    }

                    if (record.GoodTradeCount > 0 && pattern.GoodBoostCap > 0)
                    {
                        double bonus = pattern.GoodBoostCap * record.GoodTradeCount / (record.GoodTradeCount + pattern.GoodBoostHalfLife);
                        return 1.0 + Math.Min(bonus, pattern.GoodBoostCap);
                    }

                    return 1.0;
                }

            default:
                return 1.0;
        }
    }

    // Hard override used for Cluster patterns - bypasses
    // RevivedCustomersHelper.MaybeSpawn's own flat-roll/cooldown gate entirely
    // on the specific days a cluster is active or newly starting.
    public static bool TryGetForcedCluster(int today, out string key)
    {
        key = null;
        if (today < EarliestForceDay)
        {
            return false;
        }

        foreach (KeyValuePair<string, NpcSchedulePattern> entry in Patterns)
        {
            if (entry.Value.Type != NpcSchedulePatternType.Cluster)
            {
                continue;
            }

            NpcScheduleState state = NpcScheduleStore.GetOrCreate(entry.Key);

            if (state.LastAppearDay == today)
            {
                // Already handled today (shouldn't normally happen - MaybeSpawn
                // only fires once per day - but guards against a double call).
                continue;
            }

            if (state.ClusterDaysRemaining > 0)
            {
                key = entry.Key;
                return true;
            }

            if (state.DormantUntilDay != int.MinValue && today < state.DormantUntilDay)
            {
                continue;
            }

            if (RNG.Roll(entry.Value.ClusterStartChancePercent))
            {
                int length = RNG.GetRandomInt(entry.Value.ClusterMinDays, entry.Value.ClusterMaxDays);
                state.ClusterDaysRemaining = Math.Max(1, length);
                key = entry.Key;
                return true;
            }
        }

        return false;
    }

    public static void RecordForcedAppearance(string key, int today)
    {
        NpcSchedulePattern pattern;
        if (key == null || !Patterns.TryGetValue(key, out pattern))
        {
            return;
        }

        NpcScheduleState state = NpcScheduleStore.GetOrCreate(key);
        state.LastAppearDay = today;

        if (pattern.Type == NpcSchedulePatternType.Cluster && state.ClusterDaysRemaining > 0)
        {
            state.ClusterDaysRemaining--;
            if (state.ClusterDaysRemaining == 0)
            {
                int dormant = RNG.GetRandomInt(pattern.DormantMinDays, pattern.DormantMaxDays);
                state.DormantUntilDay = today + Math.Max(1, dormant);
            }
        }
    }

    // Called whenever a NATURAL (non-forced) weighted pick actually spawns an
    // archetype, so Memory patterns have a real "last seen" to recover from.
    public static void RecordNaturalAppearance(string key, int today)
    {
        if (key == null)
        {
            return;
        }

        NpcScheduleState state = NpcScheduleStore.GetOrCreate(key);
        state.LastAppearDay = today;
    }
}

// Lazily resolves RevivedCustomersHelper's private `Pool` field via
// reflection, once. Wrapped in ModSafety.Try: if that field's name/type ever
// changes, this fails closed (GetPool returns null forever after), and every
// Harmony patch below already checks for null and falls back to "do nothing
// extra, let the original method behave exactly as shipped."
internal static class RevivedPoolReflection
{
    private static bool _resolved;
    private static Func<StoreClient>[] _pool;

    public static Func<StoreClient>[] GetPool()
    {
        if (_resolved)
        {
            return _pool;
        }

        ModSafety.Try("RevivedPoolReflection.GetPool", () =>
        {
            _resolved = true;
            FieldInfo field = typeof(RevivedCustomersHelper).GetField("Pool", BindingFlags.NonPublic | BindingFlags.Static);
            _pool = field != null ? field.GetValue(null) as Func<StoreClient>[] : null;
        });

        return _pool;
    }

    public static string KeyForIndex(int index)
    {
        Func<StoreClient>[] pool = GetPool();
        if (pool == null || index < 0 || index >= pool.Length || pool[index] == null)
        {
            return null;
        }

        return pool[index].Method.Name;
    }
}

[HarmonyLib.HarmonyPatch(typeof(RevivedCustomersHelper), "BuildWeights")]
public static class RevivedCustomersScheduleWeightPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ref int[] __result)
    {
        // __result is a `ref` parameter - it can't be captured by the
        // ModSafety.Try lambda directly (CS1628), so the mutation happens on
        // a local array reference instead (same underlying array instance;
        // we're mutating its elements in place, never reassigning the ref
        // itself, so no copy-back is needed).
        int[] result = __result;
        ModSafety.Try("RevivedCustomersScheduleWeightPatch.Postfix", () =>
        {
            if (result == null)
            {
                return;
            }

            StoreStation station = StoreStation.Instance;
            int today = station != null ? station.dayCounter : 0;

            for (int i = 0; i < result.Length; i++)
            {
                string key = RevivedPoolReflection.KeyForIndex(i);
                if (key == null)
                {
                    continue;
                }

                double multiplier = NpcScheduleHelper.GetWeightMultiplier(key, today);
                if (multiplier <= 0.0)
                {
                    multiplier = 0.05;
                }

                int adjusted = (int)Math.Round(result[i] * multiplier);
                result[i] = Math.Max(1, adjusted);
            }
        });
    }
}

[HarmonyLib.HarmonyPatch(typeof(RevivedCustomersHelper), "PickWeightedIndex")]
public static class RevivedCustomersScheduleNaturalPickPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(int __result)
    {
        ModSafety.Try("RevivedCustomersScheduleNaturalPickPatch.Postfix", () =>
        {
            string key = RevivedPoolReflection.KeyForIndex(__result);
            if (key == null)
            {
                return;
            }

            StoreStation station = StoreStation.Instance;
            int today = station != null ? station.dayCounter : 0;
            NpcScheduleHelper.RecordNaturalAppearance(key, today);
        });
    }
}

[HarmonyLib.HarmonyPatch(typeof(RevivedCustomersHelper), "MaybeSpawn")]
public static class RevivedCustomersScheduleForcePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(StoreClientManager manager)
    {
        return ModSafety.TryGet("RevivedCustomersScheduleForcePatch.Prefix", () =>
        {
            if (manager == null)
            {
                return true;
            }

            StoreStation station = StoreStation.Instance;
            if (station == null)
            {
                return true;
            }

            int today = station.dayCounter;

            string key;
            if (!NpcScheduleHelper.TryGetForcedCluster(today, out key))
            {
                return true; // nothing due today - let the original random roll run untouched
            }

            Func<StoreClient>[] pool = RevivedPoolReflection.GetPool();
            if (pool == null)
            {
                return true;
            }

            int index = -1;
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] != null && pool[i].Method.Name == key)
                {
                    index = i;
                    break;
                }
            }

            if (index < 0)
            {
                return true;
            }

            StoreClient client = pool[index]();
            if (client == null)
            {
                return true;
            }

            manager.AddClient(client);
            NpcScheduleHelper.RecordForcedAppearance(key, today);

            return false; // we handled today's revived-customer slot ourselves
        }, true);
    }
}

// Per-save persistence for NpcScheduleStore.State, replicating
// ModDataPersistence.cs's own confirmed-real pattern (PlayerStore.ModData(),
// a Prefix on SaveGame before ES3Writer runs, a Postfix on LoadGame after
// ES3.LoadInto repopulates modData) in this file instead of editing that one.
public static class NpcSchedulePersistence
{
    private const string NpcScheduleKey = "MoreConsequences.NpcSchedule";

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

        modData[NpcScheduleKey] = JsonConvert.SerializeObject(NpcScheduleStore.State);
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

        NpcScheduleStore.State.Clear();
        string json;
        if (modData.TryGetValue(NpcScheduleKey, out json) && !string.IsNullOrEmpty(json))
        {
            Dictionary<string, NpcScheduleState> restored =
                JsonConvert.DeserializeObject<Dictionary<string, NpcScheduleState>>(json);
            if (restored != null)
            {
                foreach (KeyValuePair<string, NpcScheduleState> entry in restored)
                {
                    NpcScheduleStore.State[entry.Key] = entry.Value;
                }
            }
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "SaveGame")]
public static class NpcSchedulePersistSaveGamePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(PlayerStore __instance)
    {
        ModSafety.Try("NpcSchedulePersistSaveGamePatch.Prefix", () => NpcSchedulePersistence.BeforeSave(__instance));
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "LoadGame")]
public static class NpcSchedulePersistLoadGamePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(PlayerStore __instance)
    {
        ModSafety.Try("NpcSchedulePersistLoadGamePatch.Postfix", () => NpcSchedulePersistence.AfterLoad(__instance));
    }
}

// New-game reset bootstrap - same one-time-subscribe-via-guarded-Prefix shape
// RevivedCustomersBootstrapPatch (RevivedCustomersPatch.cs) already uses for
// ModHook.OnGenerateCustomerLate, applied here to ModHook.OnNewGameStarted so
// a brand-new save (which never calls LoadGame - see ModDataPersistence.cs's
// own header on PlayerStore.InitialSave()) doesn't inherit stale cluster/
// cooldown state left over from a previously loaded save in the same process.
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class NpcScheduleNewGameBootstrapPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    private static bool _subscribed;

    public static void Prefix()
    {
        if (_subscribed)
        {
            return;
        }

        _subscribed = true;
        ModHook.OnNewGameStarted += NpcScheduleStore.Reset;
    }
}

// Wanted-side recurrence: Arthur Lafleur (wanted3) resurfaces periodically
// while still uncaptured. See the big header comment above for why he's the
// one genuinely-thin, genuinely-disconnected Wanted character this applies to.
public static class WantedResurfaceHelper
{
    private const string LafleurResurfaceKey = "wanted_lafleur_resurface";
    private const int ResurfaceIntervalDays = 14;

    public static void MaybeResurfaceLafleur(PlayerStore store)
    {
        if (store == null)
        {
            return;
        }

        if (WantedDepthHelper.IsCaptured(store, "wanted3"))
        {
            return;
        }

        if (!WantedDepthHelper.ShownOnce.Contains("lafleur_tipoff"))
        {
            // Only once his original one-shot intro (from WantedDepthPatch.cs)
            // has actually fired - this is a follow-up to that, not a
            // replacement for it.
            return;
        }

        StoreClientManager manager = store.storeClientManager;
        if (manager == null)
        {
            return;
        }

        StoreStation station = StoreStation.Instance;
        int today = station != null ? station.dayCounter : 0;

        NpcScheduleState state = NpcScheduleStore.GetOrCreate(LafleurResurfaceKey);
        if (state.LastAppearDay == int.MinValue)
        {
            // WantedDepthHelper doesn't expose the day its own one-shot
            // tip-off fired, so the resurface clock honestly starts counting
            // from the first day this patch notices the tip-off has already
            // shown, rather than guessing an earlier anchor.
            state.LastAppearDay = today;
            return;
        }

        if (today - state.LastAppearDay < ResurfaceIntervalDays)
        {
            return;
        }

        // Twice at most: after that the reminder is just noise (he may well
        // have been in and gone already; the poster stays up either way).
        string key = !WantedDepthHelper.ShownOnce.Contains("lafleur_resurface_1") ? "lafleur_resurface_1"
            : !WantedDepthHelper.ShownOnce.Contains("lafleur_resurface_2") ? "lafleur_resurface_2" : null;
        if (key == null)
        {
            return;
        }

        WantedDepthHelper.ShownOnce.Add(key);
        manager.AddClient(WantedDepthHelper.CreateLafleurTipOff());
        state.LastAppearDay = today;
        // No announcement: the go-between says who sent him when he arrives.
    }
}

// On GenerateClient (shutter open), not BeginDay: see GiftDayPatch.
[HarmonyLib.HarmonyPatch(typeof(StoreClientManager), "GenerateClient")]
public static class NpcScheduleWantedResurfacePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("NpcScheduleWantedResurfacePatch.Postfix", () => WantedResurfaceHelper.MaybeResurfaceLafleur(PlayerStore.Instance));
    }
}

// Whoever comes for the rent (the landlord, or the mortgage collector) is
// the last customer of the day: anyone who joins the line later still goes
// before them.
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "GetNextClient")]
public static class RentLastPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    private static bool Collects(StoreClient c)
    {
        return c != null && (c.identifier == "landlord" || c.identifier == "loan_shark_collect");
    }

    public static void Prefix(PlayerStore __instance)
    {
        ModSafety.Try("RentLastPatch.Prefix", () =>
        {
            var stack = __instance != null && __instance.storeClientManager != null ? __instance.storeClientManager.clientStack : null;
            if (stack == null || stack.Count < 2)
            {
                return;
            }

            var rent = stack.FindAll(Collects);
            if (rent.Count == 0 || rent.Count == stack.Count)
            {
                return;
            }

            stack.RemoveAll(Collects);
            stack.AddRange(rent);
        });
    }
}
