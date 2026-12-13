using System;
using System.Collections.Generic;
using HarmonyLib;

// Feature 8: Dialogue variation + conditional selection for generic customers.
//
// The actual ask: "a lot [of dialogue] is so repeated, i want variation, and
// depending on the stuff that happens, certain dialogues are picked." Two
// distinct things: (1) multiple possible lines instead of one canned one, and
// (2) which line gets picked should depend on real mod/game state.
//
// --- Where generic dialogue text actually gets assigned (confirmed) ---
// Every StoreClientList*.CreateXxx() factory resolves its lines through
// `LocHelper.GetLocalizedDialogue(string key, object[] arguments)`,
// which is nothing more than
// `return LocHelper.Get("Dialogue", key, arguments);` - i.e. ONE fixed string
// per key, every time. That
// resolved string is then handed straight to `Dialogue.SetText(string title,
// string text)` (it wraps
// `text` into a `RichTextBuilder` for rendering and ALSO stores it verbatim in
// `Dialogue.plainText` - the second `SetText(string, class RichTextBuilder)`
// overload exists for the rare case a caller wants to hand in
// an already-built RichTextBuilder directly instead of plain text; every
// factory in this file, like every vanilla factory, uses the plain-string
// overload). Since SetText only ever sees an ALREADY-RESOLVED string, the one
// real interception point for "give it different text instead" is
// LocHelper.GetLocalizedDialogue itself - patched below.
//
// --- One honest exception found while tracing this (not invented, confirmed
// in the IL): two generic archetypes already DO have a native pool/weighting
// mechanism, just a hand-rolled one, not a general engine. `CreateScavGeneral`
// (identifier "scavGeneral") and `CreateMiner` (identifier "miner") each build
// a `List<string>` of 5-10 independently-keyed lines (e.g. "dialog_scav_greet_1"
// through "_10", "dialog_miner_offer_1" through "_5"), each resolved through
// the exact same GetLocalizedDialogue, then pick one via
// `RNG.GetRandomInt(0, list.Count - 1)` (/
// ~477786-477939). So "zero native variation anywhere" is true for the vast
// majority of generic archetypes but not literally all of them. This patch
// deliberately leaves scavGeneral/miner's own keys ("dialog_scav_greet_N" /
// "dialog_scav_offer_N" / "dialog_miner_greet_N" / "dialog_miner_offer_N")
// untouched - the Prefix below only intercepts keys it has a registered pool
// for, so those two archetypes keep using their own already-varied vanilla
// pool unmodified (a real, working, native "random flavor" case the new
// system doesn't need to duplicate or fight).
//
// --- Archetypes this patch DOES target (confirmed single-fixed-line, zero
// native variation, confirmed registered in StoreClientListDict's real daily
// identifier->factory dictionary,i.e. real,
// everyday walk-in customers, not story/wanted content) - one per interaction
// type, covering the three highest-frequency categories: ---
//   BUY      "merchant"         CreateMerchant:
//            FACTION_LOWER_LEVEL, budget scales with day counter, chem-tolerant
//            general buyer. Greeting key "dialog_merchant_1" targeted (first
//            thing the player reads, every single spawn).
//   SELL     "junker"           CreateJunker:
//            scav faction (InitScav), wholesale salvage seller who also buys
//            SUBSTANCE goods. Greeting key "dialog_junker_1" targeted.
//   DIALOGUE "upperLevelCharity" CreateUpperLevelCharity:
//            FACTION-neutral upper-level volunteer,
//            ClientIntent.DIALOGUE (no trade at all) - per its own
//            end-action lambda (<CreateUpperLevelCharity>b__85_0)
//            she only shows up once a tracked
//            FOOD/ENERGY_CELL/WEAPON/WATER/MEDICAL market-price modifier
//            crosses 66%, then directly donates stock to the shop's own
//            selling table - a shortage-reactive charity drop-off, not a
//            customer transaction. Greeting key "dialog_upper_charity_1"
//            targeted.
// Each of these only has `arguments == Array.Empty<object>()` at its one call
// site (confirmed in the IL), so overriding them never discards real
// string-format substitution data.
//
// --- The reusable pool-selection mechanism ---
// `DialogueVariationHelper.TryGetVariant(key, arguments, out result)` is the
// general-purpose piece: register a key once with up to 6 mood-keyed pools
// (RegisterPools() below), and the same DetermineMood/PickWithRecencyAvoidance
// logic handles every key - adding a 4th/5th target archetype later is just
// another RegisterPools() call plus CSV lines, not a new patch class.
//
// Mood priority (design call; moods are mutually exclusive by construction
// where no explicit order applies):
//   1. BadHistory  - ClientMemoryStore (ClientMemoryPatch.cs) shows this
//      ARCHETYPE (not an individual - see that file's own honesty note: a
//      generic walk-in's `identifier` is the shared blueprint id, so "memory"
//      here really means "scavs/merchants/volunteers as a type remember this
//      shop shot one of them") has ShotCount > 0. Most personal, most dramatic
//      - wins over everything else.
//   2. ActiveEvent (Harsh/Lenient) - WorldEventsState.ActiveStatus
//      (WorldEventsPatch.cs) is non-null. Split into two sub-pools by the real
//      active event's own `orderModifier` sign, the exact same harsh/lenient
//      split WorldEventsState.Announce() already uses for its own log-color
//      choice - so this patch's tone agrees with that system's, never
//      contradicts it, without quoting its specific per-event text (keeping
//      this generic enough to fit any of the 10 real events).
//   3. Heat - ViolenceHeatHelper.GetRecentIncidentCount() (ViolenceConsequences
//      Patch.cs) is elevated, and no world event is currently active (if one
//      is, that richer, more specific signal takes precedence).
//   4. GoodHistory - ClientMemoryStore shows GoodTradeCount > 0 with
//      ShotCount == 0 for this archetype (mirrors ClientMemoryBiasPatch's own
//      mutually-exclusive treatment of the two counters).
//   5. Normal - the plain variety pool, always populated, the fallback of
//      last resort.
// If a higher-priority mood's pool for a key somehow doesn't resolve (empty
// pool, or ModHelper.GetLocalized fails to find the CSV entry), this is
// genuinely never expected to happen in the already-registered pools below -
// DetermineMood() only reports a mood if RegisterPools() filled a non-empty
// array for it, so no silent downgrade logic is needed here on top of that.
//
// --- Recency avoidance ---
// `LastShown` remembers the last loc-key actually returned per dialogue key,
// persisted per-save (ModDataPersistence.cs below), so reloading a save or
// coming back the next day doesn't trivially repeat the exact line the player
// just read. On a pool of size > 1, a repeat of the immediately-prior pick is
// rerolled once (simple, cheap, not a full shuffle-bag - a single reroll is
// enough to kill "the same line twice in a row" without adding real
// complexity for a 5-line pool).
//
// --- Safety / fallback ---
// Every Prefix below routes through ModSafety.Try (ModSafeExec.cs). On any
// exception, or whenever TryGetVariant finds no registered pool for a key (the
// overwhelming majority of the game's loc keys), the Prefix returns `true` -
// Harmony runs the real, original LocHelper.Get(...) completely unmodified.
// Nothing here ever replaces or removes the base game's own single line; it
// only ever offers an alternative for the handful of keys this patch knows
// about, and only when that alternative resolved successfully.
public enum DialogueMood
{
    BadHistory,
    EventHarsh,
    EventLenient,
    Heat,
    GoodHistory,
    Normal
}

