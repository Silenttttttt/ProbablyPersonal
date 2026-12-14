using System;
using System.Collections.Generic;
using Newtonsoft.Json;

// The Blackmailer (the "Questionable Past" start). In the game she comes on
// day 1, then every seventh day for 40 + the day in credits; refusing her, or
// having her arrested, costs 30 standing with five factions and ends it, and
// she can't be shot. Here she is a person with a story, and there are ways
// out other than paying forever:
//
//   - Pay. After the second payment a Black Market informant comes by: for a
//     price he tells you who she is (Ilse Vantorre, a Security records clerk who
//     walked out with the case files when her unit was purged), and for a
//     little more, whether her dead man's switch is real (it isn't: the
//     "copies with her brother" are a bluff; there is one chip, in her coat).
//   - Short this week: ask for two days. She comes back with 25% on top.
//   - After three payments: buy the chip outright, five weeks' worth.
//   - Confront her with what you know: her name halves the price; her name
//     and the bluff end it, and she leaves the station.
//   - Ten payments and she is done with you: she leaves the station.
//   - Refuse: she sells your past, as in the game.
//   - Have her arrested: as in the game, unless Security has her name from
//     you (she is half believed) or the chip (nothing gets out).
//   - Shoot her: she is wanted, so the bounty is paid. Not knowing where the
//     chip is, you leave it in her coat; Security bags the coat, and your
//     file leaks from the evidence room (half the game's cost). If you knew,
//     you take the chip first and nothing gets out.
//   - Dead or in a cell, her brother Tomas comes to the counter afterwards.
public sealed class BlackmailState
{
    public int Paid;            // weekly payments made
    public int TotalPaid;
    public int Know;            // 0 nothing, 1 her name, 2 her name and the bluff
    public bool Half;           // confronted with her name: half price from then on
    public int LateDay = -1;    // she comes back on this day for a late payment
    public int LateCost;
    public int InformantDay = -1;
    public int InformantVisits;
    public int End;             // see BlackmailStory.End*
    public int EndDay = -1;
    public int BrotherDay = -1;
    public bool BrotherCame;
    public int LastQueued = -1;
}

public static class BlackmailStory
{
    public const int EndNone = 0, EndExposed = 1, EndArrested = 2, EndKilled = 3, EndPaidOff = 4, EndBought = 5, EndConfronted = 6;
    public const string HerId = "u:blackmailer";
    public const string BrotherId = "o:cast:blackmailer_brother";
    public const string HerName = "Ilse Vantorre";
    public const string BrotherName = "Tomas Vantorre";
    private const string SaveKey = "MoreConsequences.Blackmail";
    private const int LastPayment = 10;
    private const int InformantFee = 80;
    private const int InformantFullFee = 140;

    public enum Cause { None, Refused, Shot }

    private static readonly Random Rng = ModRandom.New();
    public static BlackmailState S = new BlackmailState();
    public static Cause Pending = Cause.None;

    public static bool On { get { return Features.Enabled("story_blackmailer"); } }

    public static void Reset() { S = new BlackmailState(); Pending = Cause.None; }

    public static void Save(Dictionary<string, string> d) { d[SaveKey] = JsonConvert.SerializeObject(S); }

    public static void Load(Dictionary<string, string> d)
    {
        Reset();
        string json;
        if (d != null && d.TryGetValue(SaveKey, out json) && !string.IsNullOrEmpty(json))
        {
            BlackmailState r = JsonConvert.DeserializeObject<BlackmailState>(json);
            if (r != null)
            {
                S = r;
            }
        }
    }

    private static int Today { get { return People.Today(); } }

    private static GameItem Pick { get { return DirectoryMaster.Item("$", true); } }

    private static long Cash { get { return PlayerStore.Instance.playerCash; } }

    public static int Cost()
    {
        int c = StoreClientListSpec.GetBlackmailCost();
        return S.Half ? Math.Max(1, c / 2) : c;
    }

    public static int BuyoutPrice() { return Cost() * 5; }

    // Her one record, whatever she goes by today.
    public static Person Her()
    {
        Person p;
        return People.State != null && People.State.All.TryGetValue(HerId, out p) ? p : null;
    }

    public static string Shown { get { return S.Know >= 1 ? HerName : LocHelper.GetLocalizedClientName("name_blackmailer"); } }

