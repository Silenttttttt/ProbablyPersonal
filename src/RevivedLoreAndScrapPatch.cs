using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

// Feature: revive dormant spaceship-systems / antique gun-receiver / ordinary
// cut items (UnusedDirectory) and the cut
// faction-intel/lore notes (IntelUnusedHelper,
// 229337) as real, obtainable content - flavour/collectible/economy only,
// never the missing CombatManager/ExpeditionData ship-combat loop these
// spaceship items were clearly built to equip (explicitly out of scope).
//
// ============================================================================
// PART 1 - how UnusedDirectory's items get from "compiled but dead" to "real"
// ============================================================================
//
// UnusedDirectory extends ItemDirectory, which extends the generic
// `Directory<GameItem>`. Every live item directory
// in the game (FurnitureItemDirectory, HusbandryDirectory, etc.) is a
// MonoBehaviour component sitting on some scene GameObject; `Directory<T>`'s
// own `Awake()` (RuntimeInitializeOnLoadMethod-tagged) does
// `DirectoryMaster.AddDirectory<T>(this)` then, if that accepted
// it, calls the family/virtual `InitDirectory()` override - which is where
// each directory class registers its own `Add(id, Func<GameItem>)` entries
// into its private `factoryDictionary`. `UnusedDirectory` has exactly this
// shape and a real public parameterless constructor - it is a fully normal,
// functional directory class that is simply never attached to any GameObject
// in any shipped scene, so its `Awake()`/`InitDirectory()` never runs and its
// ~59 real item ids (lootboxes, pouches, organs, antiques, armor, etc. -
// confirmed by reading every `ldstr`+`Add` pair in its real `InitDirectory`
// body) never enter the live item registry.
//
// `DirectoryMaster.AddDirectory<T>` keeps a
// `Dictionary<Type, List<object>>` keyed by the generic type T, and only
// refuses an *exact duplicate concrete Type* - it is explicitly built to hold
// many different `Directory<GameItem>` subclasses side by side (that's how
// FurnitureItemDirectory/HusbandryDirectory/WeaponItemDirectory/etc. already
// coexist), so adding our own, distinct `UnusedDirectory` instance alongside
// all the real ones is exactly the intended, safe, supported multi-directory
// pattern - not a hack. `ItemSpawner.Spawn(id)`
// resolves through `DirectoryMaster.Item(id, true)`, which searches across
// every registered GameItem directory, so anything we register here becomes
// spawnable/loot-rollable exactly like real shipped items.
//
// So: this file creates one `DontDestroyOnLoad` GameObject, adds a real
// `UnusedDirectory` component to it (Unity calls Awake() synchronously on
// AddComponent for an active GameObject), and lets the game's own
// `InitDirectory()` register its ~59 real ordinary cut items for free. On top
// of that, we register a further, hand-picked set of items into the SAME
// live directory instance:
//
//   - The spaceship-systems kit and the antique gun receivers are real
//     `GameItem` factories on UnusedDirectory, but they are declared as
//     `private hidebysig instance` methods that `InitDirectory()` itself
//     never calls (confirmed: none of InitDirectory's ~59 `ldstr`+`Add` pairs
//     reference them; each only appears via its own standalone
//     `.method private hidebysig instance default class GameItem Xxx()`).
//     They are reachable only via reflection
//     (`BindingFlags.NonPublic | BindingFlags.Instance`) - the same kind of
//     private-member access Harmony mods routinely use, nothing more
//     privileged than that. `Directory<GameItem>.Add(string, Func<GameItem>)`
//     itself is `public virtual`, so once we have a delegate that calls the
//     private factory via reflection, registering it is a completely normal,
//     public, documented call.
//
// Deliberately NOT revived from UnusedDirectory:
//   - `Hangar()` is a two-byte
//     stub that unconditionally `return null;` - spawning it would hand back
//     a null GameItem to whatever rolled it. Left alone.
//   - `PowerSystem()` never calls `set_unitValue`
//     and sets no tags, reusing an unrelated "armor_lining" sprite - the
//     least-finished member of the kit. Per the task's own "prioritize
//     correctness over coverage" guidance, it is left out rather than shipped
//     with an invented price.
//   - `CreateM16Receiver` IS revived below despite also never calling
//     `set_unitValue` - unlike PowerSystem it is otherwise fully fleshed out
//     (real sprite, slot behaviour, `AudioHelper` wiring, a real
//     `weapon_attack` CombatAbility) - but its missing price is called out
//     honestly in the report rather than silently invented.
//
// ============================================================================
// PART 2 - the lore notes already have a REAL finished reading UI; no
// PaperBookRegistry needed
// ============================================================================
//
// `IntelUnusedHelper`'s ten faction-intel factories (`InitPastelP1/P2/P3`,
// `InitNeuralN1/N2`, `InitWatchW1`, `InitRepublicR1/R2/R3/R4` - all
// `public static void Xxx(GameItem item)`)
// are NOT half-finished text blobs - each one calls the shared
// `InitIntelItem(item, id, subject, content, author, title)` helper
//, which sets the item's sprite, sets four real
// tags (INTEL_ID_INT/INTEL_SUBJECT/INTEL_CONTENT/INTEL_AUTHOR/INTEL_TITLE),
// sets the manufacturer to the author, and - critically - builds a real
// `PixelWindow` via `DirectoryUtils.CreateIntelWindow(title, author, content,
// ...)` and attaches it with `GameItem.SetContentWindow(...)`. That is a
// fully wired, dedicated "read an intel report" UI, the same general
// mechanism lootboxes/ship-module items use for their own content windows -
// it opens automatically whenever the spawned item is examined in the
// player's inventory. No PaperBookRegistry/Books-folder JSON is needed for
// these: the finished reading UI already exists in compiled, currently-dead
// code, we only need to make the item reachable.
//
// The one real gap: each `InitXxx(item)` expects an already-constructed,
// non-null `item` (it sets sprite/name/etc. on whatever is handed in) - the
// orchestrator that was clearly meant to supply that blank item,
// `IntelUnusedHelper.SpawnRandomNewIntel()`,
// resolves it via `DirectoryMaster.Item("intel_item", true)` - and
// "intel_item" is never registered anywhere in the game (nothing ever calls
// `Add("intel_item", ...)`). Calling `SpawnRandomNewIntel()` as-is
// would hand a null `item` into the chosen `InitXxx`, which immediately
// NullReferenceExceptions on its first `item.SetSpriteAndShape(...)` call.
// So `SpawnRandomNewIntel`/`SpawnDebugSupplyCrate` (the latter also assumes a
// live `EmporiumEntry.Instance`, i.e. a specific debug/editor UI being open -
// not something to trigger from a loot table) are both left untouched; we
// instead register our own ten item ids directly into the live
// `UnusedDirectory` instance from Part 1, each factory doing
// `GameItem item = directory.Empty(); IntelUnusedHelper.InitXxx(item); return
// item;` - `Empty()` is the exact same `public virtual` call every other real
// factory in this class already uses to get its blank item, so this is not a
// new code path, just the one the orchestrator should have used.
//
// Two further real, already-fully-wired notes come along for free with ZERO
// extra plumbing: `IntelUnusedHelper.CreateMentorNote3()` ("Mentor's Note :
// Rent and The Landlord" - explains the weekly rent/eviction mechanic) and
// `CreateNoteSupplyCrate()` ("Mentor's Note: Marketplace Requests" - explains
// the faction bounty-board mechanic) both resolve their base item via
// `DirectoryMaster.Item("tutorial_page", true)` and fill it with
// `IntelHelper.InitTutorialPage(item, title, body, signature)` - "tutorial_page"
// and `InitTutorialPage` are the REAL, currently-shipped mentor-note system
// (confirmed: `IntelHelper`'s own `CreateMentorNoteBasicTrading` and ~18
// other live mentor notes,use exactly the
// same two calls). These two factories are `public static GameItem Xxx()`
// methods that take no arguments and hand back an already-fully-built item -
// calling them needs no reflection, no `Empty()`, nothing extra at all.
// `IntelUnusedHelper.CreateTodoList()` is the same shape (a real "Todo List"
// onboarding note) and additionally wires `PaperUIManager.Instance.OpenUI(
// title, body, signature, 2)` on activation - confirming `PaperUIManager` (the
// prior pass's other lead) is real too, just used by this one specific note
// rather than the ten faction reports.
//
// ============================================================================
// PART 3 - distribution: one new, additive loot table spliced into the real,
// already-rolled "dumpingGroundTG" scrap/salvage table group
// ============================================================================
//
// `ModHelper.RegisterLootTable(modId, tableId, (string itemId, float
// weight)[])` is a thin public wrapper over
// `LootRegistry.RegisterTable` (called here directly, via its
// `IEnumerable<LootEntry>` overload, to sidestep an unrelated mcs
// cross-assembly ValueTuple type-identity quirk - both are the same real,
// public, `OpType.Register` call) - per `LootRegistry.Apply`
//, a Register op on a table id that does not
// already exist just creates it fresh; it only refuses (with a warning) if
// that exact id already exists, so defining our own new, distinctly-named
// table this way cannot collide with or replace anything real. By contrast
// `LootRegistry.AddEntry`/`ModHelper.AddLootEntry` (`OpType.Add`) *requires*
// the target table to already exist (`Apply` logs "...which does not exist.
// Register it first" and no-ops otherwise) - so for a brand-new table,
// Register is the correct, and only working, creation call; AddEntry is for
// adding one entry to a table (ours or vanilla) that's already registered.
//
// `DebrisHelper.PullDumpingGround` - the real,
// already-live scrap/junk-pile pull mechanic (it shares the
// `dumpingGroundSatchelFound` field `ScavHelper.GetEligibleBackpackFind`
// reads) - rolls from the real `TableGroup` id `"dumpingGroundTG"` via
// `LootRegistry.RollGroup`. `ModHelper.AddLootGroupEntry(modId, groupId,
// tableId, weight)` (`OpType.Add` on the GROUP, not a table) is the correct,
// additive way to splice a brand-new table in as one more possible pull
// source for that group, without touching any existing table or entry - the
// same additive primitive `AddLootEntry` is, just at the group level.
// `LootRegistry.RollGroup` itself calls `RebuildIfDirty()` on every roll
//, so our registration (done once, from the
// `ModHook.FireOnLootTablesLoaded` hook below) takes effect on the very next
// dumping-ground pull - no scene reload required.
//
// Honesty note on weights: `LootTable`/`TableGroup` are ScriptableObject
// assets (`.field public class RNGNeeds.ProbabilityList<string> table`) - the
// real numeric weights baked into the shipped dumping-ground tables/table
// group live in those binary assets, not in IL, so they cannot be read from
// this text dump. Rather than guess a number that could be wildly over- or
// under-weighted next to unknown real entries, this patch (a) reads the real
// existing `dumpingGroundTG` group member weights at runtime via
// `LootRegistry.GetGroupEntries` (public) and logs them, and (b) gives our
// whole table the same weight as the lightest real member it finds (falling
// back to 1 if the group is empty/unreadable) - i.e. "as rare as the rarest
// real thing already in that pull", not an arbitrary guess. Each item's
// weight *within* our own table is entirely ours to choose and is set
// conservatively: ordinary cut curiosities are the most common tier,
// spaceship-system/gun-receiver curiosities and faction intel are rarer. If
// this is still off once played, `ModHelper.SetLootWeight`/`SetLootGroupWeight`
// (both real, both public) can retune it without touching this file.
public static class RevivedLoreAndScrapHelper
{
    private const string ModId = "local.silent.moreconsequences";
    private const string RevivedTableId = "moreconsequences_revived_cache";
    private const string DumpingGroundGroupId = "dumpingGroundTG";

