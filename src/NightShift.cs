using System;

// The night shift. Three Security faces the game never connected: the
// off-duty officer who drops by for snacks or beer, Leroy in his too-big fake
// uniform, and Billy. Here they are one shift:
//   - the off-duty officer is one man, Sergeant Dale Mercer, Billy's shift
//     boss. "Everyone on the night shift takes a little" was his line, and he
//     talks about Billy (and his own part in it) as the story goes.
//   - when Security asks about the Medbay theft, you can point at him instead.
//   - Leroy's uniform is Billy's: fired, Billy sold it for food; otherwise one
//     went missing from the night-shift lockers.
public static class NightShift
{
    public const string SargeName = "Sgt. Dale Mercer";

    private static BillyState S { get { return BillyStory.S; } }

    // The off-duty officer, always the same man.
    public static void DressSarge(StoreClient c)
    {
        if (c == null || S.SargeGone)
        {
            return;
        }

        if (string.IsNullOrEmpty(S.SargeFace) || !global::Faces.Exists(S.SargeFace))
        {
            S.SargeFace = c.spriteName;
        }

        c.spriteName = S.SargeFace;
        string was = c.displayName;
        c.displayName = SargeName;
        foreach (Dialogue chain in new[] { c.mainDialogue, c.acceptDealDialogue, c.allDoneDialogue, c.placeRightItemWhenSellingToDialogue })
        {
            int steps = 0;
            for (Dialogue node = chain; node != null && steps++ < 30; node = node.nextDialogue)
            {
                if (node.title == was)
                {
                    node.title = SargeName;
                }
            }
        }
        People.Adopt(c, "o:sarge", SargeName, "official");
        S.SargeMet = true;

        string line = Line();
        if (string.IsNullOrEmpty(line) || c.mainDialogue == null)
        {
            return;
        }

        // After his first line ("Hey, got any beer?").
        Dialogue first = c.mainDialogue;
        Dialogue d = new Dialogue();
        d.SetText(c.displayName, line);
        d.nextDialogue = first.nextDialogue;
        first.nextDialogue = d;
    }

    private static string Line()
    {
        Person billy = BillyStory.Him();
        if (billy != null && billy.Fate == People.Dead)
        {
            return Tr.T("That old man they found in the Deck 4 vents. He came asking about the night shift once. No reference, so we turned him away.");
        }

        switch (S.Stage)
        {
            case BillyStory.StageHungry:
            case BillyStory.StageAsk:
                return Tr.T("Night shift's short three men. They'll take anyone with a reference these days.");
            case BillyStory.StageDrifter:
            case BillyStory.StageDrifterEnd:
                return Tr.T("Some old guy came asking about the night shift. No reference, so, no. Rules are rules.");
            case BillyStory.StageScav:
                return Tr.T("That old guy we turned down? Running the vents with a scav crew now. Probably pays better than we do.");
            case BillyStory.StageJob:
                return S.Reference == 1 ? Tr.T("Got a new old guy on my shift. Billy. Says you vouched for him. Brave of you.") : Tr.T("Got a new old guy on my shift. Billy. Stands by the Medbay doors like they're his.");
            case BillyStory.StageBonus:
            case BillyStory.StageOfficer:
                return Tr.T("If anyone asks, I never told the new guy \"everyone on the night shift takes a little\". Deal? And somebody's been in the locker room. A uniform's gone missing.");
            case BillyStory.StageResolve:
                return Tr.T("They're asking questions about the Medbay. Whole shift is sweating.");
            case BillyStory.StageAfter:
            case BillyStory.StageFriend:
            case BillyStory.StageDone:
                if (S.Named) return Tr.T("You gave them Billy's name. The night shift remembers who talks.");
                if (S.Caught) return S.UniformSold
                    ? Tr.T("Billy took the fall. Alone. Funny how that works. Heard he sold his uniform, too. Some kid's wearing it doing \"inspections\".")
                    : Tr.T("Billy took the fall. Alone. Funny how that works.");
                return Tr.T("Billy says you're good people. Next round's on him.");
            default:
                return null;
        }
    }

    // A third answer for the officer, once you know where the line came from.
    public static bool CanBlame { get { return S.SargeMet && S.HeardTakes && !S.SargeGone; } }

    public static void OnBlamed()
    {
        S.BlamedSarge = true;
        Notice.Log(Tr.T("You told Security the sergeant on the night shift tells new guards everyone takes a little."), Notice.Neutral);
    }

    // The day after: Mercer pays for it, Billy keeps the job on probation.
    public static void ResolveBlame()
    {
        S.SargeGone = true;
        Rep.Mod(StoreClient.FACTION_SECURITY, 1);
        News.Add(Tr.T("Night-shift sergeant demoted over Medbay theft"), Tr.T("A Security sergeant has lost his stripes and been moved to dock patrol after an inquiry into thefts from the Upper Levels Medbay found he \"encouraged a culture of small liberties\" on his shift. The guard on duty keeps his post, on probation."), 3);
        Notice.Log(Tr.T("Sergeant Mercer was demoted and sent to dock patrol. Billy kept his job, on probation."), Notice.Neutral);
    }

    // Leroy, the fake inspector: his uniform is Billy's.
    public static void DressLeroy(StoreClient c)
    {
        if (c == null || !S.UniformSold || c.customOnArrestDialogue == null)
        {
            return;
        }

        if (c.mainDialogue != null)
        {
            Dialogue first = new Dialogue();
            first.SetText("CLIENT", Tr.T("Don't mind the fit. The uniform's... new issue. A bit roomy."));
            first.nextDialogue = c.mainDialogue;
            c.mainDialogue = first;
        }

        Dialogue last = c.customOnArrestDialogue;
        int guard = 0;
        while (last.nextDialogue != null && guard++ < 20)
        {
            last = last.nextDialogue;
        }

        Action end = last.endAction;
        last.endAction = null;
        last.NextDialogue().SetText("CLIENT", Tr.T("Some old guy named Billy sold it to me! Fifty credits and a hot meal, I swear!"))
            .NextDialogue().SetText("SEC", Tr.T("Billy. Of course it was."))
            .SetEndAction(end);
    }
}

[HarmonyLib.HarmonyPatch]
public static class NightShiftSargePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        yield return HarmonyLib.AccessTools.Method(typeof(StoreClientListStory), "CreateOffDutyOfficerBeer");
        System.Reflection.MethodBase treat = HarmonyLib.AccessTools.Method(typeof(StoreClientListStory), "CreateOffDutyOfficier");
        if (treat != null)
        {
            yield return treat;
        }
    }

    public static void Postfix(StoreClient __result)
    {
        ModSafety.Try("NightShiftSargePatch", () => NightShift.DressSarge(__result));
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientListWanted), "CreateWanted9")]
public static class NightShiftLeroyPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient __result)
    {
        ModSafety.Try("NightShiftLeroyPatch", () => NightShift.DressLeroy(__result));
    }
}
