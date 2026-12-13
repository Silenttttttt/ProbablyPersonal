using System;
using System.Collections.Generic;
using Newtonsoft.Json;

// The night shift. The Security faces the game never connected, tied into
// one shift with its own story:
//   - the off-duty officer who drops by for snacks or beer is one man,
//     Sergeant Dale Mercer. "Everyone on the night shift takes a little" was
//     his line. He talks about his son, his cadet Serpico, Billy, and the
//     shift, as their stories go.
//   - Leroy, the fake inspector, is his son: failed the entry exam twice, no
//     reference, and took the spare uniform from his father's locker (or
//     bought Billy's, if Billy was fired). Out of holding, he asks you for the
//     reference his father won't write. Vouch and he's a cadet who warns you
//     before inspections; refuse and he goes to the Revolution.
//   - Serpico's evidence names Mercer. Where you sent it decides what the
//     station does with it: a task force (Mercer charged, inspections come
//     sooner), a leak (low ranks suspended, Security sweeps the Lower Levels),
//     or the Black Market (Security pays to keep it quiet, inspections ease).
//   - however Mercer loses his stripes, he comes by once from the docks, and
//     what you say to him carries on: to Leroy, or to his friends on the force.
public sealed class NightShiftState
{
    public int SargeVisits;
    public string SargeFall;        // why he lost his stripes: billy, task, leak
    public int DockDay = -1;        // his visit from the docks is due on this day
    public int DockDone;            // 0 not yet, 1 sorry, 2 told him the truth, 3 threw him out
    public int SerpicoDone;         // Serpico's evidence: 0 not yet, its choice (1-3) once applied, -1 too old to apply
    public int TaskForceUntil = -1;
    public int FileUntil = -1;
    public int LeroyStage;          // 0 nothing yet, 1 came to ask, 2 cadet, 3 Revolution
    public bool LeroyByDad;         // his father wrote the reference in the end
    public int LeroyNext = -1;
    public bool LeroyCadetSeen;
    public int CadetTipUntil = -1;
    public int LastQueued = -1;
}

public static class NightShift
{
    public const string SargeName = "Sgt. Dale Mercer";
    private const string SaveKey = "MoreConsequences.NightShift";
    private static readonly Random Rng = ModRandom.New();

    public static NightShiftState St = new NightShiftState();

    private static BillyState S { get { return BillyStory.S; } }

    private static GameItem Pick { get { return DirectoryMaster.Item("$", true); } }

    public static void Reset() { St = new NightShiftState(); }

    public static void Save(Dictionary<string, string> modData) { modData[SaveKey] = JsonConvert.SerializeObject(St); }

    public static void Load(Dictionary<string, string> modData)
    {
        St = new NightShiftState();
        string json;
        if (modData.TryGetValue(SaveKey, out json) && !string.IsNullOrEmpty(json))
        {
            NightShiftState r = JsonConvert.DeserializeObject<NightShiftState>(json);
            if (r != null)
            {
                St = r;
            }
        }

        ModSafety.Try("CastTies.Apply", CastTies.Apply);
    }

    private static int Today { get { return People.Today(); } }

