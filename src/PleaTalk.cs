using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

// What you say to people who come with a need, not just what you sell them.
// At the end of their opening lines the player picks an answer (the game's own
// choice cards, as the Blackmailer uses). Each answer has its own outcome:
//
//   "I'll see what I can do."   a promise. Keep it (sell or give anything)
//                               and they remember; break it and it is worse
//                               than a plain refusal.
//   "Tell me more."             who they are and who they are tied to.
//   "Not my problem."           cold. A refusal stings more, and help given
//                               afterwards earns less.
//   plus one answer per plea where it makes sense: pay the clinic queue for
//   the sick child, talk the lover down, pay a clinic bed for the addict, ask
//   the wounded man who shot him, call Security on him.
//
// Stances are settled the next morning together with the aid given
// (Aftermath.OnDayStart -> PleaTalk.Settle).
public static class PleaTalk
{
    private static readonly Random Rng = ModRandom.New();
    private static readonly ConditionalWeakTable<Dialogue, object> Done = new ConditionalWeakTable<Dialogue, object>();
    private const string ColdLabel = "Not my problem.";

    // While they are still waiting for your answer, the trade window stays
    // shut: you answer them first, then sell or give.
    public static bool Waiting()
    {
        DialogUIManager ui = DialogUIManager.Instance;
        Dialogue d = ui != null ? ui.GetCurrentDialog() : null;
        // The game runs its own copy of the dialogue, so look for our answers.
        return d != null && d.choices != null && d.choices.Exists(ch => ch.Item1 != null && ch.Item1.name == ColdLabel);
    }

    public static void Attach(StoreClient c)
    {
        if (c == null || c.mainDialogue == null)
        {
            return;
        }

        object seen;
        if (Done.TryGetValue(c.mainDialogue, out seen))
        {
            return;
        }

        Done.Add(c.mainDialogue, new object());

        Dialogue last = c.mainDialogue;
        int guard = 0;
        while (last.nextDialogue != null && guard++ < 60)
        {
            last = last.nextDialogue;
        }

        if (last.choices != null && last.choices.Count > 0)
        {
            return;
        }

        string id = c.identifier;

        // Remember who this is now, so a broken promise lands on the right person.
        Person p = People.Of(c);
        Aftermath.State.Aid[id] = new AidRecord
        {
            Day = People.Today(),
            PersonId = p != null ? p.Id : null,
            Name = p != null ? p.Name : c.displayName,
            Sprite = p != null && !string.IsNullOrEmpty(p.Sprite) ? p.Sprite : c.spriteName,
            Faction = c.clientFaction
        };

        Dialogue ask = new Dialogue();
        ask.SetText("CLIENT", Question(id));
        last.nextDialogue = ask;

        AddOption(ask, "ok", "I'll see what I can do.", Reply(id, "promise"), () => Set(id, "promise"));
        AddOption(ask, "question", "Tell me more.", MoreAbout(c), () => Set(id, "asked"));

        switch (id)
        {
            case "sickChildCaretaker":
                AddOption(ask, "coin", "I'll pay her clinic queue fee. (80₵)", Reply(id, "clinic"), () => PayClinic(c, id, 80), () => Cash() >= 80);
                break;
            case "desperateAddict":
                AddOption(ask, "coin", "I'll pay for a clinic bed. (60₵)", Reply(id, "bed"), () => PayBed(id, 60), () => Cash() >= 60);
                break;
            case "lover":
                AddOption(ask, "question", "Sit down. Talk to me first.", Reply(id, "talk"), () => TalkDown(id));
                break;
            case "woundedMan":
                AddOption(ask, "cancel", "I'm calling Security.", Reply(id, "sec"), () => CallSecurity(c, id));
                break;
            case "hungrySpacer":
            case "thirstySpacer":
            case "sickLowers":
                AddOption(ask, "coin", KindLabel(id), Reply(id, "kind"), () => KindPrice(c, id));
                break;
        }

        AddOption(ask, "cancel", ColdLabel, Reply(id, "cold"), () => Set(id, "cold"));

        // The dialogue box has a fixed number of choice bubbles; one choice
        // too many throws inside the game. Drop "Tell me more." first.
        int max = MaxChoices();
        while (ask.choices.Count > max)
        {
            int drop = ask.choices.FindIndex(ch => ch.Item1 != null && ch.Item1.name == "Tell me more.");
            ask.choices.RemoveAt(drop >= 0 ? drop : ask.choices.Count - 2);
        }
    }

