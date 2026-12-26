using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

// Feature (chemistry depth pass): real new recipe tiers for the chem-finisher
// line, built on the game's own real, already-live factory/registration
// pattern rather than a parallel system.
//
// ============================================================================
// THE REAL GAP: `ChemFinisherRecipe.InitRecipes()` is a flat list of
// EXACTLY 7 hardcoded recipes - dream_dust,
// nightmare_dust, caffeine_pill, zyanide_pill, birth_control_pill, fanta_pill
// (internally built by a method still literally named `FentanylPill()` - a
// real, shipped dev-naming leftover, left exactly as found) and pink_alt_injector
// (active ingredient "nomore"). Each recipe is just
// {identifier, displayName, requiredVolume, isRequireDry, activeIngredientId} -
// no quality/tier concept at all beyond ONE fixed purity roll per recipe
// (`ChemFinisherRecipe.SetCompositionStreetStandard`, hardcoded 60-80%; only
// `pink_alt_injector`/nomore ever uses a different band, 45-60%, via its own
// `MedsItemDirectory.SetNomoreInjectorPurity`). This is a genuine CONTENT gap,
// not a mechanical one: the actual simulation underneath (ChemicalHelper's ~20
// real reaction chains, ChemicalFeedbackHelper's lethality/euphoria/synaprest/
// birth-control thresholds, ChemicalProductHelper's 7-tier purity grading
// STARCH_GRADE(0)/JUNK_GRADE(30)/CUT_PRODUCT_GRADE(45)/STREET_STANDARD_GRADE(60)/
// NEAR_PHARMA_GRADE(80)/PHARMA_GRADE(90)/PURE_GRADE(99)) is genuinely deep and
// already fully generic - it works for ANY chemical id/purity value, it just
// has almost nothing feeding it real variety. That system is left completely
// untouched here.
//
// Confirmed via MachineChemFinisher's real "Finish" button handler
// (`<ChemFinisher>b__4`) that the actual,
// final sale-grade purity of ANY recipe's output is decided ENTIRELY at
// finish-time by `ChemicalHelper.TransferLiquidToChem` (copies whatever the
// player actually brewed) + `MachineChemFinisher.IntroduceImpurity` (upgrade-
// tier-based loss) + `ChemicalProductHelper.GradeProduct` - the recipe's own
// factory-time `SetCompositionByPurity`/`SetCompositionStreetStandard` call
// only seeds a PLACEHOLDER composition for a never-sold, freshly-spawned
// instance (e.g. one found in loot). So giving a new recipe variant a
// DIFFERENT placeholder purity band is honest and non-disruptive: it changes
// what a freshly-spawned/looted instance looks like, never what the player's
// own cooked batch grades out to.
//
// Confirmed via `ChemFinisherUIManager.OpenUI` (
// 690889, read in full) that the recipe-selection UI iterates
// `ChemFinisherRecipe.chemFinisherRecipes` directly and instantiates one real
// `ChemFinishElementPrefab` row per entry - so appending new `ChemFinisherRecipe`
// instances to that same real static list is sufficient to make them appear
// as real, clickable, fully-functional recipes with zero new UI code, exactly
// the same "extend the real list, get the real UI for free" pattern this mod
// already used for loot tables in RevivedLoreAndScrapPatch.cs.
//
// ============================================================================
// THE FIX: two new quality TIERS per existing active ingredient - a cheap,
// fast "street-cut" variant (low required volume, deliberately low 15-35%
// placeholder purity - lands in JUNK_GRADE/CUT_PRODUCT_GRADE) and a slower,
// pricier "lab-grade" variant (higher required volume, 88-99% placeholder
// purity - lands in NEAR_PHARMA/PHARMA/LAB_PURE). 7 base ingredients x 2 tiers
// = 14 new recipes (21 total, 3x the original content), built with the exact
// same real factory calls the 7 vanilla recipes' own `MedsItemDirectory`
// factories use (`ChemicalHelper.InitChemItem` + `ChemFinisherRecipe.
// SetCompositionByPurity` + `ChemicalProductHelper.InitChemicalProduct` +
// `ChemicalFeedbackHelper.InitChemicalIntentItem`), reusing each ingredient's
// REAL chemical id (so every new item is a real finished-product IDENTITY on
// top of the real, already-reactive chemistry - never an invented compound
// with no reaction chain behind it) and each base's own real sprite, game-item
// types, contraband tier and any extra init call (InitNarcotic/InitGlassVial/
// InitNarcoticRelief), all re-read directly from each base item's own factory
// body rather than guessed.
//
// Honesty note on display names: the real English text for e.g.
// "item_dream_dust_name" lives in a Unity Localization StringTable asset, not
// in the game code, so it is not available here. Rather than route through
// LocHelper with an invented loc key (risking an unknown/untested fallback
// path through Unity's localization system for a key that was never added to
// any table), every new item's display name is a plain hardcoded string
// derived from its real item id, set directly via `GameItem.name` - the same
// "don't invent fragile new text-pipeline usage" caution this mod already
// applies elsewhere.
//
// New mod-owned directory: a fresh, brand-new concrete `ItemDirectory`
// subclass (`MoreConsequencesChemDirectory`), NOT a reuse of
// RevivedLoreAndScrapPatch.cs's `UnusedDirectory` instance - kept fully
// independent so this file never depends on load order against a sibling
// feature file. `DirectoryMaster.AddDirectory<T>` keys its registry by
// exact concrete Type (see `Directory<T>.Awake()`),
// so a brand-new distinct Type coexists safely alongside every other real
// item directory. `ItemDirectory.InitDirectory()` is `protected abstract`
// so a subclass MUST
// override it; ours is intentionally empty - items are registered externally,
// the same deferred-registration shape `UnusedDirectory` itself has (its own
// InitDirectory is the one that stays real and populated; ours just never
// needed one, since every item we add needs the one-off construction a static
// per-item list below drives).
public sealed class MoreConsequencesChemDirectory : ItemDirectory
{
    protected override void InitDirectory()
    {
        // Intentionally empty. Entries are registered by
        // ChemistryDepthExpansionHelper.InitializeOnce() via this instance's
        // own public, inherited Directory<GameItem>.Add() - see the
        // class-level comment above.
    }
}