    private static Person Brother(bool create)
    {
        Person b;
        if (People.State.All.TryGetValue(BrotherId, out b) || !create)
        {
            return b;
        }

        b = new Person { Id = BrotherId, Name = BrotherName, Role = Tr.T("Ilse Vantorre's brother"), Faction = "FACTION_LOWER_LEVEL", OffScreen = true, Trait = "loyal" };
        People.State.All[BrotherId] = b;
        Person her = Her();
        if (her != null)
        {
            Kin.Tie(her, b, "family", "sibling");
        }

        return b;
    }

    private static void Leave()
    {
        DialogUIManager.Instance.CurrentClientLeave(0f);
    }

    private static void Finish(int end)
    {
        S.End = end;
        S.EndDay = Today;
        S.LateDay = -1;
        S.InformantDay = -1;
        StartingPerk.RemovePerk("blackmail");
    }

    // ------------------------------------------------------------ her visits

    // Every visit of hers (the introduction, the weekly collection, a late
    // payment): one person, shootable, with her own reaction to the gun.
    public static void Dress(StoreClient c, bool collect)
    {
        if (c == null)
        {
            return;
        }

        // The game keeps a wanted person's true name in realName, and the
        // registry renames them from it on arrest.
        c.realName = Shown;
        Person p = People.Adopt(c, HerId, Shown, "sharp");
        p.Unique = true;
        p.Faction = "FACTION_LOWER_LEVEL";
        // She reads people; older saves made her well-connected like every
        // wanted person, which doubled what trading with her did.
        p.Trait = "sharp";
        if (S.Know >= 1)
        {
            p.Role = Tr.T("Blackmailer, once a Security records clerk");
        }
        else if (string.IsNullOrEmpty(p.Role))
        {
            p.Role = LocHelper.GetLocalizedClientName("name_blackmailer");
        }

        c.nonShootable = false;
        c.forceShootable = true;
        // She is wanted: a shot is a capture (bounty, no manslaughter).
        c.shotCountsAsCapture = true;
        c.holsterResumesDialogue = true;
        c.unholsterDialogue = () => new Dialogue().SetText("CLIENT", S.Know >= 2
            ? Tr.T("Careful. You don't know what happens to those files if I don't walk out of here.")
            : Tr.T("Go on. The second my heart stops, my brother sends everything I have on you."));

        if (collect)
        {
            Collect(c);
        }
    }