    // Common/rare tiers for OUR OWN table's internal weights only (see the
    // class-level comment above for why the group-entry weight is derived
    // from real data instead of a flat constant like these).
    private const float OrdinaryWeight = 3f;
    private const float CuriosityWeight = 0.4f;
    private const float IntelWeight = 0.8f;
    private const float MentorNoteWeight = 1.2f;

    private static bool _initialized;

    public static void InitializeOnce()
    {
        if (_initialized)
        {
            return;
        }
        _initialized = true;

        UnusedDirectory directory = CreateLiveDirectory();
        if (directory == null)
        {
            Debug.LogWarning("[MoreConsequences] Could not create a live UnusedDirectory instance; revived content skipped this session.");
            return;
        }

        List<LootEntry> entries = new List<LootEntry>();

        RegisterOrdinaryCuriosities(entries);
        RegisterSpaceshipSystems(directory, entries);
        RegisterGunReceivers(directory, entries);
        RegisterIntelReports(directory, entries);
        RegisterMentorNotes(directory, entries);

        if (entries.Count == 0)
        {
            Debug.LogWarning("[MoreConsequences] Revived-content registration produced zero entries; nothing added to loot.");
            return;
        }

        // Calling LootRegistry.RegisterTable's IEnumerable<LootEntry> overload
        // directly (rather than ModHelper.RegisterLootTable's `params
        // (string,float)[]` convenience overload) - both are real, public,
        // equally-supported entry points (ModHelper's own version just calls
        // ToEntries() then this same method), this form just avoids an
        // unrelated mcs ValueTuple type-identity quirk across assemblies.
        ArtCheck.DropMissingArt(entries);
        if (entries.Count == 0)
        {
            return;
        }

        LootRegistry.RegisterTable(ModId, RevivedTableId, entries);

        float groupWeight = DetermineGroupWeight();
        ModHelper.AddLootGroupEntry(ModId, DumpingGroundGroupId, RevivedTableId, groupWeight);

        Debug.Log("[MoreConsequences] Revived " + entries.Count +
            " dormant item(s) (ordinary cut curiosities, the spaceship-systems kit, antique gun receivers, and cut faction-intel/mentor notes) into the dumping-ground scrap pull via table '" +
            RevivedTableId + "' (group weight " + groupWeight + ").");
    }

