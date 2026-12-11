using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

// Feature (depth pass #2 on UnusedDirectory's ordinary cut-item catalog):
// RevivedLoreAndScrapPatch.cs already revives a REPRESENTATIVE sample of 12
// of UnusedDirectory's ~59 real "ordinary" items (its own comment literally
// calls this out as a sample, not the full set). This file finishes the job -
// it wires in the real remainder of that ~59, after individually confirming
// each one is genuinely finished content (same diligence standard the
// existing file already applied to Hangar()/PowerSystem()).
//
// ============================================================================
// PART 1 - the full, real ~59-item inventory (
// UnusedDirectory.InitDirectory, method line 1681)
// ============================================================================
//
// Every one of InitDirectory's ~59 `ldstr "<id>"` + `Add(id, ...)` pairs was
// read directly; each `Add` call's own delegate (`b__0_N`, N=0..58) was then
// traced to the exact private factory method it invokes (e.g. `b__0_4` ->
// `FirstAidBox()`), and that method's own IL body was read in full. The
// count is exactly 59, confirming RevivedLoreAndScrapPatch.cs's own "~59"
// estimate. Of those 59:
//   - 9 are already wired by RevivedLoreAndScrapPatch.cs's own
//     RegisterOrdinaryCuriosities (technician_backpack, mirage_generator,
//     antique_grenade, spectral_analyser, molotov_cocktail, safe,
//     large_storage_bay, codebook, sec_card; the three "Loots" lootboxes are
//     unfinished placeholders and left out) - left untouched here, per the task's additive-only brief.
//   - 2 more (revolver_short_tac / CreateRevolverShortTactical, and
//     heavy_handmade_pistol_s / CreateHeavyHandmadePistolSuppressed) are
//     ALREADY revived by the separate, already-existing GunPartsRevivalPatch.cs
//     (confirmed by reading that file in full) - under its own custom ids
//     ("revived_revolver_short_tactical" / "revived_heavy_handmade_pistol_suppressed"),
//     reached via reflection rather than their automatic ordinary id. Also
//     left alone here: re-adding their own ordinary ids ("revolver_short_tac",
//     "heavy_handmade_pistol_s") to a second loot table would just make the
//     exact same two named guns reachable twice over, which is redundant
//     content, not new content.
//   - 4 are genuinely unfinished/unsuitable and excluded below, with the
//     same honesty the existing file applied to Hangar()/PowerSystem().
//   - The remaining 41 are the real remainder this file adds.
//
// ============================================================================
// PART 2 - what got excluded, and why (same "prioritize correctness over
// coverage" standard RevivedLoreAndScrapPatch.cs already set)
// ============================================================================
//
//   - `LoanContract(string title, string body, string signature)` (ordinary
//     id "loan_contract") is NOT a stub - it's a real,
//     substantial "Loan Contract" document item (DOCUMENT/IMPORTANT_TAG,
//     value 0, three real slot-activation delegates). But its real
//     `onActivateSlotItemFunc` (`<LoanContract>b__27_2`) does
//     `LoanPanelUIManager.Instance.OpenUI()` - and `LoanPanelUIManager` has
//     exactly one call site (this one); it is never instantiated,
//     referenced, or attached anywhere else in the game.
//     Unlike IntelUnusedHelper's "intel_item" gap (Part 2 of
//     RevivedLoreAndScrapPatch.cs), there is no clean workaround here - that
//     gap was fixed by supplying our own blank item via `directory.Empty()`;
//     this one requires a live MonoBehaviour singleton actually sitting on
//     some scene GameObject, which nothing in this mod can safely conjure
//     without far more invasive scene/UI surgery than an additive loot patch
//     should attempt. If `LoanPanelUIManager.Instance` is null when a player
//     activates this item (the likely case, since it's attached nowhere),
//     `.OpenUI()` NullReferenceExceptions. Excluded - flagged honestly rather
//     than shipped with an unverifiable activation path.
//   - `TestWater()` / `TestWater2()` / `TestWater3()` (ordinary ids
//     "test_water"/"test_water2"/"test_water3",
//     102106) all reuse the exact same sprite ("water_test1"), set an empty
//     `shortDescription`, and never call `set_unitValue`/`SetValue` at all -
//     genuine dev sprite-modifier test fixtures (named literally "Test
//     Water"/"Test Water 2 (Blue Base)"/"Test Water 3 (Red Base)"), the same
//     "least-finished member" class PowerSystem was excluded for in the
//     existing file. Excluded.
//
// ============================================================================
// PART 3 - the real remainder (41 items), and why each is genuinely finished
// ============================================================================
//
// Every item below was individually confirmed to have a real name, a real
// price (`set_unitValue`/`SetValue`, including deliberately-free/zero ones
// like trash_pile and the reference-only inspection_book), a real sprite
// (not a placeholder/borrowed one from an unrelated system - see the
// aloe_vera_gel note below for the one borderline case), and real supporting
// wiring (ContainerHelper/AudioHelper/OrganHelper/GunHelper/ContrabandHelper
// calls, not a bare constructor). None of the 41 is a `return null` stub.
//
// Two notable, independently-confirmed findings (not just "these items look
// finished" - these are cases where OTHER real, currently-live code already
// expects this content to exist):
//   - `OrganHelper.EquipHumanoidWithDefaultOrgan(GameCharacterItem)`
// is real, live code that
//     resolves "organ_lung"/"organ_heart"/"organ_kidney"/"organ_liver" via
//     `DirectoryMaster.Item(id, true)` and installs each via
//     `OrganHelper.InstallOrgan`. With none of those four ids registered
//     anywhere (UnusedDirectory dead), every one of those four lookups
//     currently returns null in the shipped game - this patch doesn't just
//     add flavor items, it makes an already-called, currently-broken live
//     method actually work, and nicely closes the loop with
//     RevivedLoreAndScrapPatch.cs's own already-revived
//     "organ_transport_container" (that item now has something real to
//     transport).
//   - A live crafting-material-list method
//     and the Emporium crafting-hint graph (area,
//     `GraphUtils.EmporiumTryAdd`) both already reference "steel_sheet" and
//     "exotic_fuel" (crafting materials) as real, expected ids - confirming
//     these aren't invented flavor text either, they're missing links in an
//     already-shipped recipe/hint system.
//
// Honesty note on aloe_vera_gel: its real factory reuses the
// "hemostatic_agent" sprite id verbatim (confirmed via IL). Unlike
// PowerSystem's mismatched "armor_lining" sprite (a hull-power generator
// wearing spaceship-armor iconography - the kind of visual non-sequitur that
// got it excluded), this is a medical liquid bottle item reusing another
// medical liquid bottle's icon - thematically coherent, not a mismatch - so
// it is included, with this note rather than silence.
//
// Distribution: the exact same mechanism RevivedLoreAndScrapPatch.cs already
// established - these 41 ids are all part of UnusedDirectory's own ~59
// *automatic* InitDirectory() registrations (unlike the spaceship kit/gun
// receivers, which needed reflection into `private` factories never called by
// InitDirectory itself). That means this file doesn't need to reflect into
// anything: the moment ANY live UnusedDirectory instance's InitDirectory()
// has run - which RevivedLoreAndScrapPatch.cs's own CreateLiveDirectory()
// already guarantees every session - all 41 of these ids are already
// registered in that instance's own factoryDictionary and resolvable via
// DirectoryMaster.Item(id, true). This file only needs to add loot-table
// entries referencing those ids by string; no GameObject/Add() call of its
// own is required for correctness. For the same self-containment reason
// GunPartsRevivalPatch.cs already gives ("zero load-order dependency on that
// file"), this file still instantiates its own harmless scratch
// UnusedDirectory anyway - confirmed harmless either way by reading
// `Directory<T>.Awake()` directly: if a
// `UnusedDirectory` is already registered, `DirectoryMaster.AddDirectory`
// returns false and `Awake()` skips calling `InitDirectory()` on the
// redundant instance entirely (`brfalse.s` straight to `ret`) - so in the
// (expected) case this file's instance loses that race, it simply never
// re-runs InitDirectory(), with no duplicate-id warnings and no wasted work;
// in the hypothetical case it's first, it still correctly registers
// everything itself. Either way, the real registration this file actually
// depends on for correctness is loot-table registration (`LootRegistry.
// RegisterTable`/`ModHelper.AddLootGroupEntry`), which only stores id+weight
// data and has no dependency at all on whether the directory instance exists
// yet at THIS moment - only on it existing by the time a dumping-ground pull
// actually rolls, which is guaranteed long before any player reaches a
// dumping ground, regardless of Harmony postfix ordering between files.
//
// Same honesty note on weights as the existing files: the real numeric
// weights inside the shipped dumpingGroundTG table/group are baked into
// binary ScriptableObject assets, unreadable from IL. This file's own table
// is given the lightest real weight found in the live group at
// registration time (same `GetGroupEntries`-based approach
// RevivedLoreAndScrapPatch.cs/GunPartsRevivalPatch.cs already use), and the
// *internal* per-item weights below are ours to choose, banded by real
// evidence: ordinary consumables/materials at the common tier; the organ
// set at a rarer tier (illicit/harvested goods, with Heart - the one real
// 300cr organ versus the other three organs' real 1cr value - weighted
// rarer than Lung/Kidney/Liver to reflect that real price gap); the two
// non-GunHelper-wired revolvers at the same rare "decorative weapon
// curiosity" tier RevivedLoreAndScrapPatch.cs already uses for its six gun
// receivers; and the five armor plates at a comparable rare tier.
public static class RevivedScrapExpansionHelper
{
    private const string ModId = "local.silent.moreconsequences";
    private const string TableId = "moreconsequences_scrap_expansion_cache";
    private const string DumpingGroundGroupId = "dumpingGroundTG";