    // The weekly visit, rebuilt around the game's lines: what she asks, and
    // every answer you have.
    private static void Collect(StoreClient c)
    {
        Dialogue ask = c.mainDialogue;
        int guard = 0;
        while (ask != null && (ask.choices == null || ask.choices.Count == 0) && guard++ < 20)
        {
            ask = ask.nextDialogue;
        }

        if (ask == null)
        {
            return;
        }

        bool late = S.LateDay >= 0 && Today >= S.LateDay;
        int cost = late && S.LateCost > 0 ? S.LateCost : Cost();
        string me = c.displayName;

        if (late)
        {
            ask.SetText(me, string.Format(Tr.T("Two days, as agreed. With my fee for waiting: {0}₵."), cost));
        }
        else if (S.Half)
        {
            ask.SetText(me, string.Format(Tr.T("Half, as we agreed. {0}₵."), cost));
        }
        else
        {
            ask.SetText(me, LocHelper.GetLocalizedDialogue("dialog_blackmailer_cost_line", cost.ToString()));
        }

        ask.choices.Clear();

        Dialogue pay = new Dialogue();
        pay.SetText("PLAYER", string.Format(Tr.T("Here. {0}₵."), cost)).NextDialogue()
            .SetText(me, LocHelper.GetLocalizedDialogue("dialog_blackmailer_pay_accept"))
            .SetEndAction(() => ModSafety.Try("Blackmail.Pay", () =>
            {
                PlayerStore.Instance.ModCash(-cost);
                S.Paid++;
                S.TotalPaid += cost;
                S.LateDay = -1;
                S.LateCost = 0;
                if (S.Know < 2 && S.InformantDay < 0 && S.InformantVisits < 2 && S.Paid >= 2)
                {
                    S.InformantDay = Today + 2 + Rng.Next(3);
                }

                if (S.Paid >= LastPayment)
                {
                    Notice.Say(me, Tr.T("That's ten. I'm leaving the station, and I'm taking your file with me. We're done."));
                    Notice.Log(string.Format(Tr.T("You paid the Blackmailer {0} times, {1}₵ in all. She has left the station. It's over."), S.Paid, S.TotalPaid), Notice.Neutral);
                    MarkGone(Tr.T("Left the station"));
                    Finish(EndPaidOff);
                }

                Leave();
            }));
        ask.AddChoice(Pick, "", "", pay, null, () => Cash >= cost);

        if (!late)
        {
            int owed = (int)Math.Ceiling(cost * 1.25);
            Dialogue wait = new Dialogue();
            wait.SetText("PLAYER", Tr.T("I don't have it this week. Give me two days.")).NextDialogue()
                .SetText(me, string.Format(Tr.T("Two days. It'll be {0}₵ then, for my trouble. Don't make me come back a third time."), owed))
                .SetEndAction(() => ModSafety.Try("Blackmail.Wait", () =>
                {
                    S.LateDay = Today + 2;
                    S.LateCost = owed;
                    Leave();
                }));
            ask.AddChoice(Pick, "", "", wait);
        }

        if (S.Paid >= 3)
        {
            int price = BuyoutPrice();
            Dialogue buy = new Dialogue();
            buy.SetText("PLAYER", string.Format(Tr.T("Name a price for the files. All of them. ({0}₵)"), price)).NextDialogue()
                .SetText(me, Tr.T("Five weeks' worth, and I never see this shop again.")).NextDialogue()
                .SetText(me, Tr.T("One chip. That's all there ever was. Pleasure doing business."))
                .SetEndAction(() => ModSafety.Try("Blackmail.Buy", () =>
                {
                    PlayerStore.Instance.ModCash(-price);
                    S.TotalPaid += price;
                    Notice.Log(string.Format(Tr.T("You bought your file from the Blackmailer for {0}₵: one data chip, now in your pocket. She has left the station."), price), Notice.Good);
                    MarkGone(Tr.T("Sold you your file and left the station"));
                    Finish(EndBought);
                    Leave();
                }));
            ask.AddChoice(Pick, "", "", buy, null, () => Cash >= price);
        }

        if (S.Know >= 2)
        {
            Dialogue bluff = new Dialogue();
            bluff.SetText("PLAYER", Tr.T("Records clerk, Precinct 6. Ilse Vantorre. And Tomas has nothing: there's one chip, in your coat.")).NextDialogue()
                .SetText(me, Tr.T("...Who sold me out?")).NextDialogue()
                .SetText(me, Tr.T("Fine. You're not worth the risk. You won't see me again."))
                .SetEndAction(() => ModSafety.Try("Blackmail.Bluff", () =>
                {
                    Notice.Log(Tr.T("You called the Blackmailer's bluff. Ilse Vantorre has left the station, and your past with her."), Notice.Good);
                    Rep.Mod("FACTION_BLACK_MARKET", 2);
                    MarkGone(Tr.T("Left the station after you called her bluff"));
                    Finish(EndConfronted);
                    Leave();
                }));
            ask.AddChoice(Pick, "", "", bluff);
        }
        else if (S.Know == 1 && !S.Half)
        {
            int half = Math.Max(1, StoreClientListSpec.GetBlackmailCost() / 2);
            Dialogue name = new Dialogue();
            name.SetText("PLAYER", Tr.T("I know who you are, Ilse Vantorre. Precinct 6 would love to know where its files went.")).NextDialogue()
                .SetText(me, Tr.T("...So you've been asking around.")).NextDialogue()
                .SetText(me, Tr.T("Tomas keeps copies. You can't touch me. But I'm a reasonable woman: half, from now on."))
                .SetEndAction(() => ModSafety.Try("Blackmail.Name", () =>
                {
                    S.Half = true;
                    Notice.Log(string.Format(Tr.T("You named the Blackmailer to her face. She cut her price in half: {0}₵ a week from now on."), half), Notice.Good);
                    Leave();
                }));
            ask.AddChoice(Pick, "", "", name);
        }

        Dialogue refuse = new Dialogue();
        refuse.SetText("PLAYER", LocHelper.GetLocalizedDialogue("dialog_blackmailer_choice_refuse")).NextDialogue()
            .SetText(me, LocHelper.GetLocalizedDialogue("dialog_blackmailer_pay_refuse_client"))
            .SetEndAction(() =>
            {
                Pending = Cause.Refused;
                StoreClientListSpec.TriggerBlackmailerCapture();
                Pending = Cause.None;
                DialogUIManager.Instance.CurrentClientLeave();
            });
        ask.AddChoice(Pick, "", "", refuse);
    }