public static class DialogueVariationHelper
{
    private const string ModId = "local.silent.moreconsequences";

    // Recent-incident count (ViolenceHeatHelper.GetRecentIncidentCount()) at
    // or above this is treated as "the station feels tense" for dialogue
    // purposes. Deliberately lower than ViolenceHeatHelper's own escalation
    // threshold semantics (that class starts escalating reputation penalties
    // from the 2nd recent incident onward too) - dialogue flavor is cheap to
    // trigger, unlike an actual reputation/inspection-cadence hit.
    private const int HeatThreshold = 2;

    // Loc-key -> the StoreClient.identifier it belongs to, used only to look
    // up ClientMemoryStore (see ClientMemoryPatch.cs) for that archetype's
    // shot/good-trade history.
    private static readonly Dictionary<string, string> KeyToArchetype = new Dictionary<string, string>
    {
        { "dialog_merchant_1", "merchant" },
        { "dialog_junker_1", "junker" },
        { "dialog_upper_charity_1", "upperLevelCharity" },

        // Coverage-expansion pass: 4 more high-frequency generic archetypes,
        // same confirmation bar as the original 3 - each identifier below is
        // confirmed present in StoreClientListDict's real daily
        // identifier->factory registry, each
        // factory's greeting key resolves through the same
        // LocHelper.GetLocalizedDialogue(key, Array.Empty<object>()) shape
        // (confirmed no format args at the call site, so overriding is
        // safe), and none of the four already has native variation the way
        // scavGeneral/miner/touristJunkSouvenirBuyer do (touristJunkSouvenirBuyer
        // was specifically checked and ruled out for exactly that reason -
        // its own real factory already rolls 4 greeting variants via
        // RNG.GetRandomInt over a List<string>, the same already-varied
        // shape scavGeneral/miner use, so it's left alone same as those two).
        //   thief               (SELL, FACTION_BLACK_MARKET) - "name_thief",
        //                       stolen-goods seller. dialog_thief_1/_2 chain.
        //   supplier            (SELL, FACTION_LOWER_LEVEL) - "name_supply_runner".
        //                       dialog_supplier_1/_2 chain.
        //   foodThief           (SELL, FACTION_BLACK_MARKET) - "name_food_thief".
        //                       dialog_food_thief_1/_2 chain.
        //   criminalBuyerThief  (BUY, no faction set) - "name_shopping_thief".
        //                       dialog_criminal_thief_1/2/3 chain.
        // Only each archetype's first/greeting key is targeted, same
        // "first thing the player reads, every single spawn" scope as the
        // original 3 - the later chain stages are left untouched.
        { "dialog_thief_1", "thief" },
        { "dialog_supplier_1", "supplier" },
        { "dialog_food_thief_1", "foodThief" },
        { "dialog_criminal_thief_1", "criminalBuyerThief" },
    };