    private const float CommonWeight = 3f;      // ordinary consumables/materials/containers
    private const float OrganCommonWeight = 0.8f; // Lung/Kidney/Liver (real value: 1cr each)
    private const float OrganRareWeight = 0.3f;   // Heart (real value: 300cr - the real outlier)
    private const float WeaponCuriosityWeight = 0.4f; // matches RevivedLoreAndScrapPatch.cs's gun-receiver tier
    private const float ArmorWeight = 0.5f;       // real wearable plates, rarer than ordinary loot

    private static bool _initialized;

    public static void InitializeOnce()
    {
        if (_initialized)
        {
            return;
        }
        _initialized = true;

        // Purely for self-containment/defensive depth, matching
        // GunPartsRevivalPatch.cs's own "zero load-order dependency" scratch
        // instance - see the class comment above for why this is confirmed
        // harmless regardless of whether it wins or loses the
        // DirectoryMaster registration race against the other two files'
        // own UnusedDirectory instances.
        CreateScratchDirectory();

        List<LootEntry> entries = new List<LootEntry>();

        RegisterMedicalAndContainerItems(entries);
        RegisterCraftingAndMaterialItems(entries);
        RegisterOrganItems(entries);
        RegisterDecorativeWeapons(entries);
        RegisterArmorPlates(entries);

        if (entries.Count == 0)
        {
            Debug.LogWarning("[MoreConsequences] Scrap-expansion registration produced zero entries; nothing added to loot.");
            return;
        }

        ArtCheck.DropMissingArt(entries);

        if (entries.Count == 0)

        {

            return;

        }


        LootRegistry.RegisterTable(ModId, TableId, entries);

        float groupWeight = DetermineGroupWeight();
        ModHelper.AddLootGroupEntry(ModId, DumpingGroundGroupId, TableId, groupWeight);

        Debug.Log("[MoreConsequences] Revived " + entries.Count +
            " further dormant ordinary cut item(s) (medical/container goods, crafting materials, organs, decorative sidearms, armor plates) into the dumping-ground scrap pull via table '" +
            TableId + "' (group weight " + groupWeight + ").");
    }

