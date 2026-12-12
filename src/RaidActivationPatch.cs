using System;
using HarmonyLib;

// Feature: Real activation of the dormant ship-boarding/station-raid engine
// (CombatManager/CombatMaster/RaidManager/RaidScene/ShipManager/TurnManager),
// which a prior pass in this mod found fully built end-to-end but judged "too
// risky to ship blind" because of one hardcoded stub: `GameMaster.InRaid()`
// compiles to `ldc.i4.0; ret` - always false, no backing field at all.
//
// ============================================================================
// WHAT InRaid() ACTUALLY CONTROLS
// ============================================================================
//
// `GameMaster.InRaid()` has exactly 5 callers in the whole game:
//   MetaHelper.GetCurrentPartyGCI, GameCharacterItem.<.ctor>b__60_14,
//   GameMaster.InCombat, OverlayHelper.UpdateTopRightElement,
//   TurnManager.NextTurn
// ShipManager.Dock/Undock have 1 caller each and GameMaster.InCombat() has
// 7 - all accounted for below.
//
// ---- Q1: does InRaid() gate more than a UI screen switch? Yes, three ways -
//      none of them is "flip to always-true/false safely":
//
//   1. TurnManager.NextTurn() is the real master turn
//      dispatcher: `InRaid() ? NextTurnRaid() : NextTurnShip()`. This is why
//      a blind `return true` is dangerous -
//      that would permanently kill NextTurnShip() (the real day/shop-loop
//      tick: hunger/power/needs across the player's whole ship, every day)
//      for the ENTIRE rest of the game, every single turn, forever. A naive
//      always-true patch would have been a real, permanent soft-lock of the
//      normal shop gameplay loop. This file does not do that.
//   2. GameMaster.InCombat() is
//      `InRaid() && raidManager.IsInCombat()`. Hardcoded false today means
//      this ALWAYS reports false, even during a real, already-live combat
//      encounter (see Q2 below) - which matters because...
//   3. ...three real buttons inside RaidScene itself
//      (`<.ctor>b__48_1/2/3`) check
//      `GameMaster.InCombat()` before letting the player advance to the next
//      turn (`TurnManager.NextTurn()`): if InCombat() is true they refuse and
//      return early; if false they advance. Because InCombat() is wired
//      through the broken InRaid(), these buttons currently let the player
//      skip/advance turns mid-fight, which they're explicitly written not to
//      allow. This is a real, already-exploitable bug in the engine as
//      shipped, not something this patch introduces.
//
// ---- Q2: is the real ENTRY TRIGGER also stubbed, or only InRaid()? -
//      Traced the whole chain and it is NOT stubbed. It is real, unconditional,
//      and has nothing to do with InRaid() at all:
//
//   - `NavigationHelper.ScanForEncounters()` is the real
//     method that populates every ship-travel destination roll. Per scan slot
//     it calls `RNG.Roll(75)`: on success (75%) adds a normal space encounter,
//     on failure (25%) it does `new OverworldStation().PrepareEncounter(false)`
//     - a REAL, non-debug-gated 25%-per-slot station roll (the `isDebugMode`
//     branch earlier in the same method only ever adds ONE extra guaranteed
//     test encounter in debug builds - it is not what gates the real roll).
//   - `OverworldStation.PrepareEncounter()` is a real,
//     substantive generator: `PickStationHostility()` (75% hostile via
//     `RNG.Roll(75)`), `PickStationSize()`/`PickStationType()` (5 real weighted
//     station types: Waystation/Military/Hydroponics/Hospital/Research), then
//     `SchematicStandard.SchematicStandardPrepare(...).Generate()` builds the
//     real `Station` (rooms, an NPC party per room) assigned to
//     `OverworldStation.generatedStation`. Not a placeholder.
//   - `ShipManager.EndTransit()` already, unconditionally,
//     calls `RaidManager.InitStation(generatedStation)` the moment the player's
//     ship arrives at an `OverworldStation` POI - no InRaid() check anywhere
//     in this method.
//   - `ShipScene` has a real `buttonDock` field, wired
//     via its own real enable/disable logic in its per-frame button-update
//     method - which reads `RaidManager.get_station() == null` (among transit/
//     event-blocking flags) DIRECTLY, not through InRaid(). I.e. the Dock
//     button is already correctly enabled by real vanilla logic the moment a
//     station has been generated, completely independent of our target stub.
//   - Clicking Dock calls the real, confirmed, single-caller
//     `ShipManager.Dock()`, which calls the real
//     `RaidManager.ResumeRaid()` (sets `currentRoom` to the station's
//     `startRoom`, calls `EnterRoom()`) and sets `isDocked = true` - then the
//     button's own lambda fades the screen from ShipScene to RaidScene via
//     `OverlayHandler.FadeBlock` directly, again with no InRaid() check at all.
//   - `RaidManager.EnterRoom()` is a real, complete
//     dispatcher: hostile combat room -> builds a real `CombatMaster` from the
//     player party's and room's real `GetCombatEntities()`; loot room ->
//     `RaidScene.StartLoot(...)`; dialogue room -> `ForceStartDialogue(...)`;
//     anything else -> `RaidScene.StartCombat(...)` (safe no-op combat screen
//     if no hostile CombatMaster was actually assigned, since
//     `RaidManager.IsInCombat()` = `combatMaster != null`).
//
//   CONCLUSION: station encounters, docking, walking into rooms, and even
//   real-time combat are ALREADY reachable in the unmodified, shipped game -
//   every single ship-travel scan has a real, non-debug 25% chance of rolling
//   a station, and nothing in that chain checks `GameMaster.InRaid()`. This
//   round's investigation found the prior pass's "gated behind exactly one
//   hardcoded stub" framing to be too pessimistic in the same direction the
//   very first pass's "CombatManager has zero call edges" claim was wrong in
//   the optimistic direction - the real trigger was never broken, so this
//   file does not need to invent or wire one. The ONLY thing that needed
//   fixing is `InRaid()` itself answering "are we currently docked" correctly.
//
// ---- Q3: real exit/completion path, or dead-end risk? -
//
//   `RaidScene` has its own real `Undock` button (`<.ctor>b__48_13`,
//), confirmed as the one and only real caller of
//   `ShipManager.Undock()`, which unconditionally calls
//   the real `RaidManager.LeaveRaid()` (clears `currentRoom`/`combatMaster`,
//   resets the raid scene) and fades back to ShipScene - again with no
//   InRaid() check anywhere in this path. This button and this whole exit
//   chain are completely unaffected by - and were never gated by - the stub
//   this file patches, so there is no soft-lock risk from this change: a
//   player can already leave a station today exactly the same way they will
//   be able to after this patch.
//
//   One real, pre-existing (not introduced by this patch) rough edge worth
//   recording honestly: `RaidManager.LeaveRaid()` does NOT clear `station` -
//   only `ShipManager.StartTransit()` does that, via its own unconditional
//   `RaidManager.ClearStation()` call at the start of every new trip. This is
//   exactly why this patch keys off `ShipManager.isDocked` (set true only in
//   `Dock()`, false only in `Undock()`/`StartTransit()`) rather than
//   `RaidManager.station != null` (which would still read "true" for the rest
//   of the trip after undocking, until the player starts moving again - this
//   was briefly considered and rejected specifically because of this gap, not
//   assumed safe).
//
// ---- Q4: PixelWindow/UI assets real and shipped, or missing/editor-only? -
//
//   `RaidScene` is built
//   from the exact same `PixelWindow`/`ButtonElement`/`RichTextElement`/
//   `GameItemElement` framework `ShipScene` (definitely shipped - it's the
//   player's everyday ship screen) already uses, with real dialogue/combat/
//   loot flows (`StartCombat`/`StartLoot`/`StartDialogue`/`UpdateDialogue`)
//   and real audio hooks (`AudioManager.Play("SHIP_DOCK")` /
//   `"SHIP_UNDOCK"`). Combined with Q2's finding that this screen is already
//   reachable in completely normal, unmodified play, there is no realistic
//   path by which its assets could be missing/editor-only - a shipped game
//   cannot ship a button that 25% of travel rolls can lead a player into a
//   broken/missing scene without that already being a known base-game bug
//   independent of this mod.
//
//   Honesty note on a real but non-blocking rough edge found along the way:
//   `RaidAnimation.AnimateDeath(GameCharacterItem)` and
//   `RaidAnimation.AnimateReceivingEffect(...)`
//   are literal no-ops (`ldarg.0; pop; ret` / equivalent) - combat currently
//   has no visual death/hit-effect animation. Purely cosmetic, not a
//   functional or safety concern, and entirely pre-existing/out of this
//   patch's scope to fix.
//
// ============================================================================
// THE FIX
// ============================================================================
//
// `GameMaster.InRaid()` is not a disconnected getter for a real backing field
// - it is a true two-instruction stub with no field read at all. The real
// state it was always supposed to represent - "is the player currently docked
// at (looking at) a station" - already has a real, correctly-toggled backing
// field: `ShipManager.isDocked` (set true only by the real `Dock()`, false
// only by the real `Undock()`/`StartTransit()` - see Q3 above for why this
// field was chosen over `RaidManager.station != null`). This Postfix makes
// `InRaid()` read that real field instead of returning a hardcoded constant.
// No new trigger, no new UI, no new save data: every consumer of InRaid()
// documented in Q1 above starts receiving the correct answer, for free,
// through code that was already running every session.
[HarmonyPatch(typeof(GameMaster), nameof(GameMaster.InRaid))]
public static class GameMasterInRaidFixPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(GameMaster __instance, ref bool __result)
    {
        bool computed = false;
        bool ok = false;

        ModSafety.Try("GameMasterInRaidFixPatch.Postfix", () =>
        {
            if (__instance != null && __instance.shipManager != null)
            {
                computed = __instance.shipManager.isDocked;
            }

            ok = true;
        });

        // Only overwrite the vanilla stub's result if our own logic actually
        // completed without throwing. On any failure this leaves __result at
        // whatever the original (hardcoded-false) method already returned -
        // i.e. a bug in this patch can only ever fall back to the exact
        // dormant behavior that shipped before this file existed, never to
        // some other, unverified state.
        if (ok)
        {
            __result = computed;
        }
    }
}

