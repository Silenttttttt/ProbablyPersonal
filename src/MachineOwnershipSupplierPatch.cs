using System.Collections.Generic;
using HarmonyLib;

// Feature 4: Generalized machine-ownership supplier unlock.
//
// ShowcaseHelper has these supplier pickers (all `private static string`,
// no args):
//   GetRandomWaterSupplierId, GetFoodSupplierId, GetMaterialSupplierId,
//   GetMedSupplierId, GetHouseholdSupplierId, GetLuxurySupplierId
// Note the water one is GetRandomWaterSupplierId, not GetWaterSupplierId.
//
// Water's gate:
//   if (!NetworkUpgrade.IsWaterTraderUnlocked()) return "honestBadWaterSeller";
//   <otherwise cycles through a weekly schedule that includes "waterCompany">
// NetworkUpgrade.IsWaterTraderUnlocked() reads
// PlayerStore.Instance.networkUpgrade["WATER_TRADER"].IsUnlocked() -
// PlayerStore.networkUpgrade is confirmed to be a real
// Dictionary<string, NetworkUpgrade> keyed by fixed literal-const upgrade ids
// declared on NetworkUpgrade (WATER_TRADER is a purchasable upgrade bought
// through the network-upgrade shop, NetworkUpgradeList.CreateWaterTraderUnlock).
// We deliberately do NOT add new keys to that real
// dictionary (indexing a key that was never registered in
// NetworkUpgradeList's init would throw KeyNotFoundException at runtime, and
// it's also real save-game state we shouldn't perturb) - instead each
// synthetic category upgrade is tracked purely in this mod's own static
// dictionary (MachineTraderUnlocks.Unlocked).
//
// Honesty note on what "force-unlock the dedicated supplier" means here:
// unlike water (which has a distinct "waterCompany" identity only reachable
// once unlocked), Food/Material/Med's GetXSupplierId functions only ever
// choose between two already-always-available generic sellers
// (e.g. "scavGenericFoodSeller" / "thiefGenericFoodSeller"), picked by a
// reputation-weighted coin flip (RNG.GetOdd) - there is no third/dedicated
// "company" identifier for these categories anywhere in the shipped data, and
// inventing a brand-new client id that has no StoreClientList blueprint would
// not resolve to a real NPC. So "force-unlock" is implemented as: once the
// player owns the matching production machine, skip the reputation gamble and
// deterministically return the better of the two existing real seller ids
// (the non-"thief" one) - a real, in-game-recognized identifier, functionally
// equivalent to water's "no longer gated" unlock, just without inventing data
// that doesn't exist.
//
// Machine-ownership check: PlayerStore.IsPlayerOwnThisItem(string id) (public
// instance bool) scans PlayerStore.FindAllItem(true)
// for a GameItem whose `identifier` matches - the same general "do I own this"
// check the base game itself uses elsewhere (e.g. GetEligibleBackpackFind).
// Real machine item identifiers were confirmed from FurnitureItemDirectory /
// HusbandryDirectory's InitDirectory registrations (
// 52950, ~62219-62248): "hydroponic" (MachineHydroponic), "auto_butcher"
// (MachineAutoButcher), "chem_finisher" (MachineChemFinisher), "desequencer"
// (MachineDesequencer), "furnace" (MachineFurnace), "blender" (MachineBlender).
// MachineMeatCulture was checked too: its factory (AutomaticMeatCultureLab) is
// declared on `UnusedDirectory`, not a shipping ItemDirectory - i.e. it is
// dormant/unshipped content like CombatManager, so it is intentionally
// excluded from the Food ownership check.
//
// Household and Luxury: both GetHouseholdSupplierId and
// GetLuxurySupplierId exist in the game; see HouseholdTraderUnlockPatch/LuxuryTraderUnlockPatch below for
// what was actually found: Household DOES have the same real two-seller
// shape as Food/Med/Material and IS wired up, just via a different real
// signal since no machine exists for it; Luxury's GetLuxurySupplierId really
// is a true dead stub, but real, reachable dead content for a Luxury
// supplier client exists elsewhere and is wired up too, with an honest
// caveat documented on that patch).
public static class MachineTraderUnlocks
{
    public static readonly Dictionary<string, bool> Unlocked = new Dictionary<string, bool>();

