using System.Collections.Generic;
using HarmonyLib;
using Newtonsoft.Json;

// Feature 9 (learnability): a short, diegetic "field manual" - a handful of
// in-character notes a previous owner left behind, teaching the REAL
// mechanics this mod's other 8 features actually implement (heat/escalation,
// the informant perk's real partial-bypass, the shared rent/mortgage
// countdown, machine-gated suppliers, per-archetype client memory, and
// ambient world events), surfaced progressively as the player actually runs
// into each system for the first time - never a day-1 wall of text, never a
// silent stat shift nobody notices.
//
// ============================================================================
// PART 1 - the real "give the player a readable document" mechanism
// ============================================================================
//
// How the base game does it:
//  - `IntelHelper.InitTutorialPage(class GameItem, string title, string body,
//    string signature)` (public static) is
//    the real, currently-SHIPPED mentor-note content-filler - it stores the
//    three strings onto the item via three `GameItem.ModifyTag` calls keyed
//    "TUTORIAL_PAGE_TITLE"/"_BODY"/"_SIGNATURE". It is called by ~18 real,
//    live `IntelHelper.CreateMentorNoteXxx()` factories (e.g.
//    `CreateMentorNoteBasicTrading`) which all
//    share one shape, confirmed by reading that one in full:
//      GameItem item = DirectoryMaster.Item("tutorial_page", true);
//      IntelHelper.InitTutorialPage(item, title, body, signature);
//      item.name = title;
//      return item;
//  - "tutorial_page" is NOT dormant/unused content - it is registered by the
//    real, live, currently-shipping `MiscItemDirectory.InitDirectory()` (a
//    normal attached-to-a-scene directory) via its own
//    `TutorialPage([opt] string title, [opt] string
//    body, [opt] string signature)` factory, itself built on the exact same
//    `Directory<GameItem>.Empty()` + `GameItem.SetSpriteAndShape("Items/itematlas",
//    "tutorial_page")` + `EnableTag("DOCUMENT")` + `SetGameItemType("DOCUMENT")`
//    shape `InitTutorialPage` fills in afterwards) - so `DirectoryMaster.Item(
//    "tutorial_page", true)` resolves to a real, always-spawnable item, no
//    extra directory bootstrap needed (unlike RevivedLoreAndScrapPatch.cs's
//    UnusedDirectory, which genuinely is dormant and needs its own
//    DontDestroyOnLoad host).
//  - Confirmed delivery call: `PlayerStore.AddDirectSellingItemToTable(class
//    GameItem, [opt] bool isOwend, [opt] bool isStolen, [opt] bool
//    ignorePerk, [opt] int32 forcedHeat)` (public instance) is the exact
//    call the base game itself already uses to
//    hand the player a freshly-built mentor note: `<MentorIntroDialog>b__14_0`
// does
//    `PlayerStore.Instance.AddDirectSellingItemToTable(
//    IntelHelper.CreateMentorNoteBasicTrading(), true, false, false, 0)` -
//    i.e. `isOwend: true, isStolen: false, ignorePerk: false, forcedHeat: 0`,
//    the exact same four literal argument values reused below. This is real,
//    already-shipping new-game onboarding content, not a guess at how to
//    "give" an item - every field-manual note below is delivered byte-for-
//    byte the same way the game's own first mentor note already is.
//  - `PlayerStore.AddedItemToMainInvArea(GameItem)`
//    separately confirms that once a "tutorial_page" item is actually picked
//    up into the player's own inventory area, `TutorialUIManager.Instance
//    .OnControlClick()` fires automatically - i.e. the base game's own UI
//    already knows how to react to one of these items being handled, on top
//    of whatever on-examine reading window the item's own DOCUMENT tag wires
//    (the same general "it's just a real item, read via the real item-
//    examination flow" principle RevivedLoreAndScrapPatch.cs's intel reports
//    already rely on).
//
// So: this file never invents a new UI, never does reflection, and never
// touches a dormant class - every call below is the literal real pipeline
// an actual, currently-shipping mentor note already goes through.
//
// ============================================================================
// PART 2 - discoverability: automatic day-1 note + per-system first-encounter
// ============================================================================
//
// One note ("On Rent and the Vultures") is handed over automatically on the
// very first in-game day - rent/mortgage pressure is the one system every
// single playthrough faces immediately, regardless of what the player does -
// hooked on the same confirmed-real `PlayerStore.BeginDay()` Postfix point
// EarlyGameOverWarningPatch.cs/WorldEventsPatch.cs already use (Harmony
// supports many Postfixes on one method; this one only ever reads
// `StoreStation.Instance.dayCounter`, never touches what those other two
// patches do).
//
// The other six surface the first time the player actually runs into the
// matching system, each gated on a REAL signal another feature file in this
// mod already computes and exposes (no new progress-tracking invented, only
// a brand-new independent Harmony patch per already-live method - the exact
// "many patches, one real method" shape ViolenceHeatInspectionCadencePatch/
// WorldEventsInspectionCadencePatch already coexist as on
// ComputeInspectionCooldownRange):
//   - On Violence           - ViolenceConsequencesPatch.cs's Shoot/ShootSurvivor,
//                             gated on ViolenceHeatHelper.GetRecentIncidentCount()==1.
//   - On the Streets Getting Hot - the same two methods, gated on
//                             GetRecentIncidentCount()==2 (a real repeat,
//                             not the first isolated incident) - teaches the
//                             escalation/inspection-cadence angle only once a
//                             pattern is actually visible, rather than
//                             dumping both notes on the very first shot.
//   - On the Informant Racket - PlayerStore.HandleInspectionEarlyWarning,
//                             re-deriving (read-only, independent Postfix)
//                             InformantPartialWarningPatch.cs's own real
//                             gating condition instead of touching that file.
//   - On Suppliers          - the same 5 ShowcaseHelper.GetXSupplierId
//                             methods MachineOwnershipSupplierPatch.cs
//                             patches, gated on its own real, already-public
//                             `MachineTraderUnlocks.Unlocked` dictionary.
//   - On Regulars and Grudges - StoreClientManager.AddClient, gated on
//                             ClientMemoryPatch.cs's own real, already-public
//                             `ClientMemoryStore` records.
//   - On Watching the News  - PlayerStore.BeginDay again, gated on
//                             WorldEventsPatch.cs's own real, already-public
//                             `WorldEventsState.ActiveStatus`.
// Every one of these trigger conditions only ever READS another file's
// already-public static state; nothing here mutates it, so there is zero
// risk of fighting that file's own logic.
//
// "First encounter" itself is enforced the same way for all seven notes:
// `GiveNoteIfNew(id)` only ever actually builds/delivers a note once per
// save-carrying-playthrough (backed by the persisted `ShownNotes` set below),
// so a trigger condition that would otherwise re-fire every day (e.g. "a
// world event is currently active") still only ever delivers its note the
// first time it's observed true, with no separate counter needed on top.
//
// ============================================================================
// PART 3 - persistence, following ModDataPersistence.cs's OWN real pattern
// without editing that file (owned by the concurrent integration pass)
// ============================================================================
//
// Same real mechanism that file documents in full: `PlayerStore.ModData()`
// (a plain field ES3 already serializes whole as part of the real save
// slot), written in a Prefix on `PlayerStore.SaveGame()` (before ES3 writes
// the instance) and read in a Postfix on `PlayerStore.LoadGame()` (after ES3
// has repopulated it) - this file adds its OWN independent pair of patches on
// those same two methods (Harmony already runs multiple Prefixes/Postfixes on
// both, see that file's own header comment) under its own, separately-named
// modData key, so the two files' persistence never collides. New-game reset
// mirrors `ModDataPersistence.ResetInMemoryState` exactly, subscribed to the
// same real `ModHook.OnNewGameStarted` event - but since `OnEnable` in
// MoreConsequencesMod.cs is owned by the concurrent integration pass, the
// subscription itself rides the same one-time-guarded-Postfix idiom
// RevivedLoreAndScrapPatch.cs/RevivedCustomersPatch.cs already use for
// exactly this "no dedicated OnEnable slot available" situation, hooked on
// the same `ModHook.FireOnLootTablesLoaded` bootstrap point
// RevivedLoreAndScrapBootstrapPatch already uses (a one-time, early, global
// load event - not a per-system method either of this mod's other content
// patches needs to touch).
public static class FieldManualHelper
{
    internal const string ModId = "local.silent.moreconsequences";
    private const string FieldManualSeenKey = "MoreConsequences.FieldManualSeen";

