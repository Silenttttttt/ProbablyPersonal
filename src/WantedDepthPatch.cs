using System.Collections.Generic;
using HarmonyLib;

// Feature 6: Wanted-roster depth for the thin bounty characters.
//
// Inventory (built by grepping StoreClientListWanted's real IL body,
//and its real static registry/poster-id
// set in its .cctor,the 9 identifiers
// "wanted1".."wanted9" are the complete, real roster; there is no wanted10+):
//
//   wanted1  James Bailey     (FACTION_LOWER_LEVEL) - intro (3 lines) +
//            a full "wanted1_return" revisit (3 lines) + arrest dialogue
//            (3 lines, via SetBaileyArrestDialogue). Day-state branch, no
//            deeper hook. THIN-MEDIUM.
//   wanted2  "The Butcher"    (FACTION_LOWER_LEVEL) - intro(3)+return(1)+
//            a found note (CreateButcherNote, 3 lore paragraphs)+a whole
//            separate side-NPC offer (CreateSawyerButcherOffer, "Sawyer",
//            4 lines)+arrest(2). MEDIUM - has a side-NPC and lore note.
//            SKIPPED (already textured).
//   wanted3  Arthur Lafleur   (FACTION_REVOLUTION) - intro only (2 lines,
//            dialog_wanted3_1/2), NO return visit, and - confirmed by
//            reading CreateWanted3's full IL body - NO customOnArrestDialogue
//            is ever set (the field it would warm is left null). THINNEST
//            real roster entry. DEEPENED.
//   wanted4  Odin             (FACTION_REVOLUTION) - intro(8 lines)+arrest(2)
//            +a whole separate "wanted4Normal" variant(3+arrest 2). 15 real
//            lines total. DEEP. SKIPPED.
//   wanted5  Lou              (FACTION_BLACK_MARKET) - the SerpicoStoryline
//            (confirmed real class name via DumpingGroundLocation::Arrive/
//            Leave/Tick calling SerpicoStoryline::OnArriveDumpingGround/
//            OnLeaveDumpingGround/TickDumpingGround,
//            10418) plus CreateWanted5/5Morning/LouBombVisit/BoxDrop/
//            BoxCollect/BoxOutcome/Gift/Disguise/DemandCollect - dozens of
//            real lines across many branches. DEEPEST. SKIPPED per brief.
//   wanted6  Li Bei Wen       (FACTION_LOWER_LEVEL) - intro(8)+arrest(2)+
//            thanks line+a "Supply" variant(6+2 more)+a "Finale" variant
//            (4 lines + a 5-page in-world formula note). Its own mini-arc.
//            DEEP. SKIPPED.
//   wanted7  Juan             (FACTION_LOWER_LEVEL) - only 3 real lines
//            total (dialog_wanted7_1/2/return_2) across his ENTIRE existence,
//            yet he is the one roster entry confirmed to recur on a fixed
//            cadence (StoreClientData.CanRecurrentJuanAppear(), called from
//            the daily scheduler at: GetDayCounter()
//            % 8 == 1). His CreateWanted7 body also shows he has NO
//            customOnArrestDialogue
//            either - same real gap as Lafleur. THIN + RECURRING. DEEPENED.
//   wanted8  John Smith       (FACTION_LOWER_LEVEL) - intro(6)+arrest(2)+
//            "Weekly"(2+arrest)+"Return"(5+arrest)+"Vandal"(3+arrest) - FOUR
//            separate variants. DEEP. SKIPPED.
//   wanted9  Leroy            (FACTION_LOWER_LEVEL, SEC_VIP) - a one-shot
//            "fake VIP security inspector" bit (CreateWanted9 is the one
//            factory with real inline English fallback text instead of
//            pure loc keys,: "Remain calm.
//            Please. Remain... calm.", "This is a routine security
//            inspection. A routine one. Very routine.", "This one is...
//            special. Orders from the top.", "So, uh. Open your cargo hold
//            and step aside...") - already has its own customOnArrestDialogue
//            (2 lines), just a single encounter with no return/weekly
//            variant and no before/after beat. THIN, unique premise, real
//            arrest dialogue already present. DEEPENED (no gap-fill needed).
//
// Real extension point (confirmed, not guessed):
// StoreClient.mainDialogue / .customOnArrestDialogue are plain `Dialogue`
// fields (public, StoreClient's own ctor already initializes mainDialogue =
// new Dialogue(),area "newobj ... Dialogue ... stfld ...
// StoreClient::mainDialogue" inside StoreClient::.ctor). Dialogue.SetText
// (string title, string text) just stores already-resolved text and returns
// `this`; Dialogue.NextDialogue() lazily
// creates/returns the chained child node (~931952-931972) - this is the
// exact same fluent-chain shape every CreateWantedN/CreateLouX factory uses.
// It takes an ALREADY-RESOLVED string, so it does not care whether that
// string came from LocHelper or anywhere else.
//
// The vanilla factories resolve that string via LocHelper.GetLocalizedDialogue
// (string key, object[] args), which (LocHelper::Get,
// 237210) reads straight from Unity's own Localization package
// (UnityEngine.Localization.Settings.LocalizationSettings.StringDatabase),
// backed by real Addressable String Table assets. There is no API anywhere
// on LocHelper (checked: no AddEntry/Register/etc.) for a mod to inject new
// keys into that pipeline, and authoring a real Addressable String Table
// asset is out of scope for a Harmony-only mod.
//
// The REAL, confirmed mod-facing text API is a *separate* pipeline:
// ModHelper.GetLocalized(string modId, string key, object[] args) (public
// static) looks up LoadedMod.Localization[locale][key], a
// Dictionary<string, Dictionary<string,string>> populated once per mod by
// ModLoader.LoadLocalization(LoadedMod mod):
// it scans "<ModFolder>/Localization/*.csv", using each file's name (minus
// extension) as the locale code, and parses "key,value" lines (quoted
// values via ModLoader.ParseCsvValue - "" escapes an embedded quote, \n
// becomes a real newline). modId is matched against ModManifest.ID
// - i.e. this mod's own manifest.xml <ID>,
// "local.silent.moreconsequences". This mod ships exactly that file:
// Localization/en.csv (sibling to manifest.xml/src/), and every new string
// below is resolved through ModHelper.GetLocalized instead of LocHelper -
// the real, intended way for a mod to register its own text, just not the
// same pipeline LocHelper's dialogue keys use.
public static class WantedDepthHelper
{
    private const string ModId = "local.silent.moreconsequences";

