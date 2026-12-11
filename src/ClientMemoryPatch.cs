using System.Collections.Generic;
using HarmonyLib;

// Feature 5: Per-character memory.
//
// StoreClient.identifier (public string, confirmed) is the real unique id the
// game itself keys off of elsewhere (e.g. PlayerStore.IsPlayerOwnThisItem,
// ChemicalFeedbackHelper.CancelFeedbackForShotClient(string identifier) called
// right from StoreUIManager.Shoot()). Honesty note on fidelity: for named /
// wanted clients `identifier` is a genuinely unique per-individual id (e.g.
// "wanted9"), but for ordinary walk-in customers it is the *blueprint/template*
// id shared by every spawned instance of that customer type (confirmed via
// StoreClientListDict.CreateStoreClient(string) being called with the same
// showcase-prediction template id, e.g. "scavGenericFoodSeller", in
// StoreClientManager.HandleNormalClient).
// So this feature's "memory" is genuinely per-individual for named characters,
// and per-customer-archetype for generic ones - that's the real fidelity the
// game's own data model supports, not an approximation invented here.
//
// Why not HandleNormalClient: StoreClientManager.HandleNormalClient()
// was confirmed to take NO parameters - it's a
// batch "queue today's new walk-in clients" method, not a per-client handler,
// so it can't be the right place to branch on one client's memory. The real
// per-client registration point is StoreClientManager.AddClient(StoreClient)
// (public instance, called once per client from inside HandleNormalClient's
// own loops) - that's what's patched below instead.
//
// Outcome recording:
//  - "shot": wired directly from ViolenceConsequencesPatch.cs (feature 1),
//    which already has a confirmed, correct hook on StoreUIManager.Shoot() /
//    ShootSurvivor(StoreClient).
//  - "scammed" / "shortchanged" specifically: searched extensively
// and found no dedicated
//    "scam"/"shortchange" outcome method for the generic trade flow - the
//    closest real hook is StoreReputation.OnItemTraded(string factionId,
//    int value, int originalValue, StoreClient storeClient, bool isPlayerSold,
//    GameItem gameItem) (public static), but by the
//    time Harmony's Postfix sees it, `value` has already been rewritten
//    in-place by the original method into a reputation-delta figure (via
//    several multiplier passes), not a raw price - there's no reliable signal
//    left to classify "scammed" vs "fair" from this hook alone. Rather than
//    guess at a fairness heuristic, this is scoped honestly: any trade that
//    reaches OnItemTraded for a given client is treated as a (mildly) positive
//    interaction signal (a completed voluntary trade), balanced against the
//    much heavier "shot" signal. "Shortchanged"/"treated well" as literally
//    described are NOT separately implemented - flagged here rather than faked.
//
// Per-spawn identity for generic customers is not available:
// StoreClientInstance has
// exactly TWO fields: `gridInv` (a fixed 10x10 GameGridInventory, same for
// every instance) and `storeClient` (the shared blueprint reference itself) -
// no GUID, no spawn index, no spawn-day/slot combo, nothing unique per
// instance at all. StoreClient's own ~140 fields have nothing like a
// per-spawn stamp (a visit counter, a creation timestamp) set uniquely per
// `new StoreClient()` call either; `identifier` is the only id-shaped
// field and it is the shared blueprint string this whole feature is already
// keyed on. StoreClientManager's own bookkeeping dictionaries
// (clientTracker/permanentClientTracker/uniqueClientTracker, all
// Dictionary<string,int32>) looked promising by
// name but are ALL keyed by that same shared `identifier` string too (they
// track things like "days since an identifier last appeared" for spawn
// cooldowns, e.g. ShowcaseHelper.GetDiscerningShopperCooldownLeft() reading
// clientTracker["ulDiscerningShopper"]) - not a new, orthogonal per-spawn axis
// that could be combined with it. Conclusion: there is no field anywhere in
// the real, shipped data that a mod could read, at either the shot/traded
// recording points or the AddClient bias-application point, to distinguish
// two different in-game "people" who happen to share a generic blueprint id -
// the fidelity limit documented below is real and not fixable from outside
// without inventing synthetic state that wouldn't correspond to anything the
// game itself tracks. (Note: StoreClientListUnused's recurring named
// characters like "Billy" - see RevivedCustomersPatch.cs - actually want the
// OPPOSITE of a uniquifying key: they're designed to be recognized as the
// same person across multiple visits via their shared identifier, which this
// feature already gets right for them.)
public sealed class ClientMemoryRecord
{
    public int ShotCount;
    public int GoodTradeCount;
}

public static class ClientMemoryStore
{
    public static readonly Dictionary<string, ClientMemoryRecord> Memory = new Dictionary<string, ClientMemoryRecord>();

    private static ClientMemoryRecord GetOrCreate(string id)
    {
        ClientMemoryRecord record;
        if (!Memory.TryGetValue(id, out record))
        {
            record = new ClientMemoryRecord();
            Memory[id] = record;
        }
        return record;
    }

    public static void RecordShot(string id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return;
        }
        GetOrCreate(id).ShotCount++;
    }

    public static void RecordGoodTrade(string id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return;
        }
        GetOrCreate(id).GoodTradeCount++;
    }

    public static bool TryGet(string id, out ClientMemoryRecord record)
    {
        record = null;
        return !string.IsNullOrEmpty(id) && Memory.TryGetValue(id, out record);
    }
}