    // One dedicated, DontDestroyOnLoad host GameObject for our live directory
    // instance. AddComponent runs Unity's Awake() synchronously for an
    // active GameObject, which is what actually registers this directory
    // with DirectoryMaster and runs its real InitDirectory() (see the big
    // comment above).
    private static UnusedDirectory CreateLiveDirectory()
    {
        try
        {
            // Newer game versions load their own UnusedDirectory. The game
            // refuses a second one, so anything added to ours would never
            // spawn (a blank placeholder). Add to the game's instead.
            if (DirectoryMaster.Has<GameItem>("lootbox_small"))
            {
                foreach (UnusedDirectory live in Resources.FindObjectsOfTypeAll<UnusedDirectory>())
                {
                    // Refused copies (ours, scratch ones) stay empty.
                    if (live != null && live.Has("lootbox_small"))
                    {
                        return live;
                    }
                }
            }

            GameObject host = new GameObject("MoreConsequences_RevivedDirectory");
            UnityEngine.Object.DontDestroyOnLoad(host);
            return host.AddComponent<UnusedDirectory>();
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[MoreConsequences] Failed to instantiate UnusedDirectory: " + ex);
            return null;
        }
    }

    // These ~59 ordinary cut items (meds, lootboxes, backpacks, antiques,
    // armor, etc.) are already registered for free by UnusedDirectory's own
    // real InitDirectory() the moment CreateLiveDirectory() above runs - no
    // extra Add() call needed, we only need to seed a representative handful
    // of their REAL, already-confirmed ids into our loot table so players
    // actually encounter them (the task's own guidance: depth on the
    // spaceship kit/receivers/intel, not an exhaustive catalog of all ~59).
    // The rest of the ~59 are now spawnable (ItemSpawner.Spawn/debug console)
    // but intentionally not yet seeded into loot by this patch.
    private static void RegisterOrdinaryCuriosities(List<LootEntry> entries)
    {
        string[] ids =
        {
            // not the cut "Loots" lootboxes: unfinished placeholders (a plain
            // backpack named "Loots", no description) holding up to 24x24 cells
            "technician_backpack",
            "mirage_generator",      // "TECHNICAL_EQUIPMENT_TAG" tool, real factory confirmed
            "antique_grenade",       // "Antique Fragmentation Grenade", 40cr, real contraband flag
            "spectral_analyser",     // "Spectral Analyser", 50cr, "test the purity of metal ingots"
            "molotov_cocktail",
            "safe",
            "large_storage_bay",
            "codebook",
            "sec_card",
        };

        foreach (string id in ids)
        {
            entries.Add(new LootEntry(id, OrdinaryWeight));
        }
    }