public static class ChemistryDepthExpansionHelper
{
    private const string ModId = "local.silent.moreconsequences";

    // Deliberately uniform across every base ingredient (rather than one-off
    // tuned numbers per recipe) so the new tier system reads as one coherent
    // mechanic rather than seven unrelated one-offs. CutPurity lands squarely
    // in JUNK_GRADE(30)/CUT_PRODUCT_GRADE(45); LabPurity lands in
    // NEAR_PHARMA_GRADE(80)/PHARMA_GRADE(90)/PURE_GRADE(99) - all four real
    // ChemicalProductHelper.GradeProduct thresholds, confirmed directly from
    // its own body.
    private const int CutMinPurity = 15;
    private const int CutMaxPurity = 35;
    private const int LabMinPurity = 88;
    private const int LabMaxPurity = 99;

    private sealed class BaseRecipeDef
    {
        public string BaseId;
        public string DisplayLabel; // derived from the real item id - see class comment above
        public string SpriteAtlas;
        public string SpriteId;
        public string[] GameItemTypes;
        public int? ContrabandTier;
        public ChemicalFeedbackHelper.ChemicalIntent Intent;
        public string ActiveIngredientId;
        public int CutRequiredVolume;
        public int LabRequiredVolume;
        public long CutPriceCr;
        public long LabPriceCr;
        public Action<GameItem> ExtraInit; // real per-ingredient quirk, reused verbatim from the base factory
    }

