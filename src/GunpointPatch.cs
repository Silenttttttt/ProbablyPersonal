using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.EventSystems;

// Holding an ordinary customer at gunpoint.
//
// The game only has the aug check for this: "You think I am an Aug??", and
// the customer walks off when the gun goes down. Now, once the shotgun is up,
// the customer reacts in character and the player picks what they want:
//
//   "Hand it over."        a robbery: their goods (a seller with stock on the
//                          counter) or their cash. Hard cases refuse and
//                          threaten back. A robbery may be reported to Security.
//   "Better prices. Now."  they stay and trade at the game's own threaten rate
//                          (20%, more from the gullible, less from the sharp).
//   "Get out."             they beg or bolt.
//
// Who stands their ground depends on trait, faction, stature and whether they
// are a criminal themselves. Everything leaves a grudge, the people tied to
// them hear about it and their faction thinks less of you. Lowering the gun
// afterwards sends them off with a line that fits what happened.
// Debtors are DebtCollect's business: they pay up and are left alone here.
public static class Gunpoint
{
    private static readonly System.Random Rng = ModRandom.New();

    public const string RobLabel = "Hand it over.";
    public const string DealLabel = "Better prices. Now.";
    public const string OutLabel = "Get out.";

    public sealed class Standoff
    {
        public Person Who;
        public string Outcome;      // null until something happened: robbed, goods, discount, defied, fled
        public bool Raised;         // the gun has been up at least once
        public bool LeaveLinePlayed;
    }

    private static readonly ConditionalWeakTable<StoreClient, Standoff> Standoffs = new ConditionalWeakTable<StoreClient, Standoff>();

    // Set by the EnterShootingMode prefix: this raise is about a debt.
    private static StoreClient _debtorRaise;

    public static StoreClient Current()
    {
        PlayerStore store = PlayerStore.Instance;
        return store != null && store.currentClientInstance != null ? store.currentClientInstance.GetClientBlueprint() : null;
    }

    public static Standoff Of(StoreClient c)
    {
        Standoff s;
        return c != null && Standoffs.TryGetValue(c, out s) ? s : null;
    }

    // Before DebtCollect's postfix runs: remember whether this person owes money.
    public static void BeforeRaise()
    {
        StoreClient c = Current();
        Person p = People.Of(c);
        _debtorRaise = p != null && DebtCollect.Owed(p) > 0 ? c : null;
    }

    public static bool Eligible(StoreClient c, Person p)
    {
        if (c == null || p == null || p.Fate != People.Alive)
        {
            return false;
        }

        // Story characters and the obvious augs keep the game's own reaction.
        if (c.isSecurity || c.isSentenceOfficer || c.unholsterDialogue != null || c.holsterResumesDialogue || c.augTier == 4)
        {
            return false;
        }

        if (ReferenceEquals(c, _debtorRaise))
        {
            return false;
        }

        switch (c.clientIntent)
        {
            case StoreClient.ClientIntent.BUY:
            case StoreClient.ClientIntent.SELL:
            case StoreClient.ClientIntent.SELLNBUY:
            case StoreClient.ClientIntent.BARTER:
            case StoreClient.ClientIntent.WHOLESALE:
            case StoreClient.ClientIntent.DIALOGUE:
            case StoreClient.ClientIntent.UNDEFINED:
                return true;
            default:
                return false;
        }
    }

    public static bool Criminal(StoreClient c)
    {
        return c != null && (c.IsWanted() || !string.IsNullOrEmpty(c.wantedPosterId));
    }

    public static bool Trading(StoreClient c)
    {
        return c != null && (c.IsClientSelling() || c.IsClientBuying());
    }

