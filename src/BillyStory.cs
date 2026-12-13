using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

// Billy's story. The game left four unfinished visits that read as one man's
// arc: he begs for food, gets a job in Security, comes back selling a "bonus
// from work", and a Security officer turns up asking about meds stolen from
// the Upper Levels Medbay. The mod used to bring them back as separate random
// customers in any order. Here they are one story, in order, and what you do
// at each step carries into the next:
//
//   Hungry   2-3 days in a row he asks for food. He remembers whether you fed
//            him, said sorry, or told him to get a job.
//   Job      a week later he has a Security job and comes to buy a flashlight
//            and a weapon. Feeding him earns you a bigger budget.
//   Bonus    he comes back selling Medbay stock (stolen goods). Buy or refuse.
//   Officer  Security asks who has been selling meds. Name him or don't.
//   After    named: he is arrested and comes back bitter. Covered: maybe he is
//            caught anyway (and whether he names you depends on whether you
//            fed him), or he gets away with it and becomes a friend.
public sealed class BillyState
{
    public int Stage;           // see BillyStory.Stage*
    public int NextDay = -1;    // the next visit is due on or after this day
    public int LastQueued = -1;
    public int HungryVisits;
    public int HungryTarget;
    public int Fed;
    public int Refused;
    public int Insulted;
    public bool Armed;          // you sold him a weapon
    public bool Lit;            // you sold him a flashlight
    public int Spent;
    public int MedsBought;
    public bool MedsRefused;
    public bool Named;          // you named him to Security
    public bool Caught;         // caught anyway, after you covered for him
    public bool NamedYou;       // he told Security where the meds went
    public int ResolveDay = -1;
    public int FriendVisits;
    public bool FellFed;
    public int Reference;       // 0 not asked yet, 1 you vouched, 2 you paid for a shirt, 3 you refused
    public bool Hired;
    public int DrifterVisits;
    public int DrifterFed;
    // The night shift: the off-duty sergeant who buys beer, and Leroy's uniform.
    public string SargeFace;
    public bool SargeMet;
    public bool SargeGone;
    public bool HeardTakes;     // Billy told you "everyone on the night shift takes a little"
    public bool BlamedSarge;    // you pointed Security at the sergeant instead
    public bool UniformSold;    // fired, Billy sold his uniform to Leroy
    // His daughter in the Upper Levels: she comes by once, to meet the
    // shopkeeper he talks about, or to ask about the man found in the vents.
    public int DaughterDay = -1;
    public bool DaughterMet;
    // Another mod sends Billy's cut visits itself: leave him to it, so he
    // doesn't turn up twice with two different stories.
    public bool Native;
}

public static class BillyStory
{
    public const int StageHungry = 0, StageJob = 1, StageBonus = 2, StageOfficer = 3, StageResolve = 4, StageAfter = 5, StageFriend = 6, StageDone = 7;
    // Added later; numbered after the first eight so older saves keep their place.
    public const int StageAsk = 8, StageDrifter = 9, StageDrifterEnd = 10, StageScav = 11;

    private const string SaveKey = "MoreConsequences.Billy";
    private const int FirstDay = 6;
    private static readonly Random Rng = ModRandom.New();

    public static BillyState S = new BillyState();

    public static void Save(Dictionary<string, string> modData) { modData[SaveKey] = JsonConvert.SerializeObject(S); }

    public static void Load(Dictionary<string, string> modData)
    {
        S = new BillyState();
        string json;
        if (modData.TryGetValue(SaveKey, out json) && !string.IsNullOrEmpty(json))
        {
            BillyState r = JsonConvert.DeserializeObject<BillyState>(json);
            if (r != null)
            {
                S = r;
            }
        }

        ModSafety.Try("BillyStory.Alone", Alone);
    }

    public static void Reset() { S = new BillyState(); }

    public static bool IsHim(Person p) { return p != null && p.Unique && p.Name == "Billy"; }

    // Older saves tied him to a family. He sleeps in the vents and has
    // nobody: those ties go, on both sides.
    public static void Alone()
    {
        Person me = Him();
        if (!IsHim(me) || me.Links == null || me.Links.All(l => CastTies.IsBillyTie(l.To)))
        {
            return;
        }

        foreach (Link l in me.Links)
        {
            if (CastTies.IsBillyTie(l.To))
            {
                continue;
            }

            Person other;
            if (l.To != null && People.State.All.TryGetValue(l.To, out other) && other.Links != null)
            {
                other.Links.RemoveAll(x => x.To == me.Id);
            }
        }

        me.Links.RemoveAll(l => !CastTies.IsBillyTie(l.To));
    }

    private static int Today { get { return People.Today(); } }

