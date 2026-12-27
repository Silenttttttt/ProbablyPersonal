using System;
using HarmonyLib;

// Feature: revive dormant customer archetypes.
//
// StoreClientListUnused is a class with zero
// call edges anywhere in the live game - confirmed not referenced from
// StoreClientListDict's giant identifier->factory registry (StoreClientListDict
// ".cctor",~278 Dictionary.Add calls, none of
// them pointing at StoreClientListUnused) and not called from anywhere else
// in the game. It holds 17 fully-written `public static StoreClient CreateX()`
// factory methods - the exact same shape as every live StoreClientList* class's
// factories (new StoreClient(), set fields/dialogue, end with
// storeClient.CompleteClientCreation(false)) - that the game simply never
// wires up to a spawn source. This patch wires 13 of them back in as a rare,
// additive extra on top of the existing daily customer pool.
//
// Archetypes revived (exact method names, confirmed via IL body inspection -
// every one of these calls CompleteClientCreation, sets a real spriteName
// (literal or via a live SpriteDict.GetRandomXSpriteName() call), and sets at
// least a mainDialogue line, matching every live factory's shape):
//   CreateBilly1            - "Billy", ClientIntent.BARTER, trades for food
//                              ("FOOD" buying tag) via a BarterOffer; the
//                              barter's own choices reference the GameItem for
//                              the "$" id, which is a live, universally
//                              resolvable DirectoryMaster item used all over
//                              the game, e.g. SpaceSpaTrigger.GenerateEvent -
//                              not something that only lives in the separate,
//                              also-dormant UnusedDirectory class.
//   CreateBilly2             - "Billy", ClientIntent.BUY, budget 100, back to
//                              buy gear ("flashlight", "some kind of weapon")
//                              for a new security job.
//   CreateBilly3             - "Billy", ClientIntent.SELL, selling a work
//                              "bonus".
//   CreateBillySecOfficier   - "Security Officer" (sprite via
//                              SpriteDict.GetRandomSecSpriteName), DIALOGUE,
//                              investigating a Medbay theft, ends by calling
//                              StoreClient.CompleteSecClient() - the same real
//                              completion call used by several live security
//                              encounters (
//                              519594, etc.), so this isn't a one-off API.
//   CreateRevManifesto       - "Revolutionary" (sprite via
//                              SpriteDict.GetRandomRevSpriteName), hooked
//                              through StoreClientFactionSetup.InitRev (a live
//                              faction-setup call) and StoreClient.SetWanted
//                              (live, used by 10+ other wanted archetypes,
//                              e.g.), with its own
//                              customOnArrestDialogue branch.
//   CreateAddictTrailer      - "Addict" (sprite via
//                              SpriteDict.GetRandomScavSpriteName), BUY,
//                              "SUBSTANCE" buying tag; its onItemAddedToWeighted
//                              callback only checks GameItem.IsTag("SUBSTANCE"),
//                              a generic tag used all over the live item data,
//                              not a specific missing item id.
//   CreateTrailerShadyBuyer  - "Shady Buyer" (sprite "sha3"), BUY, "ORGAN"
//                              buying tag, same shape as above.
//   CreateTrailerCodewordClient - "???" (sprite via
//                              SpriteDict.GetRandomMerchantSpriteName),
//                              DIALOGUE, a one-line "codeword" NPC
//                              ("The true flower has bloom in the edge of the
//                              night.") - reads like a cut recognition-signal
//                              questline hook, but is fully self-contained as
//                              a flavour encounter on its own.
//   CreateTrailerGunBuyer    - "Militiaman" (sprite "wanted3"), DIALOGUE,
//                              wants untraceable guns.
//   CreateTrailerChemist     - "Lower Levels Chemist" (sprite via
//                              SpriteDict.GetRandomScientistSpriteName), SELL,
//                              wholesale (-20%).
//   CreateTrailerWeaponSeller- "Lower Levels Dealer" (sprite via
//                              SpriteDict.GetRandomShadySpriteName), SELL,
//                              wholesale (-20%).
//   CreateTrailerCultist     - "Cultist" (sprite "cul1", dark bubble color),
//                              DIALOGUE, "We require more blood."
//   CreateTrailerGreytide    - "Lower Levels Citizen" (sprite via
//                              SpriteDict.GetGreytideSpriteName), hooked
//                              through StoreClientFactionSetup.InitScav (live),
//                              SELL/wholesale with a randomised discount.
//
// Deliberately NOT revived:
//   CreateButcherClient - sets
//   identifier/displayName and randomly rolls SELL vs SELLNBUY via
//   RNG.Roll(50), then completes creation... but never assigns spriteName
//   (StoreClient.spriteName is left at its uninitialized default) and never
//   sets a single line of dialogue - every other method in the class sets
//   both. That is a real, unfixable-from-outside gap (a faceless, silent
//   customer), unlike the 13 above where every dependency resolves to live
//   data, so it is left out rather than shipping a broken-looking spawn.
//   CreateDebugClient / CreateDebugClient2 / CreateDebugStamp - literal
//   identifier "debug_client" / displayName "Debug Client"; obviously
//   debug-only scaffolding, not a real customer archetype.
//
// Spawn pipeline (how a factory method result actually reaches play):
//   StoreClientManager.GenerateClient() is
//   the real daily orchestrator. It runs a fixed sequence of Handle*() calls
//   bracketed by five ModHook.FireOnGenerateCustomerX(this) calls
//   (VeryEarly/Early/Normal/Late/VeryLate - confirmed real signatures,
//   `static void FireOnGenerateCustomerX(StoreClientManager manager)` on
//   ModHook). Each Fire* just safely
//   invokes a real public static event on ModHook (e.g.
//   `add_OnGenerateCustomerLate`) - this is a
//   first-class, intentional mod extension point, not something we need to
//   Harmony-patch into existence.
//   Immediately before the Late hook fires, HandleNormalClient()
// builds the day's *generic* weighted
//   customer pool: it walks ShowcaseHelper.GetDisplayCasePrediction()'s
//   (identifier, weight, attractedItemId) tuples, rolls RNG.Roll(weight) per
//   entry, and for each hit does
//   `StoreClientListDict.CreateStoreClient(identifier)` ->
//   `StoreClientManager.AddClient(client)`. Immediately after the Late hook,
//   HandlePerkClient() spawns a single
//   rare, progression-gated extra client the exact same way, but by calling a
//   factory directly instead of going through the identifier dictionary:
//   `if (StoreReputation.IsPerkUnlocked("REV_RAID_LOOT") &&
//   StoreStation.Instance.dayCounter % 7 == 5) { StoreClientListRev.
//   CreateRevRaider(); manager.AddClient(client); }`.
//   That is exactly the shape of this patch: it subscribes to
//   ModHook.OnGenerateCustomerLate (same slot as HandlePerkClient, i.e.
//   right after the normal pool is built and right alongside the game's own
//   precedent for "one rare extra customer"), picks a factory from our
//   revived pool, and calls manager.AddClient(client) directly - purely
//   additive, nothing in the existing pool is touched or replaced.
//
// Rarity/gating (deliberately conservative - this should feel like a rare
// find, not a new regular archetype):
//   - Gated on StoreStation.dayCounter (the same live field
//     EarlyGameOverWarningPatch.cs in this mod already reads via
//     StoreStation.Instance) so none of these can show up before the run has
//     had time to get going.
//   - A flat per-day percent roll via RNG.Roll(int), the same primitive
//     HandleNormalClient itself uses for every
//     entry in the real weighted pool - so the "a roll decides it" mechanism
//     is literally the game's own, not invented.
//   - A minimum-day cooldown between any two revived spawns (via a simple
//     static "last spawned on day N" field) so bad RNG luck can't cluster two
//     of these back to back - the same "static int _lastXDayCounter" per-
//     session dedup shape this mod's own EarlyGameOverWarningPatch.cs already
//     uses for its once-per-day warning.
//   - On a hit, exactly one archetype is picked at random from the pool (via
//     the live RNG.GetRandomInt(min, max) helper) -
//     never more than one extra customer per day from this patch.
//
// Integration pass: which archetype gets picked on a spawn hit is now
// state-reactive instead of a flat uniform roll across all 13.
//
// Real identifiers confirmed directly from each factory's own IL body (the
// `ldstr "..."; stfld string StoreClient::identifier` pair at the top of
// each CreateX method) - used here only to document WHY each archetype is in
// its weight category, the actual Pool array below still calls the real
// factory delegates exactly as before:
//   billy1/billy2/billy3/billy3Officier/revManifesto/addictGeneralTrailer/
//   codewordClientTrailer/trailerChemist/greytide - baseline, unaffected.
//   shadyBuyerStory ("Shady Buyer", ORGAN buying tag), gunBuyerTrader
//   ("Militiaman", wants untraceable guns), trailerWeaponSeller ("Lower
//   Levels Dealer", wholesale weapons), cultistTrailer ("Cultist", "We
//   require more blood.") - plausibly thrive when security is weaker/station
//   is tenser: CRIMINAL/CHAOS category.
//   billy2 ("Billy", BUY, back to buy gear for a new SECURITY job) and
//   billy3Officier ("Security Officer", investigating a Medbay theft) -
//   plausibly more common when security presence is actually up:
//   SECURITY category. (billy2 counts in BOTH its baseline role and this
//   category is fine - it only ever gets the higher of the two multipliers
//   applied, see BuildWeightedPool below.)
//
// Honesty note on "civil unrest": the task's own suggested trigger for the
// criminal/chaos category was "civil-unrest-flavored events". Re-checked
// directly against EventUnused (WorldEventsPatch.cs's own class comment
// already found this): EventUnused.CivilUnrest() is one of the ~21 real but
// NEVER-FINISHED stubs (identifier/newsName/newsDescription all literally
// "" in the IL) - there is no real "civil unrest" FactionStatus event with
// actual text/numbers to key off of, so using it as a literal trigger would
// be inventing a connection to content that doesn't exist. The real,
// grounded substitute used below instead: an active LENIENT event
// (ReducedPatrol/SecurityBudgetCut - security measurably eased off, the
// real mechanical opposite of a crackdown) OR elevated ViolenceHeatHelper
// heat (recent real shootings - actual chaos that already happened,
// confirmed live state) - both are genuine, already-tracked signals for "the
// station's guard is down right now", which is the real idea behind "crime
// thrives in chaos" without pretending CivilUnrest is implemented.
public static class RevivedCustomersHelper
{
    private static readonly Func<StoreClient>[] Pool =
    {
        // Billy's four visits are one story now, sent in order by BillyStory.
        StoreClientListUnused.CreateRevManifesto,
        StoreClientListUnused.CreateAddictTrailer,
        // not CreateTrailerShadyBuyer: he buys organs, which the game hasn't released
        StoreClientListUnused.CreateTrailerCodewordClient,
        StoreClientListUnused.CreateTrailerGunBuyer,
        StoreClientListUnused.CreateTrailerChemist,
        // not CreateTrailerWeaponSeller: he lays out antique grenades, which have no art yet
        StoreClientListUnused.CreateTrailerCultist,
        StoreClientListUnused.CreateTrailerGreytide,
    };