    // Persisted (see Part 3 above) - which note ids have already been handed
    // to the player this save, so every trigger below is naturally one-shot
    // without any separate per-note counter.
    public static readonly HashSet<string> ShownNotes = new HashSet<string>();

    private static string L(string key)
    {
        return ModHelper.GetLocalized(ModId, key);
    }

    // Builds and delivers one field-manual note via the real, confirmed
    // pipeline from Part 1. Returns true only the first time `noteId` is ever
    // given this save - callers use that return value to decide whether to
    // ALSO fire a one-off in-the-moment reinforcement message (Part 2's
    // design), so the reinforcement and the note itself always share the
    // exact same "first time only" gate.
    public static bool GiveNoteIfNew(string noteId, string titleKey, string bodyKey, string signatureKey)
    {
        if (Notice.Muted)
        {
            return false;
        }

        if (!ShownNotes.Add(noteId))
        {
            return false;
        }

        PlayerStore store = PlayerStore.Instance;
        if (store == null)
        {
            // Couldn't deliver - don't consume the one-shot flag, so this is
            // retried on a later call instead of silently lost forever.
            ShownNotes.Remove(noteId);
            return false;
        }

        string title = L(titleKey);
        string body = L(bodyKey);
        string signature = L(signatureKey);

        GameItem item = DirectoryMaster.Item("tutorial_page", true);
        if (item == null)
        {
            ShownNotes.Remove(noteId);
            return false;
        }

        IntelHelper.InitTutorialPage(item, title, body, signature);
        item.name = title;

        // Exact same four literal argument values the base game's own
        // <MentorIntroDialog>b__14_0 uses to hand the player
        // IntelHelper.CreateMentorNoteBasicTrading() - see Part 1.
        store.AddDirectSellingItemToTable(item, true, false, false, 0);
        return true;
    }