    // One-time-beat flags and per-character capture bookkeeping.
    // Kept in the save (Aftermath state): one-time visits stay one-time and
    // capture counts survive quitting the game.
    public static HashSet<string> ShownOnce { get { return Aftermath.State.WantedShown ?? (Aftermath.State.WantedShown = new HashSet<string>()); } }
    public static Dictionary<string, int> CaptureDay { get { return Aftermath.State.WantedCaptureDay ?? (Aftermath.State.WantedCaptureDay = new Dictionary<string, int>()); } }
    public static Dictionary<string, int> CaptureCount { get { return Aftermath.State.WantedCaptureCount ?? (Aftermath.State.WantedCaptureCount = new Dictionary<string, int>()); } }

    public static string L(string key)
    {
        return ModHelper.GetLocalized(ModId, key);
    }

    // Matches the real end action vanilla arrest dialogues use (confirmed on
    // Bailey's own: StoreClientListWanted.<SetBaileyArrestDialogue>b__6_0,
    //is just this one call).
    public static void EndArrestDialogue()
    {
        StoreUIManager ui = StoreUIManager.Instance;
        if (ui != null)
        {
            ui.OnArrestDialoguePlayed();
        }
    }

    public static bool IsCaptured(PlayerStore store, string posterId)
    {
        if (store == null || store.wantedStatus == null)
        {
            return false;
        }

        int status;
        return store.wantedStatus.TryGetValue(posterId, out status) && status != 0;
    }