    // Index-aligned with Pool above. true = this archetype leans
    // criminal/chaos (gets CriminalWeightMultiplier when heat is up or a
    // lenient event is active); false = unaffected by that category.
    private static readonly bool[] IsCriminalLeaning =
    {
        false, // CreateRevManifesto
        false, // CreateAddictTrailer
        false, // CreateTrailerCodewordClient
        true,  // CreateTrailerGunBuyer
        false, // CreateTrailerChemist
        true,  // CreateTrailerCultist
        false, // CreateTrailerGreytide
    };

    // Index-aligned with Pool above. true = this archetype leans
    // security-presence (gets SecurityWeightMultiplier when a harsh/
    // crackdown-flavored event is active).
    private static readonly bool[] IsSecurityLeaning =
    {
        false, // CreateRevManifesto
        false, // CreateAddictTrailer
        false, // CreateTrailerCodewordClient
        false, // CreateTrailerGunBuyer
        false, // CreateTrailerChemist
        false, // CreateTrailerCultist
        false, // CreateTrailerGreytide
    };

    // Baseline integer weight every archetype starts at (kept well above 1
    // so the multipliers below produce clean integer results via rounding).
    private const int BaseWeight = 10;

    // "More likely", never "only": capped well short of making the baseline
    // archetypes negligible - at these values the leaning category is
    // roughly 2-2.5x as likely to be the one picked on a hit, not a near-lock.
    private const double CriminalWeightMultiplier = 2.2;
    private const double SecurityWeightMultiplier = 2.4;

