using System.Collections.Generic;
using HarmonyLib;
using Newtonsoft.Json;

// Feature 0 (infrastructure): real, per-save persistence for feature 4's
// MachineTraderUnlocks.Unlocked and feature 5's ClientMemoryStore.Memory -
// both of which used to be plain in-memory `static Dictionary`s that reset to
// empty on every game restart, defeating the entire point of "the shop
// remembers."
//
// Investigation:
//  - IMod is exactly a 3-method interface -
//    Init(ModManifest manifest), OnEnable(), OnDisable(). No OnSave/OnLoad/
//    GetModDataPath hook of any kind - confirmed by reading the whole
//    interface body directly, not inferred.
//  - ModLoader only exposes a Mods-folder path
//    (get_ModsPath() = Application.dataPath/"../Mods" - the shared install
//    folder every mod's manifest.xml/DLL already lives in, not a per-save
//    location) plus mod-list/trust bookkeeping - nothing save-cycle-related.
//  - The real save pipeline is PlayerStore.SaveGame() / PlayerStore.LoadGame()
//    (both public instance), which delegate to the
//    `SaveFiles` class (slot-file naming "save_{slotId}.es3", IO
//    retry/quarantine/history-rotation) and Easy Save 3
//    (`ES3`/`ES3Writer`/`ES3Reader`, the real `[Assembly-CSharp-firstpass]`
//    types used throughout the save system). Critically, `SaveFiles` itself
//    carries `[ModRestrictedAttribute("files", "reads, moves or copies files
//    in the save folder")]` - confirmed to be a real, enforced
//    static-analysis gate: `Pass.FindRestrictionAttribute`
// , inside the mod-scanning code) walks a mod assembly's IL
//    via Mono.Cecil (aliased `DseCecil` here) looking for calls into any
//    ModRestrictedAttribute-marked type, and turns a hit into a
//    ModEnableCheck capability prompt/refusal (ModEnableCheck.Undeclared /
//    PromptCapabilities / NeedsVerification / Refusal). So
//    calling SaveFiles/ES3 directly from this mod to hand-roll our own slot
//    file would be flagged, would need a "files" capability declared in
//    manifest.xml, and would risk real corruption of the player's actual save
//    data if the hand-rolled IO ever raced the game's own save - exactly the
//    kind of homemade persistence worth avoiding.
//  - BUT: `PlayerStore.WriteSlotFile()` and the `LoadGame()`
//    load path (`<LoadGame>b__0`) both go through
//    `ES3Writer.Write<PlayerStore>("playerStore", this)` /
//    `ES3.LoadInto<PlayerStore>("playerStore", loadFile, this)` - i.e. ES3
//    reflectively serializes/deserializes the ENTIRE PlayerStore instance,
//    field by field, as part of the real save-slot file. PlayerStore has a
//    real, lazily-initialized field for exactly this purpose:
//    `PlayerStore.modData` (a plain Dictionary<string,string>, exposed via
//    the public instance method `PlayerStore.ModData()`), and
//    the game ships a full, public, NOT ModRestricted wrapper API for it on
//    `ModHelper`: `SetModData(modId,key,value)` /
//    `GetModData(modId,key,fallback)` / int/bool/float typed variants, plus a
//    sibling file-based API (`GetModDataFolder`/`WriteModDataFileText`/
//    `ReadModDataFileText`, under Application.persistentDataPath/ModData/
//    <modId>, also not ModRestricted) for larger blobs that isn't needed
//    here. This mod talks to `PlayerStore.ModData()` directly rather than
//    through the ModHelper string-only convenience wrappers, since we already
//    need Harmony access to the live PlayerStore instance anyway (see below)
//    and it saves a redundant lookup of PlayerStore.Instance.
//
//    This IS the clean, game-provided per-mod persistence hook the task
//    asked us to look for - it was just one level removed from IMod itself.
//    Because `modData` is a plain field on the very same PlayerStore object
//    ES3 serializes/deserializes whole, writing into it is automatically:
//    (a) part of the real save file for whichever slot is active
//    (`PlayerStore.saveSlotId`, a real public per-slot int field confirmed at
// but we don't even need to key anything by it
//    ourselves: modData lives *inside* the per-slot object already, so
//    cross-save bleed is structurally impossible rather than merely avoided
//    by convention), and (b) exactly as durable/atomic as the rest of the
//    player's save (same IO-retry/quarantine/history-rotation machinery in
//    PlayerStore.SaveGame()) - no separate mod-owned file that can drift out
//    of sync with the real save ever gets created.
//
//  Write/read timing: there is no ModHook event for "about to save"/"just
//  saved" - ModHook has a rich set of OnGameLoadedInit/Early/
//  Normal/Late events but nothing Save-side at all (the load side
//  fires 4 distinct events from inside LoadGame(), the save side fires none
//  from inside SaveGame()). So this mod Harmony-patches the two real trigger
//  methods directly, at the only two points that are actually correct:
//   - a Prefix on PlayerStore.SaveGame(): our JSON must already be sitting in
//     `modData` BEFORE `ES3Writer.Write<PlayerStore>` runs later in that same
//     call - a Postfix here would capture last save's data one save too late.
//   - a Postfix on PlayerStore.LoadGame(): read back only after the real
//     `ES3.LoadInto<PlayerStore>` call (the very first thing LoadGame() does)
//     has fully repopulated `modData` from the slot file - a Prefix here
//     would read stale/default data from before the load happened.
//  Writing only happens at the moment the game itself is already committing
//  a save (never on every single dictionary mutation), so this never
//  thrashes disk or races the real save beyond what the base game already
//  does on its own save cadence.
//
//  New-game reset: a brand new game never calls LoadGame() at all -
//  PlayerStore.InitialSave() calls SaveGame() directly, with
//  no prior load. Without an explicit reset, this mod's static dictionaries
//  could carry over stale data from a previous save loaded earlier in the
//  same running game process (e.g. the player loads save A, returns to the
//  main menu, then starts a brand new game B without restarting the game
//  executable). `ModHook.OnNewGameStarted` (public static event,
//  Action<string>, confirmed fired via `ModHook::FireOnNewGameStarted`
// is the correct, real hook for that, and is subscribed to
//  directly - no Harmony needed, it's already a public mod-facing event -
//  from MoreConsequencesMod.OnEnable/OnDisable.
public static class ModDataPersistence
{
    private const string ClientMemoryKey = "MoreConsequences.ClientMemory";
    private const string MachineUnlocksKey = "MoreConsequences.MachineUnlocks";