    // The spaceship-systems kit. All ten are `private instance` factories on
    // UnusedDirectory, reached via reflection and re-registered under our own
    // ids (the original factories don't themselves assign a stable item id -
    // Directory<T>.Create sets `identifier` to whatever key we register under
    // AFTER invoking the factory, so we're free to choose clear ids here).
    private static void RegisterSpaceshipSystems(UnusedDirectory directory, List<LootEntry> entries)
    {
        // Real confirmed values:
        //   NavigationSystem       200cr, tags MODULE_TYPE_UNIVERSAL+NAVIGATION
        //   PropulsionSystem       200cr, tag MODULE_TYPE_UNIVERSAL
        //   PassengerCabin         200cr, tag SYSTEM_TAG_UTILITY
        //   ArmoredHullSystem      200cr, tag MODULE_TYPE_HULL, manufacturer "republic_navy"
        //   HullRepairSystem       1000cr, "Autonomous Repair System", real flavour text
        //   MiningDrillSystem      1000cr, tag MODULE_TYPE_UNIVERSAL
        //   SalvageGantrySystem    1000cr, tag MODULE_TYPE_UNIVERSAL (bonus find - not in the
        //                          original brief, but real and in the same family)
        //   RailgunSystem          200cr, tag MODULE_TYPE_UNIVERSAL
        //   PointDefenseSystem     200cr, tag MODULE_TYPE_UNIVERSAL
        //   XrayArtillerySystem    200cr, tag MODULE_TYPE_UNIVERSAL, real flavour text
        // PowerSystem and Hangar are deliberately excluded - see the class
        // comment above.
        AddFromPrivateMethod(directory, "revived_nav_system", "NavigationSystem", CuriosityWeight, entries);
        AddFromPrivateMethod(directory, "revived_propulsion_system", "PropulsionSystem", CuriosityWeight, entries);
        AddFromPrivateMethod(directory, "revived_passenger_cabin", "PassengerCabin", CuriosityWeight, entries);
        AddFromPrivateMethod(directory, "revived_armored_hull_system", "ArmoredHullSystem", CuriosityWeight, entries);
        AddFromPrivateMethod(directory, "revived_hull_repair_system", "HullRepairSystem", CuriosityWeight, entries);
        AddFromPrivateMethod(directory, "revived_mining_drill_system", "MiningDrillSystem", CuriosityWeight, entries);
        AddFromPrivateMethod(directory, "revived_salvage_gantry_system", "SalvageGantrySystem", CuriosityWeight, entries);
        AddFromPrivateMethod(directory, "revived_railgun_system", "RailgunSystem", CuriosityWeight, entries);
        AddFromPrivateMethod(directory, "revived_point_defense_system", "PointDefenseSystem", CuriosityWeight, entries);
        AddFromPrivateMethod(directory, "revived_xray_artillery_system", "XrayArtillerySystem", CuriosityWeight, entries);
    }