// Harm-reduction pass: both Prefixes below route their logic through
// ModSafety.Try (see ModSafeExec.cs).
[HarmonyLib.HarmonyPatch(typeof(StoreReputation), "OnItemTraded")]
public static class ClientMemoryTradePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, object> Counted =
        new System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, object>();

    public static void Prefix(StoreClient storeClient)
    {
        ModSafety.Try("ClientMemoryTradePatch.Prefix", () =>
        {
            // Prefix (not Postfix): captures the client reference before the
            // original method's own `starg` rewrites its numeric parameters -
            // storeClient itself isn't reassigned by the original body, but
            // reading it here keeps this patch independent of that mutation.
            // One good trade per visit, not per item sold.
            object seen;
            if (storeClient != null && !Counted.TryGetValue(storeClient, out seen))
            {
                Counted.Add(storeClient, new object());
                ClientMemoryStore.RecordGoodTrade(storeClient.identifier);
            }
        });
    }
}

// Fairness pass: this used to only ever penalize (ShotCount), while
// GoodTradeCount was tracked and never read anywhere - dead data, and a
// one-sided "memory" that only ever punished. Repeat good customers
// (GoodTradeCount > 0, ShotCount == 0 - the two are treated as mutually
// exclusive) now get a small, reciprocal, positive bias instead.
//
// Tuning reasoning for the positive side (GoodTradeBonusCap /
// GoodTradeBonusHalfLife below): the penalty formula is a blunt linear
// ramp (-25% per shot, floor at -90%) because being shot is a severe,
// rare, deliberate player action - a steep, fast-escalating punishment is
// appropriate. A good trade is the ordinary, frequent, low-effort outcome
// of just buying something, so rewarding it with the same magnitude/shape
// would be unbalanced (a loyal regular could trivially end up getting
// better treatment than the base economy intends, just by shopping a lot).
// Instead the bonus uses a bounded, diminishing-returns (hyperbolic
// saturation) curve: bonus = Cap * GoodTradeCount / (GoodTradeCount +
// HalfLife). At GoodTradeCount == HalfLife (6 good trades) the bonus is
// exactly half of Cap; it then keeps climbing but ever more slowly, and
// mathematically never exceeds Cap even in the limit as GoodTradeCount ->
// infinity. With Cap = 0.20 and HalfLife = 6: 1 good trade -> +2.9%
// (multiplier 1.029), 3 -> +6.7%, 6 -> +10%, 12 -> +13.3%, 30 -> +16.7%,
// asymptotically approaching +20% and never crossing it. That ceiling
// (+20%) is deliberately far gentler than the penalty side's worst case
// (-90% at 4+ shots, -75% at just 3) - loyalty is meant to feel nice, not
// to let the player trivially out-earn the base economy by camping one
// generous customer archetype.
[HarmonyLib.HarmonyPatch(typeof(StoreClientManager), "AddClient")]
public static class ClientMemoryBiasPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    private const double GoodTradeBonusCap = 0.20;
    private const double GoodTradeBonusHalfLife = 6.0;

    public static void Prefix(StoreClient storeClient)
    {
        ModSafety.Try("ClientMemoryBiasPatch.Prefix", () => ApplyBias(storeClient));
    }

    private static void ApplyBias(StoreClient client)
    {
        // A known person is judged on what they remember themselves (People),
        // not on what their whole kind remembers.
        if (client == null || string.IsNullOrEmpty(client.identifier) || People.Of(client) != null)
        {
            return;
        }

        ClientMemoryRecord record;
        if (!ClientMemoryStore.TryGet(client.identifier, out record))
        {
            return;
        }

        if (record.ShotCount > 0)
        {
            // Bad memory: this customer archetype remembers getting shot at
            // this store. Bias their trade trust downward using the exact
            // per-client override fields the base game's own
            // StoreClient.GetTradeRepMultiplier (
            // call site) already reads, rather than adding new fields to a
            // shipped, compiled type.
            double penalizedMultiplier = 1.0 - (0.25 * record.ShotCount);
            if (penalizedMultiplier < 0.1)
            {
                penalizedMultiplier = 0.1;
            }

            ApplyOverride(client, penalizedMultiplier);
            return;
        }

        if (record.GoodTradeCount > 0)
        {
            double bonus = GoodTradeBonusCap * record.GoodTradeCount / (record.GoodTradeCount + GoodTradeBonusHalfLife);
            double bonusMultiplier = 1.0 + bonus;
            if (bonusMultiplier > 1.0 + GoodTradeBonusCap)
            {
                bonusMultiplier = 1.0 + GoodTradeBonusCap;
            }

            ApplyOverride(client, bonusMultiplier);
        }
    }

    private static void ApplyOverride(StoreClient client, double multiplier)
    {
        if (!client.sellTradeRepMultiplierOverride.HasValue)
        {
            client.sellTradeRepMultiplierOverride = multiplier;
        }
        if (!client.buyTradeRepMultiplierOverride.HasValue)
        {
            client.buyTradeRepMultiplierOverride = multiplier;
        }
    }
}
