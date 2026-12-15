using System;

// ---------------------------------------------------------------------------
// Caught lying at the counter (1.0.67).
//
// Vanilla: a customer who catches a false label (water tested below its label,
// rust, freshness: NegociationHelper.OnFeatureExposed, -1) or a scam the item
// gives away (StoreClient.ClientExposeFeature, -4) costs reputation with that
// customer's whole faction and shows the "You lost reputation with..." toast,
// whoever it was.
//
// Now, when the customer is a person the mod tracks, it's between you and
// them: they trust you less and remember it. A second lie caught (or one
// caught by someone who already holds a grudge, or by a sharp one) turns
// into a grudge, and then they tell people: only then does the faction lose
// what the game would have taken, named after them. Untracked customers
// (tourists, story visitors) and augs keep the game's behaviour.
// ---------------------------------------------------------------------------
public static class CaughtLying
{
    // Set while ClientExposeFeature runs for a tracked person: the game's own
    // faction loss inside it is skipped (the toast with it).
    [ThreadStatic] private static string skipFaction;

    public static bool Tracked(StoreClient c, out Person p)
    {
        p = null;
        if (c == null || c.isAug || !Features.Enabled("caught_lying"))
        {
            return false;
        }

        p = People.Of(c);
        return p != null && p.Fate == 0;
    }

    public static void Caught(StoreClient c, Person p, int factionLoss)
    {
        bool hadGrudge = p.Grudge;
        p.CaughtLying++;
        People.AddTrust(p, -1.5);

        bool turns = hadGrudge || p.CaughtLying >= 2 || p.Trait == "sharp";
        if (!turns)
        {
            Notice.Log(p.Name + Pron.Fill(p, Tr.T(" caught the false label. {They} trust{s} you less, and {they}'ll remember it.")), Notice.Bad);
            return;
        }

        if (!hadGrudge)
        {
            People.Hate(p, Tr.T("you lied to them about what they were buying"));
        }

        string faction = c.clientFaction;
        if (!string.IsNullOrEmpty(faction) && factionLoss > 0)
        {
            Rep.Mod(faction, -factionLoss);
        }

        News.Add(Tr.T("Corridor shop's labels questioned"), p.Name + Tr.T(" says a Lower Levels shop sold goods that weren't what the label said. \"Check everything you buy there,\" the customer warns."), 2);
        Notice.Log(p.Name + Pron.Fill(p, Tr.T(" caught you lying about what you sold {them}")) + (p.CaughtLying > 1 ? Tr.T(" again") : "") + Pron.Fill(p, Tr.T(". {They} hold{s} a grudge now and {are} telling people. ")) + People.RepName(faction) + Tr.T(" reputation -") + factionLoss + ".", Notice.Bad);
    }

    public static bool BeginExpose(StoreClient c)
    {
        Person p;
        if (!Tracked(c, out p))
        {
            return false;
        }

        skipFaction = c.clientFaction;
        return true;
    }

    public static void EndExpose()
    {
        skipFaction = null;
    }

    public static bool SkipRep(string faction, int value)
    {
        return skipFaction != null && value < 0 && faction == skipFaction;
    }
}

// Water strip / flashlight, rust, freshness: the customer calls out the label.
// The game's method still runs (its sound); only its faction loss is skipped.
[HarmonyLib.HarmonyPatch(typeof(NegociationHelper), "OnFeatureExposed")]
public static class CaughtLyingLabelPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(StoreClient storeClient, out bool __state)
    {
        __state = ModSafety.TryGet("CaughtLyingLabelPatch.Prefix", () => CaughtLying.BeginExpose(storeClient), false);
    }

    public static void Postfix(StoreClient storeClient, bool __state)
    {
        if (!__state)
        {
            return;
        }

        ModSafety.Try("CaughtLyingLabelPatch.Postfix", () =>
        {
            CaughtLying.EndExpose();
            Person p = People.Of(storeClient);
            if (p != null)
            {
                CaughtLying.Caught(storeClient, p, 1);
            }
        });
    }

    public static Exception Finalizer(Exception __exception)
    {
        CaughtLying.EndExpose();
        return __exception;
    }
}

// A scam the customer spots on the item itself.
[HarmonyLib.HarmonyPatch(typeof(StoreClient), "ClientExposeFeature")]
public static class CaughtLyingExposePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    [HarmonyLib.HarmonyPriority(HarmonyLib.Priority.Low)]
    public static void Prefix(StoreClient __instance, GameItem gameItem, bool __runOriginal, out bool __state)
    {
        bool begun = false;
        if (!__runOriginal)
        {
            __state = false;
            return;
        }

        ModSafety.Try("CaughtLyingExposePatch.Prefix", () =>
        {
            if (gameItem == null || gameItem.itemFeatures == null)
            {
                return;
            }

            bool any = false;
            foreach (ItemFeature f in gameItem.itemFeatures)
            {
                if (__instance.CanClientExposeThisFeature(f))
                {
                    any = true;
                    break;
                }
            }

            begun = any && CaughtLying.BeginExpose(__instance);
        });
        __state = begun;
    }

    public static void Postfix(StoreClient __instance, bool __state)
    {
        if (!__state)
        {
            return;
        }

        ModSafety.Try("CaughtLyingExposePatch.Postfix", () =>
        {
            CaughtLying.EndExpose();
            Person p = People.Of(__instance);
            if (p != null)
            {
                CaughtLying.Caught(__instance, p, 4);
            }
        });
    }

    public static Exception Finalizer(Exception __exception)
    {
        CaughtLying.EndExpose();
        return __exception;
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreReputation), "ModReputation", new Type[] { typeof(string), typeof(int), typeof(bool) })]
public static class CaughtLyingRepPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(string factionId, int value)
    {
        return !CaughtLying.SkipRep(factionId, value);
    }
}