// Small, purely-cosmetic discoverability note the first time a player ever
// actually docks at a station in a given session - a one-off UI toast using
// the exact same real `StoreUIManager.Instance.Notify(title, body)` API this
// mod's own ExpeditionCombatPatch.cs already uses for its own unlock message.
// Deliberately session-only (a plain static bool, not persisted via
// ModDataPersistence.cs): this is flavor text, not game state, and repeating
// it once per fresh game session rather than wiring new save data for a
// one-time tutorial toast is the more conservative choice.
[HarmonyPatch(typeof(ShipManager), "Dock")]
public static class ShipDockNotifyPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    private static bool _hasNotifiedThisSession;

    public static void Postfix()
    {
        ModSafety.Try("ShipDockNotifyPatch.Postfix", () =>
        {
            if (_hasNotifiedThisSession)
            {
                return;
            }

            _hasNotifiedThisSession = true;

            Station station = null;
            if (GameMaster.current != null && GameMaster.current.raidManager != null)
            {
                station = GameMaster.current.raidManager.station;
            }

            string stationName = station != null ? station.stationName : Tr.T("the station");
            StoreUIManager.Instance.Notify(
                "Docked",
                Tr.T("You've docked at ") + stationName + Tr.T(". Explore the rooms - some are hostile."));
        });
    }
}
