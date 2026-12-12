using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

// What you say to people who come with a need, not just what you sell them.
// At the end of their opening lines the player picks an answer (the game's own
// choice cards, as the Blackmailer uses). Each answer has its own outcome:
//
//   "I'll see what I can do."   a promise. Keep it (at least a third of what
//                               they need) and it pays more than plain help;
//                               a token or nothing is worse than a refusal,
//                               and they and their people remember.
//   "I'm sorry. I don't have anything for you." / "I'm sorry. I can't help you today."
//                               an honest no. Costs nothing when you truly
//                               had nothing they need, little when you did.
//   "Not my problem."           cold. Their faction and people hear it, and
//                               help given afterwards earns half. The black
//                               market respects a straight no.
//   "Tell me more."             who they are and who they are tied to.
//   plus one answer per plea where it makes sense: pay the clinic queue for
//   the sick child, talk the lover down, pay a clinic bed for the addict, ask
//   the wounded man who shot him, call Security on him, sell at cost.
//
// Stances are settled the next morning together with the aid given
// (Aftermath.OnDayStart -> PleaTalk.Settle), and colour the outcome lines
// that follow (PleaTalk.Tone).
public static class PleaTalk
{
    private static readonly Random Rng = ModRandom.New();
    private static readonly ConditionalWeakTable<Dialogue, object> Done = new ConditionalWeakTable<Dialogue, object>();
    private const string ColdLabel = "Not my problem.";
    private const string MoreLabel = "Tell me more.";
    private const string NothingLabel = "I'm sorry. I don't have anything for you.";
    private const string CantLabel = "I'm sorry. I can't help you today.";
    // The game writes an answer's bubble from the first line of its reply, so
    // these are both the label and what the player says.
    private const string ClinicLabel = "I'll pay for her place in the clinic queue. (80₵)";
    private const string BedLabel = "I'll pay for a detox bed at the clinic. (60₵)";
    private const string Lower = "FACTION_LOWER_LEVEL";
    private const string Market = "FACTION_BLACK_MARKET";

    // While they are still waiting for your answer, the trade window stays
    // shut: you answer them first, then sell or give.
    public static bool Waiting()
    {
        DialogUIManager ui = DialogUIManager.Instance;
        Dialogue d = ui != null ? ui.GetCurrentDialog() : null;
        // The game runs its own copy of the dialogue, so look for our answers.
        return d != null && d.choices != null && d.choices.Exists(ch => ch.Item1 != null && ch.Item1.name == ColdLabel);
    }

    private sealed class Option
    {
        public string Icon;
        public string Label;
        public Dialogue Next;
        public Action Act;
        public Func<bool> Enabled;
        public int Keep;   // higher survives when there are too few bubbles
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
        int matching = Matching(c);
        Aftermath.State.Aid[id] = new AidRecord
        {
            Day = People.Today(),
            PersonId = p != null ? p.Id : null,
            Name = p != null ? p.Name : c.displayName,
            Sprite = p != null && !string.IsNullOrEmpty(p.Sprite) ? p.Sprite : c.spriteName,
            Faction = c.clientFaction,
            Matching = matching
        };

        Dialogue ask = new Dialogue();
        ask.SetText("CLIENT", Recalled(p) + Question(id));
        last.nextDialogue = ask;

        // With nothing they'd take, a promise can't be kept: the honest no
        // matters more than the promise when bubbles are short.
        bool empty = matching == 0;
        List<Option> opts = new List<Option>();
        opts.Add(new Option { Icon = "ok", Label = "I'll see what I can do.", Next = Reply(id, "promise", p), Act = () => Set(id, "promise"), Keep = empty ? 50 : 90 });
        Option more = new Option { Icon = "question", Label = MoreLabel, Next = MoreAbout(c), Act = () => Set(id, "asked"), Keep = 10 };
        opts.Add(more);