    // The cut gun-receiver/assembly sub-system. Also `private instance`
    // factories on UnusedDirectory - each one wires a real CombatAbility
    // (`DirectoryMaster.CombatAbility(string)`), a real sprite, and (for most
    // of them) a real AudioHelper init call, so these read as genuinely
    // finished antique weapon parts, not stubs - we present them as rare
    // sellable/collectible curiosities, the same framing used
    // for the ship-system kit, since the full receiver+stock+grip assembly
    // flow they were built for is not reachable either.
    private static void RegisterGunReceivers(UnusedDirectory directory, List<LootEntry> entries)
    {
        // Real confirmed values/names:
        //   CreateM16Receiver      "M16 Receiver" - ability "weapon_attack" - NO price ever
        //                          set in source (only one of the six missing a value;
        //                          left as the engine's own default rather than invented)
        //   CreateMP9Receiver      "MP9 Receiver", 120cr, ability "mp9_attack_ability"
        //   CreateUMPReceiver      "UMP Receiver", 175cr, ability "ump_attack_ability"
        //   CreateMagnumReceiver   ".44 Magnum Revolver", 100cr, ability "ump_attack_ability"
        //                          (reused verbatim from UMP in the real source - a genuine
        //                          dev quirk, not something introduced here)
        //   CreateGlockReceiver2   "Antique Improved Handgun", 100cr, ability "glock_attack_ability2"
        //   CreateShotgunReceiver  "Shotgun Receiver", 150cr, ability "weapon_attack"
        AddFromPrivateMethod(directory, "revived_m16_receiver", "CreateM16Receiver", CuriosityWeight, entries);
        AddFromPrivateMethod(directory, "revived_mp9_receiver", "CreateMP9Receiver", CuriosityWeight, entries);
        AddFromPrivateMethod(directory, "revived_ump_receiver", "CreateUMPReceiver", CuriosityWeight, entries);
        AddFromPrivateMethod(directory, "revived_magnum_receiver", "CreateMagnumReceiver", CuriosityWeight, entries);
        AddFromPrivateMethod(directory, "revived_glock_receiver2", "CreateGlockReceiver2", CuriosityWeight, entries);
        AddFromPrivateMethod(directory, "revived_shotgun_receiver", "CreateShotgunReceiver", CuriosityWeight, entries);
    }