    // Every field below is copied from each base item's own factory in
    // MedsItemDirectory (DreamDust, NightmareDust, CaffeinePill, ZyanidePill,
    // BirthControlPill, FentanylPill/"fanta_pill", and Injector's
    // "injector_pink_alt"/"nomore" case) - sprites, game item types,
    // contraband tiers and intents match the vanilla values.
    // Required-volume/price are the only invented numbers
    // (scaled 0.4x/1.5x and 0.5x/2x off each base's own real figures) - there
    // is no real "tier" data to copy for those, since the base game never
    // built more than one tier per ingredient.
    private static readonly BaseRecipeDef[] BaseDefs =
    {
        new BaseRecipeDef
        {
            BaseId = "dream_dust", DisplayLabel = Tr.T("Dream Dust"),
            SpriteAtlas = "Items/items_medical", SpriteId = "dream_dust",
            GameItemTypes = new[] { "MEDICAL", "NARCOTIC", "SUBSTANCE" }, ContrabandTier = 2,
            Intent = ChemicalFeedbackHelper.ChemicalIntent.NARCOTIC, ActiveIngredientId = "dream_cap_extract",
            CutRequiredVolume = 800, LabRequiredVolume = 3000, CutPriceCr = 9, LabPriceCr = 36,
            ExtraInit = item => { ConsumableHelper.InitNarcotic(item, 1); AudioHelper.InitGlassVial(item); }
        },
        new BaseRecipeDef
        {
            BaseId = "nightmare_dust", DisplayLabel = Tr.T("Nightmare Dust"),
            SpriteAtlas = "Items/items_medical", SpriteId = "nightmare_dust",
            GameItemTypes = new[] { "POISON" }, ContrabandTier = 3,
            Intent = ChemicalFeedbackHelper.ChemicalIntent.POISON, ActiveIngredientId = "nightmare_extract",
            CutRequiredVolume = 1500, LabRequiredVolume = 6000, CutPriceCr = 18, LabPriceCr = 72,
            ExtraInit = AudioHelper.InitGlassVial
        },
        new BaseRecipeDef
        {
            BaseId = "caffeine_pill", DisplayLabel = Tr.T("Caffeine Pill"),
            SpriteAtlas = "Items/items_medical", SpriteId = "cafeine_pill",
            GameItemTypes = new[] { "MEDICAL", "HOUSEHOLD_GOOD" }, ContrabandTier = null,
            Intent = ChemicalFeedbackHelper.ChemicalIntent.MEDICAL, ActiveIngredientId = "caffeine",
            CutRequiredVolume = 2000, LabRequiredVolume = 7500, CutPriceCr = 5, LabPriceCr = 20,
            ExtraInit = item => item.EnableManufacturer("spacer")
        },
        new BaseRecipeDef
        {
            BaseId = "zyanide_pill", DisplayLabel = Tr.T("Zyanide Pill"),
            SpriteAtlas = "Items/items_medical", SpriteId = "items_medical_12",
            GameItemTypes = new[] { "POISON" }, ContrabandTier = 2,
            Intent = ChemicalFeedbackHelper.ChemicalIntent.POISON, ActiveIngredientId = "zyanide",
            CutRequiredVolume = 250, LabRequiredVolume = 900, CutPriceCr = 16, LabPriceCr = 66,
            ExtraInit = null
        },
        new BaseRecipeDef
        {
            BaseId = "birth_control_pill", DisplayLabel = Tr.T("Birth Control Pill"),
            SpriteAtlas = "Items/items_medical", SpriteId = "items_medical_15",
            GameItemTypes = new[] { "MEDICAL" }, ContrabandTier = null,
            Intent = ChemicalFeedbackHelper.ChemicalIntent.BIRTH_CONTROL, ActiveIngredientId = "contraceptive",
            CutRequiredVolume = 60, LabRequiredVolume = 150, CutPriceCr = 7, LabPriceCr = 30,
            ExtraInit = null
        },
        new BaseRecipeDef
        {
            BaseId = "fanta_pill", DisplayLabel = Tr.T("Fanta Pill"),
            SpriteAtlas = "Items/items_medical", SpriteId = "oxycodone_pill",
            GameItemTypes = new[] { "MEDICAL", "NARCOTIC", "SUBSTANCE" }, ContrabandTier = 3,
            Intent = ChemicalFeedbackHelper.ChemicalIntent.NARCOTIC, ActiveIngredientId = "fanta",
            CutRequiredVolume = 200, LabRequiredVolume = 750, CutPriceCr = 6, LabPriceCr = 24,
            ExtraInit = item => { item.EnableManufacturer("spacer"); ConsumableHelper.InitNarcotic(item, 3); }
        },
        new BaseRecipeDef
        {
            BaseId = "pink_alt_injector", DisplayLabel = Tr.T("Nomore Injector"),
            SpriteAtlas = "Items/items_medical", SpriteId = "injector_pink_alt",
            GameItemTypes = new[] { "MEDICAL" }, ContrabandTier = null,
            Intent = ChemicalFeedbackHelper.ChemicalIntent.MEDICAL, ActiveIngredientId = "nomore",
            CutRequiredVolume = 1500, LabRequiredVolume = 6000, CutPriceCr = 25, LabPriceCr = 100,
            ExtraInit = item => ConsumableHelper.InitNarcoticRelief(item, 1)
        },
    };

    private static bool _initialized;

