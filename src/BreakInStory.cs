using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

// Who broke in?
//
// The morning after a burglary (PlayerStore.StealItem), a corridor fixer comes
// by: 50 credits and they'll find someone who saw it. That witness then comes
// to the counter; you can ask them (they tell if they like you), pay them, or
// put the shotgun on them. Once you have a name, the thief comes in sooner or
// later: ask for it back, threaten them with Security (and go through with
// it), take it back at gunpoint, or let it go.
public sealed class BreakInState
{
    public int Stage;           // 0 none, 1 stolen, 2 witness found, 3 thief named, 4 closed
    public int Day = -1;        // the night it was taken
    public string Item;         // identifier
    public string ItemName;
    public int Value;
    public int FixerDay = -1;
    public string Witness;      // person id
    public int WitnessDay = -1;
    public int WitnessVisits;
    public string Thief;        // person id
    public int ThiefDay = -1;
    public int ThiefVisits;
    public int LastQueued = -1;
}

public static class BreakIn
{
    private const string SaveKey = "MoreConsequences.BreakIn";
    public const int FixerFee = 50;
    private static readonly Random Rng = ModRandom.New();
    public static BreakInState S = new BreakInState();

    public static bool On { get { return Features.Enabled("break_in"); } }
    private static int Today { get { return People.Today(); } }
    private static GameItem Pick { get { return DirectoryMaster.Item("$", true); } }
    private static long Cash { get { return PlayerStore.Instance.playerCash; } }

    public static void Save(Dictionary<string, string> d) { d[SaveKey] = JsonConvert.SerializeObject(S); }

    public static void Load(Dictionary<string, string> d)
    {
        S = new BreakInState();
        string json;
        if (d != null && d.TryGetValue(SaveKey, out json) && !string.IsNullOrEmpty(json))
        {
            BreakInState r = JsonConvert.DeserializeObject<BreakInState>(json);
            if (r != null)
            {
                S = r;
            }
        }
    }

    public static void Reset() { S = new BreakInState(); }

    // ------------------------------------------------------------ the theft

    public static void OnStolen(GameItem item)
    {
        if (!On || item == null)
        {
            return;
        }

        // A case still being worked stays open; a new theft replaces an old or closed one.
        if (S.Stage == 2 || S.Stage == 3)
        {
            if (Today - S.Day < 20)
            {
                return;
            }
        }

        S = new BreakInState
        {
            Stage = 1,
            Day = Today,
            Item = item.identifier,
            ItemName = item.GetDisplayName(),
            Value = Math.Max(1, (int)item.GetNegociatedValue()),
            FixerDay = Today + 1,
        };
    }

    private static Person Get(string id)
    {
        Person p;
        return id != null && People.State.All.TryGetValue(id, out p) ? p : null;
    }

    private static bool Usable(Person p)
    {
        return p != null && p.Fate == People.Alive && !p.Unique && !string.IsNullOrEmpty(p.Sprite) && !string.IsNullOrEmpty(p.Name) && p.Visits > 0;
    }

    // Someone with a grudge is the likeliest; otherwise somebody from the
    // corridor or the Black Market who isn't close to you.
    private static Person ChooseThief()
    {
        List<Person> all = People.State.All.Values.Where(Usable).ToList();
        List<Person> grudge = all.Where(p => p.Grudge).ToList();
        if (grudge.Count > 0 && Rng.Next(100) < 70)
        {
            return grudge[Rng.Next(grudge.Count)];
        }

        List<Person> rough = all.Where(p => p.GoodTrades < 4 && (p.Faction == "FACTION_LOWER_LEVEL" || p.Faction == "FACTION_BLACK_MARKET")).ToList();
        if (rough.Count == 0)
        {
            rough = all.Where(p => p.GoodTrades < 4).ToList();
        }

        return rough.Count > 0 ? rough[Rng.Next(rough.Count)] : null;
    }