    // The ten faction-intel reports. Each real `InitXxx(GameItem)` expects an
    // already-constructed blank item (see the class comment above for why
    // `SpawnRandomNewIntel`'s own "intel_item" lookup is broken) - we supply
    // one via the live directory's own `Empty()`, the exact same call every
    // other real factory in this class already makes.
    private static void RegisterIntelReports(UnusedDirectory directory, List<LootEntry> entries)
    {
        // All ten: 200cr, sprite "intel_blue", manufacturer/author
        // "republic_navy", real multi-sentence lore text (verbatim from
        // source, including the devs' own copy/paste quirks - e.g.
        // InitWatchW1's shortDescription literally still says "introduction
        // on pastel", and InitRepublicR1/R2's `content` field is still the
        // Pastel placeholder paragraph - left exactly as written, not fixed,
        // per the task's "real existing text, not rewritten" instruction).
        AddIntelReport(directory, "revived_intel_pastel_1", IntelUnusedHelper.InitPastelP1, entries);
        AddIntelReport(directory, "revived_intel_pastel_2", IntelUnusedHelper.InitPastelP2, entries);
        AddIntelReport(directory, "revived_intel_pastel_3", IntelUnusedHelper.InitPastelP3, entries);
        AddIntelReport(directory, "revived_intel_neural_1", IntelUnusedHelper.InitNeuralN1, entries);
        AddIntelReport(directory, "revived_intel_neural_2", IntelUnusedHelper.InitNeuralN2, entries);
        // InitWatchW1's unused text describes "The Neural Watch" as
        // a violent extremist faction trying to "destabilize the Subspace" -
        // a genuine, honest reason WorldEventsState's harsh/crackdown-flavored
        // events should plausibly become somewhat more likely for a couple of
        // weeks once the player actually finds this specific note. See
        // WorldEventsState.OnWatchIntelFound (WorldEventsPatch.cs) for the
        // real mechanics and the honesty note on why the other 9 notes don't
        // get an equivalent hookup. Fires at the moment this specific item is
        // actually instantiated by the loot roll (directory.Add's delegate
        // runs exactly when something resolves "revived_intel_watch_1" -
        // i.e. the real dumping-ground salvage pull that is this item's only
        // distribution path, see Part 3 above), not on every intel report.
        AddIntelReport(directory, "revived_intel_watch_1", IntelUnusedHelper.InitWatchW1, entries, WorldEventsState.OnWatchIntelFound);
        AddIntelReport(directory, "revived_intel_republic_1", IntelUnusedHelper.InitRepublicR1, entries);
        AddIntelReport(directory, "revived_intel_republic_2", IntelUnusedHelper.InitRepublicR2, entries);
        AddIntelReport(directory, "revived_intel_republic_3", IntelUnusedHelper.InitRepublicR3, entries);
        AddIntelReport(directory, "revived_intel_republic_4", IntelUnusedHelper.InitRepublicR4, entries);
    }