    // Percent chance they refuse a robbery and threaten back.
    public static int Nerve(StoreClient c, Person p)
    {
        string f = People.FactionOf(c);
        int n = 8;
        if (f == StoreClient.FACTION_CRIME) n += 35;
        if (f == StoreClient.FACTION_SECURITY) n += 40;
        if (f == "FACTION_REVOLUTION") n += 20;
        if (f == StoreClient.FACTION_UPPER) n -= 5;
        if (Criminal(c)) n += 30;
        switch (p != null ? p.Trait : null)
        {
            case "sharp": n += 15; break;
            case "connected": n += 12; break;
            case "gullible": n -= 6; break;
            case "broke": n += 5; break; // nothing to lose
        }

        int stature = People.Stature(c, p);
        n += stature == 2 ? 25 : stature == 1 ? 8 : 0;
        if (p != null && p.Shot > 0) n -= 10; // they know you shoot
        return Mathf.Clamp(n, 2, 90);
    }

    // Percent chance a robbery gets reported to Security.
    public static int ReportChance(StoreClient c, Person p, bool robbery)
    {
        string f = People.FactionOf(c);
        if (f == StoreClient.FACTION_SECURITY) return 100;
        if (Criminal(c)) return 0; // a wanted man doesn't walk into a Security post
        int r = robbery ? 40 : 15;
        if (f == StoreClient.FACTION_CRIME) r -= 30;
        if (f == "FACTION_REVOLUTION") r -= 20;
        if (f == StoreClient.FACTION_UPPER) r += 25;
        if (p != null && p.Trait == "connected") r += 20;
        if (p != null && p.Trait == "gullible") r += 10;
        return Mathf.Clamp(r, 0, 95);
    }

    // What they have on them.
    public static int CashOn(StoreClient c, Person p)
    {
        int amt;
        if (c.useClientBudget && c.GetBudget() > 0)
        {
            amt = c.GetBudget() * (50 + Rng.Next(41)) / 100;
        }
        else
        {
            amt = 30 + People.Today() * 2 + Rng.Next(40);
        }

        string trait = p != null ? p.Trait : null;
        if (trait == "flush") amt = amt * 160 / 100;
        if (trait == "broke") amt = amt * 35 / 100;
        if (People.FactionOf(c) == StoreClient.FACTION_UPPER) amt = amt * 150 / 100;
        return Mathf.Clamp(amt, 3, 600);
    }

    private static string One(params string[] lines)
    {
        return lines[Rng.Next(lines.Length)];
    }

    private static string Tone(StoreClient c, Person p)
    {
        string f = People.FactionOf(c);
        if (Criminal(c) || f == StoreClient.FACTION_CRIME || f == StoreClient.FACTION_SECURITY) return "hard";
        if (f == "FACTION_REVOLUTION") return "rebel";
        if (f == StoreClient.FACTION_UPPER || (p != null && p.Trait == "flush")) return "proud";
        if (p != null && p.Trait == "sharp") return "hard";
        return "scared";
    }

    private static string Reaction(StoreClient c, Person p)
    {
        switch (Tone(c, p))
        {
            case "hard":
                return One("You're pointing that at the wrong person.", "Careful. That thing has a long memory, and so do I.", "Go on. Say what you want, shopkeeper.", "I've had worse pointed at me by better.", "Hm. So this is how you run a shop.", "Slowly. What is it you think you're doing?");
            case "rebel":
                return One("Of course. A shopkeeper with Security's gun. What do you want?", "You aim like a Security goon. Speak.", "Go on then, do their work for them.", "We've stared down worse than you in the lower vents.", "Brave, with a shotgun. What do you want?");
            case "proud":
                return One("Do you have ANY idea who you're aiming at?", "This is outrageous. Put that down this instant.", "I'll have your licence for this. What do you want?", "Is this how they do business down here? Unbelievable.", "My family will hear about this. Speak quickly.");
            default:
                return One("Whoa, whoa! I'm not an Aug! Please!", "Please, I don't want trouble. What do you want?", "Don't shoot! I'll do whatever you say!", "Okay, okay, hands where you can see them. What is it?", "I've got kids! Please! What do you want from me?", "I didn't do anything! Tell me what you want!");
        }
    }

    private static Dialogue Line(string player, string client)
    {
        Dialogue d = new Dialogue();
        d.SetText("PLAYER", player).NextDialogue().SetText("CLIENT", client);
        return d;
    }