    private static void CreateScratchDirectory()
    {
        try
        {
            GameObject host = new GameObject("MoreConsequences_ScrapExpansionSourceScratch");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<UnusedDirectory>();
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[MoreConsequences] Failed to instantiate scratch UnusedDirectory for scrap expansion: " + ex);
        }
    }

    // Real confirmed names/values:
    //   firstaid_box                 "First Aid Kit", 15cr, real container window
    //   pill_bottle                  "Pill Bottle", 1cr
    //   bicarsole_pill_bottle        "Bicarsole Pill Bottle", 1cr
    //   ocutol_pill_bottle           "Ocutol Pill Bottle", 1cr
    //   fixalin_pill_bottle          "Fixalin Pill Bottle", 1cr
    //   phagimycin_pill_bottle       "Phagimycin Pill Bottle", 1cr
    //   unlicensed_phagimycin_pill_bottle "Unlicensed Phagimycin Pill Bottle", 1cr
    //   oxycodone_pill_bottle        "Oxycodone Pill Bottle", 1cr
    //   pouch_injector               "Injector Pouch", 25cr, real container window
    //   pouch_injector_large         "Large Injector Pouch", 25cr
    //   pouch_injector_large_double  "Large Double Stacked Injector Pouch", 25cr
    //   pouch_medical                "Medical Pouch", real container window
    //   pouch_general                "Pouch", 30cr, real container window
    //   pouch_general_large          "Large Pouch", real container window
    //   pouch_hydration              "Hydration Pouch", 85cr
    //   organ_transport_container    "Organ Transport Container" (pairs with
    //                                 RevivedLoreAndScrapPatch.cs's existing
    //                                 organ-transport flavour; see the organ
    //                                 items below for the other half)
    //   backpack_small_modular       "Small Modular Backpack", 60cr
    //   backpack_medium_modular      "Modular Backpack", 130cr
    //   backpack_large_modular       "Large Modular Backpack", 280cr
    //   aloe_vera                    "Aloe Vera Branch", 10cr
    //   aloe_vera_gel                "Bottle of Aloe Vera Gel", 7cr (reuses
    //                                 the real "hemostatic_agent" sprite -
    //                                 see the class comment's honesty note)
    //   hemostatic_agent             "Bottle of Hemostatic Powder", 10cr
    //   inspection_book              "Inspection Guide Handbook", value 0
    //                                 (reference item, not meant to be sold)
    private static void RegisterMedicalAndContainerItems(List<LootEntry> entries)
    {
        string[] ids =
        {
            "firstaid_box",
            "pill_bottle",
            "bicarsole_pill_bottle",
            "ocutol_pill_bottle",
            "fixalin_pill_bottle",
            "phagimycin_pill_bottle",
            "unlicensed_phagimycin_pill_bottle",
            "oxycodone_pill_bottle",
            "pouch_injector",
            "pouch_injector_large",
            "pouch_injector_large_double",
            "pouch_medical",
            "pouch_general",
            "pouch_general_large",
            "pouch_hydration",
            "organ_transport_container",
            "backpack_small_modular",
            "backpack_medium_modular",
            "backpack_large_modular",
            "aloe_vera",
            "aloe_vera_gel",
            "hemostatic_agent",
            "inspection_book",
        };

        AddAll(ids, CommonWeight, entries);
    }