    private static readonly Dictionary<string, Dictionary<DialogueMood, string[]>> Pools =
        new Dictionary<string, Dictionary<DialogueMood, string[]>>();

    // Last loc-key actually shown per dialogue key. Persisted via
    // ModDataPersistence.cs under its own modData slot.
    public static readonly Dictionary<string, string> LastShown = new Dictionary<string, string>();

    static DialogueVariationHelper()
    {
        RegisterPools();
    }

    private static void Register(string key, DialogueMood mood, params string[] locKeys)
    {
        Dictionary<DialogueMood, string[]> byMood;
        if (!Pools.TryGetValue(key, out byMood))
        {
            byMood = new Dictionary<DialogueMood, string[]>();
            Pools[key] = byMood;
        }

        byMood[mood] = locKeys;
    }

    private static void RegisterPools()
    {
        // --- merchant (BUY) ---
        Register("dialog_merchant_1", DialogueMood.Normal,
            "varDlg_merchant_normal_1", "varDlg_merchant_normal_2", "varDlg_merchant_normal_3",
            "varDlg_merchant_normal_4", "varDlg_merchant_normal_5");
        Register("dialog_merchant_1", DialogueMood.GoodHistory,
            "varDlg_merchant_good_1", "varDlg_merchant_good_2", "varDlg_merchant_good_3",
            "varDlg_merchant_good_4", "varDlg_merchant_good_5");
        Register("dialog_merchant_1", DialogueMood.BadHistory,
            "varDlg_merchant_bad_1", "varDlg_merchant_bad_2", "varDlg_merchant_bad_3",
            "varDlg_merchant_bad_4", "varDlg_merchant_bad_5");
        Register("dialog_merchant_1", DialogueMood.Heat,
            "varDlg_merchant_heat_1", "varDlg_merchant_heat_2", "varDlg_merchant_heat_3",
            "varDlg_merchant_heat_4", "varDlg_merchant_heat_5");
        Register("dialog_merchant_1", DialogueMood.EventHarsh,
            "varDlg_merchant_eventharsh_1", "varDlg_merchant_eventharsh_2", "varDlg_merchant_eventharsh_3",
            "varDlg_merchant_eventharsh_4", "varDlg_merchant_eventharsh_5");
        Register("dialog_merchant_1", DialogueMood.EventLenient,
            "varDlg_merchant_eventlenient_1", "varDlg_merchant_eventlenient_2", "varDlg_merchant_eventlenient_3",
            "varDlg_merchant_eventlenient_4", "varDlg_merchant_eventlenient_5");

        // --- junker (SELL) ---
        Register("dialog_junker_1", DialogueMood.Normal,
            "varDlg_junker_normal_1", "varDlg_junker_normal_2", "varDlg_junker_normal_3",
            "varDlg_junker_normal_4", "varDlg_junker_normal_5");
        Register("dialog_junker_1", DialogueMood.GoodHistory,
            "varDlg_junker_good_1", "varDlg_junker_good_2", "varDlg_junker_good_3",
            "varDlg_junker_good_4", "varDlg_junker_good_5");
        Register("dialog_junker_1", DialogueMood.BadHistory,
            "varDlg_junker_bad_1", "varDlg_junker_bad_2", "varDlg_junker_bad_3",
            "varDlg_junker_bad_4", "varDlg_junker_bad_5");
        Register("dialog_junker_1", DialogueMood.Heat,
            "varDlg_junker_heat_1", "varDlg_junker_heat_2", "varDlg_junker_heat_3",
            "varDlg_junker_heat_4", "varDlg_junker_heat_5");
        Register("dialog_junker_1", DialogueMood.EventHarsh,
            "varDlg_junker_eventharsh_1", "varDlg_junker_eventharsh_2", "varDlg_junker_eventharsh_3",
            "varDlg_junker_eventharsh_4", "varDlg_junker_eventharsh_5");
        Register("dialog_junker_1", DialogueMood.EventLenient,
            "varDlg_junker_eventlenient_1", "varDlg_junker_eventlenient_2", "varDlg_junker_eventlenient_3",
            "varDlg_junker_eventlenient_4", "varDlg_junker_eventlenient_5");

        // --- upperLevelCharity (DIALOGUE-only) ---
        Register("dialog_upper_charity_1", DialogueMood.Normal,
            "varDlg_charity_normal_1", "varDlg_charity_normal_2", "varDlg_charity_normal_3",
            "varDlg_charity_normal_4", "varDlg_charity_normal_5");
        Register("dialog_upper_charity_1", DialogueMood.GoodHistory,
            "varDlg_charity_good_1", "varDlg_charity_good_2", "varDlg_charity_good_3",
            "varDlg_charity_good_4", "varDlg_charity_good_5");
        Register("dialog_upper_charity_1", DialogueMood.BadHistory,
            "varDlg_charity_bad_1", "varDlg_charity_bad_2", "varDlg_charity_bad_3",
            "varDlg_charity_bad_4", "varDlg_charity_bad_5");
        Register("dialog_upper_charity_1", DialogueMood.Heat,
            "varDlg_charity_heat_1", "varDlg_charity_heat_2", "varDlg_charity_heat_3",
            "varDlg_charity_heat_4", "varDlg_charity_heat_5");
        Register("dialog_upper_charity_1", DialogueMood.EventHarsh,
            "varDlg_charity_eventharsh_1", "varDlg_charity_eventharsh_2", "varDlg_charity_eventharsh_3",
            "varDlg_charity_eventharsh_4", "varDlg_charity_eventharsh_5");
        Register("dialog_upper_charity_1", DialogueMood.EventLenient,
            "varDlg_charity_eventlenient_1", "varDlg_charity_eventlenient_2", "varDlg_charity_eventlenient_3",
            "varDlg_charity_eventlenient_4", "varDlg_charity_eventlenient_5");

        // --- thief (SELL, FACTION_BLACK_MARKET) ---
        Register("dialog_thief_1", DialogueMood.Normal,
            "varDlg_thief_normal_1", "varDlg_thief_normal_2", "varDlg_thief_normal_3",
            "varDlg_thief_normal_4", "varDlg_thief_normal_5");
        Register("dialog_thief_1", DialogueMood.GoodHistory,
            "varDlg_thief_good_1", "varDlg_thief_good_2", "varDlg_thief_good_3",
            "varDlg_thief_good_4", "varDlg_thief_good_5");
        Register("dialog_thief_1", DialogueMood.BadHistory,
            "varDlg_thief_bad_1", "varDlg_thief_bad_2", "varDlg_thief_bad_3",
            "varDlg_thief_bad_4", "varDlg_thief_bad_5");
        Register("dialog_thief_1", DialogueMood.Heat,
            "varDlg_thief_heat_1", "varDlg_thief_heat_2", "varDlg_thief_heat_3",
            "varDlg_thief_heat_4", "varDlg_thief_heat_5");
        Register("dialog_thief_1", DialogueMood.EventHarsh,
            "varDlg_thief_eventharsh_1", "varDlg_thief_eventharsh_2", "varDlg_thief_eventharsh_3",
            "varDlg_thief_eventharsh_4", "varDlg_thief_eventharsh_5");
        Register("dialog_thief_1", DialogueMood.EventLenient,
            "varDlg_thief_eventlenient_1", "varDlg_thief_eventlenient_2", "varDlg_thief_eventlenient_3",
            "varDlg_thief_eventlenient_4", "varDlg_thief_eventlenient_5");

        // --- supplier (SELL, FACTION_LOWER_LEVEL) ---
        Register("dialog_supplier_1", DialogueMood.Normal,
            "varDlg_supplier_normal_1", "varDlg_supplier_normal_2", "varDlg_supplier_normal_3",
            "varDlg_supplier_normal_4", "varDlg_supplier_normal_5");
        Register("dialog_supplier_1", DialogueMood.GoodHistory,
            "varDlg_supplier_good_1", "varDlg_supplier_good_2", "varDlg_supplier_good_3",
            "varDlg_supplier_good_4", "varDlg_supplier_good_5");
        Register("dialog_supplier_1", DialogueMood.BadHistory,
            "varDlg_supplier_bad_1", "varDlg_supplier_bad_2", "varDlg_supplier_bad_3",
            "varDlg_supplier_bad_4", "varDlg_supplier_bad_5");
        Register("dialog_supplier_1", DialogueMood.Heat,
            "varDlg_supplier_heat_1", "varDlg_supplier_heat_2", "varDlg_supplier_heat_3",
            "varDlg_supplier_heat_4", "varDlg_supplier_heat_5");
        Register("dialog_supplier_1", DialogueMood.EventHarsh,
            "varDlg_supplier_eventharsh_1", "varDlg_supplier_eventharsh_2", "varDlg_supplier_eventharsh_3",
            "varDlg_supplier_eventharsh_4", "varDlg_supplier_eventharsh_5");
        Register("dialog_supplier_1", DialogueMood.EventLenient,
            "varDlg_supplier_eventlenient_1", "varDlg_supplier_eventlenient_2", "varDlg_supplier_eventlenient_3",
            "varDlg_supplier_eventlenient_4", "varDlg_supplier_eventlenient_5");

        // --- foodThief (SELL, FACTION_BLACK_MARKET) ---
        Register("dialog_food_thief_1", DialogueMood.Normal,
            "varDlg_foodthief_normal_1", "varDlg_foodthief_normal_2", "varDlg_foodthief_normal_3",
            "varDlg_foodthief_normal_4", "varDlg_foodthief_normal_5");
        Register("dialog_food_thief_1", DialogueMood.GoodHistory,
            "varDlg_foodthief_good_1", "varDlg_foodthief_good_2", "varDlg_foodthief_good_3",
            "varDlg_foodthief_good_4", "varDlg_foodthief_good_5");
        Register("dialog_food_thief_1", DialogueMood.BadHistory,
            "varDlg_foodthief_bad_1", "varDlg_foodthief_bad_2", "varDlg_foodthief_bad_3",
            "varDlg_foodthief_bad_4", "varDlg_foodthief_bad_5");
        Register("dialog_food_thief_1", DialogueMood.Heat,
            "varDlg_foodthief_heat_1", "varDlg_foodthief_heat_2", "varDlg_foodthief_heat_3",
            "varDlg_foodthief_heat_4", "varDlg_foodthief_heat_5");
        Register("dialog_food_thief_1", DialogueMood.EventHarsh,
            "varDlg_foodthief_eventharsh_1", "varDlg_foodthief_eventharsh_2", "varDlg_foodthief_eventharsh_3",
            "varDlg_foodthief_eventharsh_4", "varDlg_foodthief_eventharsh_5");
        Register("dialog_food_thief_1", DialogueMood.EventLenient,
            "varDlg_foodthief_eventlenient_1", "varDlg_foodthief_eventlenient_2", "varDlg_foodthief_eventlenient_3",
            "varDlg_foodthief_eventlenient_4", "varDlg_foodthief_eventlenient_5");

        // --- criminalBuyerThief (BUY, no faction) ---
        Register("dialog_criminal_thief_1", DialogueMood.Normal,
            "varDlg_criminalthief_normal_1", "varDlg_criminalthief_normal_2", "varDlg_criminalthief_normal_3",
            "varDlg_criminalthief_normal_4", "varDlg_criminalthief_normal_5");
        Register("dialog_criminal_thief_1", DialogueMood.GoodHistory,
            "varDlg_criminalthief_good_1", "varDlg_criminalthief_good_2", "varDlg_criminalthief_good_3",
            "varDlg_criminalthief_good_4", "varDlg_criminalthief_good_5");
        Register("dialog_criminal_thief_1", DialogueMood.BadHistory,
            "varDlg_criminalthief_bad_1", "varDlg_criminalthief_bad_2", "varDlg_criminalthief_bad_3",
            "varDlg_criminalthief_bad_4", "varDlg_criminalthief_bad_5");
        Register("dialog_criminal_thief_1", DialogueMood.Heat,
            "varDlg_criminalthief_heat_1", "varDlg_criminalthief_heat_2", "varDlg_criminalthief_heat_3",
            "varDlg_criminalthief_heat_4", "varDlg_criminalthief_heat_5");
        Register("dialog_criminal_thief_1", DialogueMood.EventHarsh,
            "varDlg_criminalthief_eventharsh_1", "varDlg_criminalthief_eventharsh_2", "varDlg_criminalthief_eventharsh_3",
            "varDlg_criminalthief_eventharsh_4", "varDlg_criminalthief_eventharsh_5");
        Register("dialog_criminal_thief_1", DialogueMood.EventLenient,
            "varDlg_criminalthief_eventlenient_1", "varDlg_criminalthief_eventlenient_2", "varDlg_criminalthief_eventlenient_3",
            "varDlg_criminalthief_eventlenient_4", "varDlg_criminalthief_eventlenient_5");
    }