    // A messenger who only came to say something now hears an answer, then
    // leaves: (icon, what you say, what they say, faction, standing change).
    private static void Answers(StoreClient c, params object[][] replies)
    {
        Dialogue last = c.mainDialogue;
        int guard = 0;
        while (last.nextDialogue != null && guard++ < 20)
        {
            last = last.nextDialogue;
        }

        string me = c.displayName;
        foreach (object[] r in replies)
        {
            string faction = (string)r[3];
            int rep = (int)r[4];
            Dialogue said = new Dialogue();
            said.SetText("PLAYER", (string)r[1]).NextDialogue().SetText(me, (string)r[2])
                .SetEndAction(() => ModSafety.Try("WantedDepth.Answer", () =>
                {
                    Rep.Mod(faction, rep, rep != 0);
                    DialogUIManager.Instance.CurrentClientLeave();
                }));
            PleaTalk.AddOption(last, (string)r[0], (string)r[1], said, () => { });
        }

        c.clientIntent = StoreClient.ClientIntent.DIALOGUE;
    }

    private static object[] A(string icon, string you, string them, string faction, int rep)
    {
        return new object[] { icon, you, them, faction, rep };
    }

    // --- Arthur Lafleur (wanted3) ---

    public static StoreClient CreateLafleurTipOff()
    {
        StoreClient client = new StoreClient();
        client.identifier = "md_lafleur_tipoff";
        client.displayName = L("wantedDepth_name_revolution_contact");
        client.spriteName = SpriteDict.GetRandomRevSpriteName();
        client.clientFaction = "FACTION_REVOLUTION";
        client.dismissable = true;
        client.arrestable = true; // a Revolution go-between can be turned in like any sympathizer, or held at gunpoint
        client.mainDialogue
            .SetText(client.displayName, L("wantedDepth_lafleur_tipoff_1"))
            .NextDialogue()
            .SetText(client.displayName, L("wantedDepth_lafleur_tipoff_2"));
        Answers(client,
            A("ok", Tr.T("I keep my nose out of politics."), Tr.T("Smart. Keep it that way."), "FACTION_REVOLUTION", 1),
            A("cancel", Tr.T("I don't take orders from the Revolution."), Tr.T("Nobody's giving orders. Yet. Remember I asked nicely."), "FACTION_REVOLUTION", -1));
        client.AddBasicDialog();
        client.CompleteClientCreation(false);
        return client;
    }

    public static StoreClient CreateLafleurFollowUp()
    {
        StoreClient client = new StoreClient();
        client.identifier = "md_lafleur_followup";
        client.displayName = L("wantedDepth_name_revolution_contact");
        client.spriteName = SpriteDict.GetRandomRevSpriteName();
        client.clientFaction = "FACTION_REVOLUTION";
        client.dismissable = true;
        client.arrestable = true; // a Revolution go-between can be turned in like any sympathizer, or held at gunpoint
        client.mainDialogue.SetText(client.displayName, L("wantedDepth_lafleur_followup_1"));
        Answers(client,
            A("ok", Tr.T("Understood."), Tr.T("Good. Then we never spoke."), "FACTION_REVOLUTION", 0),
            A("cancel", Tr.T("Get out of my shop."), Tr.T("Gladly."), "FACTION_REVOLUTION", -1));
        client.AddBasicDialog();
        client.CompleteClientCreation(false);
        return client;
    }

    // --- Juan (wanted7) ---

