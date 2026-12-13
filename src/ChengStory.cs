using System;
using System.Collections.Generic;
using Newtonsoft.Json;

// Grandpa Cheng. The game has his whole story written and never schedules
// it: an old shopkeeper in The Sector who sells at a loss so orphans and old
// workers can eat, his water purifier giving out, Sawyer (whom he fed as a
// street kid) worried about him, his illness, and Joe Wild bringing the news
// that he died. Here it plays out in order, and what you do is remembered:
//   - Cheng's last request: when he falls ill he leaves you his last food to
//     give to the food bank (the mod sends a food bank buyer by). Each of those
//     items is tracked: donated, sold, or left on the shelf.
//   - Joe Wild mentions it when he brings the news.
//   - Sawyer comes back afterwards: his crew watches your shop for Cheng's
//     sake, or he wants to know why the old man's food ended up on your
//     shelves.
//   - Cheng's regulars come to your counter once his shutter is down, with
//     almost nothing to spend; the corridor hears whether you kept his prices.
public sealed class ChengState
{
    public int Stage;               // see ChengStory.Stage*
    public int NextDay = -1;
    public int LastQueued = -1;
    public bool Native;             // the game schedules him itself: leave it alone
    public int FedHim;              // food you sold him for his customers
    public int FixedIt;             // materials for his purifier
    public int BoughtHis;           // things you bought from him
    public List<int> Gift = new List<int>(); // his last food, still unaccounted for
    public int Donated;
    public int Sold;
    public int SoldFor;
    public int FoodBankDay = -1;
    public int Regulars;            // his regulars who came by
    public int Kept;                // credits you let his regulars off
    public bool Settled;            // Sawyer's visit is over
}

public static class ChengStory
{
    public const int StageIntro = 0, StageReferral = 1, StagePurifier = 2, StageSells = 3, StageSawyer = 4, StageIll = 5,
        StageWild = 6, StageSawyerEnd = 7, StageRegulars = 8, StageDone = 9;

    private const string SaveKey = "MoreConsequences.Cheng";
    private const int FirstDay = 8;
    private static readonly Random Rng = ModRandom.New();
    private static readonly string[] GiftIds = { "processed_meat", "processed_meat", "processed_meat", "processed_meat", "nutrifruit", "nutrifruit", "nutrifruit", "nutrifruit", "nutrifruit", "galaxy_blend", "galaxy_blend", "galaxy_blend" };

    public static ChengState S = new ChengState();

    // Set while the mod builds one of his visits (so the game's own use of
    // these visits, should a later version schedule them, can be told apart).
    private static bool Making;

    public static void Reset() { S = new ChengState(); }

    public static void Save(Dictionary<string, string> modData) { modData[SaveKey] = JsonConvert.SerializeObject(S); }

    public static void Load(Dictionary<string, string> modData)
    {
        S = new ChengState();
        string json;
        if (modData.TryGetValue(SaveKey, out json) && !string.IsNullOrEmpty(json))
        {
            ChengState r = JsonConvert.DeserializeObject<ChengState>(json);
            if (r != null)
            {
                S = r;
            }
        }

        if (S.Gift == null)
        {
            S.Gift = new List<int>();
        }
    }

    private static int Today { get { return People.Today(); } }

    private static GameItem Pick { get { return DirectoryMaster.Item("$", true); } }