    private static void MarkGone(string role)
    {
        Person p = Her();
        if (p != null)
        {
            p.Role = role;
            p.OffScreen = true;
        }
    }

    // ------------------------------------------------------------ the capture

    // The game calls this when she is reported, shot, or refused. Returns
    // false when the story settled it instead of the game.
    public static bool Capture()
    {
        Cause cause = Pending;
        Pending = Cause.None;
        Person her = Her();

        if (cause == Cause.Refused)
        {
            Exposed(Tr.T("You refused the Blackmailer. She sold what she had on you before the shutter came down."));
            MarkGone(Tr.T("Sold your past"));
            S.End = EndExposed;
            S.EndDay = Today;
            return true;   // the game's 30 with each faction
        }

        if (cause == Cause.Shot)
        {
            SetFate(her, People.Dead, "killed");
            S.BrotherDay = Today + 6 + Rng.Next(4);
            if (S.Know >= 2)
            {
                Notice.Log(Tr.T("You shot the Blackmailer. You knew where to look: the only chip was in her coat, and it's in your pocket now. Nothing got out."), Notice.Good);
                Finish(EndKilled);
                return false;
            }

            Brother(true);
            Leak(15);
            News.Add(Tr.T("Old Security files surface"), Tr.T("A bundle of Precinct 6 case files, missing since the unit was purged, reached the corridor boards overnight. One of them is about a shopkeeper on our deck."), 4);
            Notice.Log(Tr.T("You shot the Blackmailer. Security bagged her coat, chip and all, and your file went around the precinct before the week was out."), Notice.Bad);
            Finish(EndKilled);
            return false;
        }

        // Reported to Security.
        SetFate(her, People.Jailed, "arrested");
        S.BrotherDay = Today + 6 + Rng.Next(4);
        if (S.Know >= 2)
        {
            Rep.Mod("FACTION_SECURITY", 5);
            Notice.Log(Tr.T("Security took Ilse Vantorre, and the chip in her coat, which you told them about. Precinct 6 gets its files back; nothing about you got out."), Notice.Good);
            Finish(EndArrested);
            return false;
        }

        if (S.Know == 1)
        {
            Leak(10);
            Notice.Log(Tr.T("Security took Ilse Vantorre. She talked in the cell, but they know who she is and what she stole, so only half of it stuck."), Notice.Neutral);
            Finish(EndArrested);
            return false;
        }

        Exposed(Tr.T("Security took the Blackmailer, and she told them everything she had on you."));
        S.End = EndArrested;
        S.EndDay = Today;
        return true;
    }

    private static void Exposed(string line)
    {
        Notice.Log(line, Notice.Bad);
        News.Add(Tr.T("A shopkeeper's past"), Tr.T("An old record about the owner of a Lower Levels shop is going around the corridor. Security says it is \"looking into it\"."), 4);
        Aftermath.AddInspectionPressure(3);
    }

    private static void Leak(int each)
    {
        Rep.Mod("FACTION_LOWER_LEVEL", -each, true);
        Rep.Mod("FACTION_REVOLUTION", -each, true);
        Rep.Mod("FACTION_SECURITY", -each, true);
        Rep.Mod("FACTION_UPPER_LEVEL", -each, true);
        Rep.Mod("FACTION_CHURCH", -each, true);
        Aftermath.AddInspectionPressure(2);
    }

    private static void SetFate(Person p, int fate, string how)
    {
        if (p == null || p.Fate != People.Alive)
        {
            return;
        }

        p.Fate = fate;
        p.FateDay = Today;
        Kin.OnFate(p, how);
    }

    // ------------------------------------------------------------ queue