    private static Person ChooseWitness(Person thief)
    {
        List<Person> all = People.State.All.Values.Where(p => Usable(p) && (thief == null || p.Id != thief.Id)).ToList();
        List<Person> local = all.Where(p => p.Faction == "FACTION_LOWER_LEVEL").ToList();
        List<Person> pool = local.Count > 0 ? local : all;
        return pool.Count > 0 ? pool[Rng.Next(pool.Count)] : null;
    }

    // ------------------------------------------------------------ queue

    public static void OnGenerate(StoreClientManager manager)
    {
        if (!On || manager == null || S.LastQueued == Today)
        {
            return;
        }

        if (S.Stage >= 1 && S.Stage <= 3 && Today - S.Day > 30)
        {
            S.Stage = 4;
            return;
        }

        StoreClient c = null;
        if (S.Stage == 1 && S.FixerDay >= 0 && Today >= S.FixerDay)
        {
            S.FixerDay = -1;
            c = Fixer();
        }
        else if (S.Stage == 2 && S.WitnessDay >= 0 && Today >= S.WitnessDay)
        {
            Person w = Get(S.Witness);
            S.WitnessDay = -1;
            if (w == null || w.Fate != People.Alive)
            {
                S.Stage = 4;
                return;
            }

            c = WitnessVisit(w);
        }
        else if (S.Stage == 3 && S.ThiefDay >= 0 && Today >= S.ThiefDay)
        {
            Person t = Get(S.Thief);
            S.ThiefDay = -1;
            if (t == null || t.Fate != People.Alive)
            {
                S.Stage = 4;
                return;
            }

            c = ThiefVisit(t);
        }

        if (c != null)
        {
            manager.AddClient(c);
            S.LastQueued = Today;
        }
    }

    private static StoreClient As(Person p)
    {
        StoreClient c = new StoreClient();
        c.identifier = "md_breakin_" + (p != null ? p.Archetype : "fixer");
        c.clientFaction = p != null && !string.IsNullOrEmpty(p.Faction) ? p.Faction : "FACTION_LOWER_LEVEL";
        StoreClientFactionSetup.InitLowerLevelCitizen(c);
        c.clientFaction = p != null && !string.IsNullOrEmpty(p.Faction) ? p.Faction : "FACTION_LOWER_LEVEL";
        c.clientIntent = StoreClient.ClientIntent.DIALOGUE;
        c.dismissable = true;
        if (p != null)
        {
            c.spriteName = p.Sprite;
            c.displayName = p.Name;
            c.realName = p.Name;
            People.Pin(c, p);
        }

        return c;
    }