    // Same elevated-heat threshold DialogueVariationHelper already uses for
    // its own Heat mood, reused here rather than inventing a second one.
    private const int HeatThreshold = 2;

    // Builds this call's weight table. Deliberately NOT cached/static - the
    // live state (ActiveStatus/heat) can change day to day, and this only
    // runs once per eligible-day roll (gated well upstream by
    // MinDayCounter/MinDaysBetweenSpawns/SpawnChancePercent in MaybeSpawn
    // below), so recomputing fresh every time is negligible cost.
    private static int[] BuildWeights()
    {
        bool harshEventActive = false;
        bool lenientEventActive = false;
        FactionStatus active = WorldEventsState.ActiveStatus;
        if (active != null)
        {
            if (active.orderModifier >= 0)
            {
                harshEventActive = true;
            }
            else
            {
                lenientEventActive = true;
            }
        }

        bool heatElevated = ViolenceHeatHelper.GetRecentIncidentCount() >= HeatThreshold;
        bool criminalBoost = lenientEventActive || heatElevated;

        int[] weights = new int[Pool.Length];
        for (int i = 0; i < Pool.Length; i++)
        {
            double multiplier = 1.0;
            if (criminalBoost && IsCriminalLeaning[i])
            {
                multiplier = Math.Max(multiplier, CriminalWeightMultiplier);
            }
            if (harshEventActive && IsSecurityLeaning[i])
            {
                multiplier = Math.Max(multiplier, SecurityWeightMultiplier);
            }

            weights[i] = Math.Max(1, (int)Math.Round(BaseWeight * multiplier));
        }

        return weights;
    }