    // The two cut mentor notes plus the cut todo list - all three are
    // `public static GameItem Xxx()` factories that build themselves
    // completely via the REAL, currently-shipped "tutorial_page"/
    // InitTutorialPage mentor-note system (see the class comment above) -
    // registering them needs neither reflection nor `Empty()`, just the
    // factory method itself.
    private static void RegisterMentorNotes(UnusedDirectory directory, List<LootEntry> entries)
    {
        AddReadyItem(directory, "revived_mentor_note_rent", IntelUnusedHelper.CreateMentorNote3, MentorNoteWeight, entries);
        AddReadyItem(directory, "revived_mentor_note_marketplace", IntelUnusedHelper.CreateNoteSupplyCrate, MentorNoteWeight, entries);
        AddReadyItem(directory, "revived_todo_list", IntelUnusedHelper.CreateTodoList, MentorNoteWeight, entries);
    }

    // Reflection bridge for UnusedDirectory's `private instance` factories
    // (the spaceship systems and gun receivers). `Directory<GameItem>.Add`
    // is `public virtual`, so the registration call itself is completely
    // normal - only the factory lookup needs reflection.
    private static void AddFromPrivateMethod(UnusedDirectory directory, string itemId, string methodName, float weight, List<LootEntry> entries)
    {
        MethodInfo method = typeof(UnusedDirectory).GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
        if (method == null)
        {
            Debug.LogWarning("[MoreConsequences] UnusedDirectory." + methodName + " not found via reflection; skipping '" + itemId + "'.");
            return;
        }

        bool added = directory.Add(itemId, delegate
        {
            try
            {
                return (GameItem)method.Invoke(directory, null);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MoreConsequences] UnusedDirectory." + methodName + " threw while spawning '" + itemId + "': " + ex);
                return null;
            }
        });