    public static StoreClient CreateJuanHardened()
    {
        StoreClient client = new StoreClient();
        client.identifier = "md_juan_hardened";
        client.displayName = L("wantedDepth_name_juan_hardened");
        client.spriteName = "wanted7";
        client.clientFaction = "FACTION_LOWER_LEVEL";
        client.wantedPosterId = "wanted7";
        client.isWanted = true;
        client.dismissable = true;
        client.arrestable = true;
        client.mainDialogue
            .SetText(client.displayName, L("wantedDepth_juan_hardened_1"))
            .NextDialogue()
            .SetText(client.displayName, L("wantedDepth_juan_hardened_2"));
        client.customOnArrestDialogue = new Dialogue()
            .SetText("CLIENT", L("wantedDepth_juan_arrest_client"))
            .NextDialogue()
            .SetText("SEC", L("wantedDepth_juan_arrest_sec"));
        client.customOnArrestDialogue.SetEndAction(EndArrestDialogue);
        client.AddBasicDialog();
        client.CompleteClientCreation(false);
        return client;
    }

    // --- Leroy (wanted9) ---

    public static StoreClient CreateLeroyTipOff()
    {
        StoreClient client = new StoreClient();
        client.identifier = "md_leroy_tipoff";
        client.displayName = L("wantedDepth_name_real_security_officer");
        client.spriteName = SpriteDict.GetRandomSecSpriteName();
        client.clientFaction = "FACTION_SECURITY";
        client.dismissable = true;
        client.mainDialogue
            .SetText(client.displayName, L("wantedDepth_leroy_tipoff_1"))
            .NextDialogue()
            .SetText(client.displayName, L("wantedDepth_leroy_tipoff_2"));
        Answers(client,
            A("ok", Tr.T("Thanks for the warning."), Tr.T("That's the job. Stay sharp."), StoreClient.FACTION_SECURITY, 1),
            A("question", Tr.T("And how do I know you're the real one?"), Tr.T("Fair question. Check the badge number with the precinct. I'll wait... or I won't. Busy day."), StoreClient.FACTION_SECURITY, 0));
        client.AddBasicDialog();
        client.CompleteClientCreation(false);
        return client;
    }

    public static StoreClient CreateLeroyFollowUp()
    {
        StoreClient client = new StoreClient();
        client.identifier = "md_leroy_followup";
        client.displayName = L("wantedDepth_name_real_security_officer");
        client.spriteName = SpriteDict.GetRandomSecSpriteName();
        client.clientFaction = "FACTION_SECURITY";
        client.dismissable = true;
        client.mainDialogue.SetText(client.displayName, L("wantedDepth_leroy_followup_1"));
        Answers(client,
            A("ok", Tr.T("Good. Glad he's off the street."), Tr.T("So are we. Have a quiet day."), StoreClient.FACTION_SECURITY, 1),
            A("question", Tr.T("What happens to him now?"), Tr.T("Fraud, impersonating an officer. He'll have a long time to practise his lines."), StoreClient.FACTION_SECURITY, 0));
        client.AddBasicDialog();
        client.CompleteClientCreation(false);
        return client;
    }

    // --- James Bailey (wanted1) ---

    public static StoreClient CreateBaileyFollowUp()
    {
        StoreClient client = new StoreClient();
        client.identifier = "md_bailey_followup";
        client.displayName = L("wantedDepth_name_lower_levels_neighbor");
        client.spriteName = SpriteDict.GetRandomLowerLevelSpriteName();
        client.clientFaction = "FACTION_LOWER_LEVEL";
        client.dismissable = true;
        client.mainDialogue
            .SetText(client.displayName, L("wantedDepth_bailey_followup_1"))
            .NextDialogue()
            .SetText(client.displayName, L("wantedDepth_bailey_followup_2"));
        Answers(client,
            A("ok", Tr.T("He was wanted. I did what anyone would."), Tr.T("Maybe. Not everyone down here would've."), "FACTION_LOWER_LEVEL", -1),
            A("question", Tr.T("I didn't want it to end like that."), Tr.T("...Yeah. Nobody ever does. I'll tell the others you said so."), "FACTION_LOWER_LEVEL", 1),
            A("cancel", Tr.T("Is there a reason you're telling me this?"), Tr.T("Just thought you should know. People talk."), "FACTION_LOWER_LEVEL", 0));
        client.AddBasicDialog();
        client.CompleteClientCreation(false);
        return client;
    }
}

