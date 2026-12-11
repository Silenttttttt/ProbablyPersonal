using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

// Feature (gun-mod depth pass): revive two more dormant, fully-real,
// stat-bearing firearms from `UnusedDirectory` (the same dead-but-compiled
// class RevivedLoreAndScrapPatch.cs already revives other content from) into
// real loot - here, specifically the items that plug into the real
// GunHelper/GunModHelper stat system.
//
// ============================================================================
// Investigation: the live
// GunHelper/GunModHelper combination system itself is NOT shallow - it's a
// genuinely deep, tag-driven stat engine (7 base stat tags summed across
// every GUN_MOD-tagged child via `GunHelper.UpdateCurrentGunStats`, 6 real mod
// slots, a real 31-entry mod item pool in `GunModDirectory`, equipment
// condition/repair/refurbish mechanics, exclusive-mod-group conflict
// checking) already backing 6 fully-moddable base guns. That system is left
// completely untouched here.
//
// RevivedLoreAndScrapPatch.cs's own 6 antique gun-receiver items (M16/MP9/
// UMP/Magnum/Glock2/Shotgun receivers) are confirmed, re-checked directly,
// structurally INERT for this system: their real factory bodies never call
// `GunHelper.InitGun`/`GunModHelper.InitGunMod`, carry none of the 7 real
// stat tags, and have no slot inventories for mods to attach to - they are a
// different, older "ability-bearing container item" shape entirely. Making
// them into real moddable guns would require reflection-writing
// `GunModDirectory`'s `private initonly` `ALLOW_GUN_*` compatibility arrays
// post-construction - technically possible, but fragile (writes into another
// class's private readonly state that was never designed to be touched after
// its own constructor runs) for payoff that's mostly cosmetic reframing of
// already-decorative items. Deliberately left alone - see the mod's overall
// report for the full reasoning.
//
// A SEPARATE, better-grounded find in that same `UnusedDirectory` class, not
// covered by RevivedLoreAndScrapPatch.cs: `CreateRevolverShortTactical`
// and
// `CreateHeavyHandmadePistolSuppressed` ("Ironcraft
// 10S") are two more dormant `private hidebysig instance` factories - but
// unlike the 6 antique receivers, BOTH already call the real, live
// `GunHelper.InitGun(firepower, style, reliability, recoil, ergonomics,
// accuracy, caliber, repairbility, moddable)` with real, fully-populated stat
// arguments (ShortTactical: 25/55/85/40/65/35, caliber .45AFP, repairbility
// 75; HeavyHandmadePistolSuppressed: 38/45/40/40/40/45, caliber 10mm,
// repairbility 70 - both confirmed directly from each method's own IL args),
// plus real contraband tiers, prices and flavor text. Both are intentionally
// `moddable:false` in their own real source (fixed, finished weapons, not
// meant to take the 31-item mod pool) - that's the real, already-decided
// design for these two, left exactly as the game itself built it rather than
// forcing them moddable. They are genuinely finished, stat-bearing guns that
// simply never got attached to any scene, same "compiled but dead" situation
// every other revived item in this mod is in - reviving them needs zero
// system changes at all, just the same reflection-into-private-factory +
// directory.Add() technique RevivedLoreAndScrapPatch.cs already established.
//
// Kept in its own file with its own scratch `UnusedDirectory` instance and
// its own new directory/loot table (rather than reusing
// RevivedLoreAndScrapPatch.cs's live instance/table) so this feature has zero
// load-order dependency on that file - each file's own
// `ModHook.FireOnLootTablesLoaded` Postfix is fully self-contained.
public sealed class MoreConsequencesGunPartsDirectory : ItemDirectory
{
    protected override void InitDirectory()
    {
        // Intentionally empty - see MoreConsequencesChemDirectory in
        // ChemistryDepthExpansionPatch.cs for the same pattern/reasoning.
    }
}

public static class GunPartsRevivalHelper
{
    private const string ModId = "local.silent.moreconsequences";
    private const string TableId = "moreconsequences_gun_parts_cache";
    private const string DumpingGroundGroupId = "dumpingGroundTG";