    // Integration pass: real machine item id -> a plain, in-universe display
    // name, used only to make the new first-unlock notification below say
    // WHICH real machine caused it instead of a generic "a supplier unlocked"
    // toast. Names are derived directly from the real Machine* class names
    // already confirmed in this file's own class-level comment
    // (MachineHydroponic, MachineAutoButcher, MachineChemFinisher,
    // MachineDesequencer, MachineFurnace, MachineBlender) - not invented.
    private static readonly Dictionary<string, string> MachineDisplayNames = new Dictionary<string, string>
    {
        { "hydroponic", Tr.T("the hydroponic farm") },
        { "auto_butcher", Tr.T("the automatic butcher") },
        { "chem_finisher", Tr.T("the chem finisher") },
        { "desequencer", Tr.T("the desequencer") },
        { "furnace", Tr.T("the furnace") },
        { "blender", Tr.T("the blender") },
    };

    // Sticky unlock, same semantics as a NetworkUpgrade: once true, stays true
    // for the rest of the session even if the machine is later scrapped.
    //
    // Integration pass: this used to unlock silently. `supplierLabel` (e.g.
    // "Food") is only used to build a one-time Notify/AddNightLog message on
    // the actual true-unlock transition, naming both the category and the
    // specific owned machine that triggered it - cause and effect, in the
    // same real notification pattern (StoreUIManager.Notify +
    // PlayerStore.AddNightLog) already used by EarlyGameOverWarningPatch.cs
    // and WorldEventsState.Announce().
    public static bool CheckAndCache(string key, string supplierLabel, params string[] ownedItemIds)
    {
        bool cached;
        if (Unlocked.TryGetValue(key, out cached) && cached)
        {
            return true;
        }

        PlayerStore store = PlayerStore.Instance;
        if (store == null)
        {
            return false;
        }

        for (int i = 0; i < ownedItemIds.Length; i++)
        {
            if (store.IsPlayerOwnThisItem(ownedItemIds[i]))
            {
                Unlocked[key] = true;
                NotifyMachineUnlock(supplierLabel, ownedItemIds[i]);
                return true;
            }
        }

        Unlocked[key] = false;
        return false;
    }

    // Same sticky semantics as CheckAndCache above, but for categories with
    // no owned-machine equivalent (Household/Luxury - see the patches below):
    // gated instead on ShowcaseHelper.GetTypeCount(string gameItemType)
    // (public static) - a real, live,
    // already-used-by-the-base-game signal (the game's own
    // GetDiscerningShopperChance,gates its one
    // real Luxury mechanic on this exact same call) for "is the player
    // actually, visibly running a storefront in this category right now",
    // rather than a specific owned item id.
    //
    // Integration pass: `unlockMessage` is the full, already-worded
    // notification text for this category's first-unlock moment - callers
    // write their own (Household vs Luxury genuinely differ - Luxury's is
    // the thief-side-only supplier, see LuxuryTraderUnlockPatch - so a single
    // auto-generated template would either be wrong for one of them or too
    // vague for both).
    public static bool CheckAndCacheByShowcaseCount(string key, string unlockMessage, string gameItemType, int threshold)
    {
        bool cached;
        if (Unlocked.TryGetValue(key, out cached) && cached)
        {
            return true;
        }

        int count = ShowcaseHelper.GetTypeCount(gameItemType);
        bool unlocked = count >= threshold;
        Unlocked[key] = unlocked;
        if (unlocked)
        {
            Notify(unlockMessage);
        }
        return unlocked;
    }

    private static void NotifyMachineUnlock(string supplierLabel, string matchedItemId)
    {
        string machineName;
        if (!MachineDisplayNames.TryGetValue(matchedItemId, out machineName))
        {
            machineName = Tr.T("the right production machine");
        }

        Notify(Tr.T("Now that you're running ") + machineName + Tr.T(", a dedicated ") + supplierLabel +
            Tr.T(" supplier is willing to deal with you directly instead of leaving it to the usual reputation gamble."));
    }

    private static void Notify(string message)
    {
        StoreUIManager ui = StoreUIManager.Instance;
        if (ui != null)
        {
            ui.Notify(message, "default");
        }

        PlayerStore player = PlayerStore.Instance;
        if (player != null)
        {
            // Same hex WorldEventsState.Announce() already uses for its own
            // "lenient"/good-news log entries - a shared, consistent visual
            // language across the mod's notifications rather than a new
            // one-off color.
            player.AddNightLog(message, "5cb85c");
        }
    }
}