// Gap-fill: Arthur Lafleur's own CreateWanted3
// never sets customOnArrestDialogue - confirmed by reading its entire IL
// body - so arresting him plays no in-character arrest line at all. This
// fills that real, confirmed-empty field; it never touches anything the
// vanilla factory already set (onCaptureAction/tryInterceptReport/OnDismiss
// are left exactly as the base game wired them).
[HarmonyLib.HarmonyPatch(typeof(StoreClientListWanted), "CreateWanted3")]
public static class LafleurArrestDialoguePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient __result)
    {
        if (__result == null || __result.customOnArrestDialogue != null)
        {
            return;
        }

        __result.customOnArrestDialogue = new Dialogue()
            .SetText("CLIENT", WantedDepthHelper.L("wantedDepth_lafleur_arrest_client"))
            .NextDialogue()
            .SetText("SEC", WantedDepthHelper.L("wantedDepth_lafleur_arrest_sec"));
        __result.customOnArrestDialogue.SetEndAction(WantedDepthHelper.EndArrestDialogue);
    }
}

// Gap-fill: Juan's own CreateWanted7 has the
// same real gap - no customOnArrestDialogue ever set.
[HarmonyLib.HarmonyPatch(typeof(StoreClientListWanted), "CreateWanted7")]
public static class JuanArrestDialoguePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient __result)
    {
        if (__result == null || __result.customOnArrestDialogue != null)
        {
            return;
        }

        __result.customOnArrestDialogue = new Dialogue()
            .SetText("CLIENT", WantedDepthHelper.L("wantedDepth_juan_arrest_client"))
            .NextDialogue()
            .SetText("SEC", WantedDepthHelper.L("wantedDepth_juan_arrest_sec"));
        __result.customOnArrestDialogue.SetEndAction(WantedDepthHelper.EndArrestDialogue);
    }
}

// Tracks captures of the 4 deepened wanted identifiers so the scheduler
// below knows when (and how many times) each has actually been brought in.
// PlayerStore.GrantWantedCaptureReward(StoreClient, bool isShot) is the
// real, single, universal "this wanted client was
// just captured" hook - it fires for both an arrest and a shootout kill
// (OnWantedClientShot -> GrantWantedCaptureReward(client, true)) and is
// where the base game itself writes
// PlayerStore.wantedStatus[wantedPosterId] = 1 - the same field this mod
// only ever reads.
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "GrantWantedCaptureReward")]
public static class WantedDepthCapturePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    private static readonly HashSet<string> Tracked = new HashSet<string>
    {
        "wanted1", "wanted3", "wanted7", "wanted9"
    };

    public static void Postfix(StoreClient storeClient, bool isShot)
    {
        if (storeClient == null || string.IsNullOrEmpty(storeClient.wantedPosterId))
        {
            return;
        }

        string posterId = storeClient.wantedPosterId;
        if (!Tracked.Contains(posterId))
        {
            return;
        }

        StoreStation station = StoreStation.Instance;
        int today = station != null ? station.dayCounter : 0;
        WantedDepthHelper.CaptureDay[posterId] = today;

        int count;
        WantedDepthHelper.CaptureCount.TryGetValue(posterId, out count);
        WantedDepthHelper.CaptureCount[posterId] = count + 1;
    }
}