    private static void Leave()
    {
        PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false);
    }

    private static GameItem Pick { get { return DirectoryMaster.Item("$", true); } }

    public static Person Him() { return People.State.All.Values.FirstOrDefault(IsHim); }

    // ---------------------------------------------------------------- daily

    // Once a day, when the day's customers are drawn: resolve what happened
    // off screen, then send Billy if his next visit is due.
    public static void OnGenerate(StoreClientManager manager)
    {
        if (manager == null || S.Native || (S.Stage == StageDone && !DaughterDue))
        {
            return;
        }

        int today = Today;
        Resolve(today);
        if (S.LastQueued == today)
        {
            return;
        }

        StoreClient c = Due(today);
        if (c != null)
        {
            manager.AddClient(c);
            S.LastQueued = today;
        }
    }

    private static bool DaughterDue { get { return S.DaughterDay >= 0 && !S.DaughterMet && Today >= S.DaughterDay; } }

    private static StoreClient Due(int today)
    {
        if (DaughterDue)
        {
            return Daughter();
        }

        if (S.Stage == StageDone)
        {
            return null;
        }

        if (S.Stage == StageHungry && S.HungryVisits == 0)
        {
            return today >= FirstDay && Rng.Next(100) < 12 ? Make() : null;
        }

        if (S.Stage == StageResolve || S.NextDay < 0 || today < S.NextDay)
        {
            return null;
        }

        return Make();
    }

    // The visit for where the story is now (also used by the debug queue).
    public static StoreClient Make()
    {
        return Own(MakeVisit);
    }

    // Set while the mod itself builds one of his visits.
    public static bool Making;

    public static StoreClient Own(Func<StoreClient> make)
    {
        bool was = Making;
        Making = true;
        try
        {
            return make();
        }
        finally
        {
            Making = was;
        }
    }

    // One of the game's Billy visits made by someone else.
    public static void Seen()
    {
        if (!Making)
        {
            S.Native = true;
        }
    }

    private static StoreClient MakeVisit()
    {
        StoreClient c;
        switch (S.Stage)
        {
            case StageHungry:
            case StageDrifter: c = StoreClientListUnused.CreateBilly1(); break;
            case StageAsk: c = Ask(); break;
            case StageJob: c = StoreClientListUnused.CreateBilly2(); break;
            case StageBonus: c = StoreClientListUnused.CreateBilly3(); break;
            case StageOfficer: return StoreClientListUnused.CreateBillySecOfficier();
            case StageAfter: c = After(); break;
            case StageFriend: c = Friend(); break;
            case StageScav: c = Scav(); break;
            default: return null;
        }

        if (c != null)
        {
            c.spriteName = Face;
        }

        return c;
    }

    // His clothes follow his life: the drifter's coat while he has nothing,
    // the night-shift uniform while he has the job.
    public static string Face
    {
        get
        {
            bool uniform = S.Stage == StageJob || S.Stage == StageBonus || S.Stage == StageFriend
                || (S.Stage == StageAfter && !S.Named && !S.Caught);
            return uniform && global::Faces.Exists("billy_sec") ? "billy_sec" : "billy";
        }
    }

    private static void Resolve(int today)
    {
        if (S.Stage == StageDrifterEnd && today >= S.ResolveDay)
        {
            DrifterEnd();
            return;
        }

        if (S.Stage != StageResolve || today < S.ResolveDay)
        {
            return;
        }

        if (S.BlamedSarge)
        {
            NightShift.ResolveBlame();
            Next(StageAfter, 4, 6);
            return;
        }

        if (S.Named)
        {
            News.Add(Tr.T("Security guard held over Medbay theft"), Tr.T("A Lower Levels recruit, three weeks on the night shift, was taken into holding over the theft of bandages, injectors and antibiotics from the Upper Levels Medbay. \"We clean our own house,\" a spokesperson said."), 3);
            Notice.Log(Tr.T("Billy was arrested for the Medbay theft and lost his Security job. He'll be in holding for a while."), Notice.Neutral);
            Next(StageAfter, 14, 20);
            return;
        }

        // You covered for him. Someone on the shift may talk anyway.
        S.Caught = Force >= 0 ? Force == 1 : Rng.Next(100) < 45;
        Force = -1;
        if (!S.Caught)
        {
            Notice.Log(Tr.T("Security closed the Medbay theft without a name. Billy still has his job."), Notice.Neutral);
            Next(StageAfter, 4, 6);
            return;
        }

        S.UniformSold = true;
        News.Add(Tr.T("Medbay thief dismissed"), Tr.T("Security has dismissed a night-shift guard over the Upper Levels Medbay theft. No charges have been filed. The stolen stock has not been recovered."), 3);
        if (S.Reference == 1)
        {
            Rep.Mod(StoreClient.FACTION_SECURITY, -2);
            Notice.Log(Tr.T("You vouched for Billy when he applied, and you told the officer you'd seen nothing. Security remembers both: -2."), Notice.Bad);
        }

        // Asked where the meds went. A man you fed keeps your name out of it.
        S.NamedYou = S.MedsBought > 0 && S.Fed == 0;
        if (S.NamedYou)
        {
            Rep.Mod(StoreClient.FACTION_SECURITY, -3);
            Aftermath.AddInspectionPressure(7);
            Notice.Log(Tr.T("Billy was fired over the Medbay theft, and he told Security where the meds went: your shop. Security -3, and inspections come sooner for a week."), Notice.Bad);
        }
        else
        {
            Notice.Log(S.MedsBought > 0
                ? Tr.T("Billy was fired over the Medbay theft. They asked him who bought the meds. He didn't say.")
                : Tr.T("Billy was fired over the Medbay theft."), Notice.Neutral);
        }

        Next(StageAfter, 5, 8);
    }

    private static void Next(int stage, int min, int max)
    {
        S.Stage = stage;
        S.NextDay = Today + min + Rng.Next(max - min + 1);
    }

    // ---------------------------------------------------------------- hungry

    // The intro lines before his three answers (BillyPatch builds the rest).
    public static Dialogue HungryIntro(StoreClient c, Dialogue d)
    {
        string me = c.displayName;
        if (S.Stage == StageAfter && S.Caught)
        {
            return d.SetText(me, Tr.T("Hey. It's Billy.")).NextDialogue()
                .SetText(me, Tr.T("No badge, no pay, no bunk. Back where I started.")).NextDialogue()
                .SetText(me, Tr.T("They took the badge. I sold the uniform to some young guy, Leroy. Fifty credits and a hot meal.")).NextDialogue()
                .SetText(me, S.NamedYou ? Tr.T("They asked me who bought the meds. I told them. I was scared, I'm sorry.") : S.MedsBought > 0 ? Tr.T("They asked me who bought the meds. I didn't say. Figured I owed you that.") : Tr.T("Somebody on the shift talked. Can't even blame him.")).NextDialogue()
                .SetText(me, Tr.T("Can you spare some food? Like before?"));
        }

        if (S.Stage == StageDrifter)
        {
            switch (S.DrifterVisits)
            {
                case 0:
                    return d.SetText(me, S.Reference == 2 ? Tr.T("I wore the shirt you paid for. They still said no.") : Tr.T("They said no. No reference, no badge.")).NextDialogue()
                        .SetText(me, Tr.T("So it's the vents again. At least I know which ones stay warm. I installed half of them.")).NextDialogue()
                        .SetText(me, Tr.T("Could you spare anything?"));
                case 1:
                    return d.SetText(me, Tr.T("Cold week. The Upper Levels turned the heat down on Deck 4 again.")).NextDialogue()
                        .SetText(me, Tr.T("Thirty years I was the one they called to turn it back up.")).NextDialogue()
                        .SetText(me, NellisLine()).NextDialogue()
                        .SetText(me, Tr.T("Anything to eat?"));
                default:
                    CastTies.Reveal("billy", CastTies.BillyDaughter);
                    return d.SetText(me, Tr.T("Still here. Mostly.")).NextDialogue()
                        .SetText(me, Tr.T("I have a daughter in the Upper Levels. Nine years. She doesn't know where I sleep.")).NextDialogue()
                        .SetText(me, Tr.T("Sorry. You didn't ask. Food?"));
            }
        }

        if (S.HungryVisits == 0)
        {
            return d.SetText(me, Tr.T("Hello, I am Billy")).NextDialogue()
                .SetText(me, Tr.T("Can you please spare some food?")).NextDialogue()
                .SetText(me, Tr.T("I don't have any money."));
        }

        if (S.Fed > 0)
        {
            return d.SetText(me, Tr.T("Hi again. It's Billy.")).NextDialogue()
                .SetText(me, Tr.T("What you gave me last time, I made it last two days.")).NextDialogue()
                .SetText(me, Tr.T("Thirty-one years I fixed the pipes on Deck 4. Then the Upper Levels sold the maintenance contract, and me with it.")).NextDialogue()
                .SetText(me, Tr.T("Could you spare a little more?"));
        }

        if (S.Insulted > 0)
        {
            return d.SetText(me, Tr.T("Billy again. I'm looking for a job, I swear.")).NextDialogue()
                .SetText(me, Tr.T("Nobody hires someone who sleeps in the vents.")).NextDialogue()
                .SetText(me, Tr.T("So... food?"));
        }

        return d.SetText(me, Tr.T("It's Billy again. I know you said you can't.")).NextDialogue()
            .SetText(me, Tr.T("I just haven't eaten since.")).NextDialogue()
            .SetText(me, Tr.T("Anything at all?"));
    }

    private static string NellisLine()
    {
        CastTies.Reveal("billy", "nellis");
        return Tr.T("Nellis, the Chief Engineer, was my foreman back then. He fought the sale. Lost.");
    }

    public static bool InFall { get { return S.Stage == StageAfter && S.Caught; } }

    // kind: 0 fed, 1 sorry, 2 "get a job"
    public static void OnHungryAnswer(int kind)
    {
        if (kind == 1)
        {
            S.Refused++;
        }
        else if (kind == 2)
        {
            S.Insulted++;
        }

        if (InFall)
        {
            S.Stage = StageDone;
            S.FellFed = kind == 0;
            if (kind != 0)
            {
                Notice.Log(Tr.T("Billy left without a word. Nobody on the corridor has seen him since."), Notice.Neutral);
            }

            return;
        }

        if (S.Stage == StageDrifter)
        {
            S.DrifterVisits++;
            if (S.DrifterVisits >= 3)
            {
                S.Stage = StageDrifterEnd;
                S.ResolveDay = Today + 5 + Rng.Next(4);
            }
            else
            {
                S.NextDay = Today + 7 + Rng.Next(6);
            }

            return;
        }

        if (S.Stage != StageHungry)
        {
            return;
        }

        if (S.HungryVisits == 0)
        {
            S.HungryTarget = 2 + Rng.Next(2);
        }

        S.HungryVisits++;
        if (S.HungryVisits >= S.HungryTarget || S.Fed >= 2)
        {
            Next(StageAsk, 3, 5);
            News.Add(Tr.T("Security hiring in the Lower Levels"), Tr.T("Security is taking on night-shift guards from the Lower Levels. No experience needed. A bunk and two meals a day come with the badge."), 3);
        }
        else
        {
            S.NextDay = Today + 1;
        }
    }

    // Food actually changed hands.
    public static void OnFed()
    {
        S.Fed++;
        if (S.Stage == StageDrifter || S.Stage == StageDrifterEnd)
        {
            S.DrifterFed++;
        }

        Person p = Him();
        if (p != null)
        {
            People.AddTrust(p, 1.0);
        }

        if (S.Stage == StageDone && S.FellFed)
        {
            S.FellFed = false;
            Notice.Log(Tr.T("You fed Billy again, after everything. He said he'd pay you back one day, and left before you could answer."), Notice.Good);
        }
    }

    // ---------------------------------------------------------------- the reference

    // Security is hiring, and they want someone with a business license to
    // vouch for him. Whether he gets the job is up to you.
    private static StoreClient Ask()
    {
        StoreClient c = Billy("billyAsk", StoreClient.ClientIntent.DIALOGUE);
        string me = c.displayName;
        string why = S.Fed > 0 ? Tr.T("You're the only one who ever gave me anything. Would you put your name down for me?")
            : S.Insulted > 0 ? Tr.T("You told me to get a job. Well. They want someone to vouch for me.")
            : Tr.T("I know you don't owe me anything. But you're the only shopkeeper who knows my name.");

        Dialogue yes = new Dialogue();
        yes.SetText("PLAYER", Tr.T("I'll vouch for you.")).NextDialogue()
            .SetText(me, Tr.T("You... thank you. I won't make you regret it."))
            .SetEndAction(() =>
            {
                S.Reference = 1;
                S.Hired = true;
                Person p = Him();
                if (p != null)
                {
                    People.AddTrust(p, 2.0);
                }

                Notice.Log(Tr.T("You vouched for Billy with Security. Your name is on his application now, for better or worse."), Notice.Good);
                Next(StageJob, 5, 7);
                Leave();
            });

        Dialogue shirt = new Dialogue();
        shirt.SetText("PLAYER", Tr.T("Here's 20₵ for a clean shirt. Try without me.")).NextDialogue()
            .SetText(me, Tr.T("A clean shirt. They might still say yes."))
            .SetEndAction(() =>
            {
                PlayerStore.Instance.ModCash(-20, true);
                S.Reference = 2;
                S.Hired = Rng.Next(100) < 50;
                if (S.Hired)
                {
                    Next(StageJob, 6, 8);
                }
                else
                {
                    Next(StageDrifter, 6, 9);
                }

                Leave();
            });

        Dialogue no = new Dialogue();
        no.SetText("PLAYER", Tr.T("I don't vouch for people.")).NextDialogue()
            .SetText(me, Tr.T("Right. Of course. Sorry I asked."))
            .SetEndAction(() =>
            {
                S.Reference = 3;
                S.Hired = false;
                Next(StageDrifter, 6, 9);
                Leave();
            });

        c.mainDialogue.SetText(me, Tr.T("Billy again. No, not food this time.")).NextDialogue()
            .SetText(me, Tr.T("Security is hiring for the night shift. A bunk and two meals a day.")).NextDialogue()
            .SetText(me, Tr.T("They want a reference. Somebody with a business license.")).NextDialogue()
            .SetText(me, why)
            .AddChoice(Pick, "", "", yes)
            .AddChoice(Pick, "", "", shirt, null, () => PlayerStore.Instance.playerCash >= 20)
            .AddChoice(Pick, "", "", no);
        c.CompleteClientCreation();
        return c;
    }

    // ---------------------------------------------------------------- no job

    // Three drifter visits, then what came of him: a man people kept feeding
    // finds his feet with a scav crew; a man nobody fed does not make it.
    private static void DrifterEnd()
    {
        if (S.DrifterFed >= 2)
        {
            Next(StageScav, 2, 4);
            return;
        }

        S.Stage = StageDone;
        if (S.DrifterFed == 1)
        {
            Notice.Log(Tr.T("Nobody on the corridor has seen Billy for a while. The vent he slept by is empty."), Notice.Neutral);
            return;
        }

        News.Add(Tr.T("Man found dead in Deck 4 ventilation"), Tr.T("Maintenance crews found the body of an elderly man in a Deck 4 ventilation shaft during a routine heat-flow check. He had no ID. A former maintenance worker identified him as a pipe-fitter laid off years ago."), 4);
        Notice.Log(Tr.T("The man they found in the Deck 4 vents was Billy."), Notice.Bad);
        S.DaughterDay = Today + 8 + Rng.Next(5);
        Person p = Him();
        if (p != null)
        {
            p.Fate = People.Dead;
            p.FateDay = Today;
        }
    }

    private static StoreClient Scav()
    {
        StoreClient c = Billy("billyScav", StoreClient.ClientIntent.DIALOGUE);
        string me = c.displayName;
        int gift = 30 + 10 * Math.Min(S.DrifterFed, 4);
        c.mainDialogue.SetText(me, Tr.T("Look at me! Still ugly, but fed.")).NextDialogue()
            .SetText(me, Tr.T("A scav crew took me on. They needed someone who knows the vents, and nobody knows them like I do.")).NextDialogue()
            .SetText(me, Tr.T("First wage I've had in two years. You kept me alive long enough to earn it.")).NextDialogue()
            .SetText(me, Tr.T("Here. From my first haul."))
            .SetEndAction(() =>
            {
                PlayerStore.Instance.ModCash(gift, true);
                Notice.Log(string.Format(Tr.T("Billy found work with a scav crew, running the vents he used to fix. He left {0}₵ on the counter from his first haul."), gift), Notice.Good);
                S.Stage = StageDone;
                Leave();
            });
        c.CompleteClientCreation();
        return c;
    }

    // ---------------------------------------------------------------- job

    public static void DressJob(StoreClient c)
    {
        string me = c.displayName;
        c.clientBuyingIdList.Add("flashlight");
        foreach (string tag in new[] { "WEAPON", "MELEE_WEAPON", "TOOL" })
        {
            if (!c.clientBuyingTagList.Contains(tag))
            {
                c.clientBuyingTagList.Add(tag);
            }
        }

        c.SetBudget(S.Fed > 0 ? 160 : 100);
        string why = S.Reference == 1
            ? Tr.T("Your name got me this. They said a shopkeeper's word still counts for something down here.")
            : S.Fed > 0
            ? Tr.T("When I had nothing, you fed me. So you get my first paycheck.")
            : S.Insulted > 0 ? Tr.T("You told me to get a job. So I got one. Don't look so surprised.")
            : Tr.T("Times were tough for both of us. Not anymore.");

        c.mainDialogue = new Dialogue();
        c.mainDialogue.SetText(me, Tr.T("Hello, I am back")).NextDialogue()
            .SetText(me, Tr.T("I am here to buy some equipment.")).NextDialogue()
            .SetText(me, Tr.T("It's for my new job!")).NextDialogue()
            .SetText("PLAYER", Tr.T("You got a job?")).NextDialogue()
            .SetText(me, Tr.T("It's in security. Night shift.")).NextDialogue()
            .SetText(me, Tr.T("Uniform's two sizes too big. Still the best thing I've worn in years.")).NextDialogue()
            .SetText(me, why).NextDialogue()
            .SetText(me, Tr.T("I need a flashlight")).NextDialogue()
            .SetText(me, Tr.T("and some kind of weapon.")).NextDialogue()
            .SetText(me, Tr.T("If you don't have any, I'll find it somewhere else."))
            .SetEndAction(() => { if (S.Stage == StageJob) { Next(StageBonus, 7, 10); } });
    }

    public static void OnSoldToBilly(GameItem item, int value)
    {
        if (item == null)
        {
            return;
        }

        S.Spent += Math.Max(0, value);
        if (item.identifier == "flashlight")
        {
            S.Lit = true;
        }
        else if (item.IsGameItemType("WEAPON") || item.IsGameItemType("MELEE_WEAPON") || item.IsTag("WEAPON"))
        {
            S.Armed = true;
        }
    }

    // ---------------------------------------------------------------- bonus

    private static readonly string[] Meds = { "hemostatic_bandage_item", "hemostatic_bandage_item", "pink_injector", "pink_injector", "phagimycin_pill", "phagimycin_pill" };

    public static void DressBonus(StoreClient c)
    {
        string me = c.displayName;
        c.isOfferWholesale = true;
        c.wholesaleDiscount = -30;

        string shift = S.Armed
            ? Tr.T("The weapon you sold me? Haven't had to use it. Mostly I stand by the Medbay doors all night.")
            : Tr.T("Never found a weapon. They gave me a stick. Mostly I stand by the Medbay doors all night.");

        Dialogue ask = new Dialogue();
        ask.SetText("PLAYER", Tr.T("Where did you get this?")).NextDialogue()
            .SetText(me, Tr.T("It's a bonus from work.")).NextDialogue()
            .SetText(me, Tr.T("Everyone on the night shift takes a little. Up there they never count.")).NextDialogue()
            .SetText(me, NightShiftSargeSays()).NextDialogue()
            .SetText(me, Tr.T("You gonna take it or what?"))
            .SetEndAction(() =>
            {
                S.HeardTakes = true;
                foreach (string id in Meds)
                {
                    PlayerStore.Instance.AddDirectSellingItemToTable(id, isStolen: true, forcedHeat: 60);
                }

                if (S.Stage == StageBonus)
                {
                    Next(StageOfficer, 2, 4);
                }
            });

        Dialogue no = new Dialogue();
        no.SetText("PLAYER", Tr.T("I'm not buying Medbay stock, Billy.")).NextDialogue()
            .SetText(me, Tr.T("It's not like that.")).NextDialogue()
            .SetText(me, S.Fed > 0 ? Tr.T("You of all people. Fine. Someone else will.") : Tr.T("Fine. Someone else will."))
            .SetEndAction(() =>
            {
                S.MedsRefused = true;
                if (S.Stage == StageBonus)
                {
                    Next(StageOfficer, 2, 4);
                }

                Leave();
            });

        c.mainDialogue = new Dialogue();
        c.mainDialogue.SetText(me, Tr.T("Hello, It's me, Billy!")).NextDialogue()
            .SetText(me, shift).NextDialogue()
            .SetText(me, Tr.T("I got some stuff for sale."))
            .AddChoice(Pick, "", "", ask)
            .AddChoice(Pick, "", "", no);
    }

    private static string NightShiftSargeSays()
    {
        return S.SargeMet ? Tr.T("That's what my sergeant says. Mercer. You've met him, he buys his beer here.") : Tr.T("That's what my sergeant says, anyway.");
    }

    public static void OnBoughtFromBilly(GameItem item)
    {
        if (item != null)
        {
            S.MedsBought++;
        }
    }

    // ---------------------------------------------------------------- officer

    public static void DressOfficer(StoreClient c)
    {
        string me = c.displayName;
        Dialogue name = new Dialogue();
        Dialogue d = name.SetText("PLAYER", S.MedsRefused || S.MedsBought == 0 ? Tr.T("A guard named Billy. He tried to sell me some.") : Tr.T("A guard named Billy. He was selling them.")).NextDialogue();
        if (S.MedsBought > 0)
        {
            d = d.SetText(me, Tr.T("Selling them. To you, by the sound of it.")).NextDialogue()
                .SetText(me, Tr.T("I'll let that go, this once. Don't buy from him again.")).NextDialogue();
        }
        else
        {
            d = d.SetText(me, Tr.T("Billy. That's one of ours.")).NextDialogue();
        }

        if (S.Reference == 1)
        {
            d = d.SetText(me, Tr.T("The one you vouched for, if I remember his file. That took something to say.")).NextDialogue();
        }

        d.SetText(me, Tr.T("Thank you, merchant. Security won't forget it."))
            .SetEndAction(() =>
            {
                S.Named = true;
                Rep.Mod(StoreClient.FACTION_SECURITY, S.MedsBought > 0 ? 1 : 2);
                Person billy = Him();
                if (billy != null)
                {
                    People.Hate(billy, Tr.T("you named him to Security"));
                }

                Notice.Log(Tr.T("You named Billy to Security over the Medbay theft."), Notice.Neutral);
                S.Stage = StageResolve;
                S.ResolveDay = Today + 1;
                Leave();
            });

        Dialogue quiet = new Dialogue();
        quiet.SetText("PLAYER", Tr.T("Haven't seen anything.")).NextDialogue()
            .SetText(me, S.Reference == 1 ? Tr.T("Hm. You vouched for one of our new night guards, didn't you? If you hear anything, you know where to find us.") : Tr.T("If you do, you know where to find us."))
            .SetEndAction(() =>
            {
                S.Stage = StageResolve;
                S.ResolveDay = Today + 2;
                Leave();
            });

        Dialogue sarge = new Dialogue();
        sarge.SetText("PLAYER", Tr.T("Ask Sergeant Mercer. He tells his new guards everyone takes a little.")).NextDialogue()
            .SetText(me, Tr.T("Mercer. That would explain a few things.")).NextDialogue()
            .SetText(me, Tr.T("Thank you, merchant. We'll start at the top of that shift."))
            .SetEndAction(() =>
            {
                NightShift.OnBlamed();
                S.Stage = StageResolve;
                S.ResolveDay = Today + 1;
                Leave();
            });

        c.mainDialogue = new Dialogue();
        c.mainDialogue.SetText(me, Tr.T("Hello merchant.")).NextDialogue()
            .SetText(me, Tr.T("We are looking for a suspect,")).NextDialogue()
            .SetText(me, Tr.T("who robbed the Upper Level Medbay storage earlier.")).NextDialogue()
            .SetText(me, Tr.T("Bandages, injectors, antibiotics. Walked out on the night shift.")).NextDialogue()
            .SetText(me, Tr.T("Have you seen anyone suspicious, selling meds?"))
            .AddChoice(Pick, "", "", name)
            .AddChoice(Pick, "", "", quiet);
        if (NightShift.CanBlame)
        {
            Dialogue ask = c.mainDialogue;
            int guard = 0;
            while (ask != null && (ask.choices == null || ask.choices.Count == 0) && guard++ < 20)
            {
                ask = ask.nextDialogue;
            }

            if (ask != null)
            {
                ask.AddChoice(Pick, "", "", sarge);
            }
        }
    }

    // ---------------------------------------------------------------- after

    private static StoreClient Billy(string id, StoreClient.ClientIntent intent)
    {
        StoreClient c = new StoreClient();
        c.identifier = id;
        c.displayName = "Billy";
        c.spriteName = "billy";
        c.clientIntent = intent;
        return c;
    }

    private static StoreClient After()
    {
        // Fired after you covered for him: back to asking for food.
        if (S.Caught)
        {
            return StoreClientListUnused.CreateBilly1();
        }

        StoreClient c = Billy("billy4", StoreClient.ClientIntent.DIALOGUE);
        string me = c.displayName;
        if (S.Named)
        {
            Dialogue sorry = new Dialogue();
            sorry.SetText("PLAYER", Tr.T("I'm sorry, Billy.")).NextDialogue()
                .SetText(me, Tr.T("Yeah. Me too."))
                .SetEndAction(() => End(Tr.T("Billy came by after his release, to look you in the eye. He won't be back."), Notice.Neutral));

            Dialogue hard = new Dialogue();
            hard.SetText("PLAYER", Tr.T("You stole from a hospital, Billy.")).NextDialogue()
                .SetText(me, Tr.T("I stole from people who'd never miss it.")).NextDialogue()
                .SetText(me, Tr.T("You'd know all about that, shopkeeper."))
                .SetEndAction(() => End(Tr.T("Billy came by after his release, to look you in the eye. He won't be back."), Notice.Neutral));

            c.mainDialogue.SetText(me, Tr.T("Hey. Remember me?")).NextDialogue()
                .SetText(me, Tr.T("Three weeks in holding.")).NextDialogue()
                .SetText(me, Tr.T("They took the badge. The pay. The bunk that came with it.")).NextDialogue()
                .SetText(me, S.Fed > 0 ? Tr.T("You fed me once. I thought that meant something.") : Tr.T("You never liked me anyway.")).NextDialogue()
                .SetText(me, Tr.T("Don't worry. I'm not here to beg."))
                .AddChoice(Pick, "", "", sorry)
                .AddChoice(Pick, "", "", hard);
        }
        else
        {
            int gift = 40 + 30 * Math.Min(S.Fed, 3);
            Dialogue g = c.mainDialogue.SetText(me, Tr.T("Hey! It's Billy.")).NextDialogue();
            g = S.BlamedSarge
                ? g.SetText(me, Tr.T("They took Mercer's stripes. Sent him to the docks.")).NextDialogue()
                    .SetText(me, Tr.T("Kept me on, on probation. You could have said my name. You didn't.")).NextDialogue()
                : g.SetText(me, Tr.T("They questioned the whole night shift.")).NextDialogue()
                    .SetText(me, Tr.T("Somebody told them they hadn't seen anything. That was you. I know it was.")).NextDialogue();
            g
                .SetText(me, Tr.T("I'm done taking stuff. I mean it.")).NextDialogue()
                .SetText(me, Tr.T("Here. For once I'm the one giving something."))
                .SetEndAction(() =>
                {
                    PlayerStore.Instance.ModCash(gift, true);
                    Rep.Mod(StoreClient.FACTION_SECURITY, 1);
                    Person p = Him();
                    if (p != null)
                    {
                        People.AddTrust(p, 2.0);
                    }

                    Notice.Log(string.Format(Tr.T("Billy came back to thank you for keeping quiet, and left {0}₵ on the counter. He still has his job, and a friend on the night shift is worth something."), gift), Notice.Good);
                    Next(StageFriend, 10, 16);
                    Leave();
                });
        }

        c.CompleteClientCreation();
        return c;
    }

    private static void End(string log, string hex)
    {
        Notice.Log(log, hex);
        S.Stage = StageDone;
        Leave();
    }

    // A regular now: off duty, buying, with news from the night shift.
    private static StoreClient Friend()
    {
        StoreClient c = Billy("billy5", StoreClient.ClientIntent.BUY);
        string me = c.displayName;
        foreach (string tag in new[] { "FOOD", "TREAT", "BREVAGE", "AMMUNITION", "TOOL" })
        {
            c.clientBuyingTagList.Add(tag);
        }

        c.SetBudget(150);
        string[][] talk =
        {
            new[] { Tr.T("Payday! Billy's buying."), Tr.T("They put me on the Upper Levels doors now. The coffee up there is real.") },
            new[] { Tr.T("Off duty. Don't tell anyone I'm in a shop like this."), Tr.T("I wrote my daughter a letter. First one in nine years. Upper Levels post costs a day's pay.") },
            new[] { Tr.T("Hey, it's Billy."), S.Insulted > 0 ? Tr.T("A rookie asked me how I got the job. I told him a shopkeeper told me to go get one.") : Tr.T("A rookie asked me how I got the job. I told him a shopkeeper fed me until I could get one.") },
            new[] { Tr.T("Evening, shopkeeper."), Tr.T("She wrote back. She wants to meet. Me, in a uniform. Can you believe it?") },
            new[] { Tr.T("Evening, shopkeeper."), Tr.T("Still standing by doors all night. Still better than the vents.") },
        };
        string[] lines = talk[S.FriendVisits % talk.Length];
        if (S.FriendVisits % talk.Length == 1 || S.FriendVisits % talk.Length == 3)
        {
            CastTies.Reveal("billy", CastTies.BillyDaughter);
        }

        c.mainDialogue.SetText(me, lines[0]).NextDialogue()
            .SetText(me, lines[1])
            .SetEndAction(() =>
            {
                if (S.FriendVisits % talk.Length == 3 && S.DaughterDay < 0)
                {
                    S.DaughterDay = Today + 6 + Rng.Next(4);
                }

                S.FriendVisits++;
                S.NextDay = Today + 10 + Rng.Next(7);
            });
        c.placeRightItemWhenSellingToDialogue = new Dialogue().SetText(me, Tr.T("That's good."));
        c.acceptDealDialogue = new Dialogue().SetText(me, Tr.T("Deal."));
        c.allDoneDialogue = new Dialogue().SetText(me, Tr.T("See you around!")).SetEndAction(() => DialogUIManager.Instance.CurrentClientLeave());
        c.CompleteClientCreation();
        return c;
    }

    // ---------------------------------------------------------------- his daughter

    public static StoreClient Daughter()
    {
        CastTies.Apply();
        Person her;
        People.State.All.TryGetValue(CastTies.BillyDaughter, out her);
        StoreClient c = new StoreClient();
        c.identifier = "md_billy_daughter";
        c.displayName = Tr.T("Upper Levels Clerk");
        c.spriteName = her != null && !string.IsNullOrEmpty(her.Sprite) ? her.Sprite : SpriteDict.GetRandomUpperFemaleSpriteName();
        c.clientFaction = "FACTION_UPPER_LEVEL";
        c.clientIntent = StoreClient.ClientIntent.DIALOGUE;
        c.dismissable = true;
        if (her != null)
        {
            her.OffScreen = false;
            People.Adopt(c, her.Id, her.Name, her.Trait);
        }

        string me = c.displayName;
        Person dad = Him();
        bool dead = dad != null && dad.Fate == People.Dead;
        CastTies.Reveal("billy", CastTies.BillyDaughter);
        if (dead)
        {
            Dialogue fed = new Dialogue();
            fed.SetText("PLAYER", Tr.T("He came here for food. I gave him what I could.")).NextDialogue()
                .SetText(me, Tr.T("...Thank you. At least somebody did."))
                .SetEndAction(() => Met(Tr.T("Billy's daughter came by. You told her you fed him when you could."), Notice.Neutral));
            Dialogue told = new Dialogue();
            told.SetText("PLAYER", Tr.T("He talked about you. Every time.")).NextDialogue()
                .SetText(me, Tr.T("He did?")).NextDialogue()
                .SetText(me, Tr.T("I wrote to him last month. First time in nine years. The letter came back. No address."))
                .SetEndAction(() => Met(Tr.T("Billy's daughter came by. You told her he talked about her."), Notice.Neutral));
            Dialogue no = new Dialogue();
            no.SetText("PLAYER", Tr.T("I didn't really know him.")).NextDialogue()
                .SetText(me, Tr.T("No. Nobody did, it seems."))
                .SetEndAction(() => Met(Tr.T("Billy's daughter came by, asking about him. You didn't have much to tell her."), Notice.Neutral));

            Dialogue q = c.mainDialogue.SetText(me, Tr.T("Excuse me. I'm looking for anyone who knew a man named Billy.")).NextDialogue()
                .SetText(me, Tr.T("Security says they found him in a vent on Deck 4. They say he was my father.")).NextDialogue()
                .SetText(me, Tr.T("Someone on the corridor said he used to come to this shop.")).NextDialogue()
                .SetText(me, Tr.T("Did you know him?"));
            if (S.Fed > 0)
            {
                q.AddChoice(Pick, "", "", fed);
            }

            q.AddChoice(Pick, "", "", told).AddChoice(Pick, "", "", no);
        }
        else
        {
            string why = S.Reference == 1 ? Tr.T("He says you put your name on his application when nobody else would.")
                : S.Fed > 0 ? Tr.T("He says you fed him when nobody else would.")
                : Tr.T("He says this is the only shop on Deck 4 that ever let him through the door.");
            c.mainDialogue.SetText(me, Tr.T("Hi. You must be the shopkeeper.")).NextDialogue()
                .SetText(me, string.Format(Tr.T("I'm {0}. Billy's daughter."), her != null ? Names.First(her.Name) : "Ada")).NextDialogue()
                .SetText(me, why).NextDialogue()
                .SetText(me, Tr.T("Nine years I didn't know if he was alive. Now he walks me to the lift after his shift.")).NextDialogue()
                .SetText(me, Tr.T("I didn't know what to bring. So: thank you."))
                .SetEndAction(() =>
                {
                    Rep.Mod("FACTION_UPPER_LEVEL", 2);
                    Met(Tr.T("Billy's daughter came down from the Upper Levels to thank you. Upper Levels reputation +2."), Notice.Good);
                });
        }

        c.CompleteClientCreation();
        return c;
    }

    private static void Met(string log, string hex)
    {
        S.DaughterMet = true;
        Notice.Log(log, hex);
        Leave();
    }

    public static bool IsBilly(StoreClient c)
    {
        return c != null && c.identifier != null && c.identifier.StartsWith("billy", StringComparison.Ordinal) && c.identifier != "billy3Officier";
    }

    // One line for the People tab.
    public static string Status()
    {
        switch (S.Stage)
        {
            case StageHungry: return S.HungryVisits == 0 ? Tr.T("Hungry, asking around for food") : string.Format(Tr.T("Hungry. You fed him {0} time(s)"), S.Fed);
            case StageAsk: return Tr.T("Looking for work");
            case StageJob: return S.Reference == 1 ? Tr.T("Hired by Security, on your word") : Tr.T("Hired by Security");
            case StageDrifter:
            case StageDrifterEnd: return Tr.T("Sleeping in the vents. Security turned him down");
            case StageScav: return Tr.T("Running the vents with a scav crew");
            case StageBonus:
            case StageOfficer: return Tr.T("Night-shift Security guard");
            case StageResolve: return Tr.T("Security is looking into the Medbay theft");
            case StageAfter: return S.Named ? Tr.T("In holding, over the Medbay theft") : S.Caught ? Tr.T("Fired from Security") : Tr.T("Night-shift Security guard");
            case StageFriend: return Tr.T("Security guard, and a friend");
            default:
                Person p = Him();
                if (p != null && p.Fate == People.Dead) return Tr.T("Found dead in the Deck 4 vents");
                return S.Named ? Tr.T("Gone. Holds it against you") : Tr.T("Gone");
        }
    }

    public static string Debug()
    {
        return "billy stage " + S.Stage + " next " + S.NextDay + " fed " + S.Fed + "/" + S.Refused + "/" + S.Insulted + " visits " + S.HungryVisits + "/" + S.HungryTarget + " armed " + S.Armed + " lit " + S.Lit + " meds " + S.MedsBought + (S.MedsRefused ? " refused" : "") + " named " + S.Named + " caught " + S.Caught + " namedYou " + S.NamedYou + " resolve " + S.ResolveDay + " friend " + S.FriendVisits + " ref " + S.Reference + " hired " + S.Hired + " drifter " + S.DrifterVisits + "/" + S.DrifterFed + " face " + Face + (S.Native ? " NATIVE" : "");
    }

    public static int Force = -1;

    public static string Tick(string how)
    {
        Force = how == "caught" ? 1 : how == "free" ? 0 : -1;
        if (S.Stage == StageResolve || S.Stage == StageDrifterEnd)
        {
            S.ResolveDay = Today;
        }

        Resolve(Today);
        return Debug();
    }

    public static string SetStage(int stage)
    {
        S.Stage = stage;
        S.NextDay = Today;
        S.LastQueued = -1;
        if (stage == StageResolve || stage == StageDrifterEnd)
        {
            S.ResolveDay = Today;
        }

        return Debug();
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientListUnused), "CreateBilly2")]
public static class BillyJobPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    [HarmonyLib.HarmonyPriority(HarmonyLib.Priority.Low)]
    public static void Postfix(StoreClient __result)
    {
        ModSafety.Try("BillyJobPatch", () => BillyStory.DressJob(__result));
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientListUnused), "CreateBilly3")]
public static class BillyBonusPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    [HarmonyLib.HarmonyPriority(HarmonyLib.Priority.Low)]
    public static void Postfix(StoreClient __result)
    {
        ModSafety.Try("BillyBonusPatch", () => BillyStory.DressBonus(__result));
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientListUnused), "CreateBillySecOfficier")]
public static class BillyOfficerPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    [HarmonyLib.HarmonyPriority(HarmonyLib.Priority.Low)]
    public static void Postfix(StoreClient __result)
    {
        ModSafety.Try("BillyOfficerPatch", () => BillyStory.DressOfficer(__result));
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreReputation), "OnItemTraded")]
public static class BillyTradePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient storeClient, bool isPlayerSold, GameItem gameItem)
    {
        ModSafety.Try("BillyTradePatch", () =>
        {
            if (storeClient == null || gameItem == null)
            {
                return;
            }

            if (storeClient.identifier == "billy2" && isPlayerSold)
            {
                BillyStory.OnSoldToBilly(gameItem, (int)gameItem.GetNegociatedValue());
            }
            else if (storeClient.identifier == "billy3" && !isPlayerSold)
            {
                BillyStory.OnBoughtFromBilly(gameItem);
            }
        });
    }
}

[HarmonyLib.HarmonyPatch]
public static class BillyNativePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        foreach (string m in new[] { "CreateBilly1", "CreateBilly2", "CreateBilly3", "CreateBillySecOfficier" })
        {
            System.Reflection.MethodBase mb = HarmonyLib.AccessTools.Method(typeof(StoreClientListUnused), m);
            if (mb != null)
            {
                yield return mb;
            }
        }
    }

    public static void Postfix()
    {
        ModSafety.Try("BillyNativePatch", BillyStory.Seen);
    }
}