    public static int MaxChoices()
    {
        DialogUIManager ui = DialogUIManager.Instance;
        int n = ui != null && ui.dialogChoiceBubbles != null ? ui.dialogChoiceBubbles.Count : 0;
        return n > 0 ? n : 3;
    }

    // For the self-test: the answers a plea from this client would offer.
    public static List<string> ChoicesFor(StoreClient c)
    {
        List<string> labels = new List<string>();
        Attach(c);
        Dialogue last = c.mainDialogue;
        int guard = 0;
        while (last != null && last.nextDialogue != null && guard++ < 80)
        {
            if (last.choices != null && last.choices.Count > 0)
            {
                break;
            }

            last = last.nextDialogue;
        }

        if (last != null && last.choices != null)
        {
            foreach (var ch in last.choices)
            {
                labels.Add(ch.Item1 != null ? ch.Item1.name : "?");
            }
        }

        return labels;
    }

    private static void AddOption(Dialogue ask, string icon, string label, Dialogue next, Action act, Func<bool> enabled = null)
    {
        GameItem card = DirectoryMaster.Item(icon, false);
        if (card == null)
        {
            return;
        }

        ask.AddChoice(card, label, "", next, () => ModSafety.Try("PleaTalk.Choice", act), enabled);
    }

    private static Dialogue Line(string player, string client)
    {
        Dialogue d = new Dialogue();
        d.SetText("PLAYER", player).NextDialogue().SetText("CLIENT", client);
        return d;
    }

    private static int Cash()
    {
        PlayerStore s = PlayerStore.Instance;
        return s != null ? s.playerCash : 0;
    }

    private static void Set(string id, string stance)
    {
        Aftermath.State.Stance[id] = stance;
    }

    private static string One(params string[] lines)
    {
        return lines[Rng.Next(lines.Length)];
    }

    private static string Question(string id)
    {
        switch (id)
        {
            case "sickChildCaretaker": return One("Please. I don't know who else to ask.", "She's burning up. The clinic won't see her for weeks. Please.", "I'll pay you back. I swear on her life. Just help me.", "Everyone keeps telling me to wait. She can't wait.");
            case "woundedMan": return One("I can't go to a clinic. They'll call it in. Will you help me or not?", "Bleeding on your floor. Sorry. Can you help?", "Don't look at the blood. Look at me. Can you help?", "Five minutes and I'm gone. Just give me something to stop this.");
            case "lover": return One("So? Are you going to help me or not?", "Everyone tells me to move on. I don't want to move on. Help me.", "Just give me what I asked for. Please.", "You don't understand. Nobody understands.");
            case "desperateAddict": return One("Come on. Just this once. Please.", "I'm good for it. I'm always good for it. Mostly.", "My hands... look at my hands. Please.", "Just enough to get through tonight. That's all.");
            case "familyMother": return One("The kids haven't eaten since yesterday.", "I'm not asking for charity. Just... something.", "Three mouths, one ration card. You do the maths.");
            case "hungrySpacer": return One("Haven't eaten in two days. Anything?", "Ship docked late, galley's closed. Help a spacer out?");
            case "thirstySpacer": return One("Water. Please. The recyclers on my ship died.", "My throat's sand. Anything to drink?");
            case "sickLowers": return One("Half my block is sick. We need supplies.", "The cough's spreading. Can you spare anything?");
            default: return One("Can you help me?", "I'm in a bad way. Can you help?", "I wouldn't ask if I had anyone else.");
        }
    }

    private static Dialogue Reply(string id, string kind)
    {
        switch (kind)
        {
            case "promise":
                return Line("I'll see what I can do.", One("Thank you. Really. I won't forget it.", "That's more than anyone else said today.", "I'll hold you to that.", "You mean it? ...Okay. Okay."));
            case "cold":
                return Line("Not my problem.", id == "woundedMan" ? One("Right. Nobody's problem. That's how people die down here.", "Remember my face. My crew will.") : One("...Right. Of course it isn't.", "It never is, for people like you.", "I'll remember that.", "Fine. Fine. I'll figure it out myself."));
            case "clinic":
                return Line("Take this to the clinic. Tell them it covers her place in the queue.", "You'd do that? For someone you don't know? I... thank you.");
            case "bed":
                return Line("I'll pay for a bed at the clinic. Detox, not a fix.", "A bed. Yeah. Maybe. I'll... I'll think about it.");
            case "kind":
                return Line(id == "sickLowers" ? "Medicine's at cost for you today." : id == "thirstySpacer" ? "Water's at cost for you today." : "Food's at cost for you today.", One("At cost? ...Thank you. I mean it.", "You're not having me on? Thanks.", "That's decent of you. Really."));
            case "talk":
                return Line("Sit down a minute. Tell me what actually happened.", "...");
            case "sec":
                return Line("I'm calling Security. They can take you to a clinic.", "You what? No. No, no. Forget I was here.");
            default:
                return Line("Go on.", "...");
        }
    }