    // Returns true (with `result` populated) only when this key has a
    // registered pool AND a line from it resolved successfully. Never throws
    // outward - called from inside ModSafety.Try by the Harmony patch below.
    public static bool TryGetVariant(string key, object[] arguments, out string result)
    {
        result = null;

        if (string.IsNullOrEmpty(key))
        {
            return false;
        }

        // Conservative: a key called with real format arguments isn't one of
        // ours (all three targeted call sites pass Array.Empty<object>() -
        // confirmed in the IL), so never risk swallowing substitution data.
        if (arguments != null && arguments.Length > 0)
        {
            return false;
        }

        Dictionary<DialogueMood, string[]> byMood;
        if (!Pools.TryGetValue(key, out byMood))
        {
            return false;
        }

        ClientMemoryRecord record = null;
        string archetype;
        KeyToArchetype.TryGetValue(key, out archetype);
        if (!string.IsNullOrEmpty(archetype))
        {
            ClientMemoryStore.TryGet(archetype, out record);
        }

        DialogueMood mood = DetermineMood(byMood, record);

        string[] pool;
        if (!byMood.TryGetValue(mood, out pool) || pool.Length == 0)
        {
            return false;
        }

        string chosenLocKey = PickWithRecencyAvoidance(key, pool);
        string text = ModHelper.GetLocalized(ModId, chosenLocKey);
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        LastShown[key] = chosenLocKey;
        result = text;
        return true;
    }