    private static void Leave()
    {
        PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false);
    }

    public static Person Mercer()
    {
        Person p;
        return People.State.All.TryGetValue("o:sarge", out p) ? p : null;
    }

    // ---------------------------------------------------------------- daily

    public static void OnGenerate(StoreClientManager manager)
    {
        if (manager == null)
        {
            return;
        }

        int today = Today;
        ModSafety.Try("CastTies.Apply", CastTies.Apply);
        if (Features.Enabled("story_serpico"))
        {
            ModSafety.Try("NightShift.Serpico", () => ApplySerpico(today));
        }

        if (St.LastQueued == today)
        {
            return;
        }

        StoreClient c = null;
        bool leroy = Features.Enabled("story_leroy");
        if (St.DockDay >= 0 && St.DockDone == 0 && today >= St.DockDay && S.SargeMet && Features.Enabled("story_mercer"))
        {
            c = Docks();
        }
        else if (leroy && LeroyDue(today))
        {
            St.LeroyStage = 1;
            c = LeroyReturn();
        }
        else if (leroy && St.LeroyStage == 2 && !St.LeroyCadetSeen && St.LeroyNext >= 0 && today >= St.LeroyNext)
        {
            c = LeroyCadet();
        }

        if (c != null)
        {
            manager.AddClient(c);
            St.LastQueued = today;
        }
    }

    // Inspections: positive = sooner by that many days.
    public static int InspectionShift()
    {
        int today = Today;
        int shift = 0;
        if (today <= St.TaskForceUntil)
        {
            shift += 1;
        }

        if (today <= St.FileUntil)
        {
            shift -= 2;
        }

        if (today <= St.CadetTipUntil)
        {
            shift -= 2;
        }

        return shift;
    }

    // ---------------------------------------------------------------- Mercer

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
        CastTies.Apply();

        string line = Line();
        if (string.IsNullOrEmpty(line) || c.mainDialogue == null)
        {
            return;
        }

        if (line == LeroyLine() || line == Lore()[1])
        {
            CastTies.Reveal("o:sarge", "u:leroy");
        }
        else if (line == SerpicoLine())
        {
            CastTies.Reveal("sarge", "serpico");
        }
        else if (line == BillyLine() && S.Hired)
        {
            CastTies.Reveal("sarge", "billy");
        }

        // After his first line ("Hey, got any beer?").
        AfterFirst(c, c.displayName, line);
    }

    // A line slipped in after a visitor's opening line.
    public static void AfterFirst(StoreClient c, string title, string line)
    {
        Dialogue first = c.mainDialogue;
        Dialogue d = new Dialogue();
        d.SetText(title, line);
        d.nextDialogue = first.nextDialogue;
        first.nextDialogue = d;
    }

    // Visits take turns: what's happening with Billy, then his own life
    // (his son, his cadet, the shift).
    private static string Line()
    {
        int v = St.SargeVisits++;
        string billy = BillyLine();
        if (billy != null && v % 2 == 0)
        {
            return billy;
        }

        List<string> own = new List<string>();
        string leroy = LeroyLine();
        string serpico = SerpicoLine();
        if (leroy != null) own.Add(leroy);
        if (serpico != null) own.Add(serpico);
        string[] lore = Lore();
        own.Add(lore[(v / 2) % lore.Length]);
        return own[(billy != null ? v / 2 : v) % own.Count];
    }

    private static string[] Lore()
    {
        return new[]
        {
            Tr.T("Twenty-two years in Security. Nine on nights. You stop missing daylight after the first year."),
            Tr.T("My boy, Leroy, wants the badge. Failed the entry twice. I won't write him a reference. Not for this job."),
            Tr.T("They cut our pay again. The Upper Levels say Security is a cost. So the shift finds other income. You didn't hear that from me."),
            Tr.T("The Upper Levels pay us to keep you lot quiet. Nobody pays us to keep you safe. Funny, that."),
        };
    }

    private static string BillyLine()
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
                return S.HungryVisits == 0 ? null : Tr.T("Night shift's short three men. They'll take anyone with a reference these days.");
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
                return S.Hired ? Tr.T("Billy says you're good people. Next round's on him.") : null;
            default:
                return null;
        }
    }

    private static bool LeroyCaught()
    {
        return WantedDepthHelper.IsCaptured(PlayerStore.Instance, "wanted9");
    }

    private static string LeroyLine()
    {
        switch (St.LeroyStage)
        {
            case 2:
                return St.LeroyByDad
                    ? Tr.T("My boy's a cadet now. I wrote the reference myself in the end. First thing I ever wrote him.")
                    : Tr.T("My boy's a cadet now. A real uniform, and it fits. On your word, not mine.");
            case 3:
                return Tr.T("My boy's running with the Revolution now. Says they don't ask for references. I never wrote him one either.");
        }

        if (!LeroyCaught())
        {
            return null;
        }

        return S.UniformSold
            ? Tr.T("They brought my boy in. Impersonating an officer. In Billy's old uniform, of all the uniforms on this station.")
            : Tr.T("They brought my boy in. Impersonating an officer. In my spare uniform, out of my own locker.");
    }

    // ---------------------------------------------------------------- Serpico

    // 0 not started, 1 on the shift, 2 wanted, 3 dead, 4 turned in,
    // 5 leaked to the Revolution, 6 sold to the Black Market, 7 to the task force
    public static int SerpicoState()
    {
        int newsDay;
        try
        {
            return SerpicoRaw(out newsDay);
        }
        catch (Exception)
        {
            return 0;
        }
    }

    private static int SerpicoNewsDay()
    {
        int newsDay = 0;
        try
        {
            SerpicoRaw(out newsDay);
        }
        catch (Exception)
        {
        }

        return newsDay;
    }

    // The game's own Serpico storyline, read in one place (a game version
    // without it fails here, inside the try, and the shift goes on).
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static int SerpicoRaw(out int newsDay)
    {
        newsDay = 0;
        int today = Today;
        int s1 = SerpicoStoryline.Serpico1Day;
        StoreClientData d = PlayerStore.GetStoreClientData();
        if (d == null || s1 <= 0 || today < s1)
        {
            return 0;
        }

        newsDay = SerpicoStoryline.DocumentNewsDay;
        if (d.serpicoDocumentChoice == 4 || SerpicoStoryline.IsReported())
        {
            return 4;
        }

        if (today < SerpicoStoryline.Serpico5Day)
        {
            return 1;
        }

        if (d.serpicoLetterDelivered && !SerpicoStoryline.IsFed() && today >= SerpicoStoryline.OutcomeFoodDay)
        {
            return 3;
        }

        if (today >= newsDay)
        {
            switch (d.serpicoDocumentChoice)
            {
                case 1: return 5;
                case 2: return 6;
                case 3: return 7;
            }
        }

        return 2;
    }

    private static string SerpicoLine()
    {
        switch (SerpicoState())
        {
            case 1: return Tr.T("New cadet on my shift. Serpico. Writes everything down in a little notebook. Kid's going to get himself hurt.");
            case 2: return Tr.T("That cadet, Serpico? Came to me with a list of names. Mine was on it. Now his face is on the posters. Funny how that works.");
            case 3: return Tr.T("They found Serpico in the Dumping Ground. I signed the warrant that put him there. Just the beer, today.");
            case 4: return Tr.T("You turned in Serpico. The whole shift drank to you. Don't let it go to your head.");
            case 6: return Tr.T("Somebody bought Serpico's notebook. Now a man in a nice coat collects from half the shift every month. Me included.");
            default: return null;
        }
    }

    // The day after Serpico's evidence lands, the station answers it.
    private static void ApplySerpico(int today)
    {
        if (St.SerpicoDone != 0)
        {
            return;
        }

        int st = SerpicoState();
        if (st < 5)
        {
            return;
        }

        // A save that went past this before the mod knew about it: keep the
        // world consistent, without news from weeks ago.
        ApplyEvidence(st, today, today - SerpicoNewsDay() > 3);
    }

    public static void ApplyEvidence(int st, int today, bool old)
    {
        St.SerpicoDone = old ? -1 : st - 4;
        Person m = Mercer();
        string name = m != null && S.SargeMet ? SargeName : Tr.T("a night-shift sergeant");
        switch (st)
        {
            case 7:
                Demote("task", !old);
                if (old)
                {
                    return;
                }

                St.TaskForceUntil = today + 20;
                News.Add(Tr.T("Task force charges night-shift sergeant"), string.Format(Tr.T("The new anti-corruption task force has charged {0} and stripped him of his rank, citing a cadet's notebook of \"small liberties\" going back nine years. He has been moved to dock patrol pending trial."), name), 4);
                Notice.Log(Tr.T("Serpico's evidence reached the top. The task force is going through every shift: for three weeks, inspections come sooner."), Notice.Neutral);
                return;
            case 5:
                Demote("leak", !old);
                if (old)
                {
                    return;
                }

                News.Add(Tr.T("Officers named in leaked file suspended"), string.Format(Tr.T("Low-ranking officers named in the leaked corruption file have been suspended, among them {0}. Command has answered with a sweep of the Lower Levels. No senior officer has been named."), name), 4);
                ModSafety.Try("NightShift.Sweep", () => StoreStation.Instance.storeEventManager.ActivateEvent(MoreEvents.SecuritySweep()));
                Notice.Log(Tr.T("The leaked file cost a few low-ranking officers their badges, Mercer among them. Security answered by sweeping the Lower Levels."), Notice.Neutral);
                return;
            case 6:
                if (old)
                {
                    return;
                }

                St.FileUntil = today + 25;
                News.Add(Tr.T("Inspections slow across the Lower Levels"), Tr.T("Shopkeepers report fewer Security inspections this month. Security says it is \"reviewing its priorities\". Corridor talk says someone has a file on half the force."), 3);
                Notice.Log(Tr.T("The Black Market holds Serpico's file over Security now. Officers named in it keep their heads down: inspections come later for a few weeks."), Notice.Good);
                return;
        }
    }

    // ---------------------------------------------------------------- his fall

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
        Demote("billy", true);
        Rep.Mod(StoreClient.FACTION_SECURITY, 1);
        News.Add(Tr.T("Night-shift sergeant demoted over Medbay theft"), Tr.T("A Security sergeant has lost his stripes and been moved to dock patrol after an inquiry into thefts from the Upper Levels Medbay found he \"encouraged a culture of small liberties\" on his shift. The guard on duty keeps his post, on probation."), 3);
        Notice.Log(Tr.T("Sergeant Mercer was demoted and sent to dock patrol. Billy kept his job, on probation."), Notice.Neutral);
    }

    public static void Demote(string why, bool visit)
    {
        if (S.SargeGone)
        {
            return;
        }

        S.SargeGone = true;
        St.SargeFall = why;
        if (visit)
        {
            St.DockDay = Today + 4 + Rng.Next(4);
        }

        Person m = Mercer();
        if (m != null)
        {
            m.Name = "Dale Mercer";
            m.Role = Tr.T("Dock patrol");
        }
    }

    // Once, from the docks: was it worth it?
    private static StoreClient Docks()
    {
        StoreClient c = new StoreClient();
        c.identifier = "md_sarge_docks";
        c.displayName = Tr.T("Dock patrol");
        c.spriteName = !string.IsNullOrEmpty(S.SargeFace) ? S.SargeFace : SpriteDict.GetRandomSecMaleSpriteName();
        c.clientFaction = StoreClient.FACTION_SECURITY;
        c.clientIntent = StoreClient.ClientIntent.DIALOGUE;
        c.dismissable = true;
        Person m = People.Adopt(c, "o:sarge", "Dale Mercer", "official");
        string me = c.displayName;

        Dialogue truth = new Dialogue();
        truth.SetText("PLAYER", Tr.T("You took more than a little, Dale.")).NextDialogue()
            .SetText(me, Tr.T("...Yeah. I did.")).NextDialogue()
            .SetText(me, Tr.T("Twenty-two years, and the first honest thing I say is in a corner shop."))
            .SetEndAction(() =>
            {
                St.DockDone = 2;
                Notice.Log(Tr.T("Dale Mercer came by from the docks and owned up to it."), Notice.Neutral);
                Leave();
            });

        Dialogue sorry = new Dialogue();
        sorry.SetText("PLAYER", Tr.T("I'm sorry it landed on you.")).NextDialogue()
            .SetText(me, Tr.T("Don't be. Somebody had to say it.")).NextDialogue()
            .SetText(me, St.LeroyStage >= 2
                ? Tr.T("Funny. Now I'd write my boy that reference, and he doesn't need it.")
                : Tr.T("Leroy's asking about the academy again. Maybe this time I'll write him that reference."))
            .SetEndAction(() =>
            {
                St.DockDone = 1;
                if (St.LeroyStage < 2)
                {
                    St.LeroyByDad = true;
                }

                if (m != null)
                {
                    People.AddTrust(m, 2.0);
                }

                Notice.Log(Tr.T("Dale Mercer came by from the docks. You told him you were sorry it landed on him."), Notice.Good);
                Leave();
            });

        Dialogue cold = new Dialogue();
        cold.SetText("PLAYER", Tr.T("Get out of my shop.")).NextDialogue()
            .SetText(me, Tr.T("Sure. Twenty-two years of friends in Security, shopkeeper. Some of them still have stripes."))
            .SetEndAction(() =>
            {
                St.DockDone = 3;
                if (m != null)
                {
                    People.Hate(m, Tr.T("you threw him out after he lost his stripes"));
                }

                Aftermath.AddInspectionPressure(10);
                Notice.Log(Tr.T("You threw Dale Mercer out. His friends on the force noticed: inspections come sooner for ten days."), Notice.Bad);
                Leave();
            });

        Dialogue d = c.mainDialogue;
        switch (St.SargeFall)
        {
            case "task":
                d = d.SetText(me, Tr.T("Dock patrol. The task force took my stripes.")).NextDialogue()
                    .SetText(me, Tr.T("Serpico's notebook. My name, third from the top. You know where he took it. Everybody does.")).NextDialogue();
                break;
            case "leak":
                d = d.SetText(me, Tr.T("Suspended. My name is on every wall in the Lower Levels.")).NextDialogue()
                    .SetText(me, Tr.T("My boy can't walk the corridor without somebody spitting. You picked who got that notebook. I know you did.")).NextDialogue();
                break;
            default:
                d = d.SetText(me, Tr.T("Dock patrol. Twenty-two years, and I count crates now.")).NextDialogue()
                    .SetText(me, Tr.T("Security asked who started the night shift taking. Somebody gave them my name. Billy kept his job. I lost my stripes.")).NextDialogue();
                break;
        }

        d.SetText(me, Tr.T("So. Was it worth it?"))
            .AddChoice(Pick, "", "", truth)
            .AddChoice(Pick, "", "", sorry)
            .AddChoice(Pick, "", "", cold);
        c.CompleteClientCreation();
        return c;
    }

    // ---------------------------------------------------------------- Leroy

    // Leroy, the fake inspector: Mercer's son, in his father's spare uniform
    // or Billy's old one.
    public static void DressLeroy(StoreClient c)
    {
        if (c == null || c.customOnArrestDialogue == null)
        {
            return;
        }

        CastTies.Leroy(false);

        if (S.UniformSold && c.mainDialogue != null)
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
        Dialogue d = last.NextDialogue().SetText("CLIENT", S.SargeGone
            ? Tr.T("My dad used to be a sergeant! Dale Mercer! Ask anyone!")
            : Tr.T("My dad's a sergeant! Dale Mercer! Ask him!"));
        d.SetStartAction(() => ModSafety.Try("NightShift.RevealLeroy", () => CastTies.Reveal("o:sarge", "u:leroy")));
        if (S.UniformSold)
        {
            d.NextDialogue().SetText("CLIENT", Tr.T("And the uniform's not even stolen! Some old guy named Billy sold it to me! Fifty credits and a hot meal!"))
                .NextDialogue().SetText("SEC", Tr.T("Billy. Of course it was."))
                .SetEndAction(end);
        }
        else
        {
            d.NextDialogue().SetText("SEC", Tr.T("Mercer's kid? Then I know exactly which locker this came out of."))
                .SetEndAction(end);
        }
    }

    private static Person Leroy()
    {
        return CastTies.Leroy(false);
    }

    private static bool LeroyDue(int today)
    {
        if (St.LeroyStage != 0 || !LeroyCaught())
        {
            return false;
        }

        Person l = Leroy();
        if (l == null || l.Fate != People.Alive)
        {
            return false;
        }

        int day;
        if (!WantedDepthHelper.CaptureDay.TryGetValue("wanted9", out day))
        {
            day = l.FateDay;
        }

        return today >= day + 10;
    }

    private static StoreClient LeroyClient(string id)
    {
        Person l = Leroy();
        StoreClient c = new StoreClient();
        c.identifier = id;
        c.displayName = "Leroy";
        c.spriteName = l != null && !string.IsNullOrEmpty(l.Sprite) ? l.Sprite : "wanted9";
        c.clientFaction = "FACTION_LOWER_LEVEL";
        c.clientIntent = StoreClient.ClientIntent.DIALOGUE;
        c.dismissable = true;
        if (l != null)
        {
            CastTies.Leroy(true);
            People.Adopt(c, l.Id, l.Name, l.Trait);
        }

        return c;
    }

    // Out of holding: the reference his father won't write.
    private static StoreClient LeroyReturn()
    {
        StoreClient c = LeroyClient("md_leroy_return");
        CastTies.Reveal("o:sarge", "u:leroy");
        string me = c.displayName;
        Dialogue d = c.mainDialogue.SetText(me, Tr.T("Hey. Leroy. The guy in the uniform.")).NextDialogue()
            .SetText(me, Tr.T("Two weeks in holding, and a fine I'll be paying off till I'm forty.")).NextDialogue()
            .SetText(me, Tr.T("You called them on me. I'd have called them too. I was wearing a fake badge in your shop.")).NextDialogue()
            .SetText(me, Tr.T("All I ever wanted was the real one. Failed the entry twice. No reference.")).NextDialogue();

        if (St.LeroyByDad)
        {
            d.SetText(me, Tr.T("Dad wrote me one in the end. First thing he ever wrote me. I start at the academy next week.")).NextDialogue()
                .SetText(me, Tr.T("Just wanted you to hear it from me."))
                .SetEndAction(() =>
                {
                    St.LeroyStage = 2;
                    St.LeroyNext = Today + 8 + Rng.Next(5);
                    Notice.Log(Tr.T("Leroy came by out of holding. His father wrote him a reference after all: he starts at the academy."), Notice.Good);
                    Leave();
                });
            c.CompleteClientCreation();
            return c;
        }

        Dialogue yes = new Dialogue();
        yes.SetText("PLAYER", Tr.T("I'll vouch for you.")).NextDialogue()
            .SetText(me, Tr.T("After I tried to con you? ...I won't forget this."))
            .SetEndAction(() =>
            {
                St.LeroyStage = 2;
                St.LeroyNext = Today + 8 + Rng.Next(5);
                Person l = Leroy();
                if (l != null)
                {
                    l.Grudge = false;
                    People.AddTrust(l, 2.0);
                }

                Notice.Log(Tr.T("You vouched for Leroy with Security. The fake inspector is going to the academy, on your word."), Notice.Good);
                Leave();
            });

        Dialogue no = new Dialogue();
        no.SetText("PLAYER", Tr.T("Not after that stunt.")).NextDialogue()
            .SetText(me, Tr.T("Yeah. Figured.")).NextDialogue()
            .SetText(me, Tr.T("The Revolution doesn't ask for references. Maybe they'll have me."))
            .SetEndAction(() =>
            {
                St.LeroyStage = 3;
                Person l = Leroy();
                if (l != null)
                {
                    l.Faction = "FACTION_REVOLUTION";
                }

                Notice.Log(Tr.T("You turned Leroy down. He's gone to the Revolution, who don't ask for references."), Notice.Neutral);
                Leave();
            });

        d.SetText(me, S.SargeGone
                ? Tr.T("Dad's on the docks now. His name's worth less than mine.")
                : Tr.T("Dad's a sergeant, and he won't write me one. Says it'd look like covering for family.")).NextDialogue()
            .SetText(me, Tr.T("You've got a business license. Would you vouch for me?"))
            .AddChoice(Pick, "", "", yes)
            .AddChoice(Pick, "", "", no);
        c.CompleteClientCreation();
        return c;
    }

    // A real badge, and a favour.
    private static StoreClient LeroyCadet()
    {
        StoreClient c = LeroyClient("md_leroy_cadet");
        c.clientFaction = StoreClient.FACTION_SECURITY;
        string me = c.displayName;
        c.mainDialogue.SetText(me, Tr.T("Cadet Leroy, reporting. Real badge this time.")).NextDialogue()
            .SetText(me, Tr.T("And it fits. Can you believe it? It actually fits.")).NextDialogue()
            .SetText(me, S.SargeGone
                ? Tr.T("Dad came to the passing-out. Stood at the back in his dock jacket.")
                : Tr.T("Dad pretends he isn't proud. He's bad at it.")).NextDialogue()
            .SetText(me, Tr.T("Listen. If your shop ever comes up on the inspection board, you'll hear it from me first."))
            .SetEndAction(() =>
            {
                St.LeroyCadetSeen = true;
                St.CadetTipUntil = Today + 30;
                Notice.Log(Tr.T("Cadet Leroy will tip you off before inspections for a month: they come later."), Notice.Good);
                Leave();
            });
        c.CompleteClientCreation();
        return c;
    }

    // ---------------------------------------------------------------- debug

    public static string Debug()
    {
        return "sarge met " + S.SargeMet + " gone " + S.SargeGone + " fall " + St.SargeFall + " dock " + St.DockDay + "/" + St.DockDone + " visits " + St.SargeVisits
            + " | serpico state " + SerpicoState() + " done " + St.SerpicoDone + " taskforce " + St.TaskForceUntil + " file " + St.FileUntil
            + " | leroy caught " + LeroyCaught() + " stage " + St.LeroyStage + " byDad " + St.LeroyByDad + " next " + St.LeroyNext + " cadet " + St.LeroyCadetSeen + " tip " + St.CadetTipUntil
            + " | shift " + InspectionShift() + " sweep " + MoreEvents.Active(MoreEvents.Sweep);
    }

    public static StoreClient Queue(string what)
    {
        switch (what)
        {
            case "docks":
                if (string.IsNullOrEmpty(St.SargeFall)) St.SargeFall = "billy";
                return Docks();
            case "leroyreturn": return LeroyReturn();
            case "leroycadet": return LeroyCadet();
            case "task": ApplyEvidence(7, Today, false); return null;
            case "leak": ApplyEvidence(5, Today, false); return null;
            case "file": ApplyEvidence(6, Today, false); return null;
            default: return null;
        }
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

// Serpico, back at the counter at the end of his story, on what became of
// his sergeant.
[HarmonyLib.HarmonyPatch]
public static class NightShiftSerpicoEndPatch
{
    public static bool Prepare() { return ModPatches.Open && TargetMethod() != null; }

    public static System.Reflection.MethodBase TargetMethod()
    {
        return HarmonyLib.AccessTools.Method(typeof(SerpicoStoryline), "CreateConclusion", new[] { typeof(int) });
    }

    public static void Postfix(int choice, StoreClient __result)
    {
        ModSafety.Try("NightShiftSerpicoEndPatch", () =>
        {
            if (__result == null || __result.mainDialogue == null)
            {
                return;
            }

            string line = choice == 3 ? Tr.T("My old sergeant, Mercer, was third on my list. He counts crates at the docks now.")
                : choice == 1 ? Tr.T("Mercer, my old sergeant, got suspended. The captain who signed my warrant is still at his desk.")
                : Tr.T("Mercer and the rest of my old shift pay the Black Market every month now. It isn't justice. But they're scared.");
            CastTies.Reveal("sarge", "serpico");
            NightShift.AfterFirst(__result, __result.mainDialogue.title, line);
        });
    }
}