    private static void Notify(string message)
    {
        StoreUIManager ui = StoreUIManager.Instance;
        if (ui != null)
        {
            ui.Notify(message, "default");
        }
    }

    // --- Part 3: persistence plumbing ---

    public static void ResetInMemoryState(string runId)
    {
        ShownNotes.Clear();
    }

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

        modData[FieldManualSeenKey] = JsonConvert.SerializeObject(new List<string>(ShownNotes));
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

        ShownNotes.Clear();
        string json;
        if (modData.TryGetValue(FieldManualSeenKey, out json) && !string.IsNullOrEmpty(json))
        {
            List<string> restored = JsonConvert.DeserializeObject<List<string>>(json);
            if (restored != null)
            {
                foreach (string id in restored)
                {
                    ShownNotes.Add(id);
                }
            }
        }
    }

    // --- Note ids (also used as the ShownNotes keys) ---
    public const string NoteRent = "fieldmanual_rent";
    public const string NoteViolence = "fieldmanual_violence";
    public const string NoteHeat = "fieldmanual_heat";
    public const string NoteInformant = "fieldmanual_informant";
    public const string NoteSuppliers = "fieldmanual_suppliers";
    public const string NoteRegulars = "fieldmanual_regulars";
    public const string NoteWorldEvents = "fieldmanual_worldevents";

    public static bool GiveRentNote()
    {
        return GiveNoteIfNew(NoteRent, "fieldmanual_rent_title", "fieldmanual_rent_body", "fieldmanual_rent_signature");
    }

    public static bool GiveViolenceNote()
    {
        return GiveNoteIfNew(NoteViolence, "fieldmanual_violence_title", "fieldmanual_violence_body", "fieldmanual_violence_signature");
    }

    public static bool GiveHeatNote()
    {
        return GiveNoteIfNew(NoteHeat, "fieldmanual_heat_title", "fieldmanual_heat_body", "fieldmanual_heat_signature");
    }

    public static bool GiveInformantNote()
    {
        return GiveNoteIfNew(NoteInformant, "fieldmanual_informant_title", "fieldmanual_informant_body", "fieldmanual_informant_signature");
    }

    public static bool GiveSuppliersNote()
    {
        return GiveNoteIfNew(NoteSuppliers, "fieldmanual_suppliers_title", "fieldmanual_suppliers_body", "fieldmanual_suppliers_signature");
    }

    public static bool GiveRegularsNote()
    {
        return GiveNoteIfNew(NoteRegulars, "fieldmanual_regulars_title", "fieldmanual_regulars_body", "fieldmanual_regulars_signature");
    }

    // Notes for the systems added later (trust, takeovers, barter, favors).
    public static void Teach(string id, string toast)
    {
        if (GiveNoteIfNew("fieldmanual_" + id, "fieldmanual_" + id + "_title", "fieldmanual_" + id + "_body", "fieldmanual_" + id + "_signature"))
        {
            Notify(toast + Tr.T(" A note about this was added to your notes."));
        }
    }

    public static bool GiveWorldEventsNote()
    {
        return GiveNoteIfNew(NoteWorldEvents, "fieldmanual_worldevents_title", "fieldmanual_worldevents_body", "fieldmanual_worldevents_signature");
    }

    // --- In-the-moment reinforcement (Part 2) ---
    // Plain inline strings, matching the established precedent of
    // EarlyGameOverWarningPatch.cs/WorldEventsPatch.cs/RevivedCustomersPatch.cs
    // (which all build their own Notify() flavor text as plain C# strings,
    // reserving ModHelper.GetLocalized for actual authored dialogue/document
    // content, not one-line toasts).
    public static void NotifyViolenceFirstTime()
    {
        Notify(Tr.T("Shooting a customer costs reputation with their faction, and their people remember it. A note about this was added to your notes."));
    }

    public static void NotifyHeatSecondTime()
    {
        Notify(Tr.T("Second shooting in a few days: Security inspections will come sooner until things cool down."));
    }

    public static void NotifyInformantFirstTime()
    {
        Notify(Tr.T("Your Security informant warned you late: with this mod the informant gives less notice than in the base game."));
    }

    public static void NotifySuppliersFirstTime()
    {
        Notify(Tr.T("You own production equipment now, so a supplier for that kind of goods will start visiting."));
    }

    public static void NotifyRegularsFirstTime()
    {
        Notify(Tr.T("Customers remember you. Trade fairly with the same person and they give you better terms each visit; shoot or report them and they turn cold."));
    }

    public static void NotifyWorldEventsFirstTime()
    {
        Notify(Tr.T("A station-wide event has started. Events change customers and how often Security inspects: check the newspaper."));
    }
}