// Harm-reduction pass: `ref string __result` can't be captured by a lambda
// (C# does not allow capturing ref/out parameters in a closure), so the risky
// part of each Postfix - MachineTraderUnlocks.CheckAndCache, which touches
// PlayerStore.Instance/FindAllItem - is wrapped via ModSafety.TryGet (see
// ModSafeExec.cs) with `fallback: false`, meaning a bug here just leaves the
// original reputation-gambled result alone instead of forcing a value. The
// one line after that (a plain string constant assignment to __result) can't
// meaningfully throw, so it's left outside the try/catch.
[HarmonyLib.HarmonyPatch(typeof(ShowcaseHelper), "GetFoodSupplierId")]
public static class FoodTraderUnlockPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ref string __result)
    {
        bool unlocked = ModSafety.TryGet(
            "FoodTraderUnlockPatch.Postfix",
            () => MachineTraderUnlocks.CheckAndCache("FOOD_TRADER", Tr.T("Food"), "hydroponic", "auto_butcher"),
            false);
        if (unlocked)
        {
            __result = "scavGenericFoodSeller";
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(ShowcaseHelper), "GetMedSupplierId")]
public static class MedTraderUnlockPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ref string __result)
    {
        bool unlocked = ModSafety.TryGet(
            "MedTraderUnlockPatch.Postfix",
            () => MachineTraderUnlocks.CheckAndCache("MED_TRADER", "Med", "chem_finisher", "desequencer"),
            false);
        if (unlocked)
        {
            __result = "scavGenericMedSeller";
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(ShowcaseHelper), "GetMaterialSupplierId")]
public static class MaterialTraderUnlockPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ref string __result)
    {
        bool unlocked = ModSafety.TryGet(
            "MaterialTraderUnlockPatch.Postfix",
            () => MachineTraderUnlocks.CheckAndCache("MATERIAL_TRADER", "Material", "furnace", "blender"),
            false);
        if (unlocked)
        {
            __result = "scavGenericMaterialSeller";
        }
    }
}

// Household. GetHouseholdSupplierId has the same reputation-weighted
// two-seller shape as Food/Med/Material - `new[] { "scavGenericHouseholdSeller",
// "thiefGenericHouseholdSeller" }`, picked via `RNG.GetOdd` weighted on
// LL/BM reputation, the same pattern as GetMedSupplierId.
//
// But there really is no Machine* class to key off of here: none of the ~35
// real Machine* classes in Assembly-CSharp (MachineHydroponic,
// MachineAutoButcher, MachineChemFinisher, MachineDesequencer, MachineFurnace,
// MachineBlender, MachineFridge, MachineWineRack, MachinePurifier, etc.)
// ever sets GameItemType "HOUSEHOLD_GOOD".
// That tag's only real source is AmenitiesItemDirectory - a plain static item catalog
// (skincare cream, box tampon, etc.), not a player-ownable production
// machine. So "owning the matching machine" genuinely has no real equivalent
// for Household - rather than force one, this uses the real alternative
// progression gate: a stocked-goods
// threshold, via the same ShowcaseHelper.GetTypeCount the game's own real
// Luxury mechanic already uses (see LuxuryTraderUnlockPatch below).
[HarmonyLib.HarmonyPatch(typeof(ShowcaseHelper), "GetHouseholdSupplierId")]
public static class HouseholdTraderUnlockPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    // Food/Med/Material's gate is binary (you either bought the one machine
    // or you didn't). Showcase slots are a renewable, visible, costed
    // resource instead - stock sitting on display not selling is lost
    // revenue - so 3 distinct HOUSEHOLD_GOOD items on display at once is a
    // real, deliberate commitment to the category, not an accidental
    // threshold crossed in passing.
    private const int HouseholdStockThreshold = 3;

    public static void Postfix(ref string __result)
    {
        bool unlocked = ModSafety.TryGet(
            "HouseholdTraderUnlockPatch.Postfix",
            () => MachineTraderUnlocks.CheckAndCacheByShowcaseCount(
                "HOUSEHOLD_TRADER",
                Tr.T("Word's gotten around that you're genuinely stocking household goods (") + HouseholdStockThreshold +
                    Tr.T("+ on display) - a dedicated Household supplier now deals with you directly."),
                "HOUSEHOLD_GOOD",
                HouseholdStockThreshold),
            false);
        if (unlocked)
        {
            __result = "scavGenericHouseholdSeller";
        }
    }
}