    public static void InitializeOnce()
    {
        if (_initialized)
        {
            return;
        }
        _initialized = true;

        GameObject host = new GameObject("MoreConsequences_ChemExpansionDirectory");
        UnityEngine.Object.DontDestroyOnLoad(host);
        MoreConsequencesChemDirectory directory = host.AddComponent<MoreConsequencesChemDirectory>();

        int registered = 0;
        foreach (BaseRecipeDef def in BaseDefs)
        {
            if (RegisterVariant(directory, def, isLab: false))
            {
                registered++;
            }
            if (RegisterVariant(directory, def, isLab: true))
            {
                registered++;
            }
        }

        Debug.Log("[MoreConsequences] Chemistry depth pass: registered " + registered +
            " new chem-finisher product item(s) across " + BaseDefs.Length + " base ingredient(s).");
    }

    private static bool RegisterVariant(MoreConsequencesChemDirectory directory, BaseRecipeDef def, bool isLab)
    {
        string suffix = isLab ? "_lab" : "_cut";
        string id = "mc_" + def.BaseId + suffix;
        string label = (isLab ? Tr.T("Lab-Grade ") : Tr.T("Street-Cut ")) + def.DisplayLabel;

        bool added = directory.Add(id, () => BuildItem(def, isLab, id, label));
        if (!added)
        {
            Debug.LogWarning("[MoreConsequences] Directory refused to register '" + id + "' (id already present?).");
        }
        return added;
    }

    private static GameItem BuildItem(BaseRecipeDef def, bool isLab, string id, string label)
    {
        GameItem item = ItemDirectory.CreateEmptyItem(id);
        item.SetSpriteAndShape(def.SpriteAtlas, def.SpriteId);
        item.name = label;
        item.flavorText = isLab
            ? Tr.T("A painstakingly refined batch - pharmaceutical-grade purity, slow and expensive to produce.")
            : Tr.T("A hastily cut batch - thin, cheap and unreliable.");

        foreach (string type in def.GameItemTypes)
        {
            item.SetGameItemType(type);
        }

        if (def.ContrabandTier.HasValue)
        {
            ContrabandHelper.InitContrabandItem(item, def.ContrabandTier.Value);
        }

        item.unitValue = isLab ? def.LabPriceCr : def.CutPriceCr;

        def.ExtraInit?.Invoke(item);

        // Same real factory shape every vanilla recipe's own item uses
        // (ChemicalHelper.InitChemItem(isBlendable:true, isSoluble:true) is
        // the exact (true,true) pair all 7 vanilla recipes already pass).
        ChemicalHelper.InitChemItem(item, true, true);

        int requiredVolume = isLab ? def.LabRequiredVolume : def.CutRequiredVolume;
        int minPurity = isLab ? LabMinPurity : CutMinPurity;
        int maxPurity = isLab ? LabMaxPurity : CutMaxPurity;
        ChemFinisherRecipe.SetCompositionByPurity(item, minPurity, maxPurity, requiredVolume, def.ActiveIngredientId);

        ChemicalProductHelper.InitChemicalProduct(item, def.ActiveIngredientId);
        ChemicalFeedbackHelper.InitChemicalIntentItem(item, def.Intent);

        return item;
    }

    // Builds the matching ChemFinisherRecipe entries - same {identifier,
    // displayName, requiredVolume, isRequireDry, activeIngredientId} shape
    // every vanilla recipe uses, appended to the real, live static list so
    // ChemFinisherUIManager.OpenUI (confirmed to iterate that list directly)
    // renders them as real, selectable recipes.
    public static void AddExpansionRecipes(List<ChemFinisherRecipe> recipes)
    {
        if (recipes == null)
        {
            return;
        }

        foreach (BaseRecipeDef def in BaseDefs)
        {
            AddRecipeVariant(recipes, def, isLab: false);
            AddRecipeVariant(recipes, def, isLab: true);
        }
    }

    private static void AddRecipeVariant(List<ChemFinisherRecipe> recipes, BaseRecipeDef def, bool isLab)
    {
        string suffix = isLab ? "_lab" : "_cut";
        string id = "mc_" + def.BaseId + suffix;
        string label = (isLab ? Tr.T("Lab-Grade ") : Tr.T("Street-Cut ")) + def.DisplayLabel;
        int requiredVolume = isLab ? def.LabRequiredVolume : def.CutRequiredVolume;

        recipes.Add(new ChemFinisherRecipe
        {
            identifier = id,
            displayName = label,
            requiredVolume = requiredVolume,
            // Every vanilla recipe requires a dry container before it can be
            // finished - matched here rather than inventing a new wet-finish
            // path with no precedent in the real data.
            isRequireDry = true,
            activeIngredientId = def.ActiveIngredientId,
        });
    }
}