    private static DialogueMood DetermineMood(Dictionary<DialogueMood, string[]> byMood, ClientMemoryRecord record)
    {
        if (record != null && record.ShotCount > 0 && byMood.ContainsKey(DialogueMood.BadHistory))
        {
            return DialogueMood.BadHistory;
        }

        FactionStatus activeEvent = WorldEventsState.ActiveStatus;
        if (activeEvent != null)
        {
            bool harsh = activeEvent.orderModifier >= 0;
            DialogueMood eventMood = harsh ? DialogueMood.EventHarsh : DialogueMood.EventLenient;
            if (byMood.ContainsKey(eventMood))
            {
                return eventMood;
            }
        }

        if (ViolenceHeatHelper.GetRecentIncidentCount() >= HeatThreshold && byMood.ContainsKey(DialogueMood.Heat))
        {
            return DialogueMood.Heat;
        }

        if (record != null && record.GoodTradeCount > 0 && record.ShotCount == 0
            && byMood.ContainsKey(DialogueMood.GoodHistory))
        {
            return DialogueMood.GoodHistory;
        }

        return DialogueMood.Normal;
    }

    private static string PickWithRecencyAvoidance(string key, string[] pool)
    {
        if (pool.Length == 1)
        {
            return pool[0];
        }

        string last;
        LastShown.TryGetValue(key, out last);

        int index = RNG.GetRandomInt(0, pool.Length - 1);
        if (pool[index] == last)
        {
            index = (index + 1) % pool.Length;
        }

        return pool[index];
    }
}