    private static void Leave()
    {
        PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false);
    }

    private static bool Armed()
    {
        PlayerStore store = PlayerStore.Instance;
        return store != null && store.isShootingUnlocked && !Confiscation.State.Confiscated;
    }

    // ------------------------------------------------------------ the fixer

    public static StoreClient Fixer()
    {
        StoreClient c = As(null);
        List<string> pool = SpriteDict.GetPool("maleLower");
        c.spriteName = pool != null && pool.Count > 0 ? pool[Rng.Next(pool.Count)] : c.spriteName;
        c.displayName = Tr.T("Corridor fixer");
        string me = c.displayName;

        Dialogue pay = new Dialogue();
        pay.SetText("PLAYER", string.Format(Tr.T("Find out. ({0}₵)"), FixerFee));
        Action paid = () => ModSafety.Try("BreakIn.FixerPaid", () =>
        {
            Person thief = ChooseThief();
            Person witness = ChooseWitness(thief);
            if (thief == null || witness == null)
            {
                S.Stage = 4;
                pay.NextDialogue().SetText(me, Tr.T("I asked. Nobody saw a thing, or nobody's saying. Keep your money.")).SetEndAction(Leave);
                return;
            }

            PlayerStore.Instance.ModCash(-FixerFee);
            S.Stage = 2;
            S.Thief = thief.Id;
            S.Witness = witness.Id;
            S.WitnessDay = Today + 1 + Rng.Next(3);
            Notice.Log(string.Format(Tr.T("The fixer says {0} saw someone at your shutter the night your {1} went. When {0} comes in, you can ask."), witness.Name, S.ItemName), Notice.Neutral);
            pay.NextDialogue().SetText(me, string.Format(Tr.T("Give me a minute... {0}. Lives two corridors down, saw someone at your shutter that night."), witness.Name))
                .NextDialogue().SetText(me, Tr.T("I'll tell them you want a word. Whether they talk is your business.")).SetEndAction(Leave);
        });

        Dialogue no = new Dialogue();
        no.SetText("PLAYER", Tr.T("Not worth it.")).NextDialogue()
            .SetText(me, Tr.T("Your loss. Literally."))
            .SetEndAction(() => ModSafety.Try("BreakIn.FixerNo", () => { S.Stage = 4; Leave(); }));

        c.mainDialogue.SetText(me, string.Format(Tr.T("Heard someone cracked your shutter and walked off with your {0}."), S.ItemName)).NextDialogue()
            .SetText(me, Tr.T("Somebody always sees something down here. For the right money, I find out who."))
            .AddChoice(Pick, "", "", pay, paid, () => Cash >= FixerFee)
            .AddChoice(Pick, "", "", no);
        c.CompleteClientCreation();
        return c;
    }

    // ------------------------------------------------------------ the witness

    private static int WitnessFee { get { return Math.Max(30, 30 + S.Value / 5); } }

    public static StoreClient WitnessVisit(Person w)
    {
        StoreClient c = As(w);
        string me = c.displayName;
        Dialogue start = c.mainDialogue.SetText(me, Tr.T("The fixer said you wanted a word. About your shutter, right?"));
        WitnessChoices(start, w, me, true);
        c.CompleteClientCreation();
        return c;
    }

    private static void WitnessChoices(Dialogue at, Person w, string me, bool canAsk)
    {
        Person thief = Get(S.Thief);
        string name = thief != null ? thief.Name : Tr.T("someone");

        if (canAsk)
        {
            Dialogue ask = new Dialogue();
            ask.SetText("PLAYER", Tr.T("Who was it?"));
            at.AddChoice(Pick, "", "", ask, () => ModSafety.Try("BreakIn.Ask", () =>
            {
                bool tells = !w.Grudge && (w.GoodTrades >= 2 || Rng.Next(100) < 35);
                if (tells)
                {
                    ask.NextDialogue().SetText(me, string.Format(Tr.T("For you? It was {0}. Didn't even try to hide it."), name)).SetEndAction(() => Named(w, "told"));
                    People.AddTrust(w, 0.5);
                }
                else
                {
                    Dialogue again = ask.NextDialogue().SetText(me, w.Grudge ? Tr.T("After how you've treated me? Figure it out yourself.") : Tr.T("I don't stick my neck out for free."));
                    WitnessChoices(again, w, me, false);
                }
            }));
        }

        int fee = WitnessFee;
        Dialogue pay = new Dialogue();
        pay.SetText("PLAYER", string.Format(Tr.T("Here. Now talk. ({0}₵)"), fee));
        at.AddChoice(Pick, "", "", pay, () => ModSafety.Try("BreakIn.Pay", () =>
        {
            pay.NextDialogue().SetText(me, string.Format(Tr.T("{0}. Carried it out under a tarp like nobody'd notice."), name)).SetEndAction(() =>
            {
                PlayerStore.Instance.ModCash(-fee);
                Named(w, "paid");
            });
        }), () => Cash >= fee);

        if (Armed())
        {
            Dialogue gun = new Dialogue();
            gun.SetText("PLAYER", Tr.T("[Point the shotgun] Name. Now."));
            at.AddChoice(Pick, "", "", gun, () => ModSafety.Try("BreakIn.Gun", () =>
            {
                gun.NextDialogue().SetText(me, string.Format(Tr.T("Okay! Okay. {0}. It was {0}. Put that down."), name)).SetEndAction(() =>
                {
                    w.HeldUp++;
                    People.Hate(w, Tr.T("you pulled a shotgun on them for a name"));
                    if (!string.IsNullOrEmpty(w.Faction))
                    {
                        Rep.Mod(w.Faction, -2, true);
                    }

                    Named(w, "gun");
                });
            }));
        }

        Dialogue leave = new Dialogue();
        leave.SetText("PLAYER", Tr.T("Forget it."));
        at.AddChoice(Pick, "", "", leave, () => ModSafety.Try("BreakIn.WitnessLeave", () =>
        {
            leave.NextDialogue().SetText(me, Tr.T("Suit yourself.")).SetEndAction(() =>
            {
                // They may come by once more.
                S.WitnessVisits++;
                if (S.WitnessVisits < 2)
                {
                    S.WitnessDay = Today + 3 + Rng.Next(4);
                }
                else
                {
                    S.Stage = 4;
                }

                Leave();
            });
        }));
    }

    private static void Named(Person w, string how)
    {
        Person t = Get(S.Thief);
        S.Stage = 3;
        S.ThiefDay = Today + 1 + Rng.Next(4);
        if (t != null)
        {
            Notice.Log(string.Format(Tr.T("{0} named {1} as the one who took your {2}. When {1} comes in, you can have it out."), w.Name, t.Name, S.ItemName), Notice.Neutral);
        }

        Leave();
    }

    // ------------------------------------------------------------ the thief

    public static StoreClient ThiefVisit(Person t)
    {
        StoreClient c = As(t);
        string me = c.displayName;
        Dialogue start = c.mainDialogue.SetText(me, Tr.T("What? You're looking at me like I owe you something."));

        Dialogue ask = new Dialogue();
        ask.SetText("PLAYER", string.Format(Tr.T("You took my {0}. I want it back."), S.ItemName));
        start.AddChoice(Pick, "", "", ask, () => ModSafety.Try("BreakIn.ThiefAsk", () =>
        {
            bool gives = !t.Grudge && Rng.Next(100) < 35;
            if (gives)
            {
                ask.NextDialogue().SetText(me, Tr.T("...Fine. Someone told you, huh. Take it. We're square.")).SetEndAction(() => Recover(t, "returned"));
                return;
            }

            Dialogue denied = ask.NextDialogue().SetText(me, Tr.T("Never touched your junk. Prove it."));
            ThiefPressure(denied, t, me);
        }));
        ThiefPressure(start, t, me);
        c.CompleteClientCreation();
        return c;
    }

    private static void ThiefPressure(Dialogue at, Person t, string me)
    {
        Dialogue sec = new Dialogue();
        sec.SetText("PLAYER", Tr.T("Give it back or I call Security."));
        at.AddChoice(Pick, "", "", sec, () => ModSafety.Try("BreakIn.ThiefSec", () =>
        {
            bool folds = Rng.Next(100) < (t.Grudge ? 30 : 55);
            if (folds)
            {
                sec.NextDialogue().SetText(me, Tr.T("Alright, alright! No Security. Here, take it.")).SetEndAction(() => Recover(t, "returned"));
            }
            else
            {
                sec.NextDialogue().SetText(me, Tr.T("Call them. Your word against mine.")).NextDialogue()
                    .SetText("PLAYER", Tr.T("[Press the alarm]")).NextDialogue()
                    .SetText("SEC", Tr.T("Security. You, with us. The shopkeeper has a witness.")).SetEndAction(() => Reported(t));
            }
        }));

        if (Armed())
        {
            Dialogue gun = new Dialogue();
            gun.SetText("PLAYER", Tr.T("[Point the shotgun] Hand it over."));
            at.AddChoice(Pick, "", "", gun, () => ModSafety.Try("BreakIn.ThiefGun", () =>
            {
                gun.NextDialogue().SetText(me, Tr.T("Easy! Easy... here. Take it. You're crazy, you know that?")).SetEndAction(() =>
                {
                    t.HeldUp++;
                    People.Hate(t, Tr.T("you took your stolen goods back at gunpoint"));
                    Recover(t, "gun");
                });
            }));
        }

        Dialogue go = new Dialogue();
        go.SetText("PLAYER", Tr.T("Get out. We're not done."));
        at.AddChoice(Pick, "", "", go, () => ModSafety.Try("BreakIn.ThiefGo", () =>
        {
            go.NextDialogue().SetText(me, Tr.T("Whatever.")).SetEndAction(() =>
            {
                S.ThiefVisits++;
                if (S.ThiefVisits < 2)
                {
                    S.ThiefDay = Today + 4 + Rng.Next(5);
                }
                else
                {
                    S.Stage = 4;
                }

                Leave();
            });
        }));
    }

    private static void Recover(Person t, string how)
    {
        S.Stage = 4;
        GameItem back = null;
        try
        {
            back = string.IsNullOrEmpty(S.Item) ? null : DirectoryMaster.Item(S.Item, true);
        }
        catch (Exception)
        {
            back = null;
        }

        if (back != null && back.identifier == S.Item)
        {
            PlayerStore.Instance.AddDirectSellingItemToTableMiddle(back, isOwend: true);
            Notice.Log(string.Format(Tr.T("You got your {0} back from {1}."), S.ItemName, t.Name), Notice.Good);
        }
        else
        {
            PlayerStore.Instance.ModCash(S.Value);
            Notice.Log(string.Format(Tr.T("{1} had already sold your {0} and paid you {2}₵ for it."), S.ItemName, t.Name, S.Value), Notice.Good);
        }

        Leave();
    }

    private static void Reported(Person t)
    {
        S.Stage = 4;
        int today = Today;
        t.Fate = People.Jailed;
        t.FateDay = today;
        t.ReleaseDay = today + 7 + Rng.Next(6);
        People.Hate(t, Tr.T("you reported them to Security"));
        People.Record(today, t, null, "arrested", false);
        Rep.Mod(StoreClient.FACTION_SECURITY, 1, true);
        PlayerStore.Instance.ModCash(S.Value);
        News.Add(Tr.T("Burglar caught at corridor shop"), People.Describe(t) + Tr.T(" was arrested at a Lower Levels shop over a break-in, named by a witness."), 2);
        Notice.Post(t.Name + Tr.T(" was arrested for the break-in."),
            string.Format(Tr.T("Security took {0} in on the witness's word and recovered {1}₵ for your {2}. {0} will be held for about {3} days."), t.Name, S.Value, S.ItemName, t.ReleaseDay - today),
            Notice.Good);
        Leave();
    }

    // Debug: breakin [steal|fixer|witness|thief|status]
    public static string Debug(string rest)
    {
        string v = (rest ?? "").Trim();
        StoreClientManager m = PlayerStore.Instance.storeClientManager;
        switch (v)
        {
            case "steal":
                PlayerStore.Instance.StealRandomEligibleItem();
                break;
            case "fixer":
                m.AddNextClient(Fixer());
                break;
            case "witness":
                if (Get(S.Witness) != null) m.AddNextClient(WitnessVisit(Get(S.Witness)));
                break;
            case "thief":
                if (Get(S.Thief) != null) m.AddNextClient(ThiefVisit(Get(S.Thief)));
                break;
        }

        Person w = Get(S.Witness), t = Get(S.Thief);
        return "stage " + S.Stage + ", day " + S.Day + ", item " + S.Item + " (" + S.Value + "), fixer day " + S.FixerDay + ", witness " + (w != null ? w.Name : "-") + " day " + S.WitnessDay + ", thief " + (t != null ? t.Name : "-") + " day " + S.ThiefDay;
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "StealItem")]
public static class BreakInStealPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(GameItem gameItem)
    {
        ModSafety.Try("BreakInStealPatch.Prefix", () => BreakIn.OnStolen(gameItem));
    }
}