    private static void Leave()
    {
        PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false);
    }

    private static void Next(int stage, int min, int max)
    {
        S.Stage = stage;
        S.NextDay = Today + min + Rng.Next(max - min + 1);
    }

    public static Person Cheng() { return CastTies.Find("cheng"); }

    private static Person Sawyer() { return CastTies.Find("sawyer"); }

    // ---------------------------------------------------------------- daily

    public static void OnGenerate(StoreClientManager manager)
    {
        if (manager == null || S.Native || S.Stage >= StageDone)
        {
            ModSafety.Try("ChengStory.Regulars", Close);
            return;
        }

        int today = Today;
        if (S.LastQueued == today)
        {
            return;
        }

        StoreClient c = null;
        if (S.FoodBankDay >= 0 && today >= S.FoodBankDay)
        {
            S.FoodBankDay = -1;
            c = StoreClientList.CreateFoodBankBuyer();
        }
        else if (S.Stage == StageIntro && S.NextDay < 0)
        {
            c = today >= FirstDay && Rng.Next(100) < 12 ? Make() : null;
        }
        else if (S.NextDay >= 0 && today >= S.NextDay)
        {
            c = Make();
        }

        if (c != null)
        {
            manager.AddClient(c);
            S.LastQueued = today;
        }
    }

    // His visit for where the story is now; the story moves on when it's sent.
    public static StoreClient Make()
    {
        Making = true;
        try
        {
            switch (S.Stage)
            {
                case StageIntro: Next(StageReferral, 4, 6); return StoreClientUniqueList.GrandpaChengIntro();
                case StageReferral: Next(StagePurifier, 4, 6); return StoreClientUniqueList.GrandpaChengReferral();
                case StagePurifier: Next(StageSells, 5, 7); return StoreClientUniqueList.GrandpaCheng2();
                case StageSells: Next(StageSawyer, 3, 5); return StoreClientUniqueList.GrandpaCheng3();
                case StageSawyer: Next(StageIll, 3, 5); return StoreClientUniqueList.SawyerGrandpaCheng();
                case StageIll:
                    Next(StageWild, 7, 9);
                    S.FoodBankDay = Today + 2 + Rng.Next(2);
                    return StoreClientUniqueList.GrandpaChengIll();
                case StageWild:
                    Next(StageSawyerEnd, 4, 6);
                    StoreClient wild = StoreClientUniqueList.WildGrandpaCheng();
                    return wild;
                case StageSawyerEnd: Next(StageRegulars, 5, 8); return SawyerEnd();
                case StageRegulars:
                    if (S.Regulars >= 1)
                    {
                        S.Stage = StageDone;
                        S.NextDay = Today + 2;
                    }
                    else
                    {
                        S.NextDay = Today + 6 + Rng.Next(4);
                    }

                    return Regular(S.Regulars++);
                default: return null;
            }
        }
        finally
        {
            Making = false;
        }
    }

    // ---------------------------------------------------------------- what you did

    public static void OnTraded(StoreClient c, bool playerSold, GameItem item, int value, int originalValue)
    {
        if (c == null || item == null)
        {
            return;
        }

        string id = c.identifier ?? "";
        if (playerSold && S.Gift.Remove(item.uniqueId))
        {
            if (id == "foodBankBuyer")
            {
                S.Donated++;
            }
            else
            {
                S.Sold++;
                S.SoldFor += Math.Max(0, value);
            }

            return;
        }

        if (playerSold && id == "grandpa_cheng_intro") S.FedHim++;
        else if (playerSold && id == "grandpa_cheng_2") S.FixedIt++;
        else if (!playerSold && id == "grandpa_cheng_3") S.BoughtHis++;
        else if (playerSold && id == "md_cheng_regular" && originalValue > value) S.Kept += originalValue - value;
    }

    private static bool Helped { get { return S.FedHim + S.FixedIt + S.BoughtHis > 0; } }

    private static bool Honored { get { return S.Donated >= 8; } }

    private static bool Profited { get { return S.Sold >= 6 || (S.Sold > S.Donated && S.Sold >= 3); } }

    // His illness: the same last food the game gives you, each item noted.
    public static void DressIll(StoreClient c)
    {
        if (c == null || c.mainDialogue == null)
        {
            return;
        }

        Dialogue last = c.mainDialogue;
        int guard = 0;
        while (last.nextDialogue != null && guard++ < 30)
        {
            last = last.nextDialogue;
        }

        last.endAction = () =>
        {
            S.Gift.Clear();
            foreach (string id in GiftIds)
            {
                GameItem g = DirectoryMaster.Item(id, false);
                if (g == null)
                {
                    continue;
                }

                g.AddItemFeature(ItemFeatureList.FreeFeature());
                PlayerStore.Instance.AddDirectSellingItemToTable(g);
                S.Gift.Add(g.GetUniqueID());
            }

            Notice.Log(Tr.T("Grandpa Cheng left you his last food, to give to the food bank. A food bank buyer will come by in a few days."), Notice.Neutral);
        };
    }

    // Joe Wild brings the news, and knows what became of the food.
    public static void DressWild(StoreClient c)
    {
        if (c == null || c.mainDialogue == null)
        {
            return;
        }

        string line = Honored ? Tr.T("He told me his last food reached the food bank. Through you. That pleased him more than you'd think.")
            : Profited ? Tr.T("His last food was meant for the food bank. I hear some of it ended up on your shelves instead.")
            : null;

        // Before "I got something for you to remember him by."
        Dialogue before = c.mainDialogue;
        int guard = 0;
        while (before.nextDialogue != null && before.nextDialogue.nextDialogue != null && guard++ < 30)
        {
            before = before.nextDialogue;
        }

        Dialogue gift = before.nextDialogue;
        if (gift == null)
        {
            return;
        }

        Action end = gift.endAction;
        gift.endAction = () =>
        {
            ModSafety.Try("ChengStory.Died", Died);
            if (end != null)
            {
                end();
            }
        };

        if (line != null)
        {
            Dialogue d = new Dialogue();
            d.SetText(before.title, line);
            d.nextDialogue = gift;
            before.nextDialogue = d;
        }
    }

    private static void Died()
    {
        Person p = Cheng();
        if (p != null && p.Fate != People.Dead)
        {
            p.Fate = People.Dead;
            p.FateDay = Today;
        }

        if (S.Stage < StageSawyerEnd)
        {
            Next(StageSawyerEnd, 4, 6);
        }

        News.Add(Tr.T("Sector shopkeeper dies"), Tr.T("\"Grandpa\" Cheng, who kept a small grocery in The Sector for forty years and sold below cost to anyone who couldn't pay, died in his sleep. His savings went to Lower Levels charities. His shutter stays down."), 3);
    }

    // ---------------------------------------------------------------- Sawyer

    private static StoreClient SawyerEnd()
    {
        StoreClient c = new StoreClient();
        c.identifier = "md_sawyer_cheng_end";
        StoreClientListStory.SetupSawyer(c);
        c.displayName = "Sawyer";
        c.spriteName = "sawyer";
        StoreClientFactionSetup.InitLowerLevelCitizen(c);
        c.clientIntent = StoreClient.ClientIntent.DIALOGUE;
        c.arrestable = false;
        c.dismissable = true;
        Person me = Sawyer();
        if (me != null)
        {
            People.Adopt(c, me.Id, me.Name, me.Trait);
        }

        string who = c.displayName;
        Dialogue d = c.mainDialogue.SetText(who, Tr.T("Hey, it's Sawyer.")).NextDialogue();
        if (Helped)
        {
            d = d.SetText(who, Tr.T("He told me about you. The shop that sold him food at a fair price when his supplier let him down.")).NextDialogue();
        }

        if (Honored)
        {
            d.SetText(who, Tr.T("The food bank lady told me. Parcels \"from Grandpa Cheng, by way of the corner shop\".")).NextDialogue()
                .SetText(who, Tr.T("He asked you one thing, and you did it.")).NextDialogue()
                .SetText(who, Tr.T("My crew walks past your shop every night now. Anyone who tries anything answers to us."))
                .SetEndAction(() =>
                {
                    Rep.Mod("FACTION_LOWER_LEVEL", 3);
                    Aftermath.State.FoodBankUntil = Math.Max(Aftermath.State.FoodBankUntil, Today + 21);
                    if (me != null)
                    {
                        People.AddTrust(me, 2.0);
                    }

                    Settle(Tr.T("Sawyer's crew is watching your shop for Grandpa Cheng's sake: no food thieves for three weeks. Lower Levels reputation +3."), Notice.Good);
                });
        }
        else if (Profited)
        {
            int owed = Math.Max(10, S.SoldFor);
            Dialogue pay = new Dialogue();
            pay.SetText("PLAYER", string.Format(Tr.T("I'll give the food bank what I made. {0}₵."), owed)).NextDialogue()
                .SetText(who, Tr.T("...Alright. That's what he'd have wanted."))
                .SetEndAction(() =>
                {
                    PlayerStore.Instance.ModCash(-owed, true);
                    Rep.Mod("FACTION_LOWER_LEVEL", 1);
                    Settle(string.Format(Tr.T("You gave the food bank the {0}₵ you made on Grandpa Cheng's last food. Sawyer let it go."), owed), Notice.Neutral);
                });

            Dialogue shrug = new Dialogue();
            shrug.SetText("PLAYER", Tr.T("It was free food. This is a shop.")).NextDialogue()
                .SetText(who, Tr.T("Then this is a warning, shopkeeper."))
                .SetEndAction(() =>
                {
                    Rep.Mod("FACTION_LOWER_LEVEL", -4);
                    if (me != null)
                    {
                        People.Hate(me, Tr.T("you sold Grandpa Cheng's last food"));
                    }

                    Settle(Tr.T("Sawyer told the corridor you sold Grandpa Cheng's last food. Lower Levels reputation -4, and Sawyer holds it against you."), Notice.Bad);
                });

            d.SetText(who, string.Format(Tr.T("You know what the food bank got from his last pantry? {0} things. You sold {1} of them, for {2} credits."), S.Donated, S.Sold, S.SoldFor)).NextDialogue()
                .SetText(who, Tr.T("He fed me when I was a kid. He gave you his last."))
                .AddChoice(Pick, "", "", pay, null, () => PlayerStore.Instance.playerCash >= owed)
                .AddChoice(Pick, "", "", shrug);
        }
        else
        {
            d.SetText(who, Tr.T("Did any of the old man's food make it to the food bank? ...Doesn't matter now.")).NextDialogue()
                .SetText(who, Tr.T("If his regulars come by, go easy on them. They've got nowhere else."))
                .SetEndAction(() => Settle(Tr.T("Sawyer came by about Grandpa Cheng. His regulars have nowhere else to go now."), Notice.Neutral));
        }

        c.CompleteClientCreation();
        return c;
    }

    private static void Settle(string log, string hex)
    {
        S.Settled = true;
        S.Gift.Clear();
        Notice.Log(log, hex);
        Leave();
    }

    // ---------------------------------------------------------------- his regulars

    private static StoreClient Regular(int n)
    {
        StoreClient c = new StoreClient();
        c.identifier = "md_cheng_regular";
        StoreClientFactionSetup.InitLowerLevelCitizen(c);
        c.clientIntent = StoreClient.ClientIntent.BUY;
        c.clientBuyingTagList.Add("FOOD");
        c.clientBlackTagList.Add("LUXURY_ITEM");
        c.arrestable = false;
        c.dismissable = true;
        c.SetBudget(12 + Rng.Next(10));
        string who;
        if (n == 0)
        {
            who = c.displayName = Tr.T("One of Cheng's regulars");
            c.spriteName = SpriteDict.GetRandomLowerFemaleSpriteName();
            c.mainDialogue.SetText(who, Tr.T("Grandpa Cheng's shutter is down for good.")).NextDialogue()
                .SetText(who, Tr.T("Forty years I bought my rice there. He let me pay at the end of the month.")).NextDialogue()
                .SetText(who, Tr.T("I don't have much. What can I get for it?"));
        }
        else
        {
            who = c.displayName = Tr.T("A kid from The Sector");
            c.spriteName = SpriteDict.GetRandomScavSpriteName();
            c.mainDialogue.SetText(who, Tr.T("Cheng's closed. He gave us the bruised fruit for free, me and my brother.")).NextDialogue()
                .SetText(who, Tr.T("Somebody said yours is the shop he talked about.")).NextDialogue()
                .SetText(who, Tr.T("I've got a few credits. Is that enough for anything?"));
        }

        c.AddBasicDialog();
        c.CompleteClientCreation();
        return c;
    }

    // After the last of his regulars: what the corridor says about you.
    private static void Close()
    {
        if (S.Stage != StageDone || S.NextDay < 0 || Today < S.NextDay || S.Regulars == 0)
        {
            return;
        }

        S.NextDay = -1;
        if (S.Kept >= 15)
        {
            Rep.Mod("FACTION_LOWER_LEVEL", 2);
            Notice.Log(Tr.T("Grandpa Cheng's regulars tell the corridor your shop kept his prices. Lower Levels reputation +2."), Notice.Good);
        }
        else
        {
            Notice.Log(Tr.T("Grandpa Cheng's regulars have found somewhere else to go, or nowhere."), Notice.Neutral);
        }
    }

    // ---------------------------------------------------------------- the game's own

    public static void Seen(StoreClient c)
    {
        if (!Making && c != null && c.identifier == "grandpa_cheng_intro")
        {
            S.Native = true;
        }
    }

    public static string Debug()
    {
        return "cheng stage " + S.Stage + " next " + S.NextDay + " native " + S.Native + " fed " + S.FedHim + " fixed " + S.FixedIt + " bought " + S.BoughtHis
            + " gift " + S.Gift.Count + " donated " + S.Donated + " sold " + S.Sold + "/" + S.SoldFor + " foodbank " + S.FoodBankDay + " regulars " + S.Regulars + " kept " + S.Kept + " settled " + S.Settled;
    }

    public static string SetStage(int stage)
    {
        S.Stage = stage;
        S.NextDay = Today;
        S.LastQueued = -1;
        return Debug();
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientUniqueList), "GrandpaChengIntro")]
public static class ChengIntroPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient __result)
    {
        ModSafety.Try("ChengIntroPatch", () => ChengStory.Seen(__result));
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientUniqueList), "GrandpaChengIll")]
public static class ChengIllPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient __result)
    {
        ModSafety.Try("ChengIllPatch", () => ChengStory.DressIll(__result));
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientUniqueList), "WildGrandpaCheng")]
public static class ChengWildPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient __result)
    {
        ModSafety.Try("ChengWildPatch", () => ChengStory.DressWild(__result));
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreReputation), "OnItemTraded")]
public static class ChengTradePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(int value, int originalValue, StoreClient storeClient, bool isPlayerSold, GameItem gameItem)
    {
        ModSafety.Try("ChengTradePatch", () => ChengStory.OnTraded(storeClient, isPlayerSold, gameItem, value, originalValue));
    }
}