// Appends the 14 new recipes to the live static list.
//
// This must NOT be a patch on ChemFinisherRecipe.InitRecipes: that method's
// only caller is ChemFinisherRecipe's own static constructor, and Harmony runs
// the declaring type's static constructor while installing a patch. The list
// would be built, unpatched, at mod-enable time and InitRecipes would never
// run again. Instead the list is topped up, idempotently, on game load, new
// game and day start.
public static class ChemRecipeEnsure
{
    public static void EnsureAdded()
    {
        List<ChemFinisherRecipe> recipes = ChemFinisherRecipe.chemFinisherRecipes;
        if (recipes == null)
        {
            return;
        }

        for (int i = 0; i < recipes.Count; i++)
        {
            ChemFinisherRecipe r = recipes[i];
            if (r != null && r.identifier != null && r.identifier.StartsWith("mc_"))
            {
                return;
            }
        }

        ChemistryDepthExpansionHelper.AddExpansionRecipes(recipes);
    }
}

// Recipes switched off (the items stay known, so ones already made keep
// working): a finisher still set to one goes back to the plain recipe, or the
// game would look up a recipe that isn't there every second.
[HarmonyLib.HarmonyPatch(typeof(ModHook), "FireOnGameLoadedLate")]
public static class ChemRecipeOffPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        if (!Features.Enabled("chem_recipes"))
        {
            ModSafety.Try("ChemRecipeOffPatch.Postfix", ResetFinishers);
        }
    }

    private static void ResetFinishers()
    {
        foreach (GameItem machine in EmporiumEntry.Instance.GetAllItems())
        {
            if (!machine.IsTag(MachineChemFinisher.SELECTED_CHEM_ID_TAG))
            {
                continue;
            }

            string id = machine.GetTagReadonly(MachineChemFinisher.SELECTED_CHEM_ID_TAG).GetString() ?? "";
            if (id.StartsWith("mc_") && (id.EndsWith("_cut") || id.EndsWith("_lab")))
            {
                // mc_dream_dust_cut -> dream_dust
                string plain = id.Substring(3, id.Length - 7);
                machine.ModifyTag(MachineChemFinisher.SELECTED_CHEM_ID_TAG, (TagState state) => { state.Enable().SetString(plain); }, false);
            }
        }
    }
}

// The hooks below deliberately sit on methods that never touch
// ChemFinisherRecipe: Harmony compiles a patched method up front, and
// compiling anything that reads the recipe list would run that static
// constructor at mod-enable time (which is why ChemFinisherUIManager.OpenUI and
// MachineChemFinisher.CanOutput are not patched).
[HarmonyLib.HarmonyPatch(typeof(ModHook), "FireOnNewGameStarted")]
public static class ChemRecipeEnsureNewGamePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("ChemRecipeEnsureNewGamePatch.Postfix", ChemRecipeEnsure.EnsureAdded);
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class ChemRecipeEnsureBeginDayPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("ChemRecipeEnsureBeginDayPatch.Postfix", ChemRecipeEnsure.EnsureAdded);
    }
}

// Covers a loaded save whose finisher already has one of the new recipes
// selected, before the player opens any finisher UI.
[HarmonyLib.HarmonyPatch(typeof(ModHook), "FireOnGameLoadedLate")]
public static class ChemRecipeEnsureGameLoadedPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("ChemRecipeEnsureGameLoadedPatch.Postfix", ChemRecipeEnsure.EnsureAdded);
    }
}

// Bootstraps the new item directory. Same real, proven hook
// RevivedLoreAndScrapPatch.cs already uses (`ModHook.FireOnLootTablesLoaded`,
// a reliable early mod-load-time Postfix point) - Harmony supports multiple
// independent Postfixes on one method, so this coexists with that file's own
// Postfix with no conflict, and this directory is fully independent of that
// file's own UnusedDirectory instance (no shared state, no load-order
// dependency between the two files).
[HarmonyLib.HarmonyPatch(typeof(ModHook), "FireOnLootTablesLoaded")]
public static class ChemistryDepthExpansionBootstrapPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("ChemistryDepthExpansionBootstrapPatch.Postfix", ChemistryDepthExpansionHelper.InitializeOnce);
    }
}