// --- Persistence patches (Part 3) ---

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "SaveGame")]
public static class FieldManualPersistSavePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(PlayerStore __instance)
    {
        ModSafety.Try("FieldManualPersistSavePatch.Prefix", () => FieldManualHelper.BeforeSave(__instance));
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "LoadGame")]
public static class FieldManualPersistLoadPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(PlayerStore __instance)
    {
        ModSafety.Try("FieldManualPersistLoadPatch.Postfix", () => FieldManualHelper.AfterLoad(__instance));
    }
}

// Bootstraps the ModHook.OnNewGameStarted subscription exactly once, riding
// the same early, global, once-per-process-ish load event
// RevivedLoreAndScrapBootstrapPatch.cs already hooks (see Part 3 above for
// why - OnEnable itself is off-limits here).
[HarmonyLib.HarmonyPatch(typeof(ModHook), "FireOnLootTablesLoaded")]
public static class FieldManualBootstrapPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    private static bool _subscribed;

    public static void Postfix()
    {
        if (_subscribed)
        {
            return;
        }
        _subscribed = true;

        ModSafety.Try("FieldManualBootstrapPatch.Postfix", () =>
        {
            ModHook.OnNewGameStarted += FieldManualHelper.ResetInMemoryState;
        });
    }
}

// --- Day-1 automatic note + "On Watching the News" first-world-event note ---
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class FieldManualDayTickPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(PlayerStore __instance)
    {
        ModSafety.Try("FieldManualDayTickPatch.Postfix", () => RunPostfix(__instance));
    }

    private static void RunPostfix(PlayerStore __instance)
    {
        StoreStation station = StoreStation.Instance;
        int today = station != null ? station.dayCounter : 0;

        if (today <= 1)
        {
            FieldManualHelper.GiveRentNote();
        }

        if (WorldEventsState.ActiveStatus != null)
        {
            if (FieldManualHelper.GiveWorldEventsNote())
            {
                FieldManualHelper.NotifyWorldEventsFirstTime();
            }
        }
    }
}

