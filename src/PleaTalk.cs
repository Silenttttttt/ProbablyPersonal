using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

// What you say to people who come with a need, not just what you sell them.
// At the end of their opening lines the player picks an answer (the game's own
// choice cards, as the Blackmailer uses). Each answer has its own outcome:
//
//   "I'll see what I can do. (-20%)"  a promise: what they need is 20% off
//                               this visit. Keep it (sell or give at least a
//                               third of what they need) and it pays more than
//                               plain help; nothing is worse than a refusal,
//                               and they and their people remember. Only when
//                               there's no real offer below (at cost, the
//                               clinic, a bed, talking them down).
//   "I'm sorry. I don't have anything for you." / "I'm sorry. I can't help you today."
//                               an honest no: they leave. Costs nothing when
//                               you truly had nothing they need, little when
//                               you did.
//   "Not my problem."           cold: they leave. Their faction and people
//                               hear it. The black market respects a straight
//                               no.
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
    private static string ColdLabel { get { return Tr.T("Not my problem."); } }
    private static string MoreLabel { get { return Tr.T("Tell me more."); } }
    private static string NothingLabel { get { return Tr.T("I'm sorry. I don't have anything for you."); } }
    private static string CantLabel { get { return Tr.T("I'm sorry. I can't help you today."); } }
    // The game writes an answer's bubble from the first line of its reply, so
    // these are both the label and what the player says.
    private static string ClinicLabel { get { return Tr.T("I'll pay for her place in the clinic queue. (80₵)"); } }
    private static string BedLabel { get { return Tr.T("I'll pay for a detox bed at the clinic. (60₵)"); } }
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
            Name = People.NameOrNull(c, p),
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
        // The promise is a real offer: what they came for is cheaper for this
        // visit (PromisePercent off). With nothing to sell them it stays a
        // plain promise.
        string promise = empty ? Tr.T("I'll see what I can do.") : Tr.T("I'll see what I can do. (-") + PromisePercent + "%)";
        Dialogue promiseNext = Reply(id, "promise", p);
        promiseNext.SetText("PLAYER", promise);
        Option vow = new Option { Icon = "ok", Label = promise, Next = promiseNext, Act = () => { Set(id, "promise"); if (!empty) Discount(c, PromisePercent, "mc_promise_price", Tr.T("Your word")); }, Keep = empty ? 50 : 90 };
        Option more = new Option { Icon = "question", Label = MoreLabel, Next = MoreAbout(c), Act = () => Set(id, "asked"), Keep = 10 };
        opts.Add(more);

        Option special = null;
        switch (id)
        {
            case "sickChildCaretaker":
                special = new Option { Icon = "coin", Label = ClinicLabel, Next = Reply(id, "clinic", p), Act = () => PayClinic(c, id, 80), Enabled = () => Cash() >= 80 };
                break;
            case "desperateAddict":
                special = new Option { Icon = "coin", Label = BedLabel, Next = Reply(id, "bed", p), Act = () => PayBed(c, id, 60), Enabled = () => Cash() >= 60 };
                break;
            case "lover":
                special = new Option { Icon = "question", Label = Tr.T("Sit down. Talk to me first."), Next = Reply(id, "talk", p), Act = () => TalkDown(c, id) };
                break;
            case "woundedMan":
            {
                // The game's own Security button would call it a wrongful
                // report (he's wanted for nothing) and fine you: both the
                // button and this answer bring Security to take him in.
                Func<bool> before = c.tryInterceptReport;
                c.tryInterceptReport = () => before != null && before() || Arrest(c, id);
                Dialogue sec = Reply(id, "sec", p);
                Dialogue secEnd = sec;
                while (secEnd.nextDialogue != null)
                {
                    secEnd = secEnd.nextDialogue;
                }

                secEnd.SetEndAction(() => ModSafety.Try("PleaTalk.CallSecurity", () => PlayerStore.Instance.OnCustomerReported()));
                special = new Option { Icon = "cancel", Label = Tr.T("I'm calling Security."), Next = sec, Act = () => { } };
                break;
            }
            case "hungrySpacer":
            case "thirstySpacer":
            case "sickLowers":
                if (!empty)
                {
                    special = new Option { Icon = "coin", Label = KindLabel(id), Next = Reply(id, "kind", p), Act = () => KindPrice(c, id) };
                }

                break;
        }

        // Only selling at cost replaces the promise: it is itself the sale.
        // The clinic, a bed, talking them down and Security are other ways to
        // answer, so the promise (selling them what they came for) stays
        // beside them (1.0.75: an addict could only get a bed or a no). Short
        // of the money, the offer is greyed out and drops first.
        bool usable = special != null && (special.Enabled == null || special.Enabled());
        bool isSale = id == "hungrySpacer" || id == "thirstySpacer" || id == "sickLowers";
        if (special != null)
        {
            special.Keep = usable ? 70 : 30;
            opts.Add(special);
        }

        if (!usable || !isSale)
        {
            opts.Insert(0, vow);
        }

        // The honest no always fits: without it "Not my problem." was the
        // only way to say no. The vague promise gives way to real offers.
        // A no sends them on their way: they go and try elsewhere.
        // With few bubbles (the public game has fewer than the beta), a way
        // to help outranks the polite no: "Not my problem." is always there.
        opts.Add(new Option { Icon = "cancel", Label = empty ? NothingLabel : CantLabel, Next = Goes(Reply(id, empty ? "nothing" : "cant", p)), Act = () => Set(id, "honest"), Keep = usable ? 60 : 95 });
        // Always kept: the trade lock looks for it.
        opts.Add(new Option { Icon = "cancel", Label = ColdLabel, Next = Goes(Reply(id, "cold", p)), Act = () => Set(id, "cold"), Keep = 100 });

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

    // Debug: pretend the dialogue box has only this many choice bubbles (0 = real count).
    public static int ForceMax;

    public static int MaxChoices()
    {
        DialogUIManager ui = DialogUIManager.Instance;
        int n = ui != null && ui.dialogChoiceBubbles != null ? ui.dialogChoiceBubbles.Count : 0;
        n = n > 0 ? n : 3;
        return ForceMax > 0 ? Math.Min(n, ForceMax) : n;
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

    // The tablet lies over the speech bubble and the answers: folded away
    // while this line is up, if it was open.
    public static void ClearView(Dialogue ask)
    {
        ask.SetStartAction(() => ModSafety.Try("PleaTalk.ClearView", () =>
        {
            NegociationUIManager tablet = NegociationUIManager.Instance;
            if (tablet != null && tablet.IsOpen)
            {
                tablet.CloseUI();
            }
        }));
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

    // After their last line they leave.
    private static Dialogue Goes(Dialogue d)
    {
        Dialogue end = d;
        while (end.nextDialogue != null)
        {
            end = end.nextDialogue;
        }

        end.SetEndAction(() => ModSafety.Try("PleaTalk.Goes", () => DialogUIManager.Instance.CurrentClientLeave()));
        return d;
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
            case "sickChildCaretaker": return One(Tr.T("Please. I don't know who else to ask."), Tr.T("She's burning up. The clinic won't see her for weeks. Please."), Tr.T("I'll pay you back. I swear on her life. Just help me."), Tr.T("Everyone keeps telling me to wait. She can't wait."));
            case "woundedMan": return One(Tr.T("I can't go to a clinic. They'll call it in. Will you help me or not?"), Tr.T("Bleeding on your floor. Sorry. Can you help?"), Tr.T("Don't look at the blood. Look at me. Can you help?"), Tr.T("Five minutes and I'm gone. Just give me something to stop this."));
            case "lover": return One(Tr.T("So? Are you going to help me or not?"), Tr.T("Everyone tells me to move on. I don't want to move on. Help me."), Tr.T("Just give me what I asked for. Please."), Tr.T("You don't understand. Nobody understands."));
            case "desperateAddict": return One(Tr.T("Come on. Just this once. Please."), Tr.T("I'm good for it. I'm always good for it. Mostly."), Tr.T("My hands... look at my hands. Please."), Tr.T("Just enough to get through tonight. That's all."));
            case "familyMother": return One(Tr.T("Our cabin's falling apart and the kids keep getting sick. I need the basics."), Tr.T("I'm not asking for charity. Just what a home needs."), Tr.T("Three kids, one ration card, and nothing left to clean with. You do the maths."));
            case "hungrySpacer": return One(Tr.T("Haven't eaten in two days. Anything?"), Tr.T("Ship docked late, galley's closed. Help a spacer out?"));
            case "thirstySpacer": return One(Tr.T("Water. Please. The recyclers on my ship died."), Tr.T("My throat's sand. Anything to drink?"));
            case "sickLowers": return One(Tr.T("Half my block is sick. We need supplies."), Tr.T("The cough's spreading. Can you spare anything?"));
            default: return One(Tr.T("Can you help me?"), Tr.T("I'm in a bad way. Can you help?"), Tr.T("I wouldn't ask if I had anyone else."));
        }
    }

    // What they remember of your last answer, said before they ask again.
    private static string Recalled(Person p)
    {
        if (p == null || string.IsNullOrEmpty(p.PleaWord))
        {
            return "";
        }

        string from = p.PleaWordFrom ?? Tr.T("someone");
        Func<string, string> f = t => string.Format(t, from);
        switch (p.PleaWord)
        {
            case "broke": return One(Tr.T("Last time you said you'd see what you could do. Then nothing. "), Tr.T("I remember you. You made me a promise once. "), Tr.T("You told me you'd help, last time. I'm still waiting. "), Tr.T("Don't tell me you'll see what you can do. Not again. "));
            case "short": return One(Tr.T("Last time you promised and gave me scraps. "), Tr.T("You said you'd help. What you gave didn't last a day. "), Tr.T("I haven't forgotten how little your promise was worth. "), Tr.T("Last time was barely anything. Still, here I am. "));
            case "kept": return One(Tr.T("You came through for me before. "), Tr.T("You kept your word last time. I haven't forgotten. "), Tr.T("I told people you were good for it. "), Tr.T("Last time you said you'd help, and you did. "));
            case "cold": return One(Tr.T("I know what you said last time. I'm asking anyway. "), Tr.T("Not your problem, you said. It still isn't, I suppose. "), Tr.T("I swore I'd never ask you again. Yet here I am. "), Tr.T("You sent me off last time. "));
            case "honest": return One(Tr.T("You were straight with me last time. "), Tr.T("Last time you said you had nothing. Got anything now? "), Tr.T("You didn't lie to me before. I appreciated that. "), Tr.T("You told me the truth last time, so I'm back. "));
            case "heard_broke": return f(One(Tr.T("{0} says you promise and don't deliver. "), Tr.T("I heard what you promised {0}. "), Tr.T("{0} told me not to bother with your promises. "), Tr.T("Word is you strung {0} along. ")));
            case "heard_cold": return f(One(Tr.T("{0} told me what you said to them. "), Tr.T("I know how you treated {0}. "), Tr.T("{0} says you don't help people like us. "), Tr.T("After what you said to {0}, I almost didn't come. ")));
            case "heard_kept": return f(One(Tr.T("{0} says you keep your word. "), Tr.T("You helped {0}. That's why I'm here. "), Tr.T("{0} sent me. Said you'd come through. "), Tr.T("I heard you came through for {0}. ")));
            default: return "";
        }
    }

    private static Dialogue Reply(string id, string kind, Person p)
    {
        bool burned = p != null && (p.PleaWord == "broke" || p.PleaWord == "short" || p.PleaWord == "heard_broke");
        switch (kind)
        {
            case "promise":
                return Line(Tr.T("I'll see what I can do."), burned
                    ? One(Tr.T("You said that last time."), Tr.T("Heard that before. From you."), Tr.T("...Sure you will."), Tr.T("I'll believe it when I see it."))
                    : One(Tr.T("Thank you. Really. I won't forget it."), Tr.T("That's more than anyone else said today."), Tr.T("I'll hold you to that."), Tr.T("You mean it? ...Okay. Okay.")));
            case "nothing":
                return Line(NothingLabel, One(Tr.T("Nothing? ...Alright. Thanks for not pretending."), Tr.T("I can see the shelves. Fair enough."), Tr.T("Okay. At least you said it straight."), Tr.T("Right. I'll try down the corridor."), Tr.T("Not your fault. Nobody's got anything this week.")));
            case "cant":
                return Line(CantLabel, One(Tr.T("Can't, or won't? ...Never mind."), Tr.T("Okay. I won't beg."), Tr.T("Alright. Maybe another day."), Tr.T("I heard you. I'll go.")));
            case "cold":
                return Line(ColdLabel, id == "woundedMan"
                    ? One(Tr.T("Fair. Straight answers are rare down here."), Tr.T("Huh. At least you didn't waste my time."), Tr.T("Right. Nobody's problem. That's how people die down here."), Tr.T("No promises, no lies. My crew can live with that."))
                    : One(Tr.T("...Right. Of course it isn't."), Tr.T("It never is, for people like you."), Tr.T("I'll remember that. So will everyone I know."), Tr.T("Fine. Fine. I'll figure it out myself.")));
            case "clinic":
                return Line(ClinicLabel, One(Tr.T("You'd do that? For someone you don't know? I... thank you."), Tr.T("The queue fee? That's... that's tonight, then. Not three weeks."), Tr.T("I'll go straight there. Straight there."), Tr.T("Nobody's ever paid for anything of ours. Thank you.")));
            case "bed":
                return Line(BedLabel, One(Tr.T("A bed. Yeah. Maybe. I'll... I'll think about it."), Tr.T("Detox. Right. Sure. ...Thanks, I guess."), Tr.T("You're paying? For me? ...I'll try. I'll try."), Tr.T("That's not what I asked for. But okay.")));
            case "kind":
                return Line(KindLabel(id), One(Tr.T("At cost? ...Thank you. I mean it."), Tr.T("You're not having me on? Thanks."), Tr.T("That's decent of you. Really."), Tr.T("At cost. Huh. I'll tell the others.")));
            case "talk":
                return Line(Tr.T("Sit down a minute. Tell me what actually happened."), One("...", Tr.T("...Fine. One minute."), Tr.T("Why do you even care?"), Tr.T("...Okay. Okay. From the start.")));
            case "sec":
                return Line(Tr.T("I'm calling Security. They can take you to a clinic."), One(Tr.T("You what? No. No, no. Forget I was here."), Tr.T("You'd hand me to them? Bleeding?"), Tr.T("Big mistake. My crew hears everything."), Tr.T("Cuffs and a clinic. Thanks for nothing.")));
            default:
                return Line(Tr.T("Go on."), "...");
        }
    }

    public const int KindPercent = 40;

    private static string KindLabel(string id)
    {
        return (id == "sickLowers" ? Tr.T("Medicine") : id == "thirstySpacer" ? Tr.T("Water") : Tr.T("Food")) + Tr.T(" at cost for you. (-") + KindPercent + "%)";
    }

    public const int PromisePercent = 20;

    // What they came for is 40% off for this visit: the game's own price
    // modifier, put on each of your items they'd buy.

    private static void KindPrice(StoreClient c, string id)
    {
        Set(id, "kind");
        Discount(c, KindPercent, "mc_kind_price", Tr.T("Kind price"));
    }

    // Whatever they'd buy (the game's own check), so it matches their needs exactly.
    private static void Discount(StoreClient c, int percent, string feature, string label)
    {
        Action<GameItem> mark = item =>
        {
            if (item != null && GeneralHelper.IsItemOwned(item) && item.FindItemFeatureByID(feature) == null && c.IsClientBuyingThisItem(item))
            {
                ItemFeature f = new ItemFeature(ItemFeature.FeatureType.ClientTemporary);
                f.identifier = feature;
                f.category = feature;
                f.valueStage = ItemFeature.ValueStage.Final;
                f.SetPublicDisplay(label);
                f.SetActualDisplay(label);
                f.isFeatureMatch = true;
                f.SetPreExposedValueMod(-percent);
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
            case "sickChildCaretaker": story = One(Tr.T("She's my sister's girl. The clinic queue is three weeks long and she doesn't have three weeks."), Tr.T("Her parents went up to the Upper Levels for work and never came back. It's just me now."), Tr.T("The water on our deck went bad. She drank it before anyone knew.")); break;
            case "woundedMan": story = One(Tr.T("Turf fight over a docking bay. My crew will pay you back, if I live to tell them who helped."), Tr.T("Wrong place, wrong night. They thought I was someone else."), Tr.T("Owed the wrong people. They sent a reminder.")); break;
            case "lover": story = One(Tr.T("Six years. Then one morning they're gone, moved in with someone from the upper decks."), Tr.T("They said they needed space. On this station. Space."), Tr.T("I found the messages. Months of them.")); break;
            case "desperateAddict": story = One(Tr.T("I worked the refinery until my hands shook too much. Then the shaking was all I had."), Tr.T("Started with painkillers after the accident. Then the pain was the drugs."), Tr.T("Lost my kid's custody last month. Made it worse. Made everything worse.")); break;
            case "familyMother": story = One(Tr.T("Their father works the ice haulers. Six months gone, and the money stopped coming."), Tr.T("My ration card got flagged. Clerical error, they said. Three weeks to fix.")); break;
            default: story = One(Tr.T("Lost my work last month. Since then it's one thing after another."), Tr.T("Got robbed on the stairs. Everything. Even my shoes."), Tr.T("My contract ended and nobody's hiring my kind.")); break;
        }

        // Someone close who'll hear how this goes, in their own words.
        string tail = Tr.T("Not many people down here would notice if I went.");
        if (p != null && p.Links != null)
        {
            foreach (Link l in p.Links)
            {
                Person q;
                if ((l.Kind == "family" || l.Kind == "partner" || l.Kind == "friend") && People.State.All.TryGetValue(l.To, out q) && q.Fate == People.Alive)
                {
                    string rel = Kin.RoleName(l, q) ?? (l.Kind == "family" ? Tr.T("relative") : l.Kind);
                    tail = One(Tr.T("My ") + rel + " " + q.Name + Tr.T(" will hear how this goes."), q.Name + Tr.T("'s my ") + rel + Tr.T(". We look out for each other."), Tr.T("My ") + rel + ", " + q.Name + Tr.T(", told me to try your shop."));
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
        AidRecord aid = Aid(c, id);

        // Paid at the clinic, it counts as much as 100₵ of goods given.
        aid.Given += cost;
        aid.Extra += Math.Max(0, (int)(1.5 * (100 - cost)));
        aid.Medical++;
        aid.Items++;
        Notice.Log(Tr.T("You paid ") + cost + Tr.T("₵ for the sick child's place in the clinic queue. She'll be seen tonight, not in three weeks."), Notice.Good);
    }

    // Their aid record, made when you first help (it's what the follow-up
    // weighs: what you gave, what you sold and how).
    private static AidRecord Aid(StoreClient c, string id)
    {
        AidRecord aid;
        if (!Aftermath.State.Aid.TryGetValue(id, out aid))
        {
            Person p = People.Of(c);
            aid = new AidRecord { Day = People.Today(), PersonId = p != null ? p.Id : null, Name = People.NameOrNull(c, p), Sprite = c.spriteName, Faction = c.clientFaction };
            Aftermath.State.Aid[id] = aid;
        }

        aid.Acted = true;
        return aid;
    }

    private static void PayBed(StoreClient c, string id, int cost)
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null || store.playerCash < cost)
        {
            return;
        }

        store.ModCash(-cost, true);
        // Money given for their sake: help, whatever you sell them next
        // (it was told as "a sale, not help" when you also sold them a drink).
        Aid(c, id).Given += cost;
        Set(id, Rng.Next(100) < 45 ? "bed_taken" : "bed_skipped");
        Notice.Log(Tr.T("You paid ") + cost + Tr.T("₵ for a clinic bed for the Desperate Addict. Whether they show up is up to them."), Notice.Neutral);
    }

    private static void TalkDown(StoreClient c, string id)
    {
        Aid(c, id);
        Set(id, Rng.Next(100) < 55 ? "calmed" : "riled");
    }

    // Security comes for the wounded man (from the answer or the button):
    // the game's arrest, without its wrongful-report fine.
    private static bool Arrest(StoreClient c, string id)
    {
        PlayerStore store = PlayerStore.Instance;
        StoreUIManager ui = StoreUIManager.Instance;
        if (store == null || ui == null || c == null)
        {
            return false;
        }

        string stance;
        if (!Aftermath.State.Stance.TryGetValue(id, out stance) || stance != "sec")
        {
            CallSecurity(c, id);
        }

        c.reported = true;
        ui.StoreGlass.ToggleShutterDoor();
        store.onSecAlarmLeftAction = null;
        c.customOnArrestDialogue = new Dialogue();
        c.customOnArrestDialogue.SetText("SEC", Tr.T("Gunshot wound. You're coming with us."))
            .NextDialogue().SetText("CLIENT", Tr.T("I need a doctor, not cuffs!"))
            .NextDialogue().SetText("SEC", Tr.T("You'll get both."))
            .SetEndAction(() => StoreUIManager.Instance.OnArrestDialoguePlayed());
        ui.StartArrestSequence(2.5f);
        return true;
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

        Notice.Log(Tr.T("His crew knows you called Security on him: black market reputation -3, Security +1."), Notice.Bad);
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
            case "hungrySpacer": kind = "food"; break;
            case "familyMother": kind = "household"; break;
            case "thirstySpacer": case "scavWaterMinor": kind = "water"; break;
            case "sickLowers": case "spacerMedical": kind = "medicine"; break;
            case "desperateAddict": kind = "addict"; break;
            case "sickChildCaretaker": kind = "child"; break;
            default: return false;
        }

        int pct = p != null && (p.Trait == "gullible" || p.Trait == "loyal") ? ConPct / 2 : ConPct;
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

        string who = aid != null && !string.IsNullOrEmpty(aid.Name) ? aid.Name : Tr.T("Someone");
        if (p != null)
        {
            p.ConDay = People.Today();
        }

        string cost = aid != null && aid.Given > 0 ? Tr.T(" Whatever you gave is gone.") : aid != null && aid.Paid > 0 ? Tr.T(" At least {they} paid for it.") : "";
        string line;
        switch (kind)
        {
            case "food":
                line = One(who + Tr.T(" wasn't going hungry. By noon your food was on a stall two decks down: ") + who + Tr.T(" sold it to them."),
                    Tr.T("The \"starving\" ") + who + Tr.T(" ate well last night, at a noodle bar, on what your food fetched at resale."));
                break;
            case "household":
                line = One(who + Tr.T(" has no kids at home. What you gave was on a market stall by the next morning."), Tr.T("The \"family\" ") + who + Tr.T(" was asking for was a story. Your goods went to a reseller."));
                break;
            case "water":
                line = One(who + Tr.T(" sold your water on the next deck at twice the price."), Tr.T("Turns out ") + who + Tr.T(" has a tap at home. Your water went to a reseller."));
                break;
            case "medicine":
                line = One(who + Tr.T(" wasn't sick. {They} sold your medicine to a back-room pharmacist the same afternoon."), who + Tr.T("'s fever was gone the moment {they} left your shop. Your medicine was resold within the hour."));
                break;
            case "addict":
                line = One(who + Tr.T(" never went near a detox bed. {They} traded what you gave for a fix."), Tr.T("The clinic has never heard of ") + who + Tr.T(". What you gave went straight to {their} dealer."));
                break;
            default:
                line = One(Tr.T("There is no sick girl. ") + who + Tr.T(" runs the same story at every counter on the deck."), Tr.T("The clinic has no child under ") + who + Tr.T("'s name. The story was an act."));
                break;
        }

        Notice.Log(Pron.Fill(who, line + Tr.T(" It was a con: helping earned you nothing.") + cost), Notice.Bad);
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

        string who = aid != null && !string.IsNullOrEmpty(aid.Name) ? aid.Name : Tr.T("They");
        Person p = Aftermath.PersonFor(aid);
        string trait = p != null ? p.Trait : null;
        int tier = aided && aid != null ? aid.Tier(Aftermath.NeedFor(id)) : -1;

        switch (stance)
        {
            case "promise":
                if (aided && aid.FullPrice())
                {
                    // "I'll see what I can do", then full price: they got what
                    // they needed, but that isn't what you promised.
                    Notice.Log(string.Format(Pron.Fill(who, Tr.T("{0} heard \"I'll see what I can do\" and then paid full price. {They} got what {they} needed, but nobody calls that keeping your word.")), who), Notice.Neutral);
                    return false;
                }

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
                        Favours.Earn(p);
                        Referrals.Spark(p, "kept", tier >= 2 ? 70 : 35);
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
                        who + Tr.T(": you promised to see what you could do, and what you handed over was barely a gesture. Lower Levels reputation -1."),
                        who + Tr.T(" expected more after \"I'll see what I can do\". What you gave won't last {them} the day. Lower Levels reputation -1."),
                        Tr.T("\"I'll see what I can do\" turned out to mean almost nothing for ") + who + Tr.T(". {They} noticed. Lower Levels reputation -1."),
                        who + Tr.T(" is telling people your promises come cheap: what you gave was a fraction of what {they} needed. Lower Levels reputation -1."))), Notice.Bad);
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

                    string ties = heard.Count > 0 ? " " + News.JoinNames(heard) + Tr.T(" heard about it too.") : "";
                    Notice.Log(Pron.Fill(who, One(
                        who + Tr.T(": you said you would see what you could do, then gave {them} nothing. A broken promise is worse than a no."),
                        Tr.T("You promised ") + who + Tr.T(" you'd see what you could do. You did nothing, and {they} waited for it."),
                        who + Tr.T(" told the stairwell you promised help and never delivered. {They} won't ask twice."),
                        Tr.T("\"I'll see what I can do\", you told ") + who + Tr.T(". Nothing came of it, and the corridor knows."))) + Tr.T(" Lower Levels reputation ") + hit + "." + ties, Notice.Bad);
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
                        who + Tr.T(" knows you had nothing {they} needed. You said so, and nobody holds it against you."),
                        Tr.T("You told ") + who + Tr.T(" straight you had nothing for {them}. {They} went elsewhere without a grudge."),
                        who + Tr.T(" left with nothing, but not with a grudge: your shelves really were bare of what {they} needed."),
                        Tr.T("Nobody blames a shop for empty shelves. ") + who + Tr.T(" says you were honest with {them}."))) + (trait == "sharp" || trait == "loyal" ? " " + who + Tr.T(" trusts you a little more for it.") : ""), Notice.Neutral);
                    return false;
                }

                if (p != null && trait == "sharp")
                {
                    People.AddTrust(p, -1.0);
                }

                Notice.Log(Pron.Fill(who, One(
                    Tr.T("You told ") + who + Tr.T(" you couldn't help. It stings, but a plain no is better than a promise you won't keep."),
                    who + Tr.T(" took your honest \"I can't help you today\" without a scene. {They} won't count on you, but won't curse you either."),
                    Tr.T("You said no to ") + who + Tr.T(", plainly. {They} went to try somewhere else."),
                    who + Tr.T(" heard a straight no from you and moved on. Nobody's calling it kindness, nobody's calling it a betrayal."))) + (trait == "sharp" ? " " + who + Tr.T(" saw what was on your shelves, though.") : ""), Notice.Neutral);
                return false;

            case "cold":
                if (aided)
                {
                    Notice.Log(Pron.Fill(who, One(
                        who + Tr.T(" got what {they} needed from you, but after \"not my problem\" nobody is calling it kindness."),
                        Tr.T("You told ") + who + Tr.T(" it wasn't your problem, then sold {them} what {they} needed anyway. The corridor gives you half the credit."),
                        who + Tr.T(" won't forget the \"not my problem\", even if what you handed over helped."),
                        Tr.T("Help that comes after \"not my problem\" lands colder. ") + who + Tr.T(" took it and said nothing."))), Notice.Neutral);
                    return false;
                }

                // The upside of a hard no: word gets around that this shop
                // doesn't do charity, and fewer people come asking for a week.
                Aftermath.State.ColdUntil = Math.Max(Aftermath.State.ColdUntil, People.Today() + 7);
                string fewer = Tr.T(" Fewer people will come to you asking for help this week.");
                string fac = aid != null && !string.IsNullOrEmpty(aid.Faction) ? aid.Faction : Lower;
                if (fac == Market)
                {
                    // The black market prefers a hard no to a soft maybe.
                    Rep.Mod(Market, 1, false);
                    Remember(p, "honest", null);
                    Notice.Log(Pron.Fill(who, One(
                        who + Tr.T("'s crew heard you told {them} flat out it wasn't your problem. Down there, a hard no beats a soft maybe: black market reputation +1."),
                        Tr.T("\"Not my problem\" is a language the black market speaks. ") + who + Tr.T("'s people respect it: reputation +1."),
                        who + Tr.T(" didn't like your answer, but {their} crew likes a trader who doesn't make promises: black market reputation +1."),
                        Tr.T("No lies, no maybes. ") + who + Tr.T("'s people noted it: black market reputation +1."))) + fewer, Notice.Neutral);
                    return false;
                }

                if (p != null && p.ConDay >= 0)
                {
                    // They conned you with a sob story before: nobody blames
                    // you for not believing them again. No reputation hit, no
                    // grudge, and their people don't turn on you over it.
                    Remember(p, "cold", null);
                    Notice.Log(Pron.Fill(who, One(
                        who + Tr.T(" conned you with a hard-luck story before. You told {them} it wasn't your problem, and nobody blames you for it."),
                        Tr.T("\"Not my problem\", you told ") + who + Tr.T(". After the last story {they} sold you, people understand."),
                        who + Tr.T(" tried to repeat your \"not my problem\" around the deck. Everyone remembers how {they} conned you, so it went nowhere."))) + fewer, Notice.Neutral);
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

                    string ties = heard.Count > 0 ? " " + News.JoinNames(heard) + Tr.T(" heard what you said.") : "";
                    Notice.Log(Pron.Fill(who, One(
                        who + Tr.T(" is repeating your \"not my problem\" to anyone who'll listen."),
                        Tr.T("\"Not my problem.\" ") + who + Tr.T(" made sure the whole deck knows you said it."),
                        who + Tr.T(" came to you in need and got \"not my problem\". People who've been there remember that."),
                        Tr.T("Word of how you sent ") + who + Tr.T(" off is going round."))) + " " + People.RepName(fac) + Tr.T(" reputation ") + hit + "." + ties + fewer, Notice.Bad);
                    if (trait == "connected" || Rng.Next(100) < 40)
                    {
                        News.Add(Tr.T("\"Not my problem\""), who + Tr.T(" asked a Lower Levels shopkeeper for help this week and was told it was not the shop's problem. \"I'll remember that when the shop needs us,\" a neighbour said."), 2);
                    }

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
                    Tr.T("You offered ") + who + Tr.T(" what {they} needed at cost. {They} couldn't stretch even to that."),
                    who + Tr.T(" couldn't afford your at-cost price, but {they} know{s} you tried."),
                    Tr.T("Even at cost it was too much for ") + who + Tr.T(". The offer was noticed."),
                    who + Tr.T(" left without buying, but said you were the only one who offered a fair price."))), Notice.Neutral);
                return false;

            case "calmed":
                if (!aided)
                {
                    Rep.Mod(Lower, 2, false);
                    Notice.Log(Pron.Fill(who, One(
                        who + Tr.T(" left your store calmer than {they} came in. {They} {are} staying with a friend for a while. Lower Levels reputation +2."),
                        Tr.T("Your talk with ") + who + Tr.T(" stuck. {They} went home and slept for the first time in days. Lower Levels reputation +2."),
                        who + Tr.T(" says you were the first person who listened. {They} {are} letting it go. Lower Levels reputation +2."),
                        Tr.T("Sitting ") + who + Tr.T(" down worked. Nobody got hurt, and the neighbours noticed. Lower Levels reputation +2."))), Notice.Good);
                    return true;
                }

                return false;

            case "riled":
                Notice.Log(Pron.Fill(who, One(
                    Tr.T("Talking to ") + who + Tr.T(" only wound {them} up. {They} left angrier than {they} came in."),
                    Tr.T("Your talk with ") + who + Tr.T(" went badly: every question made it worse."),
                    who + Tr.T(" didn't want to talk. {They} stormed out mid-sentence."),
                    Tr.T("You tried to talk ") + who + Tr.T(" down. {They} heard a lecture instead."))), Notice.Bad);
                if (!aided && Rng.Next(100) < 50)
                {
                    Rep.Mod(StoreClient.FACTION_SECURITY, -1, false);
                    News.Add(Tr.T("Shouting match turns into brawl on Deck 4"), Tr.T("Security broke up a fight between a Lower Levels resident and their former partner's new companion. Both were taken to the clinic."), 2);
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
                News.Add(Tr.T("Addict checks into clinic"), Tr.T("A Lower Levels addict walked into a clinic this week with a bed already paid for. Staff say a corridor shopkeeper covered it."), 3);
                Notice.Log(Pron.Fill(who, One(
                    who + Tr.T(" actually used the clinic bed you paid for. Lower Levels reputation +3."),
                    Tr.T("The clinic bed you paid for wasn't wasted: ") + who + Tr.T(" checked in. Lower Levels reputation +3."),
                    who + Tr.T(" is three days into detox in the bed you paid for. Lower Levels reputation +3."),
                    Tr.T("Against the odds, ") + who + Tr.T(" showed up at the clinic. {They} told the staff who paid. Lower Levels reputation +3."))), Notice.Good);
                return true;

            case "bed_skipped":
                {
                    int back = Rng.Next(100) < 30 ? 30 : 0;
                    if (back > 0 && PlayerStore.Instance != null)
                    {
                        PlayerStore.Instance.ModCash(back, false);
                    }

                    Notice.Log(Pron.Fill(who, One(
                        who + Tr.T(" never showed up at the clinic. Your money paid for an empty bed."),
                        Tr.T("The clinic bed you paid for stayed empty. ") + who + Tr.T(" went the other way."),
                        who + Tr.T(" skipped the detox bed. {They} {were} seen on the corridor that night, using."),
                        Tr.T("No sign of ") + who + Tr.T(" at the clinic."))) + (back > 0 ? Tr.T(" The clinic refunded ") + back + "₵." : ""), Notice.Bad);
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
                    who + Tr.T(" spent the night in a Security clinic ward, cuffed to the bed."),
                    who + Tr.T(" lived. Security has him, and his crew has your name."),
                    Tr.T("Security patched ") + who + Tr.T(" up and booked him. He'll be out before long."),
                    who + Tr.T(" is alive, in holding, and telling everyone who called it in."))), Notice.Neutral);
                return true;
        }

        return false;
    }

    // How what you said colours their outcome line: reputation scaling (in
    // percent, for gains and for losses) and a short line saying why.
    private static bool Conned(AidRecord aid)
    {
        Person p = aid != null ? Aftermath.PersonFor(aid) : null;
        return p != null && p.ConDay >= 0;
    }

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
                    tail = One(Tr.T(" After \"not my problem\", the credit was halved."), Tr.T(" People still remember you said it wasn't your problem (half credit)."), Tr.T(" Kind help, cold words: half the goodwill."), Tr.T(" \"Not my problem\" took the shine off it (half credit)."));
                }
                else if (Conned(aid))
                {
                    lossPct = 0;
                    tail = One(Tr.T(" {They} had conned you before, so nobody blames you for turning {them} away."), Tr.T(" After the last story {they} sold you, nobody holds your no against you."));
                }
                else
                {
                    tail = One(Tr.T(" You'd told {them} it was not your problem, and that got around too."), Tr.T(" Telling {them} \"not my problem\" made it worse."), Tr.T(" What you said to {them}, \"not my problem\", is being repeated."), Tr.T(" \"Not my problem,\" you told {them}. People heard."));
                }

                break;

            case "promise":
                if (!helped)
                {
                    tail = One(Tr.T(" And you had promised to see what you could do."), Tr.T(" Your promise made it worse."), Tr.T(" {They} had counted on your word."), Tr.T(" {They} waited on your promise instead of looking elsewhere."));
                }

                break;

            case "honest":
                if (helped)
                {
                    tail = One(Tr.T(" You'd said you couldn't help, then did anyway (+1)."), Tr.T(" Nobody expected it after your no, which made it count (+1)."), Tr.T(" A no that turned into help: people noticed (+1)."), Tr.T(" You under-promised and delivered (+1)."));
                }
                else if (aid.Matching == 0)
                {
                    lossPct = 0;
                    tail = One(Tr.T(" You had nothing {they} needed, and said so: nobody blames you."), Tr.T(" Your shelves were bare and you said it straight: no blame."), Tr.T(" Everyone knows you had nothing to give: it isn't held against you."), Tr.T(" You were honest about having nothing: your name stays out of it."));
                }
                else
                {
                    lossPct = 50;
                    tail = One(Tr.T(" You said no plainly, so it stings less (half)."), Tr.T(" An honest no softened it (half)."), Tr.T(" At least you didn't string {them} along (half)."), Tr.T(" Your plain \"I can't help\" took some of the edge off (half)."));
                }

                break;

            case "clinic":
                if (helped)
                {
                    tail = One(Tr.T(" Paying the clinic queue kept it above board: Security +1."), Tr.T(" The clinic has your name on the receipt: Security +1."), Tr.T(" Through the clinic, on the record: Security +1."), Tr.T(" The queue fee went through proper channels: Security +1."));
                }

                break;

            case "kind":
                if (helped)
                {
                    tail = One(Tr.T(" Selling at cost got noticed (+1)."), Tr.T(" Your at-cost price is being talked about (+1)."), Tr.T(" \"At cost\", {they} keep saying (+1)."), Tr.T(" People heard you sold at cost (+1)."));
                }
                else
                {
                    lossPct = 50;
                    tail = One(Tr.T(" You had offered it at cost (half)."), Tr.T(" Your at-cost offer softened it (half)."), Tr.T(" At least you offered a fair price (half)."), Tr.T(" {They} remember you offered it at cost (half)."));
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

        if (from == null)
        {
            RunTally.Inc("plea_" + word);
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
