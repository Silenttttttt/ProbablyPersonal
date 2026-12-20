using System;

// Calling Security on an aug.
//
// In the game it never works: Security arrives, "the Aug is gone again", the
// aug counts as walking out (aug presence up), and the mentor warns you off it
// from the start ("they got access to Security's communications"). With the
// mod's takeovers walking in every day, and the shotgun sometimes confiscated,
// that left no way to deal with one. Now the shotgun is still best (full
// presence drop, the bounty), but Security works: they usually catch it
// (presence drops by half of a kill, no bounty, and they bill you for the
// call-out); sometimes it gets away before they arrive, as in the game.
public static class AugReport
{
    public const int CatchPercent = 75;
    public const int CallOutFee = 40;
    private static readonly Random Rng = ModRandom.New();

    public static StoreClient Client;
    public static bool Caught;

    public static bool On { get { return Features.Enabled("aug_report"); } }

    public static void OnReport(StoreClient c)
    {
        Client = null;
        if (!On || c == null || !c.isAug || !c.CanReport())
        {
            return;
        }

        Client = c;
        Caught = Rng.Next(100) < AugUpgrades.CatchPercent(CatchPercent);
    }

    public static bool Mine(StoreClient c)
    {
        return Client != null && (c == null || c == Client);
    }

    // The aug is taken away: no "left alive", half a kill's drop instead.
    public static bool SkipLeftAlive()
    {
        PlayerStore s = PlayerStore.Instance;
        StoreClient c = s != null && s.currentClientInstance != null ? s.currentClientInstance.GetClientBlueprint() : null;
        if (!Mine(c) || !Caught)
        {
            return false;
        }

        s.augPresence = Math.Max(0, s.augPresence - Math.Max(1, Difficulty.Rules.augKillPresenceDrop / 2));
        return true;
    }

    public static Dialogue Scene()
    {
        bool caught = Caught;
        Client = null;
        Dialogue d = new Dialogue();
        const string sec = "SEC";
        Dialogue last;
        if (caught)
        {
            last = d.SetText(sec, Tr.T("Got it. Took three of us to hold it down.")).NextDialogue()
                .SetText(sec, Tr.T("Next time use the shotgun. We're stretched thin, and these things don't wait for us.")).NextDialogue()
                .SetText(sec, (AugUpgrades.CallOutFee(CallOutFee) > 0 ? string.Format(Tr.T("The call-out goes on your account: {0}₵."), CallOutFee) : Tr.T("Wild's line got us here fast. No charge for the call-out.")));
        }
        else
        {
            last = d.SetText(sec, Tr.T("Damn it. It was gone before we got here.")).NextDialogue()
                .SetText(sec, Tr.T("We're too slow for these things. If you've got the shotgun, use it."));
        }

        last.SetEndAction(() =>
        {
            ModSafety.Try("AugReport.Leave", () =>
            {
                if (caught)
                {
                    bool billed = AugUpgrades.CallOutFee(CallOutFee) > 0;
                    PlayerStore.Instance.ModCash(-AugUpgrades.CallOutFee(CallOutFee));
                    RunTally.Inc("aug_report_caught");
                    Notice.Log(billed ? Tr.T("Security took an aug away from your counter and billed you for the call-out.") : Tr.T("Security took an aug away from your counter. Wild's line meant no call-out fee."), Notice.Good);
                    News.Add(Tr.T("Security takes aug at corridor shop"), billed
                        ? Tr.T("Officers answering a shopkeeper's call restrained an aug at a Lower Levels counter. \"Call us,\" a spokesperson said. \"We'll come.\" The shop was billed for the call-out.")
                        : Tr.T("Officers answering a shopkeeper's call restrained an aug at a Lower Levels counter. \"Call us,\" a spokesperson said. \"We'll come.\""), 2);
                }
                else
                {
                    RunTally.Inc("aug_report_escaped");
                    Notice.Log(Tr.T("The aug you reported got away before Security arrived."), Notice.Bad);
                }
            });
            StoreUIManager.Instance.StartLeaveSec();
            PlayerStore.Instance.isClientBeingArrested = false;
        });
        return d;
    }

    // The mentor's warning, for the mod's augs.
    public static void Mentor(Dialogue head)
    {
        string old = LocHelper.GetLocalizedDialogue("dialog_mentor_shotgun_10");
        Dialogue d = head;
        int guard = 0;
        while (d != null && guard++ < 30)
        {
            if (!string.IsNullOrEmpty(old) && d.plainText == old)
            {
                d.SetText(d.title, Tr.T("If you can't use the gun, call Security. They'll come, but they're slow: some Augs get away before they arrive, and they bill you for the trouble."));
                return;
            }

            d = d.nextDialogue;
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "OnCustomerReported")]
public static class AugReportPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(PlayerStore __instance)
    {
        ModSafety.Try("AugReportPatch.Prefix", () => AugReport.OnReport(__instance.currentClientInstance != null ? __instance.currentClientInstance.GetClientBlueprint() : null));
    }
}

[HarmonyLib.HarmonyPatch(typeof(AugHelper), "OnAugLeftAlive")]
public static class AugReportLeftPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix()
    {
        return !ModSafety.TryGet("AugReportLeftPatch.Prefix", AugReport.SkipLeftAlive, false);
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientDialogList), "SecAugDialog")]
public static class AugReportScenePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ref Dialogue __result)
    {
        if (AugReport.Client == null)
        {
            return;
        }

        Dialogue mine = null;
        ModSafety.Try("AugReportScenePatch.Postfix", () => mine = AugReport.Scene());
        if (mine != null)
        {
            __result = mine;
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientDialogList), "MentorShotgunDialog")]
public static class AugReportMentorPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(Dialogue __result)
    {
        ModSafety.Try("AugReportMentorPatch.Postfix", () => { if (AugReport.On) AugReport.Mentor(__result); });
    }
}