[HarmonyLib.HarmonyPatch(typeof(LocHelper), "GetLocalizedDialogue")]
public static class DialogueVariationPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    private static readonly System.Random Rng = ModRandom.New();

    // A disguised aug talks like the person it is wearing (the game's own
    // tells are how it stands and looks, not what it says). Once in a visit
    // at most, and not every visit, the machine slips into one of its
    // after-sale or goodbye lines and catches itself.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, object> Slipped =
        new System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, object>();

    private static string AugUtil(string key)
    {
        if (key == null || !key.StartsWith("dialog_util_", StringComparison.Ordinal))
        {
            return null;
        }

        PlayerStore store = PlayerStore.Instance;
        StoreClient c = store != null && store.currentClientInstance != null ? store.currentClientInstance.GetClientBlueprint() : null;
        object seen;
        if (c == null || !c.isAug || Slipped.TryGetValue(c, out seen))
        {
            return null;
        }

        string[] pool;
        switch (key)
        {
            case "dialog_util_after_sell": pool = new[] { Tr.T("Transaction logged. Present additional... sorry. Got anything else?"), Tr.T("Acquisition successful. Continue. ...I mean, great. Anything else?"), Tr.T("Acknowledged. Are further items... uh. Got more?") }; break;
            case "dialog_util_after_sell_done": pool = new[] { Tr.T("Credit reserves depleted. ...I'm out of money, I mean."), Tr.T("Funds exhausted. Sorry. That's all I've got.") }; break;
            case "dialog_util_after_buy": pool = new[] { Tr.T("Exchange complete. Do you require... Want anything else?"), Tr.T("Credits received. ...Thanks. Anything else?") }; break;
            case "dialog_util_all_done_1": pool = new[] { Tr.T("Objective complete. I mean, that's everything."), Tr.T("Requirements satisfied. Sorry. I'm all set.") }; break;
            case "dialog_util_all_done_2": pool = new[] { Tr.T("This unit will now depart. I mean: goodbye."), Tr.T("Disengaging. ...Bye. Take care."), Tr.T("Your cooperation is noted. Ha. Bye.") }; break;
            default: return null;
        }

        // Any of these lines may be the slip; after one, it is careful.
        if (Rng.Next(100) >= 25)
        {
            return null;
        }

        Slipped.Add(c, new object());
        return pool[Rng.Next(pool.Length)];
    }

    // bool Prefix + ref __result: HarmonyLib's documented way to replace a
    // method's return value and skip its original body (return false) -
    // used here instead of every other patch's void Prefix/Postfix shape
    // because this is the one place this mod needs to actually REPLACE a
    // vanilla return value rather than just read state or nudge an out/ref
    // numeric parameter. `key`/`arguments` are ordinary (non-ref) parameters
    // so the lambda below can capture them directly; only `__result` can't be
    // touched from inside a lambda, so it's set/returned from the Prefix body
    // itself, after the risky work already ran safely inside ModSafety.Try -
    // same split ViolenceHeatInspectionCadencePatch.Postfix already uses for
    // its own ref parameters.
    public static bool Prefix(string key, object[] arguments, ref string __result)
    {
        string variant = null;
        bool found = false;

        ModSafety.Try("DialogueVariationPatch.Prefix", () =>
        {
            variant = AugUtil(key);
            found = variant != null || DialogueVariationHelper.TryGetVariant(key, arguments, out variant);
        });

        if (found && !string.IsNullOrEmpty(variant))
        {
            __result = variant;
            return false;
        }

        // Fail open: no registered pool for this key, a resolution failure,
        // or a bug in this mod's own logic - let the real, original
        // LocHelper.Get(...) run exactly as the base game shipped it.
        return true;
    }
}