    // Feature 8 (DialogueVariationPatch.cs): recency-avoidance state - the
    // last variant loc-key actually shown per dialogue key, so a reload or a
    // return visit the next day doesn't just repeat the exact line the
    // player read moments ago. Small (one entry per targeted dialogue key, a
    // handful of short strings), so it rides along in the same modData blob
    // as the other two instead of needing its own save-cycle wiring.
    private const string DialogueVariationKey = "MoreConsequences.DialogueVariation";

    // Matches the Action<string> signature of ModHook.OnNewGameStarted
    // directly, so MoreConsequencesMod can subscribe/unsubscribe this same
    // method group without an extra lambda/wrapper to keep a reference to.
    public static void ResetInMemoryState(string runId)
    {
        ClientMemoryStore.Memory.Clear();
        MachineTraderUnlocks.Unlocked.Clear();
        DialogueVariationHelper.LastShown.Clear();
        People.Reset();
        Aftermath.Reset();
        Clerk.Reset();
        Naloxgone.Reset();
        BillyStory.Reset();
        NightShift.Reset();
        ChengStory.Reset();
        BlackmailStory.Reset();
        BreakIn.Reset();
        Witnesses.Reset();
        Report.Reset();
        BottleFilament.Reset();
        Confiscation.Reset();
        RunTally.Reset();
        Bulletins.Reset();
        Referrals.Reset();
        Slip.Reset();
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

        modData[ClientMemoryKey] = JsonConvert.SerializeObject(ClientMemoryStore.Memory);
        modData[MachineUnlocksKey] = JsonConvert.SerializeObject(MachineTraderUnlocks.Unlocked);
        modData[DialogueVariationKey] = JsonConvert.SerializeObject(DialogueVariationHelper.LastShown);
        People.Save(modData);
        Aftermath.Save(modData);
        Clerk.Save(modData);
        Naloxgone.Save(modData);
        BillyStory.Save(modData);
        NightShift.Save(modData);
        ChengStory.Save(modData);
        BlackmailStory.Save(modData);
        BreakIn.Save(modData);
        Witnesses.Save(modData);
        BottleFilament.Save(modData);
        Confiscation.Save(modData);
        RunTally.Save(modData);
        Bulletins.Save(modData);
        Referrals.Save(modData);
        Slip.Save(modData);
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

        People.Load(modData);
        ModSafety.Try("Infection.OnLoaded", Infection.OnLoaded);
        Aftermath.Load(modData);
        Clerk.Load(modData);
        Naloxgone.Load(modData);
        BillyStory.Load(modData);
        ChengStory.Load(modData);
        BlackmailStory.Load(modData);
        BreakIn.Load(modData);
        Witnesses.Load(modData);
        BottleFilament.Load(modData);
        NightShift.Load(modData);
        Confiscation.Load(modData);
        RunTally.Load(modData);
        Bulletins.Load(modData);
        ModSafety.Try("Referrals.Load", () => Referrals.Load(modData));
        ModSafety.Try("Slip.Load", () => Slip.Load(modData));
        ModSafety.Try("Bulletins.AfterLoad", Bulletins.AfterLoad);
        ModSafety.Try("OneItem.Sweep", () => OneItem.Sweep(true));
        WaterNames.Sync();
        Citations.Reset();

        ClientMemoryStore.Memory.Clear();
        string clientMemoryJson;
        if (modData.TryGetValue(ClientMemoryKey, out clientMemoryJson) && !string.IsNullOrEmpty(clientMemoryJson))
        {
            Dictionary<string, ClientMemoryRecord> restored =
                JsonConvert.DeserializeObject<Dictionary<string, ClientMemoryRecord>>(clientMemoryJson);
            if (restored != null)
            {
                foreach (KeyValuePair<string, ClientMemoryRecord> entry in restored)
                {
                    ClientMemoryStore.Memory[entry.Key] = entry.Value;
                }
            }
        }

        MachineTraderUnlocks.Unlocked.Clear();
        string machineUnlocksJson;
        if (modData.TryGetValue(MachineUnlocksKey, out machineUnlocksJson) && !string.IsNullOrEmpty(machineUnlocksJson))
        {
            Dictionary<string, bool> restored = JsonConvert.DeserializeObject<Dictionary<string, bool>>(machineUnlocksJson);
            if (restored != null)
            {
                foreach (KeyValuePair<string, bool> entry in restored)
                {
                    MachineTraderUnlocks.Unlocked[entry.Key] = entry.Value;
                }
            }
        }

        DialogueVariationHelper.LastShown.Clear();
        string dialogueVariationJson;
        if (modData.TryGetValue(DialogueVariationKey, out dialogueVariationJson) && !string.IsNullOrEmpty(dialogueVariationJson))
        {
            Dictionary<string, string> restored = JsonConvert.DeserializeObject<Dictionary<string, string>>(dialogueVariationJson);
            if (restored != null)
            {
                foreach (KeyValuePair<string, string> entry in restored)
                {
                    DialogueVariationHelper.LastShown[entry.Key] = entry.Value;
                }
            }
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "SaveGame")]
public static class PlayerStoreSaveGamePersistPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(PlayerStore __instance)
    {
        ModSafety.Try("PlayerStoreSaveGamePersistPatch.Prefix", () => ModDataPersistence.BeforeSave(__instance));
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "LoadGame")]
public static class PlayerStoreLoadGamePersistPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(PlayerStore __instance)
    {
        ModSafety.Try("PlayerStoreLoadGamePersistPatch.Postfix", () => ModDataPersistence.AfterLoad(__instance));
    }
}