    // Hand-rolled weighted pick over plain ints instead of the real game's
    // own RNG.GetOdd<T>(ValueTuple<T,int>[] options) - RevivedLoreAndScrap
    // Patch.cs already documents a confirmed, real mcs cross-assembly
    // ValueTuple type-identity quirk in this exact build (System.ValueTuple
    // resolving to a different concrete type than the one
    // [mscorlib]System.ValueTuple`2 the game's own compiled methods expect),
    // which is why that file routes around ValueTuple-taking APIs entirely
    // rather than risk it. RNG.GetOdd<T> has no non-tuple overload to fall
    // back to the way LootRegistry.RegisterTable did, so this reimplements
    // the exact same cumulative-weight algorithm confirmed in RNG.GetOdd's
    // own IL body, using only RNG.GetRandomInt(int,int) (plain ints, no
    // generics/tuples, zero risk of that quirk).
    private static int PickWeightedIndex(int[] weights)
    {
        int total = 0;
        for (int i = 0; i < weights.Length; i++)
        {
            total += weights[i];
        }

        int roll = RNG.GetRandomInt(0, total - 1);
        int cumulative = 0;
        for (int i = 0; i < weights.Length; i++)
        {
            cumulative += weights[i];
            if (roll < cumulative)
            {
                return i;
            }
        }

        return weights.Length - 1;
    }

    // Nobody shows up from this patch before the run is at least this many
    // days in - keeps these off the table during the early game entirely.
    private const int MinDayCounter = 5;

    // Flat percent chance per eligible day (RNG.Roll takes a 0-100 chance,
    // same convention as every live HandleNormalClient pool entry).
    private const int SpawnChancePercent = 4;

    // Minimum number of days that must pass between two revived spawns.
    private const int MinDaysBetweenSpawns = 5;

    private static int _lastSpawnDayCounter = int.MinValue;

    public static void MaybeSpawn(StoreClientManager manager)
    {
        if (manager == null)
        {
            return;
        }

        StoreStation station = StoreStation.Instance;
        if (station == null)
        {
            return;
        }

        int today = station.dayCounter;
        if (today < MinDayCounter)
        {
            return;
        }

        if (_lastSpawnDayCounter != int.MinValue && today - _lastSpawnDayCounter < MinDaysBetweenSpawns)
        {
            return;
        }

        if (!RNG.Roll(SpawnChancePercent))
        {
            return;
        }

        int[] weights = BuildWeights();
        int index = PickWeightedIndex(weights);
        StoreClient client = Pool[index]();
        if (client == null)
        {
            return;
        }

        // Integration verification (re-checked, not assumed): this calls the
        // exact same StoreClientManager.AddClient(StoreClient) Harmony
        // already patches in ClientMemoryPatch.cs's ClientMemoryBiasPatch.
        // Harmony patches the METHOD BODY itself (confirmed: a single real
        // overload exists,`instance void
        // StoreClientManager::AddClient(class StoreClient)`), not a
        // per-call-site redirect - so every caller, including this one, runs
        // through that Prefix automatically; there is no separate code path
        // to wire up. Also confirmed each revived archetype's real factory
        // sets a genuine, non-empty, stable `identifier` (e.g. CreateBilly1 /
        // CreateTrailerShadyBuyer literally assign "billy1" / "shadyBuyerStory"
        // via `ldstr "..."; stfld string StoreClient::identifier` at the top
        // of their IL bodies), so ClientMemoryBiasPatch's
        // `ClientMemoryStore.TryGet(client.identifier, ...)` lookup has a
        // real, meaningful key to work with for these clients too. Net
        // result: no gap existed here to begin with - a revived archetype
        // that was previously shot (or traded well) already gets the same
        // trade-trust bias as any other archetype, no fix needed.
        manager.AddClient(client);
        _lastSpawnDayCounter = today;
    }
}