    // Replace the game's aug-check reaction with a real standoff.
    public static Dialogue OnReaction(Dialogue vanilla)
    {
        StoreClient c = Current();
        Person p = People.Of(c);
        if (!Eligible(c, p))
        {
            return vanilla;
        }

        Standoff s = Of(c);
        if (s == null)
        {
            s = new Standoff { Who = p };
            Standoffs.Add(c, s);
        }

        // Second time the gun comes up: no more talking.
        if (s.Raised)
        {
            if (s.Outcome == "discount" || s.Outcome == null)
            {
                s.Outcome = "fled";
                Consequences(c, p, "fled", false);
            }

            s.LeaveLinePlayed = false;
            return new Dialogue().SetText("CLIENT", One("Again?! That's it. I'm leaving.", "Not twice. I'm going, I'm going.", "You're out of your mind. I'm done here.", "Enough! Keep your shop!", "Fine. You win. I'm gone."));
        }

        s.Raised = true;
        Ensure();

        int nerve = Nerve(c, p);
        bool tradeable = Trading(c);
        List<GameItem> goods = c.IsClientSelling() && EmporiumEntry.Instance != null ? EmporiumEntry.Instance.GetAllNonOwnedItem() : new List<GameItem>();

        Dialogue head = new Dialogue();
        Dialogue ask = head.SetText("CLIENT", Reaction(c, p));

        int max = MaxChoices();
        if (max < 2)
        {
            // No choice cards available here: the customer reads the room.
            Branch rolled = Rng.Next(100) < 50 ? RobBranch(c, p, s, nerve, goods) : OutBranch(c, p, s);
            Action act = rolled.Act;
            ask.SetNextDialogue(rolled.Line.nextDialogue.SetStartAction(() => ModSafety.Try("Gunpoint.Rolled", act)));
            return head;
        }

        ask = ask.NextDialogue().SetText("CLIENT", One("What do you want?", "...What do you want from me?", "Say it, then.", "Well? What is it?", "Name it."));
        AddOption(ask, "coin", RobBranch(c, p, s, nerve, goods));
        if (tradeable && max >= 3)
        {
            AddOption(ask, "ok", DealBranch(c, p, s, nerve));
        }

        AddOption(ask, "cancel", OutBranch(c, p, s));
        return head;
    }

    // One answer: the player's line, the customer's reply, and what it does.
    private struct Branch
    {
        public Dialogue Line;
        public Action Act;

        public Branch(Dialogue line, Action act) { Line = line; Act = act; }
    }

    private static void AddOption(Dialogue ask, string icon, Branch b)
    {
        GameItem card = DirectoryMaster.Item(icon, false);
        if (card != null)
        {
            ask.AddChoice(card, b.Line.plainText, "", b.Line, () => ModSafety.Try("Gunpoint.Choice", b.Act));
        }
    }

    public static int MaxChoices()
    {
        DialogUIManager ui = DialogUIManager.Instance;
        return ui != null && ui.dialogChoiceBubbles != null ? ui.dialogChoiceBubbles.Count : 0;
    }

    private static Branch RobBranch(StoreClient c, Person p, Standoff s, int nerve, List<GameItem> goods)
    {
        Dialogue d;
        Action act;
        if (Rng.Next(100) < nerve)
        {
            d = Line(RobLabel, Defiance(c, p));
            act = () => { s.Outcome = "defied"; Consequences(c, p, "defied", true); };
        }
        else if (goods.Count > 0)
        {
            d = Line(RobLabel, Pron.Fill(p, One("Take it. Take all of it. Just... point that somewhere else.", "Fine! It's yours. It was never worth dying for.", "Here. Here! The whole lot. Happy?", "You're robbing me in your own shop. Unbelievable. Take it.", "Okay. It's on the counter. It's yours. I'm not moving.", "Take the goods. I'll remember the face behind the gun.")));
            act = () => { s.Outcome = "goods"; TakeGoods(c, p); Consequences(c, p, "goods", true); };
        }
        else
        {
            int cash = CashOn(c, p);
            bool broke = p != null && p.Trait == "broke";
            d = Line(RobLabel, broke
                ? One("This is all I have. " + cash + "₵. That's rent. Please.", cash + "₵. That's it. I swear, that's it.", "You're robbing ME? Here. " + cash + "₵. Feel big?", "Take it. " + cash + "₵. I'll go hungry, you happy?", "That's everything. " + cash + "₵ and a bus token.")
                : One("Okay! Okay. " + cash + "₵. Take it.", "Here. " + cash + "₵. Don't shoot.", cash + "₵. That's what I've got on me. Please.", "Fine. " + cash + "₵. You'll regret this.", "Take it. " + cash + "₵. Just take it and put that down.", "There. " + cash + "₵. Is that what a life costs in here?"));
            act = () => { s.Outcome = "robbed"; TakeCash(c, cash); Consequences(c, p, "robbed", true, cash); };
        }

        return new Branch(d, act);
    }