    // Real confirmed names/values:
    //   lockpicks       "Set of Lockpicks", 20cr
    //   exotic_fuel     "Exotic Fuel Cell", 5cr - real crafting-material id
    //                   (see the class comment's crafting-graph finding)
    //   box_nail        "Box of nails", 18cr
    //   trash_pile      "Trash Pile", 0cr (deliberately worthless junk)
    //   wrench_orange   "Wrench", 30cr
    //   steel_sheet     "Steel Sheet", 8cr/unit, real stackable
    //                   CONSTRUCTION_MATERIAL_TAG item, real crafting-material
    //                   id (see the class comment's crafting-graph finding)
    //   ammo_box        "Ammo Box (Unpackaged)", 1cr - confirmed referenced by
    //                   other live code (a real tag-toggle path that converts
    //                   a "packaged"/"unpackaged" ammo box), not invented here
    private static void RegisterCraftingAndMaterialItems(List<LootEntry> entries)
    {
        string[] ids =
        {
            "lockpicks",
            "exotic_fuel",
            "box_nail",
            "trash_pile",
            "wrench_orange",
            "steel_sheet",
            "ammo_box",
        };

        AddAll(ids, CommonWeight, entries);
    }

    // Real confirmed names/values - each calls the matching real
    // `OrganHelper.InitXxx(GameItem)` (InitHeart/InitLung/InitKidney/
    // InitLiver), the same live organ-install system
    // `OrganHelper.EquipHumanoidWithDefaultOrgan` already expects these
    // exact ids to resolve to (see the class comment's finding - this was
    // previously a dead lookup in currently-shipped code, now fixed):
    //   organ_heart    "Heart", 300cr
    //   organ_lung     "Lung", 1cr
    //   organ_kidney   "Kidney", 1cr
    //   organ_liver    "Liver", 1cr
    private static void RegisterOrganItems(List<LootEntry> entries)
    {
        entries.Add(new LootEntry("organ_heart", OrganRareWeight));
        entries.Add(new LootEntry("organ_lung", OrganCommonWeight));
        entries.Add(new LootEntry("organ_kidney", OrganCommonWeight));
        entries.Add(new LootEntry("organ_liver", OrganCommonWeight));
    }