// Luxury. GetLuxurySupplierId is just `ldstr ""; ret;` - a stub that
// returns an empty string. There is no reputation roll and no two-option
// array to extend here the way Food/Med/Material/Household's shared shape
// works.
//
// BUT real, compiled, half-finished dead content for exactly this category
// does exist: StoreClientListSupplier.CreateThiefLuxurySeller() (public
// static) calls the exact same proven
// CreateThiefGenericSeller("LUXURY_ITEM", "thiefGenericLuxurySeller") helper
// that EVERY OTHER live thief-side supplier (CreateThiefFoodSeller/
// CreateThiefMedSeller/CreateThiefMaterialSeller - all real, all already
// shipping today as the "else" branch of Food/Med/Material's own RNG pick)
// uses - so the client itself is proven, shipping-quality code, not a stub.
// The real gap: the id "thiefGenericLuxurySeller" is registered NOWHERE in
// StoreClientListDict's ~278-entry registry (the id appears only inside this
// one factory's own string literal) - so even if GetLuxurySupplierId returned it
// today, StoreClientListDict.CreateStoreClient(string) would miss the
// dictionary lookup and silently fall back to
// StoreClientList.CreateScavGeneral() (the real,
// confirmed fallback path for an unrecognized id) while logging a red error
// line every time - not a crash, but not the intended client either.
//
// This patch registers the real id properly instead, directly into
// StoreClientListDict's own `storeClientDict` field - confirmed `public
// static Dictionary<string, Func<StoreClient>>`, not ModRestricted - the same
// "the public static field/registry itself is the real, intended mod
// extension point" shape this mod already relies on elsewhere (e.g.
// ModDataPersistence.cs's use of PlayerStore.ModData(),
// RevivedLoreAndScrapPatch.cs's use of UnusedDirectory.Add).
//
// Honesty note: unlike Food/Med/Material/Household, there is no legitimate
// ("scav") Luxury seller anywhere in the shipped data to progress TOWARDS -
// only the thief-side variant was ever built. So this can't be "force-unlock
// the better of two real sellers" the way the other three are; it is "make
// the one real Luxury supplier that was ever built reachable at all, once
// the player is genuinely in the luxury trade" - a strictly smaller, honestly
// smaller claim than the other three, stated as such rather than inventing a
// fake legitimate counterpart with no real data behind it. Gated on the same
// real, live signal Household uses above
// (ShowcaseHelper.GetTypeCount("LUXURY_ITEM")) - the game's own
// GetDiscerningShopperChance already gates its
// one real Luxury mechanic (a rare "Discerning Shopper" buyer client) on this
// exact same call, so reusing it here for the seller side is consistent with
// how the game itself already treats "is the player really selling luxury
// goods," not a new progression axis invented for this mod.
[HarmonyLib.HarmonyPatch(typeof(ShowcaseHelper), "GetLuxurySupplierId")]
public static class LuxuryTraderUnlockPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    private const int LuxuryStockThreshold = 3;
    private static bool _sellerRegistered;

    public static void Postfix(ref string __result)
    {
        // Harm-reduction pass: registration touches a static field on a real
        // game type and is wrapped in ModSafety.Try on its own so a failure
        // there can never block the (independent) unlock-check branch below.
        ModSafety.Try("LuxuryTraderUnlockPatch.EnsureRegistered", EnsureSellerRegistered);

        bool unlocked = ModSafety.TryGet(
            "LuxuryTraderUnlockPatch.Postfix",
            () => MachineTraderUnlocks.CheckAndCacheByShowcaseCount(
                "LUXURY_TRADER",
                Tr.T("You're moving enough luxury goods (") + LuxuryStockThreshold +
                    Tr.T("+ on display) that a supplier has taken notice - don't expect it to be a legitimate one, this corner of the trade never had one."),
                "LUXURY_ITEM",
                LuxuryStockThreshold),
            false);
        if (unlocked)
        {
            __result = "thiefGenericLuxurySeller";
        }
    }

    private static void EnsureSellerRegistered()
    {
        if (_sellerRegistered)
        {
            return;
        }

        if (StoreClientListDict.storeClientDict != null
            && !StoreClientListDict.storeClientDict.ContainsKey("thiefGenericLuxurySeller"))
        {
            StoreClientListDict.storeClientDict["thiefGenericLuxurySeller"] = StoreClientListSupplier.CreateThiefLuxurySeller;
        }

        _sellerRegistered = true;
    }
}