    private static Branch DealBranch(StoreClient c, Person p, Standoff s, int nerve)
    {
        Dialogue d;
        Action act;
        int pct = p != null && p.Trait == "gullible" ? 30 : p != null && p.Trait == "sharp" ? 15 : 20;
        if (Rng.Next(100) < nerve - 10)
        {
            d = Line(DealLabel, Defiance(c, p));
            act = () => { s.Outcome = "defied"; Consequences(c, p, "defied", false); };
        }
        else
        {
            d = Line(DealLabel, One("Fine. " + pct + "% your way. Just put it down.", "Okay, okay, better prices. You win.", "...Fine. Let's call it a discount.", "You'll get your price. Lower the gun.", "Alright! Alright. Whatever you say. Business as usual, yes?", "A gun to haggle with. Fine. " + pct + "%."));
            act = () => { s.Outcome = "discount"; Squeeze(c, pct); Consequences(c, p, "discount", false); };
        }

        return new Branch(d, act);
    }

    private static Branch OutBranch(StoreClient c, Person p, Standoff s)
    {
        string tone = Tone(c, p);
        string line = tone == "hard"
            ? One("Gladly. You'll see me again, though.", "I'm going. Remember this moment.", "Walk out with my back to you? Fine. Don't miss.", "Easy. I'm leaving. Next time I won't be alone.", "Sure. Enjoy that shotgun while you have it.")
            : tone == "proud"
                ? One("I'm leaving. My lawyer won't.", "Gladly! What a disgusting little shop.", "You'll be hearing from the Upper Levels about this.", "Don't you dare follow me.", "Fine. I'll take my business somewhere civilised.")
                : One("Going! I'm going! Don't shoot!", "Please, I'm leaving, I'm leaving!", "Okay! Okay, I'm out! Don't...", "I'm sorry, I'm sorry, whatever I did, I'm sorry!", "I won't come back, I swear!", "Running. See? I'm running.");
        return new Branch(Line(OutLabel, line), () => { s.Outcome = "fled"; Consequences(c, p, "fled", false); });
    }

    private static string Defiance(StoreClient c, Person p)
    {
        string f = People.FactionOf(c);
        if (f == StoreClient.FACTION_SECURITY)
        {
            return One("I'm Security, you idiot. Pull that trigger and see what happens.", "Robbing an officer? I'm writing this down. Every word.", "You just made my report very easy.", "Put it down. Now. Before this becomes your last mistake.", "Badge number's on my chest. Read it. Remember it.");
        }

        if (f == StoreClient.FACTION_CRIME || Criminal(c))
        {
            return One("No. And now you owe me.", "You don't rob people like me. You'll learn why.", "Pull it or put it down. I'm not paying.", "Funny. My friends will laugh too, when they visit.", "I've been robbed by professionals. You're not one.", "Nothing. You get nothing. Except a problem.");
        }

        return One("No. Shoot me or don't, you're getting nothing.", "You won't do it. I can see it in your hands.", "Not a chance. Everyone in this corridor will hear about this.", "I'd rather take the shot.", "You want it? Come and take it off me.", "No. And you just lost a customer, and all of mine.");
    }

    private static void TakeCash(StoreClient c, int cash)
    {
        PlayerStore.Instance.ModCash(cash);
        if (c.useClientBudget)
        {
            c.OverrideBudget(Math.Max(0, c.GetBudget() - cash));
        }
    }

