using System;
using System.Collections.Generic;
using System.Reflection;

// The Appraiser Board does not wait forever.
//
// Vanilla: "Ask them to come back later" sends the board member away for a
// week, as often as you like, at no cost. Here every "later" has a price:
//   - the entry fee (or the promotion fee) goes up 25% each time you put her off
//   - on the third visit she says it is the last time she comes down about it
//   - put her off again and the Board stops asking: no seat (or no promotion)
public static class BoardPatience
{
    public const int Limit = 3;

    public static int FeePercent(bool promotion)
    {
        return 100 + 25 * (promotion ? Clerk.State.PromoPostponed : Clerk.State.Postponed);
    }

    private static Dialogue ChoiceNode(StoreClient c)
    {
        Dialogue d = c.mainDialogue;
        int guard = 0;
        while (d != null && (d.choices == null || d.choices.Count == 0) && guard++ < 40)
        {
            d = d.nextDialogue;
        }

        return d;
    }

    // Before her question: on the last visit she says so, and her answer to
    // "come back later" becomes a goodbye.
    public static void OnCreated(StoreClient c, bool promotion)
    {
        if (c == null || c.mainDialogue == null)
        {
            return;
        }

        int put = promotion ? Clerk.State.PromoPostponed : Clerk.State.Postponed;
        if (put <= 0)
        {
            return;
        }

        Dialogue ask = ChoiceNode(c);
        if (ask == null)
        {
            return;
        }

        // The line just before the choices.
        Dialogue before = c.mainDialogue;
        int guard = 0;
        while (before.nextDialogue != null && before.nextDialogue != ask && guard++ < 40)
        {
            before = before.nextDialogue;
        }

        if (before.nextDialogue != ask)
        {
            return;
        }

        var said = new List<string>();
        said.Add(put == 1
            ? (promotion ? Tr.T("The fee has gone up since last time. The Board does not like being kept waiting.") : Tr.T("The fee has gone up since last time. Seats on the Board do not get cheaper while you think."))
            : (promotion ? Tr.T("The fee went up again. And this is the last time I bring it up.") : Tr.T("The fee went up again. And this is the last time I come down here about it.")));

        Action end = before.endAction;
        float delay = before.endActionDelay;
        before.endAction = null;
        foreach (string line in said)
        {
            Dialogue d = new Dialogue();
            d.SetText(c.displayName, line);
            d.nextDialogue = before.nextDialogue;
            before.nextDialogue = d;
            before = d;
        }

        before.endAction = end;
        before.endActionDelay = delay;

        if (put >= Limit - 1 && ask.choices.Count > 1)
        {
            Dialogue later = ask.choices[1].Item2;
            Dialogue reply = later == null ? null : later.nextDialogue;
            if (reply != null)
            {
                reply.SetText("CLIENT", promotion ? Tr.T("Then you will stay where you are. The Board will not ask again.") : Tr.T("Then don't expect me back. The Board has other shops to choose from."));
            }
        }
    }

    // "Later" on joining: the game queues her a week out.
    public static bool OnQueued(string id)
    {
        if (id != "appraisalBoardIntro2")
        {
            return true;
        }

        Clerk.State.Postponed++;
        if (Clerk.State.Postponed < Limit)
        {
            Notice.Log(Clerk.Name + (Clerk.State.Postponed == Limit - 1
                ? Tr.T(" will come back about the Appraiser Board one last time, and the entry fee has gone up again.")
                : Tr.T(" will come back about the Appraiser Board in a week. Every time you put her off, the entry fee goes up.")), Notice.Neutral);
            return true;
        }

        Notice.Log(Clerk.Name + Tr.T(" will not come back about the Appraiser Board. You kept her waiting too long."), Notice.Bad);
        return false;
    }

    public static void OnPromotionPostponed()
    {
        Clerk.State.PromoPostponed++;
        if (Clerk.State.PromoPostponed < Limit)
        {
            Notice.Log(Clerk.State.PromoPostponed == Limit - 1
                ? Tr.T("The Appraiser Board will ask about your promotion one last time, for a higher fee.")
                : Tr.T("The Appraiser Board will ask again next week. Every time you put them off, the promotion fee goes up."), Notice.Neutral);
            return;
        }

        AppraisalRankHelper.DeclinePromotionForGood();
        Notice.Log(Tr.T("The Appraiser Board has stopped offering you a promotion. You kept them waiting too long."), Notice.Bad);
    }
}

[HarmonyLib.HarmonyPatch]
[HarmonyLib.HarmonyPriority(HarmonyLib.Priority.Low)]
public static class BoardPatienceDialoguePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static IEnumerable<MethodBase> TargetMethods()
    {
        yield return HarmonyLib.AccessTools.Method(typeof(StoreClientListStory), "CreateStoryAppraisalBoard2");
        yield return HarmonyLib.AccessTools.Method(typeof(StoreClientListAppraisal), "CreatePromotionOffer");
    }

    public static void Postfix(StoreClient __result, MethodBase __originalMethod)
    {
        ModSafety.Try("BoardPatienceDialoguePatch", () => BoardPatience.OnCreated(__result, __originalMethod.Name == "CreatePromotionOffer"));
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "QueueFuturClient")]
public static class BoardPatienceQueuePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(string storeClientId)
    {
        bool go = true;
        ModSafety.Try("BoardPatienceQueuePatch", () => go = BoardPatience.OnQueued(storeClientId));
        return go;
    }
}

[HarmonyLib.HarmonyPatch(typeof(AppraisalRankHelper), "DeclinePromotionForNow")]
public static class BoardPatiencePromoLaterPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("BoardPatiencePromoLaterPatch", BoardPatience.OnPromotionPostponed);
    }
}

[HarmonyLib.HarmonyPatch(typeof(AppraisalRankHelper), "Promote")]
public static class BoardPatiencePromotedPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        Clerk.State.PromoPostponed = 0;
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "GetAppraisalJoinCost")]
public static class BoardPatienceJoinFeePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(PlayerStore __instance, ref int __result)
    {
        if (!__instance.isAppraisalIntroduced && Clerk.State.Postponed > 0)
        {
            __result = __result * BoardPatience.FeePercent(false) / 100;
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(AppraisalRankHelper), "GetPromotionCost")]
public static class BoardPatiencePromoFeePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ref int __result)
    {
        if (Clerk.State.PromoPostponed > 0)
        {
            __result = __result * BoardPatience.FeePercent(true) / 100;
        }
    }
}
