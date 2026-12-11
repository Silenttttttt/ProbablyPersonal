using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

// Feature (chemistry depth pass, part 2): make the real, already-computed
// chem-product purity grade (ChemicalProductHelper.GetPurity /
// ChemicalProductHelper.GradeProduct - confirmed live, generic, and already
// run on every chem-finisher output; see ChemistryDepthExpansionPatch.cs's
// class comment for the full confirmed call chain) actually MATTER at the
// point of sale, by wiring it into two systems this mod already built:
//
//  - A sloppy (JUNK_GRADE/STARCH_GRADE, i.e. < CUT_PRODUCT_GRADE=45) batch
//    sold to a client draws real police attention - the same
//    StoreClientManager.ComputeInspectionCooldownRange(ref min, ref max) lever
//    ViolenceConsequencesPatch.cs's ViolenceHeatHelper and WorldEventsPatch.cs's
//    WorldEventsState already both independently shift (Harmony supports
//    multiple Postfixes on one method; all three only ever read the CURRENT
//    ref value and shift it further by their own independently-computed
//    amount, so they compose by simple addition regardless of run order -
//    same reasoning ViolenceHeatHelper's own class comment already gives for
//    stacking with WorldEventsState). Deliberately a SEPARATE, smaller-cap
//    tracker (ChemBatchRiskHelper below) rather than literally calling into
//    ViolenceHeatHelper itself - selling a cut-rate batch is a real but
//    categorically less severe red flag than shooting a customer, and
//    sharing one counter would conflate the two in ViolenceHeatHelper's own
//    "recent incident" log/escalation reasoning.
//  - A genuinely pure (>= PHARMA_GRADE=90) batch sold to a client the shop
//    already remembers well (ClientMemoryStore.GoodTradeCount > 0, see
//    ClientMemoryPatch.cs) gets one EXTRA ClientMemoryStore.RecordGoodTrade()
//    call - a real, direct cascade into that file's own already-tuned,
//    bounded, diminishing-returns bonus curve (GoodTradeBonusCap=0.20,
//    HalfLife=6 good trades). No new bonus system invented: quality
//    compounds the SAME existing mechanism a loyal customer already benefits
//    from, rather than a separate one-off reward.
//
// Both hooks key off the real, confirmed StoreReputation.OnItemTraded
// signature:
// `OnItemTraded(string factionId, int value, int originalValue, StoreClient
// storeClient, bool isPlayerSold, GameItem gameItem)`. ClientMemoryPatch.cs
// already Prefixes this same method (reading only `storeClient`); Harmony
// supports multiple independent Prefixes on one method, and this one reads
// different parameters (`isPlayerSold`, `gameItem`) for an entirely separate
// purpose, so the two coexist with no shared mutable state and no ordering
// requirement.
//
// `isPlayerSold` gates both hooks to an actual SALE (the player handing a
// batch they made to a client) rather than a purchase - a client selling the
// PLAYER a sloppy/pure chem item isn't the player's own craftsmanship and
// shouldn't trigger either consequence.
//
// `GameItem.IsTag("CHEMICAL_PRODUCT_TAG")` (the real tag
// ChemicalProductHelper.InitChemicalProduct sets) is how this mod
// recognizes ANY real chem product -
// this applies to the 7 vanilla recipes and this mod's own 14 new ones alike,
// not just the new content, since the purity-grading mechanic itself was
// already real and generic in the base game.
public static class ChemBatchRiskHelper
{
    // Deliberately smaller than ViolenceHeatHelper's own 10-day base window/
    // 4-day cap (see ViolenceConsequencesPatch.cs) - a sloppy batch is a real
    // but lesser red flag than an actual shooting, so both the memory window
    // and the maximum inspection-cadence shift stay well under that file's
    // own worst case.
    private const int RiskWindowDays = 6;
    private const int MaxInspectionShiftDays = 2;

    private static readonly List<int> _recentSloppyBatchDays = new List<int>();

    public static void RecordSloppyBatch()
    {
        int today = CurrentDay();
        _recentSloppyBatchDays.Add(today);
        Prune(today);
    }

    public static int GetInspectionShiftDays()
    {
        Prune(CurrentDay());
        int count = _recentSloppyBatchDays.Count;
        return count > MaxInspectionShiftDays ? MaxInspectionShiftDays : count;
    }

    private static void Prune(int today)
    {
        _recentSloppyBatchDays.RemoveAll(day => today - day > RiskWindowDays);
    }

    private static int CurrentDay()
    {
        StoreStation station = StoreStation.Instance;
        return station != null ? station.dayCounter : 0;
    }
}

public static class ChemBatchConsequenceHelper
{
    public static void OnItemTraded(bool isPlayerSold, StoreClient storeClient, GameItem gameItem)
    {
        if (!isPlayerSold || gameItem == null)
        {
            return;
        }

        if (!gameItem.IsTag(ChemicalProductHelper.CHEMICAL_PRODUCT_TAG))
        {
            return;
        }

        double purity = ChemicalProductHelper.GetPurity(gameItem);

        if (purity < ChemicalProductHelper.CUT_PRODUCT_GRADE)
        {
            ChemBatchRiskHelper.RecordSloppyBatch();
            return;
        }

        if (purity < ChemicalProductHelper.PHARMA_GRADE)
        {
            return;
        }

        if (storeClient == null || string.IsNullOrEmpty(storeClient.identifier))
        {
            return;
        }

        ClientMemoryRecord record;
        if (!ClientMemoryStore.TryGet(storeClient.identifier, out record))
        {
            return;
        }

        // Matches ClientMemoryBiasPatch's own mutually-exclusive treatment
        // (ClientMemoryPatch.cs): a client who's also been shot doesn't get
        // the cascading quality bonus on top.
        if (record.ShotCount > 0 || record.GoodTradeCount <= 0)
        {
            return;
        }

        ClientMemoryStore.RecordGoodTrade(storeClient.identifier);
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreReputation), "OnItemTraded")]
public static class ChemBatchConsequenceTradePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(bool isPlayerSold, StoreClient storeClient, GameItem gameItem)
    {
        ModSafety.Try("ChemBatchConsequenceTradePatch.Prefix", () => ChemBatchConsequenceHelper.OnItemTraded(isPlayerSold, storeClient, gameItem));
    }
}

// Third independent Postfix on this exact method (see ViolenceConsequencesPatch.cs
// and WorldEventsPatch.cs for the other two) - all three compose by addition.
[HarmonyLib.HarmonyPatch(typeof(StoreClientManager), "ComputeInspectionCooldownRange")]
public static class ChemBatchRiskInspectionCadencePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ref int min, ref int max)
    {
        int shift = 0;
        ModSafety.Try("ChemBatchRiskInspectionCadencePatch.Postfix", () =>
        {
            shift = ChemBatchRiskHelper.GetInspectionShiftDays();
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