    public const int KindPercent = 40;

    private static string KindLabel(string id)
    {
        return (id == "sickLowers" ? "Medicine" : id == "thirstySpacer" ? "Water" : "Food") + " at cost for you. (-" + KindPercent + "%)";
    }

    // What they came for is 40% off for this visit: the game's own price
    // modifier, put on each of your items they'd buy.
    private static void KindPrice(StoreClient c, string id)
    {
        Set(id, "promise");
        // Whatever they'd buy (the game's own check), so it matches their needs exactly.
        Action<GameItem> mark = item =>
        {
            if (item != null && GeneralHelper.IsItemOwned(item) && item.FindItemFeatureByID("mc_kind_price") == null && c.IsClientBuyingThisItem(item))
            {
                ItemFeature f = new ItemFeature(ItemFeature.FeatureType.ClientTemporary);
                f.identifier = "mc_kind_price";
                f.category = "mc_kind_price";
                f.valueStage = ItemFeature.ValueStage.Final;
                f.SetPublicDisplay("Kind price (-" + KindPercent + "%)");
                f.SetActualDisplay("Kind price (-" + KindPercent + "%)");
                f.isFeatureMatch = true;
                f.SetPreExposedValueMod(-KindPercent);
                item.AddItemFeature(f);
            }
        };
        foreach (GameItem item in EmporiumEntry.Instance.backInvinvElement.childItems)
        {
            mark(item);
        }

        c.onItemAddedToWeighted = (Action<GameItem>)Delegate.Combine(c.onItemAddedToWeighted, mark);
    }

    private static Dialogue MoreAbout(StoreClient c)
    {
        Person p = People.Of(c);
        string ties = p != null ? Kin.Summary(p) : null;
        string story;
        switch (c.identifier)
        {
            case "sickChildCaretaker": story = One("She's my sister's girl. The clinic queue is three weeks long and she doesn't have three weeks.", "Her parents went up to the Upper Levels for work and never came back. It's just me now.", "The water on our deck went bad. She drank it before anyone knew."); break;
            case "woundedMan": story = One("Turf fight over a docking bay. My crew will pay you back, if I live to tell them who helped.", "Wrong place, wrong night. They thought I was someone else.", "Owed the wrong people. They sent a reminder."); break;
            case "lover": story = One("Six years. Then one morning they're gone, moved in with someone from the upper decks.", "They said they needed space. On this station. Space.", "I found the messages. Months of them."); break;
            case "desperateAddict": story = One("I worked the refinery until my hands shook too much. Then the shaking was all I had.", "Started with painkillers after the accident. Then the pain was the drugs.", "Lost my kid's custody last month. Made it worse. Made everything worse."); break;
            case "familyMother": story = One("Their father works the ice haulers. Six months gone, and the money stopped coming.", "My ration card got flagged. Clerical error, they said. Three weeks to fix."); break;
            default: story = One("Lost my work last month. Since then it's one thing after another.", "Got robbed on the stairs. Everything. Even my shoes.", "My contract ended and nobody's hiring my kind."); break;
        }

        string tail = string.IsNullOrEmpty(ties) ? "Not many people down here would notice if I went." : "People know me: " + ties;
        Dialogue d = new Dialogue();
        d.SetText("PLAYER", "Tell me more.").NextDialogue().SetText("CLIENT", story).NextDialogue().SetText("CLIENT", tail);
        return d;
    }

    // ----- immediate answers ---------------------------------------------