        Option special = null;
        switch (id)
        {
            case "sickChildCaretaker":
                special = new Option { Icon = "coin", Label = ClinicLabel, Next = Reply(id, "clinic", p), Act = () => PayClinic(c, id, 80), Enabled = () => Cash() >= 80 };
                break;
            case "desperateAddict":
                special = new Option { Icon = "coin", Label = BedLabel, Next = Reply(id, "bed", p), Act = () => PayBed(id, 60), Enabled = () => Cash() >= 60 };
                break;
            case "lover":
                special = new Option { Icon = "question", Label = "Sit down. Talk to me first.", Next = Reply(id, "talk", p), Act = () => TalkDown(id) };
                break;
            case "woundedMan":
                special = new Option { Icon = "cancel", Label = "I'm calling Security.", Next = Reply(id, "sec", p), Act = () => CallSecurity(c, id) };
                break;
            case "hungrySpacer":
            case "thirstySpacer":
            case "sickLowers":
                if (!empty)
                {
                    special = new Option { Icon = "coin", Label = KindLabel(id), Next = Reply(id, "kind", p), Act = () => KindPrice(c, id) };
                }

                break;
        }

        if (special != null)
        {
            special.Keep = special.Enabled == null || special.Enabled() ? 70 : 30;
            opts.Add(special);
        }

        // The honest no always fits: without it "Not my problem." was the
        // only way to say no. The vague promise gives way to real offers.
        opts.Add(new Option { Icon = "cancel", Label = empty ? NothingLabel : CantLabel, Next = Reply(id, empty ? "nothing" : "cant", p), Act = () => Set(id, "honest"), Keep = 95 });
        if (special != null)
        {
            opts[0].Keep = Math.Min(opts[0].Keep, 60);
        }
        // Always kept: the trade lock looks for it.
        opts.Add(new Option { Icon = "cancel", Label = ColdLabel, Next = Reply(id, "cold", p), Act = () => Set(id, "cold"), Keep = 100 });

        // The dialogue box has a fixed number of choice bubbles; one choice
        // too many throws inside the game. Drop the least needed first
        // ("Tell me more." always goes first), keeping the order shown.
        int max = MaxChoices();
        AddKept(ask, opts, max);

        // After their story the same answers come back, without "Tell me more."
        Dialogue end = more.Next;
        while (end.nextDialogue != null)
        {
            end = end.nextDialogue;
        }

        AddKept(end, opts.Where(o => o != more).ToList(), max);
    }