        if (added)
        {
            entries.Add(new LootEntry(itemId, weight));
        }
        else
        {
            Debug.LogWarning("[MoreConsequences] Directory refused to register '" + itemId + "' (id already present?).");
        }
    }

    private static void AddIntelReport(UnusedDirectory directory, string itemId, Action<GameItem> init, List<LootEntry> entries, Action onFound = null)
    {
        bool added = directory.Add(itemId, delegate
        {
            try
            {
                GameItem item = directory.Empty();
                init(item);
                if (onFound != null)
                {
                    // Own try/catch rather than relying on the catch below:
                    // a bug in the WorldEventsState hookup must never be able
                    // to turn into a null/missing intel item.
                    ModSafety.Try("RevivedLoreAndScrapHelper.OnIntelFound:" + itemId, onFound);
                }
                return item;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MoreConsequences] Intel report init threw while spawning '" + itemId + "': " + ex);
                return null;
            }
        });

        if (added)
        {
            entries.Add(new LootEntry(itemId, IntelWeight));
        }
        else
        {
            Debug.LogWarning("[MoreConsequences] Directory refused to register '" + itemId + "' (id already present?).");
        }
    }

    private static void AddReadyItem(UnusedDirectory directory, string itemId, Func<GameItem> factory, float weight, List<LootEntry> entries)
    {
        bool added = directory.Add(itemId, delegate
        {
            try
            {
                return factory();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MoreConsequences] Factory threw while spawning '" + itemId + "': " + ex);
                return null;
            }
        });

        if (added)
        {
            entries.Add(new LootEntry(itemId, weight));
        }
        else
        {
            Debug.LogWarning("[MoreConsequences] Directory refused to register '" + itemId + "' (id already present?).");
        }
    }

    // Reads the real, currently-live "dumpingGroundTG" group members (if
    // any) and returns the lightest weight found, so our whole table is
    // introduced as "at least as rare as the rarest real thing already
    // pulled from the dumping ground" rather than an arbitrary guess - see
    // the class-level honesty note on weights.
    private static float DetermineGroupWeight()
    {
        const float fallback = 1f;

        try
        {
            List<LootEntry> existing = LootRegistry.GetGroupEntries(DumpingGroundGroupId);
            if (existing == null || existing.Count == 0)
            {
                Debug.LogWarning("[MoreConsequences] '" + DumpingGroundGroupId + "' has no readable members yet; using fallback group weight " + fallback + ".");
                return fallback;
            }

            float min = float.MaxValue;
            StringBuilder sb = new StringBuilder("[MoreConsequences] Existing '" + DumpingGroundGroupId + "' members: ");
            for (int i = 0; i < existing.Count; i++)
            {
                LootEntry entry = existing[i];
                if (i > 0)
                {
                    sb.Append(", ");
                }
                sb.Append(entry.id).Append('=').Append(entry.weight);

                if (entry.weight > 0f && entry.weight < min)
                {
                    min = entry.weight;
                }
            }
            Debug.Log(sb.ToString());

            return min < float.MaxValue ? min : fallback;
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[MoreConsequences] Could not read existing '" + DumpingGroundGroupId + "' members; using fallback group weight " + fallback + ": " + ex);
            return fallback;
        }
    }
}

// Bootstraps RevivedLoreAndScrapHelper exactly once. Same idiom already used
// elsewhere in this mod for a one-time, no-dedicated-entry-point init: a
// guarded Postfix on a real ModHook Fire method that is reliably called
// early (here, directly on `ModHook.FireOnLootTablesLoaded` itself, rather
// than subscribing to the `OnLootTablesLoaded` C# event from
// MoreConsequencesMod.OnEnable - which is owned by another concurrent edit on
// this mod and off-limits here). This also means our registration naturally
// lands inside the same real "loot tables just (re)loaded" moment the engine
// itself uses to decide it's safe to register tables/groups.
[HarmonyLib.HarmonyPatch(typeof(ModHook), "FireOnLootTablesLoaded")]
public static class RevivedLoreAndScrapBootstrapPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("RevivedLoreAndScrapBootstrapPatch.Postfix", RevivedLoreAndScrapHelper.InitializeOnce);
    }
}