    private static void PayClinic(StoreClient c, string id, int cost)
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null || store.playerCash < cost)
        {
            return;
        }

        store.ModCash(-cost, true);
        Set(id, "promise");
        AidRecord aid;
        if (!Aftermath.State.Aid.TryGetValue(id, out aid))
        {
            Person p = People.Of(c);
            aid = new AidRecord { Day = People.Today(), PersonId = p != null ? p.Id : null, Name = p != null ? p.Name : c.displayName, Sprite = c.spriteName, Faction = c.clientFaction };
            Aftermath.State.Aid[id] = aid;
        }

        aid.Given += 100;
        aid.Medical++;
        aid.Items++;
        Notice.Log("You paid the clinic queue fee for the sick child (" + cost + "₵). That counts as real help, whatever you sell them on top.", Notice.Good);
    }

    private static void PayBed(string id, int cost)
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null || store.playerCash < cost)
        {
            return;
        }

        store.ModCash(-cost, true);
        Set(id, Rng.Next(100) < 45 ? "bed_taken" : "bed_skipped");
        Notice.Log("You paid " + cost + "₵ for a clinic bed for the Desperate Addict. Whether they show up is up to them.", Notice.Neutral);
    }

    private static void TalkDown(string id)
    {
        Set(id, Rng.Next(100) < 55 ? "calmed" : "riled");
    }

    private static void CallSecurity(StoreClient c, string id)
    {
        Set(id, "sec");
        Rep.Mod(StoreClient.FACTION_SECURITY, 1, false);
        Rep.Mod("FACTION_BLACK_MARKET", -3, false);
        Person p = People.Of(c);
        if (p != null)
        {
            p.Grudge = true;
        }

        Notice.Post("You called Security on the wounded man.", "Security picked him up outside and took him to a clinic, in cuffs. His crew knows who called: black market reputation -3, Security +1.", Notice.Bad);
    }

    // ----- next morning --------------------------------------------------

    // Returns true when the stance already decided what happens, so the
    // plain refusal roll is skipped.
    public static bool Settle(string id, string stance, bool aided, AidRecord aid)
    {
        if (string.IsNullOrEmpty(stance))
        {
            return false;
        }

        const string Lower = "FACTION_LOWER_LEVEL";
        string who = aid != null && !string.IsNullOrEmpty(aid.Name) ? aid.Name : "They";

        switch (stance)
        {
            case "promise":
                if (aided)
                {
                    // Mentioned in their outcome line, not a line of its own.
                    Rep.Mod(Lower, 1, false);
                    if (aid != null)
                    {
                        aid.KeptWord = true;
                    }

                    return false;
                }

                Rep.Mod(Lower, -2, false);
                GrudgeFor(aid, id);
                Notice.Log(who + ": you said you would see what you could do, then gave " + Pron.Fill(who, "{them}") + " nothing. A broken promise is worse than a no. Lower Levels reputation -2.", Notice.Bad);
                return false;

            case "cold":
                if (aided)
                {
                    Notice.Log(who + Pron.Fill(who, " got what {they} needed from you,") + " but after \"not my problem\" nobody is calling it kindness.", Notice.Neutral);
                    return false;
                }

                Rep.Mod(Lower, -1, false);
                return false;

            case "calmed":
                if (!aided)
                {
                    Rep.Mod(Lower, 2, false);
                    Notice.Log("The Desperate Lover left your store calmer than they came in. They are staying with a friend for a while. Lower Levels reputation +2.", Notice.Good);
                    return true;
                }

                return false;

            case "riled":
                Notice.Log("Talking to the Desperate Lover only wound them up. They left angrier than they came in.", Notice.Bad);
                if (!aided && Rng.Next(100) < 50)
                {
                    Rep.Mod(StoreClient.FACTION_SECURITY, -1, false);
                    News.Add("Shouting match turns into brawl on Deck 4", "Security broke up a fight between a Lower Levels resident and their former partner's new companion. Both were taken to the clinic.", 2);
                }

                return !aided;

            case "bed_taken":
                Rep.Mod(Lower, 3, false);
                News.Add("Addict checks into clinic", "A Lower Levels addict walked into a clinic this week with a bed already paid for. Staff say a corridor shopkeeper covered it.", 3);
                Notice.Log("The Desperate Addict actually used the clinic bed you paid for. Lower Levels reputation +3.", Notice.Good);
                return true;

            case "bed_skipped":
                Notice.Log("The Desperate Addict never showed up at the clinic. Your money paid for an empty bed.", Notice.Bad);
                return !aided;

            case "sec":
                return true;
        }

        return false;
    }

    private static void GrudgeFor(AidRecord aid, string id)
    {
        if (aid == null || aid.PersonId == null)
        {
            return;
        }

        Person p;
        if (People.State.All.TryGetValue(aid.PersonId, out p))
        {
            p.Grudge = true;
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(NegociationUIManager), "IsTradeLocked")]
public static class PleaTradeLockPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ref bool __result)
    {
        if (!__result && ModSafety.TryGet("PleaTradeLock", PleaTalk.Waiting, false))
        {
            __result = true;
        }
    }
}