// Daily scheduler for the new tip-off/follow-up/escalation visits. Modeled
// on the real cadence the base game's own daily scheduler already uses for
// Lou/Juan (StoreStation.GetDayCounter()-based checks like
// StoreClientData.CanRecurrentJuanAppear()/CanLouFirstVisit(int)), just
// re-implemented as this mod's own simple day-offset
// checks instead of depending on the base game's private per-character
// scheduling fields. PlayerStore.BeginDay() (same real hook
// EarlyGameOverWarningPatch.cs already uses) runs once per day, after
// dayCounter/wantedStatus for the day are already settled.
// On GenerateClient (shutter open), not BeginDay: see GiftDayPatch.
[HarmonyLib.HarmonyPatch(typeof(StoreClientManager), "GenerateClient")]
public static class WantedDepthSchedulePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        PlayerStore __instance = PlayerStore.Instance;
        if (__instance == null)
        {
            return;
        }

        StoreClientManager manager = __instance.storeClientManager;
        if (manager == null)
        {
            return;
        }

        StoreStation station = StoreStation.Instance;
        int today = station != null ? station.dayCounter : 0;

        bool lafleurCaptured = WantedDepthHelper.IsCaptured(__instance, "wanted3");
        bool leroyCaptured = WantedDepthHelper.IsCaptured(__instance, "wanted9");
        bool baileyCaptured = WantedDepthHelper.IsCaptured(__instance, "wanted1");

        int juanCaptures;
        WantedDepthHelper.CaptureCount.TryGetValue("wanted7", out juanCaptures);

        // Lafleur: one-time pre-capture tip-off from a fellow Revolution
        // contact, once the poster's been up a few days.
        if (!lafleurCaptured
            && today >= 5
            && !People.HasRecentFate("FACTION_REVOLUTION", 30)
            && WantedDepthHelper.ShownOnce.Add("lafleur_tipoff"))
        {
            manager.AddClient(WantedDepthHelper.CreateLafleurTipOff());
        }

        // Lafleur: one-time post-capture follow-up.
        if (lafleurCaptured && !WantedDepthHelper.ShownOnce.Contains("lafleur_followup"))
        {
            int captureDay;
            WantedDepthHelper.CaptureDay.TryGetValue("wanted3", out captureDay);
            if (today >= captureDay + 5 && WantedDepthHelper.ShownOnce.Add("lafleur_followup"))
            {
                manager.AddClient(WantedDepthHelper.CreateLafleurFollowUp());
            }
        }

        // Juan: one-time "hardened" escalation visit once he's been brought
        // in repeatedly (his own recurring appearances otherwise never vary).
        if (juanCaptures >= 3 && !WantedDepthHelper.ShownOnce.Contains("juan_hardened"))
        {
            int captureDay;
            WantedDepthHelper.CaptureDay.TryGetValue("wanted7", out captureDay);
            if (today >= captureDay + 3 && WantedDepthHelper.ShownOnce.Add("juan_hardened"))
            {
                manager.AddClient(WantedDepthHelper.CreateJuanHardened());
            }
        }

        // Leroy: one-time pre-capture tip-off from a real security officer.
        if (!leroyCaptured
            && today >= 3
            && WantedDepthHelper.ShownOnce.Add("leroy_tipoff"))
        {
            manager.AddClient(WantedDepthHelper.CreateLeroyTipOff());
        }

        // Leroy: one-time post-capture follow-up.
        if (leroyCaptured && !WantedDepthHelper.ShownOnce.Contains("leroy_followup"))
        {
            int captureDay;
            WantedDepthHelper.CaptureDay.TryGetValue("wanted9", out captureDay);
            if (today >= captureDay + 3 && WantedDepthHelper.ShownOnce.Add("leroy_followup"))
            {
                manager.AddClient(WantedDepthHelper.CreateLeroyFollowUp());
            }
        }

        // Bailey: one-time post-capture follow-up.
        if (baileyCaptured && !WantedDepthHelper.ShownOnce.Contains("bailey_followup"))
        {
            int captureDay;
            WantedDepthHelper.CaptureDay.TryGetValue("wanted1", out captureDay);
            if (today >= captureDay + 4 && WantedDepthHelper.ShownOnce.Add("bailey_followup"))
            {
                manager.AddClient(WantedDepthHelper.CreateBaileyFollowUp());
            }
        }
    }
}