    public static void OnGenerate(StoreClientManager manager)
    {
        if (manager == null || S.LastQueued == Today)
        {
            return;
        }

        StoreClient c = null;
        if (S.End == EndNone && StartingPerk.IsBlackmail())
        {
            if (S.LateDay >= 0 && Today >= S.LateDay && Today % 7 != 1)
            {
                c = StoreClientListSpec.CreateBlackmailer();
            }
            else if (S.InformantDay >= 0 && Today >= S.InformantDay && S.Know < 2)
            {
                S.InformantDay = -1;
                S.InformantVisits++;
                c = Informant();
            }
        }
        else if ((S.End == EndKilled || S.End == EndArrested) && !S.BrotherCame && S.BrotherDay >= 0 && Today >= S.BrotherDay)
        {
            S.BrotherCame = true;
            c = BrotherVisit();
        }

        if (c != null)
        {
            manager.AddClient(c);
            S.LastQueued = Today;
        }
    }

    // A late payment still unpaid when the next weekly visit comes is folded
    // into it.
    public static void BeforeWeekly()
    {
        if (S.LateDay >= 0 && Today % 7 == 1)
        {
            S.LateDay = Today;
        }
    }

    // ------------------------------------------------------------ the informant

    public static StoreClient Informant()
    {
        StoreClient c = new StoreClient();
        c.identifier = "md_blackmail_informant";
        c.clientFaction = "FACTION_BLACK_MARKET";
        StoreClientFactionSetup.InitLowerLevelCitizen(c);
        c.clientFaction = "FACTION_BLACK_MARKET";
        List<string> pool = SpriteDict.GetPool("maleBM");
        c.spriteName = pool != null && pool.Count > 0 ? pool[Rng.Next(pool.Count)] : "maleBM1";
        c.displayName = Tr.T("Informant");
        c.clientIntent = StoreClient.ClientIntent.DIALOGUE;
        c.dismissable = true;
        string me = c.displayName;

        Dialogue name = new Dialogue();
        name.SetText("PLAYER", string.Format(Tr.T("Who is she? ({0}₵)"), InformantFee)).NextDialogue()
            .SetText(me, Tr.T("Ilse Vantorre. Records clerk at Precinct 6 until they purged the unit. She walked out with the case files.")).NextDialogue()
            .SetText(me, Tr.T("She's wanted for it, quietly. She has a brother, Tomas, on Deck 9. She says he holds the copies."))
            .SetEndAction(() => ModSafety.Try("Blackmail.Informant1", () =>
            {
                PlayerStore.Instance.ModCash(-InformantFee);
                Learn(1);
                PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false);
            }));