    // Their goods on the counter become the player's.
    private static void TakeGoods(StoreClient c, Person p)
    {
        EmporiumEntry e = EmporiumEntry.Instance;
        List<GameItem> goods = e.GetAllNonOwnedItem();
        foreach (GameItem item in goods)
        {
            GeneralHelper.SetItemOwned(item);
            ModSafety.Try("Gunpoint.MoveGoods", () => GraphUtils.TryAcceptAll(e.invElement, item));
        }

        Notice.Log("Taken from " + (p != null ? p.Name : c.displayName) + ": " + string.Join(", ", goods.Select(i => i.GetDisplayName()).ToArray()) + ".", Notice.Neutral);
    }

    // The game's own threaten rate on every item in this deal.
    private static void Squeeze(StoreClient c, int pct)
    {
        EmporiumEntry e = EmporiumEntry.Instance;
        bool selling = c.IsClientSelling();
        bool buying = c.IsClientBuying();
        foreach (GameItem item in e.frontInvinvElement.childItems.Concat(e.backInvinvElement.childItems).ToList())
        {
            Mark(item, selling, buying, pct);
        }

        if (selling)
        {
            c.onItemAddedToCounters = (Action<GameItem>)Delegate.Combine(c.onItemAddedToCounters, (Action<GameItem>)(item => Mark(item, true, false, pct)));
        }

        if (buying)
        {
            c.onItemAddedToWeighted = (Action<GameItem>)Delegate.Combine(c.onItemAddedToWeighted, (Action<GameItem>)(item => Mark(item, false, true, pct)));
        }

        PlayerStore.Instance.RefreshCounterItem();
    }

    private static void Mark(GameItem item, bool selling, bool buying, int pct)
    {
        if (item == null)
        {
            return;
        }

        bool owned = GeneralHelper.IsItemOwned(item);
        if (selling && !owned && item.FindItemFeatureByID("threatenDiscount") == null)
        {
            item.AddItemFeature(ItemFeatureList.ThreatenDiscount(pct));
        }

        if (buying && owned && item.FindItemFeatureByID("threatenMarkup") == null)
        {
            item.AddItemFeature(ItemFeatureList.ThreatenMarkup(pct));
        }
    }

    // Grudge, ties, faction, news and maybe Security.
    public static void Consequences(StoreClient c, Person p, string outcome, bool robbery, int cash = 0)
    {
        string faction = People.FactionOf(c);
        string name = p != null ? p.Name : c.displayName;
        bool connected = p != null && p.Trait == "connected";
        int rep = outcome == "robbed" || outcome == "goods" ? -4 : outcome == "defied" ? -3 : outcome == "discount" ? -2 : -1;
        if (connected) rep *= 2;
        if (People.Stature(c, p) == 2) rep -= 3;

        if (p != null)
        {
            p.Grudge = true;
            p.GoodTrades = Math.Max(0, p.GoodTrades - (robbery ? 3 : 1));
            p.TrustXp = 0;
            p.Squeezed++;
        }

        if (!string.IsNullOrEmpty(faction))
        {
            Rep.Mod(faction, rep);
        }

        if (faction != StoreClient.FACTION_LOWER && (outcome == "robbed" || outcome == "goods"))
        {
            // The corridor sees it either way.
            Rep.Mod(StoreClient.FACTION_LOWER, -1);
        }

        Ties(p, outcome);

        string what = outcome == "robbed" ? "robbed " + Pron.Fill(p, "{them}") + " of " + cash + "₵"
            : outcome == "goods" ? "took " + Pron.Fill(p, "{their}") + " goods"
            : outcome == "discount" ? "forced a better price out of " + Pron.Fill(p, "{them}")
            : outcome == "defied" ? "tried to rob " + Pron.Fill(p, "{them}") + " and got nothing"
            : "ran " + Pron.Fill(p, "{them}") + " out of the shop";
        string facName = !string.IsNullOrEmpty(faction) ? People.FactionName(faction) : "the corridor";
        Notice.Post(name + (outcome == "defied" ? " called your bluff." : " won't forget the shotgun."),
            "You held " + name + " at gunpoint and " + what + ". " + Pron.Fill(p, "{They} hold{s} a grudge now" + (connected ? ", and {they} know{s} people" : "")) + ". " + facName + " reputation " + rep + ".",
            outcome == "defied" ? Notice.Bad : Notice.Neutral);

        if (robbery && outcome != "defied")
        {
            Confiscation.State.Robberies.Add(People.Today());
            News.Add(One("Shopkeeper robs customer at gunpoint", "Armed robbery at a corridor shop", "Customer held up by shopkeeper"),
                (p != null ? People.Describe(p) : name) + " says a Lower Levels shopkeeper " + (outcome == "goods" ? "took " + Pron.Fill(p, "{their}") + " goods" : "emptied " + Pron.Fill(p, "{their}") + " pockets") + " at the point of a Security-issue shotgun.", 3);
        }

        // Running them off is rude, not a crime anyone reports.
        if (outcome == "fled")
        {
            return;
        }

        if (Rng.Next(100) < ReportChance(c, p, robbery && outcome != "defied"))
        {
            Report(name, robbery && outcome != "defied" ? 120 + cash / 2 : 60);
        }
    }