    private static void AddKept(Dialogue ask, List<Option> opts, int max)
    {
        List<Option> kept = opts.OrderByDescending(o => o.Keep).Take(max).ToList();
        foreach (Option o in opts)
        {
            if (kept.Contains(o))
            {
                AddOption(ask, o.Icon, o.Label, o.Next, o.Act, o.Enabled);
            }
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

    // How many of your items they would take (the game's own buying check);
    // -1 when it can't be told.
    private static int Matching(StoreClient c)
    {
        int n = -1;
        ModSafety.Try("PleaTalk.Matching", () =>
        {
            EmporiumEntry e = EmporiumEntry.Instance;
            if (e == null)
            {
                return;
            }

            int count = 0;
            foreach (GameItem item in e.GetAllOwnedItems())
            {
                if (item != null && c.IsClientBuyingThisItem(item))
                {
                    count++;
                }
            }

            n = count;
        });
        return n;
    }

    public static void AddOption(Dialogue ask, string icon, string label, Dialogue next, Action act, Func<bool> enabled = null)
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

    // What they remember of your last answer, said before they ask again.
    private static string Recalled(Person p)
    {
        if (p == null || string.IsNullOrEmpty(p.PleaWord))
        {
            return "";
        }

        string from = p.PleaWordFrom ?? "someone";
        switch (p.PleaWord)
        {
            case "broke": return One("Last time you said you'd see what you could do. Then nothing. ", "I remember you. You made me a promise once. ", "You told me you'd help, last time. I'm still waiting. ", "Don't tell me you'll see what you can do. Not again. ");
            case "short": return One("Last time you promised and gave me scraps. ", "You said you'd help. What you gave didn't last a day. ", "I haven't forgotten how little your promise was worth. ", "Last time was barely anything. Still, here I am. ");
            case "kept": return One("You came through for me before. ", "You kept your word last time. I haven't forgotten. ", "I told people you were good for it. ", "Last time you said you'd help, and you did. ");
            case "cold": return One("I know what you said last time. I'm asking anyway. ", "Not your problem, you said. It still isn't, I suppose. ", "I swore I'd never ask you again. Yet here I am. ", "You sent me off last time. ");
            case "honest": return One("You were straight with me last time. ", "Last time you said you had nothing. Got anything now? ", "You didn't lie to me before. I appreciated that. ", "You told me the truth last time, so I'm back. ");
            case "heard_broke": return One(from + " says you promise and don't deliver. ", "I heard what you promised " + from + ". ", from + " told me not to bother with your promises. ", "Word is you strung " + from + " along. ");
            case "heard_cold": return One(from + " told me what you said to them. ", "I know how you treated " + from + ". ", from + " says you don't help people like us. ", "After what you said to " + from + ", I almost didn't come. ");
            case "heard_kept": return One(from + " says you keep your word. ", "You helped " + from + ". That's why I'm here. ", from + " sent me. Said you'd come through. ", "I heard you came through for " + from + ". ");
            default: return "";
        }
    }

    private static Dialogue Reply(string id, string kind, Person p)
    {
        bool burned = p != null && (p.PleaWord == "broke" || p.PleaWord == "short" || p.PleaWord == "heard_broke");
        switch (kind)
        {
            case "promise":
                return Line("I'll see what I can do.", burned
                    ? One("You said that last time.", "Heard that before. From you.", "...Sure you will.", "I'll believe it when I see it.")
                    : One("Thank you. Really. I won't forget it.", "That's more than anyone else said today.", "I'll hold you to that.", "You mean it? ...Okay. Okay."));
            case "nothing":
                return Line(NothingLabel, One("Nothing? ...Alright. Thanks for not pretending.", "I can see the shelves. Fair enough.", "Okay. At least you said it straight.", "Right. I'll try down the corridor.", "Not your fault. Nobody's got anything this week."));
            case "cant":
                return Line(CantLabel, One("Can't, or won't? ...Never mind.", "Okay. I won't beg.", "Alright. Maybe another day.", "I heard you. I'll go."));
            case "cold":
                return Line(ColdLabel, id == "woundedMan"
                    ? One("Fair. Straight answers are rare down here.", "Huh. At least you didn't waste my time.", "Right. Nobody's problem. That's how people die down here.", "No promises, no lies. My crew can live with that.")
                    : One("...Right. Of course it isn't.", "It never is, for people like you.", "I'll remember that. So will everyone I know.", "Fine. Fine. I'll figure it out myself."));
            case "clinic":
                return Line(ClinicLabel, One("You'd do that? For someone you don't know? I... thank you.", "The queue fee? That's... that's tonight, then. Not three weeks.", "I'll go straight there. Straight there.", "Nobody's ever paid for anything of ours. Thank you."));
            case "bed":
                return Line(BedLabel, One("A bed. Yeah. Maybe. I'll... I'll think about it.", "Detox. Right. Sure. ...Thanks, I guess.", "You're paying? For me? ...I'll try. I'll try.", "That's not what I asked for. But okay."));
            case "kind":
                return Line(KindLabel(id), One("At cost? ...Thank you. I mean it.", "You're not having me on? Thanks.", "That's decent of you. Really.", "At cost. Huh. I'll tell the others."));
            case "talk":
                return Line("Sit down a minute. Tell me what actually happened.", One("...", "...Fine. One minute.", "Why do you even care?", "...Okay. Okay. From the start."));
            case "sec":
                return Line("I'm calling Security. They can take you to a clinic.", One("You what? No. No, no. Forget I was here.", "You'd hand me to them? Bleeding?", "Big mistake. My crew hears everything.", "Cuffs and a clinic. Thanks for nothing."));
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
        Set(id, "kind");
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

        // Someone close who'll hear how this goes, in their own words.
        string tail = "Not many people down here would notice if I went.";
        if (p != null && p.Links != null)
        {
            foreach (Link l in p.Links)
            {
                Person q;
                if ((l.Kind == "family" || l.Kind == "partner" || l.Kind == "friend") && People.State.All.TryGetValue(l.To, out q) && q.Fate == People.Alive)
                {
                    string rel = Kin.RoleName(l, q) ?? (l.Kind == "family" ? "relative" : l.Kind);
                    tail = One("My " + rel + " " + q.Name + " will hear how this goes.", q.Name + "'s my " + rel + ". We look out for each other.", "My " + rel + ", " + q.Name + ", told me to try your shop.");
                    break;
                }
            }
        }
        Dialogue d = new Dialogue();
        d.SetText("PLAYER", MoreLabel).NextDialogue().SetText("CLIENT", story).NextDialogue().SetText("CLIENT", tail);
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
        Set(id, "clinic");
        AidRecord aid;
        if (!Aftermath.State.Aid.TryGetValue(id, out aid))
        {
            Person p = People.Of(c);
            aid = new AidRecord { Day = People.Today(), PersonId = p != null ? p.Id : null, Name = p != null ? p.Name : c.displayName, Sprite = c.spriteName, Faction = c.clientFaction };
            Aftermath.State.Aid[id] = aid;
        }

        // Paid at the clinic, it counts as much as 100₵ of goods given.
        aid.Given += cost;
        aid.Extra += Math.Max(0, (int)(1.5 * (100 - cost)));
        aid.Medical++;
        aid.Items++;
        Notice.Log("You paid " + cost + "₵ for the sick child's place in the clinic queue. She'll be seen tonight, not in three weeks.", Notice.Good);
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
        Rep.Mod(Market, -3, false);
        Person p = People.Of(c);
        if (p != null)
        {
            People.Hate(p, "you called Security on them");
        }

        Notice.Post("You called Security on the wounded man.", "Security picked him up outside and took him to a clinic, in cuffs. His crew knows who called: black market reputation -3, Security +1.", Notice.Bad);
    }

    // ----- next morning --------------------------------------------------

    // A promise counts as kept from this share of what they need (tier 1+).
    public const int KeptRep = 2;

    // Some hard-luck stories are an act: the food goes to a stall two decks
    // down, the clinic money to a card game. When you helped one of those,
    // the help earns nothing (no reputation, no trust, no repayment) and the
    // morning report says what they really did. Rarer for the trusting and
    // the loyal, never twice in a row from the same person's own record.
    public const int ConPct = 20;
    public static bool ForceCon; // debug: the next eligible plea is a con

    public static bool Con(string id, AidRecord aid)
    {
        Person p = Aftermath.PersonFor(aid);
        string kind;
        switch (id)
        {
            case "hungrySpacer": case "familyMother": kind = "food"; break;
            case "thirstySpacer": case "scavWaterMinor": kind = "water"; break;
            case "sickLowers": case "spacerMedical": kind = "medicine"; break;
            case "desperateAddict": kind = "addict"; break;
            case "sickChildCaretaker": kind = "child"; break;
            default: return false;
        }

        int pct = p != null && (p.Trait == "trusting" || p.Trait == "loyal") ? ConPct / 2 : ConPct;
        if (kind == "child")
        {
            pct /= 2;
        }

        if (p != null && p.ConDay >= 0)
        {
            pct = 0; // found out once, they don't try the same act on you again
        }

        if (ForceCon)
        {
            ForceCon = false;
            pct = 100;
        }

        if (Rng.Next(100) >= pct)
        {
            return false;
        }

        string who = aid != null && !string.IsNullOrEmpty(aid.Name) ? aid.Name : "Someone";
        if (p != null)
        {
            p.ConDay = People.Today();
        }

        string cost = aid != null && aid.Given > 0 ? " Whatever you gave is gone." : aid != null && aid.Paid > 0 ? " At least {they} paid for it." : "";
        string line;
        switch (kind)
        {
            case "food":
                line = One(who + " wasn't going hungry. By noon your food was on a stall two decks down: " + who + " sold it to them.",
                    "The \"starving\" " + who + " ate well last night, at a noodle bar, on what your food fetched at resale.");
                break;
            case "water":
                line = One(who + " sold your water on the next deck at twice the price.", "Turns out " + who + " has a tap at home. Your water went to a reseller.");
                break;
            case "medicine":
                line = One(who + " wasn't sick. {They} sold your medicine to a back-room pharmacist the same afternoon.", who + "'s fever was gone the moment {they} left your shop. Your medicine was resold within the hour.");
                break;
            case "addict":
                line = One(who + " never went near a detox bed. {They} traded what you gave for a fix.", "The clinic has never heard of " + who + ". What you gave went straight to {their} dealer.");
                break;
            default:
                line = One("There is no sick girl. " + who + " runs the same story at every counter on the deck.", "The clinic has no child under " + who + "'s name. The story was an act.");
                break;
        }

        Notice.Log(Pron.Fill(who, line + " It was a con: helping earned you nothing." + cost), Notice.Bad);
        return true;
    }

    // Returns true when the stance already decided what happens, so the
    // plain refusal roll is skipped.
    public static bool Settle(string id, string stance, bool aided, AidRecord aid)
    {
        if (string.IsNullOrEmpty(stance))
        {
            return false;
        }

        string who = aid != null && !string.IsNullOrEmpty(aid.Name) ? aid.Name : "They";
        Person p = Aftermath.PersonFor(aid);
        string trait = p != null ? p.Trait : null;
        int tier = aided && aid != null ? aid.Tier(Aftermath.NeedFor(id)) : -1;

        switch (stance)
        {
            case "promise":
                if (aided && tier >= 1)
                {
                    // Kept: said in their outcome line (Aftermath._kept), not a line of its own.
                    Rep.Mod(Lower, KeptRep, false);
                    aid.KeptWord = true;
                    if (p != null)
                    {
                        p.GoodTrades += trait == "loyal" ? 2 : 1;
                        p.Grudge = false;
                        Remember(p, "kept", null);
                        if (tier >= 2)
                        {
                            foreach (Person q in Kin.Close(p))
                            {
                                q.GoodTrades += 1;
                                Remember(q, "heard_kept", p.Name);
                            }
                        }
                    }

                    return false;
                }

                if (aided)
                {
                    // A token after a promise: they notice how little it was.
                    Rep.Mod(Lower, -1, false);
                    if (p != null && trait != "gullible")
                    {
                        People.AddTrust(p, -1.0);
                    }

                    Remember(p, "short", null);
                    Notice.Log(Pron.Fill(who, One(
                        who + ": you promised to see what you could do, and what you handed over was barely a gesture. Lower Levels reputation -1.",
                        who + " expected more after \"I'll see what I can do\". What you gave won't last {them} the day. Lower Levels reputation -1.",
                        "\"I'll see what I can do\" turned out to mean almost nothing for " + who + ". {They} noticed. Lower Levels reputation -1.",
                        who + " is telling people your promises come cheap: what you gave was a fraction of what {they} needed. Lower Levels reputation -1.")), Notice.Bad);
                    return false;
                }

                {
                    // Broken: worse than an honest no, and it travels.
                    int hit = trait == "connected" ? -5 : -3;
                    Rep.Mod(Lower, hit, false);
                    List<string> heard = new List<string>();
                    if (p != null)
                    {
                        if (trait == "gullible")
                        {
                            People.AddTrust(p, -1.0);
                        }
                        else
                        {
                            People.Hate(p, "you promised to help and gave them nothing");
                        }

                        Remember(p, "broke", null);
                        foreach (Person q in Kin.Close(p))
                        {
                            q.GoodTrades = Math.Max(0, q.GoodTrades - (trait == "loyal" ? 2 : 1));
                            Remember(q, "heard_broke", p.Name);
                            heard.Add(Kin.Tagged(q, p.Name));
                            Kin.RevealLater(p, q);
                        }
                    }

                    string ties = heard.Count > 0 ? " " + string.Join(", ", heard.ToArray()) + " heard about it too." : "";
                    Notice.Log(Pron.Fill(who, One(
                        who + ": you said you would see what you could do, then gave {them} nothing. A broken promise is worse than a no.",
                        "You promised " + who + " you'd see what you could do. You did nothing, and {they} waited for it.",
                        who + " told the stairwell you promised help and never delivered. {They} won't ask twice.",
                        "\"I'll see what I can do\", you told " + who + ". Nothing came of it, and the corridor knows.")) + " Lower Levels reputation " + hit + "." + ties, Notice.Bad);
                    return false;
                }

            case "honest":
                if (aided)
                {
                    // Said no, then helped anyway: a pleasant surprise (said in the outcome line).
                    Rep.Mod(Lower, 1, false);
                    return false;
                }

                if (aid != null && aid.Matching == 0)
                {
                    if (p != null && (trait == "sharp" || trait == "loyal"))
                    {
                        People.AddTrust(p, 1.0);
                    }

                    Remember(p, "honest", null);
                    Notice.Log(Pron.Fill(who, One(
                        who + " knows you had nothing {they} needed. You said so, and nobody holds it against you.",
                        "You told " + who + " straight you had nothing for {them}. {They} went elsewhere without a grudge.",
                        who + " left with nothing, but not with a grudge: your shelves really were bare of what {they} needed.",
                        "Nobody blames a shop for empty shelves. " + who + " says you were honest with {them}.")) + (trait == "sharp" || trait == "loyal" ? " " + who + " trusts you a little more for it." : ""), Notice.Neutral);
                    return false;
                }

                if (p != null && trait == "sharp")
                {
                    People.AddTrust(p, -1.0);
                }

                Notice.Log(Pron.Fill(who, One(
                    "You told " + who + " you couldn't help. It stings, but a plain no is better than a promise you won't keep.",
                    who + " took your honest \"I can't help you today\" without a scene. {They} won't count on you, but won't curse you either.",
                    "You said no to " + who + ", plainly. {They} went to try somewhere else.",
                    who + " heard a straight no from you and moved on. Nobody's calling it kindness, nobody's calling it a betrayal.")) + (trait == "sharp" ? " " + who + " saw what was on your shelves, though." : ""), Notice.Neutral);
                return false;

            case "cold":
                if (aided)
                {
                    Notice.Log(Pron.Fill(who, One(
                        who + " got what {they} needed from you, but after \"not my problem\" nobody is calling it kindness.",
                        "You told " + who + " it wasn't your problem, then sold {them} what {they} needed anyway. The corridor gives you half the credit.",
                        who + " won't forget the \"not my problem\", even if what you handed over helped.",
                        "Help that comes after \"not my problem\" lands colder. " + who + " took it and said nothing.")), Notice.Neutral);
                    return false;
                }

                // The upside of a hard no: word gets around that this shop
                // doesn't do charity, and fewer people come asking for a week.
                Aftermath.State.ColdUntil = Math.Max(Aftermath.State.ColdUntil, People.Today() + 7);
                const string fewer = " Fewer people will come to you asking for help this week.";
                string fac = aid != null && !string.IsNullOrEmpty(aid.Faction) ? aid.Faction : Lower;
                if (fac == Market)
                {
                    // The black market prefers a hard no to a soft maybe.
                    Rep.Mod(Market, 1, false);
                    Remember(p, "honest", null);
                    Notice.Log(Pron.Fill(who, One(
                        who + "'s crew heard you told {them} flat out it wasn't your problem. Down there, a hard no beats a soft maybe: black market reputation +1.",
                        "\"Not my problem\" is a language the black market speaks. " + who + "'s people respect it: reputation +1.",
                        who + " didn't like your answer, but {their} crew likes a trader who doesn't make promises: black market reputation +1.",
                        "No lies, no maybes. " + who + "'s people noted it: black market reputation +1.")) + fewer, Notice.Neutral);
                    return false;
                }

                {
                    int hit = trait == "connected" ? -4 : trait == "flush" ? -1 : -2;
                    Rep.Mod(fac, hit, false);
                    List<string> heard = new List<string>();
                    if (p != null)
                    {
                        if (trait != "flush")
                        {
                            People.Hate(p, "you told them \"Not my problem.\" when they needed help");
                        }

                        Remember(p, "cold", null);
                        foreach (Person q in Kin.Close(p))
                        {
                            q.GoodTrades = Math.Max(0, q.GoodTrades - 1);
                            Remember(q, "heard_cold", p.Name);
                            heard.Add(Kin.Tagged(q, p.Name));
                            Kin.RevealLater(p, q);
                        }
                    }

                    string ties = heard.Count > 0 ? " " + string.Join(", ", heard.ToArray()) + " heard what you said." : "";
                    Notice.Log(Pron.Fill(who, One(
                        who + " is repeating your \"not my problem\" to anyone who'll listen.",
                        "\"Not my problem.\" " + who + " made sure the whole deck knows you said it.",
                        who + " came to you in need and got \"not my problem\". People who've been there remember that.",
                        "Word of how you sent " + who + " off is going round.")) + " " + People.RepName(fac) + " reputation " + hit + "." + ties + fewer, Notice.Bad);
                    return false;
                }

            case "clinic":
                // Through the clinic, on the record: Security approves.
                Rep.Mod(StoreClient.FACTION_SECURITY, 1, false);
                Remember(p, "kept", null);
                return false;

            case "kind":
                if (aided)
                {
                    Rep.Mod(Lower, 1, false);
                    if (p != null)
                    {
                        p.GoodTrades += 1;
                    }

                    Remember(p, "kept", null);
                    return false;
                }

                Notice.Log(Pron.Fill(who, One(
                    "You offered " + who + " what {they} needed at cost. {They} couldn't stretch even to that.",
                    who + " couldn't afford your at-cost price, but {they} know{s} you tried.",
                    "Even at cost it was too much for " + who + ". The offer was noticed.",
                    who + " left without buying, but said you were the only one who offered a fair price.")), Notice.Neutral);
                return false;

            case "calmed":
                if (!aided)
                {
                    Rep.Mod(Lower, 2, false);
                    Notice.Log(Pron.Fill(who, One(
                        who + " left your store calmer than {they} came in. {They} {are} staying with a friend for a while. Lower Levels reputation +2.",
                        "Your talk with " + who + " stuck. {They} went home and slept for the first time in days. Lower Levels reputation +2.",
                        who + " says you were the first person who listened. {They} {are} letting it go. Lower Levels reputation +2.",
                        "Sitting " + who + " down worked. Nobody got hurt, and the neighbours noticed. Lower Levels reputation +2.")), Notice.Good);
                    return true;
                }

                return false;

            case "riled":
                Notice.Log(Pron.Fill(who, One(
                    "Talking to " + who + " only wound {them} up. {They} left angrier than {they} came in.",
                    "Your talk with " + who + " went badly: every question made it worse.",
                    who + " didn't want to talk. {They} stormed out mid-sentence.",
                    "You tried to talk " + who + " down. {They} heard a lecture instead.")), Notice.Bad);
                if (!aided && Rng.Next(100) < 50)
                {
                    Rep.Mod(StoreClient.FACTION_SECURITY, -1, false);
                    News.Add("Shouting match turns into brawl on Deck 4", "Security broke up a fight between a Lower Levels resident and their former partner's new companion. Both were taken to the clinic.", 2);
                }

                return !aided;

            case "bed_taken":
                Rep.Mod(Lower, 3, false);
                if (p != null)
                {
                    p.GoodTrades += 2;
                    p.Grudge = false;
                }

                Remember(p, "kept", null);
                News.Add("Addict checks into clinic", "A Lower Levels addict walked into a clinic this week with a bed already paid for. Staff say a corridor shopkeeper covered it.", 3);
                Notice.Log(Pron.Fill(who, One(
                    who + " actually used the clinic bed you paid for. Lower Levels reputation +3.",
                    "The clinic bed you paid for wasn't wasted: " + who + " checked in. Lower Levels reputation +3.",
                    who + " is three days into detox in the bed you paid for. Lower Levels reputation +3.",
                    "Against the odds, " + who + " showed up at the clinic. {They} told the staff who paid. Lower Levels reputation +3.")), Notice.Good);
                return true;

            case "bed_skipped":
                {
                    int back = Rng.Next(100) < 30 ? 30 : 0;
                    if (back > 0 && PlayerStore.Instance != null)
                    {
                        PlayerStore.Instance.ModCash(back, false);
                    }

                    Notice.Log(Pron.Fill(who, One(
                        who + " never showed up at the clinic. Your money paid for an empty bed.",
                        "The clinic bed you paid for stayed empty. " + who + " went the other way.",
                        who + " skipped the detox bed. {They} {were} seen on the corridor that night, using.",
                        "No sign of " + who + " at the clinic.")) + (back > 0 ? " The clinic refunded " + back + "₵." : ""), Notice.Bad);
                    return !aided;
                }

            case "sec":
                if (p != null)
                {
                    foreach (Person q in Kin.Close(p))
                    {
                        q.GoodTrades = Math.Max(0, q.GoodTrades - 2);
                        Remember(q, "heard_cold", p.Name);
                    }
                }

                Notice.Log(Pron.Fill(who, One(
                    who + " spent the night in a Security clinic ward, cuffed to the bed.",
                    who + " lived. Security has him, and his crew has your name.",
                    "Security patched " + who + " up and booked him. He'll be out before long.",
                    who + " is alive, in holding, and telling everyone who called it in.")), Notice.Neutral);
                return true;
        }

        return false;
    }

    // How what you said colours their outcome line: reputation scaling (in
    // percent, for gains and for losses) and a short line saying why.
    public static void Tone(AidRecord aid, bool helped, out int gainPct, out int lossPct, out string tail)
    {
        gainPct = 100;
        lossPct = 100;
        tail = null;
        string stance = aid != null ? aid.Stance : null;
        switch (stance)
        {
            case "cold":
                if (helped)
                {
                    gainPct = 50;
                    tail = One(" After \"not my problem\", the credit was halved.", " People still remember you said it wasn't your problem (half credit).", " Kind help, cold words: half the goodwill.", " \"Not my problem\" took the shine off it (half credit).");
                }
                else
                {
                    tail = One(" You'd told {them} it was not your problem, and that got around too.", " Telling {them} \"not my problem\" made it worse.", " What you said to {them}, \"not my problem\", is being repeated.", " \"Not my problem,\" you told {them}. People heard.");
                }

                break;

            case "promise":
                if (!helped)
                {
                    tail = One(" And you had promised to see what you could do.", " Your promise made it worse.", " {They} had counted on your word.", " {They} waited on your promise instead of looking elsewhere.");
                }

                break;

            case "honest":
                if (helped)
                {
                    tail = One(" You'd said you couldn't help, then did anyway (+1).", " Nobody expected it after your no, which made it count (+1).", " A no that turned into help: people noticed (+1).", " You under-promised and delivered (+1).");
                }
                else if (aid.Matching == 0)
                {
                    lossPct = 0;
                    tail = One(" You had nothing {they} needed, and said so: nobody blames you.", " Your shelves were bare and you said it straight: no blame.", " Everyone knows you had nothing to give: it isn't held against you.", " You were honest about having nothing: your name stays out of it.");
                }
                else
                {
                    lossPct = 50;
                    tail = One(" You said no plainly, so it stings less (half).", " An honest no softened it (half).", " At least you didn't string {them} along (half).", " Your plain \"I can't help\" took some of the edge off (half).");
                }

                break;

            case "clinic":
                if (helped)
                {
                    tail = One(" Paying the clinic queue kept it above board: Security +1.", " The clinic has your name on the receipt: Security +1.", " Through the clinic, on the record: Security +1.", " The queue fee went through proper channels: Security +1.");
                }

                break;

            case "kind":
                if (helped)
                {
                    tail = One(" Selling at cost got noticed (+1).", " Your at-cost price is being talked about (+1).", " \"At cost\", {they} keep saying (+1).", " People heard you sold at cost (+1).");
                }
                else
                {
                    lossPct = 50;
                    tail = One(" You had offered it at cost (half).", " Your at-cost offer softened it (half).", " At least you offered a fair price (half).", " {They} remember you offered it at cost (half).");
                }

                break;
        }
    }

    // A person (or someone close to them) brings up your last answer when
    // they next walk in.
    public static void Recall(Person p)
    {
        if (p == null || string.IsNullOrEmpty(p.PleaWord) || p.PleaWordTold)
        {
            return;
        }

        p.PleaWordTold = true;
        string line = Recalled(p).Trim();
        if (line.Length > 0)
        {
            Notice.Say(p.Name, line);
        }
    }

    private static void Remember(Person p, string word, string from)
    {
        if (p == null)
        {
            return;
        }

        // Their own answer outweighs what they only heard.
        if (from != null && !string.IsNullOrEmpty(p.PleaWord) && p.PleaWordFrom == null && !p.PleaWordTold)
        {
            return;
        }

        p.PleaWord = word;
        p.PleaWordFrom = from;
        p.PleaWordTold = false;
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