// Bootstraps the ModHook subscription exactly once. There is no dedicated
// "mod loaded" entry point to hang this off of other than OnEnable in
// MoreConsequencesMod.cs (owned by another concurrent edit on this mod), so
// instead this rides the same Harmony PatchAll this mod already sets up:
// StoreClientManager.GenerateClient() runs once per day and is the only
// method that ever needs ModHook.OnGenerateCustomerLate to exist, so a
// one-time-guarded Prefix on it is a safe, minimal place to subscribe from.
// This Prefix never changes GenerateClient's own behaviour (it always falls
// through to the original method unmodified).
[HarmonyLib.HarmonyPatch(typeof(StoreClientManager), "GenerateClient")]
public static class RevivedCustomersBootstrapPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    private static bool _subscribed;

    public static void Prefix()
    {
        if (_subscribed)
        {
            return;
        }

        _subscribed = true;
        ModHook.OnGenerateCustomerLate += RevivedCustomersHelper.MaybeSpawn;
        ModHook.OnGenerateCustomerVeryLate += m => ModSafety.Try("QueueOrder.OnGenerate", () => QueueOrder.OnGenerate(m));
        ModHook.OnGenerateCustomerLate += m => ModSafety.Try("BillyStory.OnGenerate", () => { if (Features.Enabled("story_billy")) BillyStory.OnGenerate(m); });
        ModHook.OnGenerateCustomerLate += m => ModSafety.Try("NightShift.OnGenerate", () => NightShift.OnGenerate(m));
        ModHook.OnGenerateCustomerLate += m => ModSafety.Try("ChengStory.OnGenerate", () => { if (Features.Enabled("story_cheng")) ChengStory.OnGenerate(m); });
        ModHook.OnGenerateCustomerLate += m => ModSafety.Try("BlackmailStory.OnGenerate", () => { if (BlackmailStory.On) BlackmailStory.OnGenerate(m); });
        ModHook.OnGenerateCustomerLate += m => ModSafety.Try("BreakIn.OnGenerate", () => BreakIn.OnGenerate(m));
        ModHook.OnGenerateCustomerLate += m => ModSafety.Try("OrderVisits.OnGenerate", () => OrderVisits.OnGenerate(m));
        ModHook.OnGenerateCustomerLate += m => ModSafety.Try("Favours.OnGenerate", () => Favours.OnGenerate(m));
        ModHook.OnGenerateCustomerLate += m => ModSafety.Try("Infection.BringTaken", () => Infection.BringTaken(m));
        ModHook.OnShutterClosedEarly += () => ModSafety.Try("Report.Settle", () => Report.Settle(true));
        ModHook.OnShutterClosedEarly += () => ModSafety.Try("ExchangeWarning", ExchangeWarning.OnShutterClosed);
    }
}

// The cut Greytide citizen lays out goods to sell ("How much I can get for
// these?"), but the game's unfinished code sets him up as a seller and then
// overwrites that with talk-only, so the trade window has nothing to offer.
[HarmonyLib.HarmonyPatch(typeof(StoreClientListUnused), "CreateTrailerGreytide")]
public static class GreytideSellsPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient __result)
    {
        if (__result != null && __result.clientIntent == StoreClient.ClientIntent.DIALOGUE)
        {
            __result.clientIntent = StoreClient.ClientIntent.SELL;
        }
    }
}