    private static void Report(string name, int amount)
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null || store.secData == null)
        {
            return;
        }

        store.secData.CommitCrime("ENDANGERMENT", Math.Min(400, amount));
        Aftermath.AddInspectionPressure(3);
        Confiscation.State.Reported.Add(People.Today());
        Notice.Post(name + " reported you to Security.", name + " went straight to Security about the shotgun. They have opened a file on it: investigation pressure up, inspections sooner.", Notice.Bad);
    }

    // The people tied to them hear about it.
    private static void Ties(Person p, string outcome)
    {
        if (p == null || p.Links == null)
        {
            return;
        }

        bool serious = outcome != "fled" && outcome != "discount";
        foreach (Link link in p.Links)
        {
            Person q;
            if (link == null || link.To == null || !People.State.All.TryGetValue(link.To, out q) || q.Fate == People.Dead)
            {
                continue;
            }

            if (Kin.IsClose(link.Kind))
            {
                if (!serious && Rng.Next(100) < 50)
                {
                    continue;
                }

                q.Grudge = true;
                Kin.Reveal(p, q);
                Notice.Log(q.Name + Pron.Fill(p, " heard you pulled a gun on " + p.Name + ", and will deal with you coldly from now on."), Notice.Bad);
            }
            else if (link.Kind == "rival" && serious)
            {
                q.GoodTrades += 1;
                Kin.Reveal(p, q);
                Notice.Log(q.Name + " (rival of " + p.Name + ") enjoyed hearing about it.", Notice.Good);
            }
        }
    }

    // The gun goes down: the game would dismiss them silently. Give them a line.
    public static bool OnHolster()
    {
        StoreClient c = Current();
        Standoff s = Of(c);
        if (c == null || s == null || !s.Raised || s.LeaveLinePlayed || StoreUIManager.Instance.isShot)
        {
            return false;
        }

        s.LeaveLinePlayed = true;
        Person p = s.Who;
        if (s.Outcome == null)
        {
            // Gun down before they heard what you wanted.
            s.Outcome = "fled";
            Consequences(c, p, "fled", false);
        }

        if (s.Outcome == "discount")
        {
            // They stay and finish the deal at your price.
            DialogUIManager.Instance.StartDialogue(new Dialogue().SetText("CLIENT", One("...Right. Let's get this over with.", "Your prices, then. Quickly.", "Fine. Let's trade. Carefully.", "I'm still here. Don't make me regret it.", "Business. Just business. Okay.")), forcedStart: true);
            return true;
        }

        string line;
        switch (s.Outcome)
        {
            case "robbed":
            case "goods":
                line = One("Happy now? I hope it chokes you.", "Everyone's going to hear about this.", "I'll be back. Not alone.", "Thief. Thief with a shop.", "You'll pay for that. One way or another.", "Keep it. Keep looking over your shoulder too.");
                break;
            case "defied":
                line = One("That's what I thought.", "Next time, pull the trigger or don't pick it up.", "I'll be seeing you.", "Remember this when your shop's quiet.", "Coward.", "Nice talk. We'll finish it somewhere else.");
                break;
            default:
                line = One("I'm going. Don't... don't follow me.", "Never again. Never coming back here.", "You're insane, you know that?", "I'm leaving. Just let me leave.", "My hands are still shaking. Thanks for that.", "...Goodbye.");
                break;
        }

        Dialogue d = new Dialogue();
        d.SetText("CLIENT", line).SetEndAction(() => DialogUIManager.Instance.CurrentClientLeave());
        if (!DialogUIManager.Instance.StartDialogue(d, forcedStart: true))
        {
            return false;
        }

        return true;
    }

    // Track the mouse over the choice cards, so clicking one doesn't also fire.
    public static void Ensure()
    {
        DialogUIManager ui = DialogUIManager.Instance;
        if (ui == null || ui.dialogChoiceBubbles == null)
        {
            return;
        }

        foreach (DialogChoiceBubble b in ui.dialogChoiceBubbles)
        {
            if (b != null && b.GetComponent<ChoiceHover>() == null)
            {
                b.gameObject.AddComponent<ChoiceHover>();
            }
        }
    }

    public static string Debug(string rest)
    {
        StoreClient c = Current();
        Person p = People.Of(c);
        if (c == null)
        {
            return "nobody at the counter";
        }

        Standoff s = Of(c);
        return c.displayName + (p != null ? " = " + People.Describe(p) + ", trait " + p.Trait + ", grudge " + p.Grudge : " (no person record)")
            + "\neligible " + Eligible(c, p) + ", faction " + People.FactionOf(c) + ", stature " + People.Stature(c, p) + ", criminal " + Criminal(c) + ", trading " + Trading(c)
            + "\nnerve " + Nerve(c, p) + "%, report " + ReportChance(c, p, true) + "%, cash on them ~" + CashOn(c, p) + "₵"
            + "\nstandoff: " + (s == null ? "none" : "raised " + s.Raised + ", outcome " + (s.Outcome ?? "none") + ", left " + s.LeaveLinePlayed)
            + "\n" + Confiscation.Status();
    }
}