        Dialogue all = new Dialogue();
        all.SetText("PLAYER", string.Format(Tr.T("Who is she, and are the copies real? ({0}₵)"), InformantFullFee)).NextDialogue()
            .SetText(me, Tr.T("Ilse Vantorre. Records clerk at Precinct 6 until they purged the unit. She walked out with the case files.")).NextDialogue()
            .SetText(me, Tr.T("The brother, Tomas, is a dock hand who can't work a terminal. There are no copies.")).NextDialogue()
            .SetText(me, Tr.T("One chip. She keeps it in her coat, every visit. Do what you like with that."))
            .SetEndAction(() => ModSafety.Try("Blackmail.Informant2", () =>
            {
                PlayerStore.Instance.ModCash(-InformantFullFee);
                Learn(2);
                PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false);
            }));

        Dialogue no = new Dialogue();
        no.SetText("PLAYER", Tr.T("Not interested.")).NextDialogue()
            .SetText(me, Tr.T("Suit yourself. Enjoy paying her."))
            .SetEndAction(() => ModSafety.Try("Blackmail.InformantNo", () =>
            {
                if (S.InformantVisits < 2)
                {
                    S.InformantDay = Today + 8 + Rng.Next(4);
                }

                PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false);
            }));

        c.mainDialogue.SetText(me, Tr.T("You're paying the woman in the grey coat. Every seventh day, like clockwork.")).NextDialogue()
            .SetText(me, Tr.T("So are four other shops on this deck. Some of them would like her gone.")).NextDialogue()
            .SetText(me, Tr.T("I know who she is. Information costs."))
            .AddChoice(Pick, "", "", name, null, () => Cash >= InformantFee)
            .AddChoice(Pick, "", "", all, null, () => Cash >= InformantFullFee)
            .AddChoice(Pick, "", "", no);
        c.CompleteClientCreation();
        return c;
    }

    private static void Learn(int level)
    {
        S.Know = Math.Max(S.Know, level);
        if (S.Know >= 2)
        {
            S.InformantDay = -1;
        }
        Person her = Her();
        if (her != null)
        {
            her.Name = HerName;
            her.Role = Tr.T("Blackmailer, once a Security records clerk");
        }

        Person b = Brother(true);
        if (her != null && b != null)
        {
            Kin.Reveal(her, b);
        }

        Notice.Log(level >= 2
            ? Tr.T("The Blackmailer is Ilse Vantorre, a records clerk who stole Precinct 6's case files. Her brother has no copies: there is one chip, and she carries it.")
            : Tr.T("The Blackmailer is Ilse Vantorre, a records clerk who stole Precinct 6's case files. She says her brother Tomas holds copies."), Notice.Neutral);
    }

    // ------------------------------------------------------------ her brother

    public static StoreClient BrotherVisit()
    {
        StoreClient c = new StoreClient();
        c.identifier = "md_blackmail_brother";
        StoreClientFactionSetup.InitLowerLevelCitizen(c);
        c.clientFaction = "FACTION_LOWER_LEVEL";
        List<string> pool = SpriteDict.GetPool("maleLower");
        c.spriteName = pool != null && pool.Count > 0 ? pool[Rng.Next(pool.Count)] : "maleLower1";
        c.clientIntent = StoreClient.ClientIntent.DIALOGUE;
        c.dismissable = true;
        Person b = Brother(true);
        People.Adopt(c, b.Id, b.Name, b.Trait);
        b.OffScreen = false;
        b.Unique = true;
        Person sister = Her();
        if (sister != null)
        {
            // He tells you her name, if nobody had.
            sister.Name = HerName;
            Kin.Tie(sister, b, "family", "sibling");
            Kin.Reveal(sister, b);
        }
        string me = c.displayName;
        bool dead = S.End == EndKilled;
        bool leaked = dead && S.Know < 2;

        Dialogue cold = new Dialogue();
        cold.SetText("PLAYER", Tr.T("She was bleeding me dry. She knew what she was doing.")).NextDialogue()
            .SetText(me, dead ? Tr.T("So did you. The whole corridor will know what you are.") : Tr.T("Maybe. She's still my sister."))
            .SetEndAction(() => ModSafety.Try("Blackmail.BrotherCold", () =>
            {
                b.Grudge = true;
                b.GrudgeWhy = dead ? Tr.T("You killed his sister") : Tr.T("You put his sister in a cell");
                if (dead)
                {
                    Rep.Mod("FACTION_LOWER_LEVEL", -4, true);
                    Notice.Log(Tr.T("Tomas Vantorre is telling the corridor how his sister died at your counter."), Notice.Bad);
                }

                PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false);
            }));

        Dialogue sorry = new Dialogue();
        sorry.SetText("PLAYER", Tr.T("I'm sorry it came to this.")).NextDialogue()
            .SetText(me, Tr.T("Yeah. Me too."))
            .SetEndAction(() => ModSafety.Try("Blackmail.BrotherSorry", () => PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false)));

        Dialogue help = new Dialogue();
        help.SetText("PLAYER", dead ? Tr.T("For the funeral. (50₵)") : Tr.T("For her lawyer. (50₵)")).NextDialogue()
            .SetText(me, Tr.T("...I didn't expect that. Thank you."))
            .SetEndAction(() => ModSafety.Try("Blackmail.BrotherHelp", () =>
            {
                PlayerStore.Instance.ModCash(-50);
                Rep.Mod("FACTION_LOWER_LEVEL", 2, true);
                People.AddTrust(b, 1.0);
                Notice.Log(Tr.T("You gave Tomas Vantorre 50₵ for his sister. Word gets around the corridor."), Notice.Good);
                PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false);
            }));

        Dialogue d = c.mainDialogue.SetText(me, Tr.T("I'm Tomas. Ilse's brother.")).NextDialogue();
        if (dead)
        {
            d = d.SetText(me, Tr.T("They gave me her coat. Nothing in the pockets.")).NextDialogue();
            d = d.SetText(me, leaked
                ? Tr.T("Security kept what was in her pockets. People say your name was on it.")
                : Tr.T("She always said she had something on you. Guess it's gone now, like her.")).NextDialogue();
        }
        else
        {
            d = d.SetText(me, Tr.T("Six years, they gave her. For files nobody else wanted.")).NextDialogue();
        }

        d.SetText(me, Tr.T("I wanted to see who you were."))
            .AddChoice(Pick, "", "", sorry)
            .AddChoice(Pick, "", "", help, null, () => Cash >= 50)
            .AddChoice(Pick, "", "", cold);
        c.CompleteClientCreation();
        return c;
    }

    // Debug: bm [show | perk | set <field> <n> | reset]
    public static string DebugCmd(string rest)
    {
        string[] a = (rest ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (a.Length > 0 && a[0] == "perk")
        {
            if (!StartingPerk.IsBlackmail())
            {
                PlayerStore.Instance.startingPerks.Add(new StartingPerk { id = "blackmail", cost = -2, type = StartingPerk.StartingPerkType.NEGATIVE });
            }
        }
        else if (a.Length > 0 && a[0] == "reset")
        {
            Reset();
            Person dead = Her();
            if (dead != null)
            {
                dead.Fate = People.Alive;
                dead.OffScreen = false;
            }

            if (!StartingPerk.IsBlackmail())
            {
                PlayerStore.Instance.startingPerks.Add(new StartingPerk { id = "blackmail", cost = -2, type = StartingPerk.StartingPerkType.NEGATIVE });
            }
        }
        else if (a.Length > 2 && a[0] == "set")
        {
            int n = int.Parse(a[2]);
            switch (a[1])
            {
                case "paid": S.Paid = n; break;
                case "know": S.Know = n; break;
                case "half": S.Half = n != 0; break;
                case "end": S.End = n; break;
                case "late": S.LateDay = n; break;
                case "brother": S.BrotherDay = n; S.BrotherCame = false; break;
                case "informant": S.InformantDay = n; break;
            }
        }

        Person h = Her();
        return Debug() + (h != null ? " | her: " + h.Name + ", " + h.Role + ", fate " + h.Fate : " | no record");
    }

    public static string Debug()
    {
        return "paid " + S.Paid + " (" + S.TotalPaid + "₵), know " + S.Know + ", half " + S.Half + ", late " + S.LateDay + "/" + S.LateCost
            + ", informant " + S.InformantDay + " x" + S.InformantVisits + ", end " + S.End + " day " + S.EndDay + ", brother " + S.BrotherDay + (S.BrotherCame ? " (came)" : "")
            + ", perk " + StartingPerk.IsBlackmail() + ", cost " + Cost();
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientListSpec), "CreateBlackmailer")]
public static class BlackmailerVisitPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix()
    {
        ModSafety.Try("BlackmailerVisitPatch.Prefix", () => { if (BlackmailStory.On) BlackmailStory.BeforeWeekly(); });
    }

    public static void Postfix(StoreClient __result)
    {
        ModSafety.Try("BlackmailerVisitPatch.Postfix", () => { if (BlackmailStory.On) BlackmailStory.Dress(__result, true); });
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientListSpec), "CreateBlackmailerIntro")]
public static class BlackmailerIntroPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient __result)
    {
        ModSafety.Try("BlackmailerIntroPatch.Postfix", () => { if (BlackmailStory.On) BlackmailStory.Dress(__result, false); });
    }
}

// Shot at the counter: the game runs her capture next; tell it why.
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "OnWantedClientShot")]
public static class BlackmailerShotPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(StoreClient storeClient)
    {
        if (storeClient != null && storeClient.identifier != null && storeClient.identifier.StartsWith("blackmailer", StringComparison.Ordinal) && BlackmailStory.On)
        {
            BlackmailStory.Pending = BlackmailStory.Cause.Shot;
        }
    }

    public static void Postfix()
    {
        BlackmailStory.Pending = BlackmailStory.Cause.None;
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientListSpec), "TriggerBlackmailerCapture")]
public static class BlackmailerCapturePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix()
    {
        if (!BlackmailStory.On)
        {
            return true;
        }

        return ModSafety.TryGet("BlackmailerCapturePatch.Prefix", BlackmailStory.Capture, true);
    }
}