// --- "On Violence" (first shooting) + "On the Streets Getting Hot" (second
// shooting within the heat window) ---
// Independent Postfixes on the exact same two methods
// ViolenceConsequencesPatch.cs already patches via its own Prefixes - Harmony
// runs every Prefix (across all patch classes) before the original method and
// every Postfix after, so by the time either Postfix below runs,
// ViolenceConsequencesHelper.ApplyShotPenalty (and the
// ViolenceHeatHelper.RecordIncident() call inside it) has already executed
// for this exact shot, regardless of ordering between the two files'
// Prefixes - this never reads a stale pre-increment count.
[HarmonyLib.HarmonyPatch(typeof(StoreUIManager), "ShootSurvivor")]
public static class FieldManualViolenceSurvivorPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient target)
    {
        ModSafety.Try("FieldManualViolenceSurvivorPatch.Postfix", FieldManualViolenceHelper.CheckAfterShot);
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreUIManager), "Shoot")]
public static class FieldManualViolenceShootPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("FieldManualViolenceShootPatch.Postfix", FieldManualViolenceHelper.CheckAfterShot);
    }
}

public static class FieldManualViolenceHelper
{
    public static void CheckAfterShot()
    {
        int count = ViolenceHeatHelper.GetRecentIncidentCount();

        if (count == 1)
        {
            if (FieldManualHelper.GiveViolenceNote())
            {
                FieldManualHelper.NotifyViolenceFirstTime();
            }
        }
        else if (count == 2)
        {
            if (FieldManualHelper.GiveHeatNote())
            {
                FieldManualHelper.NotifyHeatSecondTime();
            }
        }
    }
}

// --- "On the Informant Racket" (first scaled-down imminent-only warning) ---
// Independent, read-only Postfix on the same method
// InformantPartialWarningPatch.cs patches via its own Prefix. Postfixes run
// regardless of whether a Prefix elsewhere returned false (skipping the
// original), so this fires correctly even though that Prefix always skips
// the original method once the informant perk is active.
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "HandleInspectionEarlyWarning")]
public static class FieldManualInformantPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(PlayerStore __instance)
    {
        ModSafety.Try("FieldManualInformantPatch.Postfix", () => RunPostfix(__instance));
    }

    private static void RunPostfix(PlayerStore __instance)
    {
        if (__instance == null || __instance.storeClientManager == null)
        {
            return;
        }

        if (!StoreReputation.IsPerkUnlocked("SEC_VIP"))
        {
            return;
        }

        StoreService service = StoreService.GetInspectionEarlyWarningService();
        if (service == null || !service.unlocked || !service.isUsing)
        {
            return;
        }

        if (!__instance.storeClientManager.IsInspectionCountdownActive())
        {
            return;
        }

        if (__instance.storeClientManager.dayUntilInspection != 1)
        {
            return;
        }

        if (FieldManualHelper.GiveInformantNote())
        {
            FieldManualHelper.NotifyInformantFirstTime();
        }
    }
}

// --- "On Suppliers" (first machine/stock-gated supplier unlock, any category) ---
// Independent Postfixes on the same 5 real methods
// MachineOwnershipSupplierPatch.cs already patches, only ever reading that
// file's own already-public MachineTraderUnlocks.Unlocked dictionary - never
// mutating __result, so this can never change which supplier id is actually
// returned.
[HarmonyLib.HarmonyPatch(typeof(ShowcaseHelper), "GetFoodSupplierId")]
public static class FieldManualFoodSupplierPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("FieldManualFoodSupplierPatch.Postfix", () => FieldManualSupplierHelper.CheckUnlock("FOOD_TRADER"));
    }
}