// Hover state of the dialogue choice cards.
public class ChoiceHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public static int Hovered;
    private bool _in;

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!_in)
        {
            _in = true;
            Hovered++;
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        Leave();
    }

    private void OnDisable()
    {
        Leave();
    }

    private void Leave()
    {
        if (_in)
        {
            _in = false;
            Hovered = Math.Max(0, Hovered - 1);
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreUIManager), "EnterShootingMode")]
public static class GunpointRaisePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix()
    {
        ModSafety.Try("GunpointRaisePatch.Prefix", Gunpoint.BeforeRaise);
    }
}

[HarmonyLib.HarmonyPatch(typeof(AugHelper), "GetClientReactionUnholster")]
public static class GunpointReactionPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ref Dialogue __result)
    {
        Dialogue vanilla = __result;
        Dialogue mine = vanilla;
        ModSafety.Try("GunpointReactionPatch.Postfix", () => mine = Gunpoint.OnReaction(vanilla));
        __result = mine ?? vanilla;
    }
}

// ResumeConversation runs only when the gun goes down; false means "dismiss them".
[HarmonyLib.HarmonyPatch(typeof(DialogUIManager), "ResumeConversation")]
public static class GunpointHolsterPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ref bool __result)
    {
        if (__result)
        {
            return;
        }

        __result = ModSafety.TryGet("GunpointHolsterPatch.Postfix", Gunpoint.OnHolster, false);
    }
}

// A click on a choice card is not a trigger pull.
[HarmonyLib.HarmonyPatch(typeof(StoreUIManager), "CanShoot")]
public static class GunpointChoiceClickPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(ref bool __result)
    {
        bool blocked = ModSafety.TryGet("GunpointChoiceClickPatch.Prefix", () => ChoiceHover.Hovered > 0 && DialogUIManager.Instance != null && DialogUIManager.Instance.IsChoice(), false);
        if (blocked)
        {
            __result = false;
            return false;
        }

        return true;
    }
}
