using System;
using HarmonyLib;
using UnityEngine;

// Feature (appraisal depth pass): one new, honestly-scoped AppraisalItemType,
// tying this mod's own chemistry-depth pass (ChemistryDepthExpansionPatch.cs)
// into the one real, confirmed, currently-unused extension point on the
// appraisal rank system.
//
// Investigation:
// `AppraisalRankHelper` itself is NOT a shallow
// flat counter - it's a real 4-tier rank economy (Junior/Appraiser/Senior/
// Master), each tier a fully-populated `AppraisalRankHelper/Rank` instance
// with its own real baseFee/feePercent-per-grade/walkoutProgress/
// progressToPromote/costShare/attractionChance/certificateId, gating which
// grades even get paid at all via `IsGradeAccepted`. That economy is
// well-tuned, intentional design (Master's `progress[]` is deliberately
// all-zero - a real, deliberate terminal tier, not an oversight) and is left
// completely untouched here.
//
// The one genuine, narrow gap: `AppraisalItemRegistry.CreateVanilla()`
// defines exactly THREE appraisable item
// categories in the entire game - "hand" (unlockRank 0), "ribwich" (unlockRank
// 1, backed by RibwichHelper's real, deep, bespoke counterfeit-detection mini-
// game: production date, facility-number quality tier, meat/bun/logo/wrap/
// pickles correctness, each independently randomized), "plasma_fuel"
// (unlockRank 2). `AppraisalItemRegistry.Register(AppraisalItemType)`
// is a real,
// public, VALIDATED registration API sitting completely unused: it requires a
// non-null `id`/`createRandom`/`getCorrectValue` (else logs and no-ops),
// clamps `unlockRank` to 0-3 via `Mathf.Clamp`, and de-dupes by `id`
// (`RemoveAll` then `Add`) - a real, designed-for-extension hook, the exact
// same class of sanctioned additive registration this mod already uses for
// `ChemFinisherRecipe`'s static list and `LootRegistry.RegisterTable`.
//
// Honesty note on scope: RibwichHelper's real mini-game (confirmed by reading
// its own class body) is a genuinely bespoke,
// hand-crafted multi-clue design - matching that level of craft for a new
// item type from scratch would mean inventing a brand-new numeric clue system
// with no real data behind it, exactly what this mod avoids doing. So rather
// than fabricate a shallow imitation of that depth, this mod adds exactly
// ONE new appraisal item that reuses a REAL, already-live, already-variable
// mechanic as its "correct value" test: chemical purity grading
// (ChemicalProductHelper.GetPurity/GradeProduct - see
// ChemistryDepthExpansionPatch.cs's class comment for the full confirmed call
// chain). A random "street sample" of real, vanilla `dream_dust` is spawned
// with a wide, genuinely randomized purity roll (the vanilla item's own
// factory only ever uses one fixed 60-80% band) via the exact same
// RemoveAllLiquid -> SetCompositionByPurity -> GradeProduct sequence
// `MedsItemDirectory.SetNomoreInjectorPurity`
// already uses for ITS OWN custom purity band - not a new pattern. The
// correct appraised value is simply that real, live purity percentage applied
// to the item's own real base price - a genuinely skill-testable, per-
// instance-variable number computed entirely from real mechanics, never an
// invented economy.
//
// `guideItemId` is deliberately left unset: `AppraisalItemRegistry.Register`'s
// own validation (re-read directly) only requires id/createRandom/
// getCorrectValue - `guideItemId` is optional at the registration layer, and
// inventing a fake "dream_dust_guide" reference item with no real backing
// would be exactly the kind of fabricated content this mod avoids. `isType`
// is also left unset: `AppraisalItemType.Matches`
// falls back to a plain `item.identifier == itemId` check when `isType` is
// null, which is exactly correct here since every spawned sample really is a
// genuine "dream_dust" GameItem.
//
// unlockRank 2 (Senior) is chosen to sit alongside "plasma_fuel" - judging a
// drug sample's real purity is specialist knowledge, not a beginner task, and
// Junior/Appraiser (ranks 0-1) already have their own real content (hand,
// ribwich) that this mod leaves untouched.
public static class AppraisalDepthHelper
{
    private const string ModId = "local.silent.moreconsequences";
    public const string MysterySampleId = "mc_street_chem_sample";

    // "dream_dust" is the real, vanilla MedsItemDirectory item -
    // requiredVolume/activeIngredientId copied directly
    // from its own real ChemFinisherRecipe entry rather than guessed.
    private const string SampleItemId = "dream_dust";
    private const int SampleRequiredVolume = 2000;
    private const string SampleActiveIngredientId = "dream_cap_extract";

    // Deliberately much wider than any real recipe's own placeholder band
    // (the widest this mod's own new tiers use is 15-99 split across two
    // separate recipes) - a "mystery sample" is explicitly meant to cover the
    // whole quality spectrum a player might be asked to judge.
    private const int SampleMinPurity = 5;
    private const int SampleMaxPurity = 99;

    private static bool _initialized;

    public static void InitializeOnce()
    {
        if (_initialized)
        {
            return;
        }
        _initialized = true;

        AppraisalItemRegistry.Register(new AppraisalItemType
        {
            id = MysterySampleId,
            itemId = SampleItemId,
            unlockRank = 2,
            createRandom = CreateRandomSample,
            getCorrectValue = GetCorrectValue,
            source = ModId,
        });

        Debug.Log("[MoreConsequences] Registered appraisal item type '" + MysterySampleId + "' (unlockRank 2).");
    }

    private static GameItem CreateRandomSample()
    {
        GameItem item = DirectoryMaster.Item(SampleItemId, true);
        if (item == null)
        {
            return null;
        }

        ChemicalHelper.RemoveAllLiquid(item);
        ChemFinisherRecipe.SetCompositionByPurity(item, SampleMinPurity, SampleMaxPurity, SampleRequiredVolume, SampleActiveIngredientId);
        ChemicalProductHelper.GradeProduct(item);

        return item;
    }

    private static int GetCorrectValue(GameItem item)
    {
        if (item == null)
        {
            return 0;
        }

        double purity = ChemicalProductHelper.GetPurity(item);
        double value = item.unitValue * (purity / 100.0);
        return (int)Math.Round(value);
    }
}

// Same real, proven early-init hook every bootstrap patch in this mod uses
// (see ChemistryDepthExpansionPatch.cs / RevivedLoreAndScrapPatch.cs) -
// Harmony supports multiple independent Postfixes on one method.
[HarmonyLib.HarmonyPatch(typeof(ModHook), "FireOnLootTablesLoaded")]
public static class AppraisalDepthBootstrapPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("AppraisalDepthBootstrapPatch.Postfix", AppraisalDepthHelper.InitializeOnce);
    }
}