[HarmonyLib.HarmonyPatch(typeof(ShowcaseHelper), "GetMedSupplierId")]
public static class FieldManualMedSupplierPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("FieldManualMedSupplierPatch.Postfix", () => FieldManualSupplierHelper.CheckUnlock("MED_TRADER"));
    }
}

[HarmonyLib.HarmonyPatch(typeof(ShowcaseHelper), "GetMaterialSupplierId")]
public static class FieldManualMaterialSupplierPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("FieldManualMaterialSupplierPatch.Postfix", () => FieldManualSupplierHelper.CheckUnlock("MATERIAL_TRADER"));
    }
}

[HarmonyLib.HarmonyPatch(typeof(ShowcaseHelper), "GetHouseholdSupplierId")]
public static class FieldManualHouseholdSupplierPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("FieldManualHouseholdSupplierPatch.Postfix", () => FieldManualSupplierHelper.CheckUnlock("HOUSEHOLD_TRADER"));
    }
}

[HarmonyLib.HarmonyPatch(typeof(ShowcaseHelper), "GetLuxurySupplierId")]
public static class FieldManualLuxurySupplierPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("FieldManualLuxurySupplierPatch.Postfix", () => FieldManualSupplierHelper.CheckUnlock("LUXURY_TRADER"));
    }
}

public static class FieldManualSupplierHelper
{
    public static void CheckUnlock(string key)
    {
        bool unlocked;
        if (!MachineTraderUnlocks.Unlocked.TryGetValue(key, out unlocked) || !unlocked)
        {
            return;
        }

        if (FieldManualHelper.GiveSuppliersNote())
        {
            FieldManualHelper.NotifySuppliersFirstTime();
        }
    }
}

// --- "On Regulars and Grudges" (first time a returning archetype's real
// client-memory record is observed) ---
// Independent Postfix on the same method ClientMemoryPatch.cs's
// ClientMemoryBiasPatch patches via its own Prefix, only ever reading that
// file's own already-public ClientMemoryStore - never touching the bias it
// applies.
[HarmonyLib.HarmonyPatch(typeof(StoreClientManager), "AddClient")]
public static class FieldManualRegularsPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient storeClient)
    {
        ModSafety.Try("FieldManualRegularsPatch.Postfix", () => RunPostfix(storeClient));
    }

    private static void RunPostfix(StoreClient client)
    {
        if (client == null || string.IsNullOrEmpty(client.identifier))
        {
            return;
        }

        ClientMemoryRecord record;
        if (!ClientMemoryStore.TryGet(client.identifier, out record) || record == null)
        {
            return;
        }

        if (record.ShotCount <= 0 && record.GoodTradeCount <= 0)
        {
            return;
        }

        if (FieldManualHelper.GiveRegularsNote())
        {
            FieldManualHelper.NotifyRegularsFirstTime();
        }
    }
}

// A note handed out before its text existed shows raw keys (fieldmanual_street_title
// until 1.0.51). Each morning, any such note you still own gets its real text.
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class FieldManualRepairPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("FieldManualRepairPatch.Postfix", () => Repair());
    }

    public static int Repair()
    {
        int fixedCount = 0;
        {
            EmporiumEntry e = EmporiumEntry.Instance;
            if (e == null)
            {
                return 0;
            }

            foreach (GameItem item in e.GetAllOwnedItems())
            {
                if (item == null || item.identifier != "tutorial_page")
                {
                    continue;
                }

                string title = item.GetTagReadonly("TUTORIAL_PAGE_TITLE").GetString();
                if (title == null || !title.StartsWith("fieldmanual_", System.StringComparison.Ordinal) || !title.EndsWith("_title", System.StringComparison.Ordinal))
                {
                    continue;
                }

                string id = title.Substring(0, title.Length - "_title".Length);
                string t = ModHelper.GetLocalized(FieldManualHelper.ModId, id + "_title");
                if (string.IsNullOrEmpty(t) || t == title)
                {
                    continue;
                }

                IntelHelper.InitTutorialPage(item, t, ModHelper.GetLocalized(FieldManualHelper.ModId, id + "_body"), ModHelper.GetLocalized(FieldManualHelper.ModId, id + "_signature"));
                item.name = t;
                fixedCount++;
            }
        }

        return fixedCount;
    }
}