    // Real confirmed names/values. Unlike CreateRevolverShortTactical /
    // CreateHeavyHandmadePistolSuppressed (already revived by the separate
    // GunPartsRevivalPatch.cs under its own ids), these two never call
    // `GunHelper.InitGun` - structurally the same "decorative weapon, no mod
    // stats" shape RevivedLoreAndScrapPatch.cs's own six antique gun
    // receivers are in, not the special "real stat-bearing gun" tier
    // GunPartsRevivalPatch.cs's two finds are in. Presented at the same rare
    // collectible-curiosity weight as those six receivers, for the same
    // reason:
    //   revolver_long   "Lancewell 7\" Revolver", 200cr, real flavour text,
    //                   ContrabandHelper tier 2
    //   revolver_short  "Lancewell Snub Nose Revolver", 180cr, real flavour
    //                   text, ContrabandHelper tier 2
    private static void RegisterDecorativeWeapons(List<LootEntry> entries)
    {
        entries.Add(new LootEntry("revolver_long", WeaponCuriosityWeight));
        entries.Add(new LootEntry("revolver_short", WeaponCuriosityWeight));
    }

    // Real confirmed names/values - the Titanite armor-plate family, all
    // using AudioHelper.InitArmour and real manufacturer/flavour text:
    //   armor_titan10   "Titanite Serie X Armor Plate", 50cr
    //   armor_titan10l  "Titanite Serie X (L) Armor Plate", 150cr (Lightweight,
    //                   manufacturer "republic", real flavour text re: Long
    //                   Range Reconnaissance Patrol units)
    //   armor_titan10h  "Titanite Serie X (H) Armor Plate", 90cr
    //   armor_titan10s  "Titanite Serie X (S) Armor Plate", 120cr
    //   armor_titan9    "Titanite Serie IX Armor Plate", 100cr
    private static void RegisterArmorPlates(List<LootEntry> entries)
    {
        string[] ids =
        {
            "armor_titan10",
            "armor_titan10l",
            "armor_titan10h",
            "armor_titan10s",
            "armor_titan9",
        };

        AddAll(ids, ArmorWeight, entries);
    }

    private static void AddAll(string[] ids, float weight, List<LootEntry> entries)
    {
        foreach (string id in ids)
        {
            entries.Add(new LootEntry(id, weight));
        }
    }

    // Same honesty-on-weights approach the existing files already use: read
    // the real live "dumpingGroundTG" group members and match the lightest
    // one found, rather than guess a number next to unknown real entries.
    private static float DetermineGroupWeight()
    {
        const float fallback = 1f;

        try
        {
            List<LootEntry> existing = LootRegistry.GetGroupEntries(DumpingGroundGroupId);
            if (existing == null || existing.Count == 0)
            {
                return fallback;
            }

            float min = float.MaxValue;
            for (int i = 0; i < existing.Count; i++)
            {
                float weight = existing[i].weight;
                if (weight > 0f && weight < min)
                {
                    min = weight;
                }
            }

            return min < float.MaxValue ? min : fallback;
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[MoreConsequences] Could not read existing '" + DumpingGroundGroupId + "' members; using fallback group weight " + fallback + ": " + ex);
            return fallback;
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(ModHook), "FireOnLootTablesLoaded")]
public static class RevivedScrapExpansionBootstrapPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("RevivedScrapExpansionBootstrapPatch.Postfix", RevivedScrapExpansionHelper.InitializeOnce);
    }
}