    // Both are rarer than this mod's own "ordinary curiosity" tier
    // (RevivedLoreAndScrapPatch.cs's OrdinaryWeight=3f) - real, finished,
    // stat-bearing firearms are a meaningfully bigger find than a lootbox or
    // an antique grenade.
    private const float GunWeight = 0.5f;

    private static bool _initialized;

    public static void InitializeOnce()
    {
        if (_initialized)
        {
            return;
        }
        _initialized = true;

        UnusedDirectory source = CreateScratchSourceDirectory();
        if (source == null)
        {
            Debug.LogWarning("[MoreConsequences] Could not create a scratch UnusedDirectory instance; gun-parts revival skipped this session.");
            return;
        }

        GameObject host = new GameObject("MoreConsequences_GunPartsDirectory");
        UnityEngine.Object.DontDestroyOnLoad(host);
        MoreConsequencesGunPartsDirectory directory = host.AddComponent<MoreConsequencesGunPartsDirectory>();

        List<LootEntry> entries = new List<LootEntry>();
        AddFromPrivateMethod(directory, source, "revived_revolver_short_tactical", "CreateRevolverShortTactical", entries);
        AddFromPrivateMethod(directory, source, "revived_heavy_handmade_pistol_suppressed", "CreateHeavyHandmadePistolSuppressed", entries);

        if (entries.Count == 0)
        {
            Debug.LogWarning("[MoreConsequences] Gun-parts revival produced zero entries; nothing added to loot.");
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
            " dormant real, stat-bearing gun(s) into the dumping-ground scrap pull via table '" +
            TableId + "' (group weight " + groupWeight + ").");
    }

    // Purely a reflection-invocation target for UnusedDirectory's two
    // private instance factories below - NOT the same live instance
    // RevivedLoreAndScrapPatch.cs creates, so this has no load-order
    // dependency on that file. `Directory<T>.Awake()` will still run on this
    // instance (it's a normal Unity component) and call
    // `DirectoryMaster.AddDirectory<UnusedDirectory>(this)`, which the real
    // `Directory<T>.Awake()` body only uses
    // to decide whether to also call `InitDirectory()` on it - confirmed
    // harmless either way: if a `UnusedDirectory` is already registered
    // (RevivedLoreAndScrapPatch.cs's own instance, depending on load order)
    // this one is simply refused and its own `InitDirectory()` never runs,
    // which is fine, since this file never calls `Create()`/relies on that
    // instance's own factory dictionary - the two methods below are invoked
    // directly by reflection regardless.
    private static UnusedDirectory CreateScratchSourceDirectory()
    {
        try
        {
            GameObject host = new GameObject("MoreConsequences_GunPartsSourceScratch");
            UnityEngine.Object.DontDestroyOnLoad(host);
            return host.AddComponent<UnusedDirectory>();
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[MoreConsequences] Failed to instantiate scratch UnusedDirectory: " + ex);
            return null;
        }
    }

    private static void AddFromPrivateMethod(MoreConsequencesGunPartsDirectory directory, UnusedDirectory source, string itemId, string methodName, List<LootEntry> entries)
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
                return (GameItem)method.Invoke(source, null);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MoreConsequences] UnusedDirectory." + methodName + " threw while spawning '" + itemId + "': " + ex);
                return null;
            }
        });

        if (added)
        {
            entries.Add(new LootEntry(itemId, GunWeight));
        }
        else
        {
            Debug.LogWarning("[MoreConsequences] Directory refused to register '" + itemId + "' (id already present?).");
        }
    }

    // Same honesty-on-weights approach RevivedLoreAndScrapPatch.cs already
    // established: read the real live dumpingGroundTG group members and
    // match the lightest one found, rather than guess a number next to
    // unknown real entries.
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
public static class GunPartsRevivalBootstrapPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("GunPartsRevivalBootstrapPatch.Postfix", GunPartsRevivalHelper.InitializeOnce);
    }
}
