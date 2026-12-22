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

    public static string RobLabel { get { return Tr.T("Hand it over."); } }
    public static string DealLabel { get { return Tr.T("Better prices. Now."); } }
    public static string OutLabel { get { return Tr.T("Get out."); } }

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
        DebtCollect.PendingLine = null;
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

        // Story characters keep the game's own reaction. Obvious augs get the
        // standoff too, in their own stiff voice (Reaction).
        if (c.isSecurity || c.isSentenceOfficer || c.unholsterDialogue != null || c.holsterResumesDialogue)
        {
            return false;
        }

        // One-of-a-kind characters (Odin, the Butcher...) have their own story.
        if (p.Unique)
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

    public static string WhyNot(StoreClient c, Person p)
    {
        if (c == null) return Tr.T("no client");
        if (p == null) return "not a tracked person";
        if (p.Fate != People.Alive) return "fate " + p.Fate;
        if (c.isSecurity || c.isSentenceOfficer) return Tr.T("Security");
        if (c.unholsterDialogue != null || c.holsterResumesDialogue) return "story character with its own reaction";
        if (p.Unique) return "one-of-a-kind character";
        return "intent " + c.clientIntent;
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
        if (c.isAug)
        {
            // An aug's wallet is a prop: robbing one before shooting it
            // never pays more than Security's bounty for it would have
            // (100 to 250, rising with the days since augs appeared), so
            // rob-then-shoot is no better than a clean kill.
            int bounty = Mathf.Clamp(100 + StoreStation.Instance.dayCounter - PlayerStore.GetAugIntroducedDay(), 100, 250);
            amt = Math.Min(amt, bounty * (60 + Rng.Next(41)) / 100);
        }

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
        // An obvious aug doesn't bother pretending.
        if (c.isAug && c.augTier == 4)
        {
            return One(Tr.T("Your weapon is noted. State the purpose of this interaction."), Tr.T("Hostility detected. This body would prefer to remain intact."), Tr.T("Lower the weapon. This transaction was proceeding within acceptable parameters."), Tr.T("That is a Security-issue shotgun. Recalculating. What do you require?"), Tr.T("Fear response... simulated. What do you want, shopkeeper?"));
        }

        switch (Tone(c, p))
        {
            case "hard":
                return One(Tr.T("You're pointing that at the wrong person."), Tr.T("Careful. That thing has a long memory, and so do I."), Tr.T("Go on. Say what you want, shopkeeper."), Tr.T("I've had worse pointed at me by better."), Tr.T("Hm. So this is how you run a shop."), Tr.T("Slowly. What is it you think you're doing?"));
            case "rebel":
                return One(Tr.T("Of course. A shopkeeper with Security's gun. What do you want?"), Tr.T("You aim like a Security goon. Speak."), Tr.T("Go on then, do their work for them."), Tr.T("We've stared down worse than you in the lower vents."), Tr.T("Brave, with a shotgun. What do you want?"));
            case "proud":
                return One(Tr.T("Do you have ANY idea who you're aiming at?"), Tr.T("This is outrageous. Put that down this instant."), Tr.T("I'll have your licence for this. What do you want?"), Tr.T("Is this how they do business down here? Unbelievable."), Tr.T("My family will hear about this. Speak quickly."));
            default:
                return One(Tr.T("Whoa, whoa! I'm not an Aug! Please!"), Tr.T("Please, I don't want trouble. What do you want?"), Tr.T("Don't shoot! I'll do whatever you say!"), Tr.T("Okay, okay, hands where you can see them. What is it?"), Tr.T("I've got kids! Please! What do you want from me?"), Tr.T("I didn't do anything! Tell me what you want!"));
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
        // The answers that were on screen before the gun came up go now, not
        // when the new talk replaces them.
        ModSafety.Try("Gunpoint.HideOld", () => { if (DialogUIManager.Instance != null) DialogUIManager.Instance.HideChoiceBubble(); });

        if (DebtCollect.PendingLine != null)
        {
            string said = DebtCollect.PendingLine;
            DebtCollect.PendingLine = null;
            return new Dialogue().SetText("CLIENT", said);
        }

        StoreClient c = Current();
        Person p = People.Of(c);
        if (Clerk.IsClerk(c) && p != null && p.Fate == People.Alive && MaxChoices() >= 2)
        {
            Standoff cs = Of(c);
            if (cs == null)
            {
                cs = new Standoff { Who = p };
                Standoffs.Add(c, cs);
            }

            return ClerkStandoff(c, p, cs);
        }

        if (!Eligible(c, p))
        {
            UnityEngine.Debug.Log("[MoreConsequences] hold-up menu skipped for " + (c != null ? c.identifier + " / " + c.displayName + " (" + c.clientIntent + ")" : "nobody") + ": " + WhyNot(c, p));
            return vanilla;
        }

        Standoff s = Of(c);
        if (s == null)
        {
            s = new Standoff { Who = p };
            Standoffs.Add(c, s);
        }

        if (Kin.Reckoning(c))
        {
            return ReckonStandoff(c, p, s, vanilla);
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
            return new Dialogue().SetText("CLIENT", One(Tr.T("Again?! That's it. I'm leaving."), Tr.T("Not twice. I'm going, I'm going."), Tr.T("You're out of your mind. I'm done here."), Tr.T("Enough! Keep your shop!"), Tr.T("Fine. You win. I'm gone.")));
        }

        // Without room for "Get out" and the trigger, keep the game's own
        // reaction: the gun stays up and a click fires (1.0.76: it used to
        // roll an answer for you and lower the gun, so you couldn't shoot).
        int max = MaxChoices();
        if (max < 2)
        {
            return vanilla;
        }

        s.Raised = true;
        Ensure();
        // During the talk a click moves it on, not the trigger: the
        // shoot/holster hint would lie. The choices carry "Pull the trigger."
        HintBar(false);

        int nerve = Nerve(c, p);
        bool tradeable = Trading(c);
        List<GameItem> goods = c.IsClientSelling() && EmporiumEntry.Instance != null ? EmporiumEntry.Instance.GetAllNonOwnedItem() : new List<GameItem>();

        Dialogue head = new Dialogue();
        Dialogue ask = head.SetText("CLIENT", Reaction(c, p));


        ask = ask.NextDialogue().SetText("CLIENT", One(Tr.T("What do you want?"), Tr.T("...What do you want from me?"), Tr.T("Say it, then."), Tr.T("Well? What is it?"), Tr.T("Name it.")));
        // "Get out" and the trigger always fit; the rest fill what room the
        // dialogue box has (the public game has fewer choice bubbles than the
        // beta): robbing first, then a debt, then a better price.
        int owed = DebtCollect.Owed(p);
        bool trigger = CanTrigger(c);
        int room = max - 1 - (trigger ? 1 : 0);
        bool rob = room-- > 0;
        bool debt = owed > 0 && room-- > 0;
        bool deal = tradeable && room-- > 0;
        if (debt)
        {
            Action debtAct;
            bool refused;
            string said = DebtCollect.Threat(c, p, out debtAct, out refused);
            AddOption(ask, "coin", new Branch(Line(Tr.T("Pay what you owe. (") + owed + "₵)", said), () => { s.Outcome = refused ? "defied" : "debt"; debtAct(); }));
        }

        if (rob)
        {
            AddOption(ask, "coin", RobBranch(c, p, s, nerve, goods));
        }

        if (deal)
        {
            AddOption(ask, "ok", DealBranch(c, p, s, nerve));
        }

        AddOption(ask, "cancel", OutBranch(c, p, s));
        AddTrigger(ask, c);
        return head;
    }

    // Someone who came about a death you caused, and you raise the shotgun:
    // there is nothing to rob or haggle over. Tell them to drop it, tell them
    // to get out, or fire. Their anger decides whether they back down.
    private static Dialogue ReckonStandoff(StoreClient c, Person p, Standoff s, Dialogue vanilla)
    {
        string first = Kin.DeadFirst(p);
        if (s.Raised)
        {
            if (s.Outcome == null)
            {
                s.Outcome = "fled";
                Kin.Defied(p, true);
            }

            s.LeaveLinePlayed = false;
            return new Dialogue().SetText("CLIENT", One(Tr.T("Again. That's who you are."), Tr.T("I'm going. Everyone will know."), Tr.T("Enough.")));
        }

        if (MaxChoices() < 2)
        {
            return vanilla;
        }

        s.Raised = true;
        Ensure();
        HintBar(false);
        int fury = p.Fury > 0 ? p.Fury : 2;
        Dialogue head = new Dialogue();
        Dialogue ask = head.SetText("CLIENT", fury >= 3
            ? One(string.Format(Tr.T("Go on. You already did it to {0}."), first), string.Format(Tr.T("So this is what {0} saw last."), first), Tr.T("Finish it, then. Finish the family."))
            : One(string.Format(Tr.T("A gun? Over {0}?"), first), Tr.T("Of course. That's your answer to everything."), Tr.T("You'd shoot me too? For asking why?")));

        bool dares = Rng.Next(100) < Kin.DareOdds(p);
        string threat = string.Format(Tr.T("Let it go. Or you join {0}."), first);
        if (MaxChoices() >= 2 + (CanTrigger(c) ? 1 : 0))
        AddOption(ask, "question", new Branch(Line(threat, dares
            ? One(string.Format(Tr.T("Then do it. Like you did {0}."), first), Tr.T("You don't scare me. You took that from me too."), Tr.T("I'm not letting it go. Shoot or don't."))
            : One(Tr.T("...Alright. Alright. I'm done. I won't come back."), Tr.T("I'll... let it go. Just let me walk out."), Tr.T("Okay. You win. I never came here."))),
            () => { s.Outcome = dares ? "defied" : "cowed"; if (dares) Kin.Defied(p, false); else Kin.Cowed(p); }));
        AddOption(ask, "cancel", new Branch(Line(OutLabel, One(Tr.T("I'm going. Straight to Security."), Tr.T("Running, see? And telling everyone why."), string.Format(Tr.T("You'll answer for {0}. And for this."), first))),
            () => { s.Outcome = "fled"; Kin.Defied(p, true); }));
        AddTrigger(ask, c);
        return head;
    }

    // The Trade Board official: nothing to rob, nothing to haggle. What you
    // can do with a gun on her is make the money she's owed go away, or make
    // her go away. Once she's out she reports the threat (an official, so
    // Security and the Upper Levels both hear it), unless she has taken two
    // or more bribes from you: she can't report anything without that coming
    // out too.
    private static Action _clerkAfter;

    private static Dialogue ClerkStandoff(StoreClient c, Person p, Standoff s)
    {
        if (s.Raised)
        {
            s.LeaveLinePlayed = false;
            return new Dialogue().SetText("CLIENT", One(Tr.T("Again? I'm leaving. This is going in my report."), Tr.T("Enough. I'm walking out of here.")));
        }

        s.Raised = true;
        Ensure();
        HintBar(false);
        bool quiet = Clerk.Corrupt;
        Dialogue head = new Dialogue();
        Dialogue ask = head.SetText("CLIENT", One(Tr.T("You're pointing that at a Trade Board official. Think very carefully."), Tr.T("...This is a mistake. Whatever you want, it's a mistake."), Tr.T("Put that down. People know where I am today.")));
        ask = ask.NextDialogue().SetText("CLIENT", One(Tr.T("Say it, then."), Tr.T("What do you want?")));

        int owed = PlayerStore.Instance != null && PlayerStore.Instance.storeClientData != null ? PlayerStore.Instance.storeClientData.businessPermitBribeAmount : 0;
        if (Clerk.IsPermitVisit(c) && owed > 0 && MaxChoices() >= 2 + (CanTrigger(c) ? 1 : 0))
        {
            AddOption(ask, "coin", new Branch(Line(string.Format(Tr.T("Wipe what I owe. Now. ({0}₵)"), owed), quiet
                ? Tr.T("...Fine. It's wiped. And we never speak of this, or of the money you've already given me.")
                : Tr.T("...Fine. It's wiped. You'll regret this.")),
                () =>
                {
                    s.Outcome = "cowed";
                    PlayerStore.Instance.storeClientData.businessPermitBribeAmount = 0;
                    c.clientIntent = StoreClient.ClientIntent.DIALOGUE;
                    _clerkAfter = () => ClerkReport(p, quiet, Tr.T("made {them} wipe your bribe debt at gunpoint"));
                }));
        }

        AddOption(ask, "cancel", new Branch(Line(Tr.T("Get out. You never came here."), quiet
            ? Tr.T("I never came here. And you never paid me. Remember that.")
            : Tr.T("I'm going. Straight to my office, then to Security.")),
            () =>
            {
                s.Outcome = "fled";
                c.clientIntent = StoreClient.ClientIntent.DIALOGUE;
                _clerkAfter = () =>
                {
                    if (Clerk.IsPermitVisit(c))
                    {
                        // The permit is still unpaid, as if you'd refused it.
                        PlayerStore.Instance.secData.CommitCrime("OPERATING_WITHOUT_LICENSE", RNG.ModuloWithCount(StoreStation.Instance.dayCounter, 7).Item1 * 20 + 50);
                    }

                    ClerkReport(p, quiet, Tr.T("threw {them} out at gunpoint"));
                };
            }));
        AddTrigger(ask, c);
        return head;
    }

    private static void ClerkReport(Person p, bool quiet, string what)
    {
        what = Pron.Fill(p, what);
        if (quiet)
        {
            Notice.Log(string.Format(Pron.Fill(p, Tr.T("{0} won't report that you {1}: {they} took too many of your bribes to go near Security.")), Clerk.Name, what), Notice.Neutral);
            return;
        }

        Rep.Mod("FACTION_UPPER_LEVEL", -4, true);
        Rep.Mod(StoreClient.FACTION_SECURITY, -3, true);
        Report(string.Format(Tr.T("{0} reported that you {1}. Threatening a station official goes on your file."), Clerk.Name, what), false, Severity.Scale(300), 6);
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
            ask.AddChoice(card, b.Line.plainText, "", b.Line, () =>
            {
                ModSafety.Try("Gunpoint.Choice", b.Act);
                ModSafety.Try("Gunpoint.FollowUp", () => FollowUp(b.Line));
            });
        }
    }

    private static void HintBar(bool on)
    {
        StoreUIManager ui = StoreUIManager.Instance;
        if (ui != null && ui.shootingUI != null && ui.isShootingMode)
        {
            ui.shootingUI.SetActive(on);
        }
    }

    // An action, not a line: bracketed like the game's own "[Refuse]".
    public static string TriggerLabel { get { return "[" + Tr.T("Pull the trigger.").TrimEnd('.', '。', '!') + "]"; } }
    public const string GoLabel = "Go.";

    // After you've robbed them or told them to get out, the gun is still on
    // them: let them go, or shoot. (The talk owns the left click, so this is
    // how you fire mid-standoff.)
    private static void FollowUp(Dialogue line)
    {
        StoreClient c = Current();
        Standoff s = Of(c);
        if (c == null || s == null || s.Outcome == null || s.Outcome == "discount" || MaxChoices() < 2)
        {
            return;
        }

        Dialogue last = line;
        while (last.nextDialogue != null)
        {
            last = last.nextDialogue;
        }

        Dialogue ask = last.NextDialogue().SetText("CLIENT", s.Outcome == "defied"
            ? One(Tr.T("Well? Use it or put it away."), Tr.T("Go on, then. Or are we done?"), Tr.T("I'm still standing here."))
            : s.Outcome == "fled"
                ? One(Tr.T("I'm going. ...I'm going, right?"), Tr.T("Don't shoot. I'm walking out."), Tr.T("Just let me get to the door."))
                : One(Tr.T("...Can I go now?"), Tr.T("Are we done?"), Tr.T("So? Do I walk out of here?"), Tr.T("Well? Can I go?"), Tr.T("That's it, right? I can go?")));
        GameItem go = DirectoryMaster.Item("cancel", false);
        if (go != null)
        {
            Dialogue leave = new Dialogue();
            leave.SetText("PLAYER", GoLabel).NextDialogue().SetText("CLIENT", LeaveLine(s)).SetEndAction(() =>
            {
                // No hint back: they're leaving, and the game lowers the gun
                // when they're gone (it flashed Shoot/Holster otherwise).
                DialogUIManager.Instance.CurrentClientLeave();
                ModSafety.Try("Gunpoint.SettleOnLeave", Settle);
            });
            ask.AddChoice(go, GoLabel, "", leave, () => s.LeaveLinePlayed = true);
        }

        AddTrigger(ask, c);
    }

    private static void AddTrigger(Dialogue ask, StoreClient c)
    {
        GameItem gun = DirectoryMaster.Item("cancel", false);
        if (gun == null || c == null || c.nonShootable)
        {
            return;
        }

        // The game draws the button from the chosen line's text, and shows
        // that line: it is the bracketed action. The shot rides on the next
        // line (running it in the choice action itself breaks the game's
        // choice handling), and drops the conversation before it is shown.
        Dialogue fire = new Dialogue();
        fire.SetText("PLAYER", TriggerLabel).NextDialogue().SetText("PLAYER", "...").SetStartAction(() => ModSafety.Try("Gunpoint.Trigger", () =>
        {
            StoreUIManager ui = StoreUIManager.Instance;
            if (ui != null && !ui.isShot)
            {
                ui.Shoot();
            }
        }));
        ask.AddChoice(gun, TriggerLabel, "", fire, null);
    }

    private static string LeaveLine(Standoff s)
    {
        switch (s.Outcome)
        {
            case "robbed":
            case "goods":
                return One(Tr.T("Happy now? I hope it chokes you."), Tr.T("Everyone's going to hear about this."), Tr.T("I'll be back. Not alone."), Tr.T("Thief. Thief with a shop."), Tr.T("You'll pay for that. One way or another."), Tr.T("Keep it. Keep looking over your shoulder too."));
            case "defied":
                return One(Tr.T("That's what I thought."), Tr.T("Next time, pull the trigger or don't pick it up."), Tr.T("I'll be seeing you."), Tr.T("Remember this when your shop's quiet."), Tr.T("Coward."), Tr.T("Nice talk. We'll finish it somewhere else."));
            default:
                return One(Tr.T("I'm going. Don't... don't follow me."), Tr.T("Never again. Never coming back here."), Tr.T("You're insane, you know that?"), Tr.T("I'm leaving. Just let me leave."), Tr.T("My hands are still shaking. Thanks for that."), Tr.T("...Goodbye."));
        }
    }

    // Same count as the pleas use: when the game doesn't list its choice
    // bubbles (seen on the public branch), three fit, as the pleas show.
    public static int MaxChoices()
    {
        return PleaTalk.MaxChoices();
    }

    // Whether AddTrigger will add the "[Pull the trigger]" card.
    private static bool CanTrigger(StoreClient c)
    {
        return c != null && !c.nonShootable && DirectoryMaster.Item("cancel", false) != null;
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
            // A seller hands over the goods; one who was also buying, the money too.
            int cash = c.IsClientBuying() ? CashOn(c, p) : 0;
            d = Line(RobLabel, cash > 0
                ? One(Tr.T("All of it. The goods and ") + cash + Tr.T("₵. Just point that somewhere else."), Tr.T("Here! The lot, and ") + cash + Tr.T("₵. That's everything."), Tr.T("Take the goods. Take the ") + cash + Tr.T("₵. Happy?"), Tr.T("Fine. Everything on the counter and ") + cash + Tr.T("₵. I'll remember your face."))
                : One(Tr.T("Take it. Take all of it. Just... point that somewhere else."), Tr.T("Fine! It's yours. It was never worth dying for."), Tr.T("Here. Here! The whole lot. Happy?"), Tr.T("You're robbing me in your own shop. Unbelievable. Take it."), Tr.T("Okay. It's on the counter. It's yours. I'm not moving."), Tr.T("Take the goods. I'll remember the face behind the gun.")));
            act = () =>
            {
                s.Outcome = "goods";
                List<string> taken = TakeGoods(c);
                if (cash > 0)
                {
                    TakeCash(c, cash);
                }

                Consequences(c, p, "goods", true, cash, taken);
            };
        }
        else
        {
            int cash = CashOn(c, p);
            bool broke = p != null && p.Trait == "broke";
            d = Line(RobLabel, broke
                ? One(Tr.T("This is all I have. ") + cash + Tr.T("₵. That's rent. Please."), cash + Tr.T("₵. That's it. I swear, that's it."), Tr.T("You're robbing ME? Here. ") + cash + Tr.T("₵. Feel big?"), Tr.T("Take it. ") + cash + Tr.T("₵. I'll go hungry, you happy?"), Tr.T("That's everything. ") + cash + Tr.T("₵ and a bus token."))
                : One(Tr.T("Okay! Okay. ") + cash + Tr.T("₵. Take it."), Tr.T("Here. ") + cash + Tr.T("₵. Don't shoot."), cash + Tr.T("₵. That's what I've got on me. Please."), Tr.T("Fine. ") + cash + Tr.T("₵. You'll regret this."), Tr.T("Take it. ") + cash + Tr.T("₵. Just take it and put that down."), Tr.T("There. ") + cash + Tr.T("₵. Is that what a life costs in here?")));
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
            d = Line(DealLabel, One(Tr.T("Fine. ") + pct + Tr.T("% your way. Just put it down."), Tr.T("Okay, okay, better prices. You win."), Tr.T("...Fine. Let's call it a discount."), Tr.T("You'll get your price. Lower the gun."), Tr.T("Alright! Alright. Whatever you say. Business as usual, yes?"), Tr.T("A gun to haggle with. Fine. ") + pct + "%."));
            act = () => { s.Outcome = "discount"; Squeeze(c, pct); Consequences(c, p, "discount", false); HintBar(true); };
        }

        return new Branch(d, act);
    }

    private static Branch OutBranch(StoreClient c, Person p, Standoff s)
    {
        string tone = Tone(c, p);
        string line = tone == "hard"
            ? One(Tr.T("Gladly. You'll see me again, though."), Tr.T("I'm going. Remember this moment."), Tr.T("Walk out with my back to you? Fine. Don't miss."), Tr.T("Easy. I'm leaving. Next time I won't be alone."), Tr.T("Sure. Enjoy that shotgun while you have it."))
            : tone == "proud"
                ? One(Tr.T("I'm leaving. My lawyer won't."), Tr.T("Gladly! What a disgusting little shop."), Tr.T("You'll be hearing from the Upper Levels about this."), Tr.T("Don't you dare follow me."), Tr.T("Fine. I'll take my business somewhere civilised."))
                : One(Tr.T("Going! I'm going! Don't shoot!"), Tr.T("Please, I'm leaving, I'm leaving!"), Tr.T("Okay! Okay, I'm out! Don't..."), Tr.T("I'm sorry, I'm sorry, whatever I did, I'm sorry!"), Tr.T("I won't come back, I swear!"), Tr.T("Running. See? I'm running."));
        return new Branch(Line(OutLabel, line), () => { s.Outcome = "fled"; Consequences(c, p, "fled", false); });
    }

    private static string Defiance(StoreClient c, Person p)
    {
        string f = People.FactionOf(c);
        if (f == StoreClient.FACTION_SECURITY)
        {
            return One(Tr.T("I'm Security, you idiot. Pull that trigger and see what happens."), Tr.T("Robbing an officer? I'm writing this down. Every word."), Tr.T("You just made my report very easy."), Tr.T("Put it down. Now. Before this becomes your last mistake."), Tr.T("Badge number's on my chest. Read it. Remember it."));
        }

        if (f == StoreClient.FACTION_CRIME || Criminal(c))
        {
            return One(Tr.T("No. And now you owe me."), Tr.T("You don't rob people like me. You'll learn why."), Tr.T("Pull it or put it down. I'm not paying."), Tr.T("Funny. My friends will laugh too, when they visit."), Tr.T("I've been robbed by professionals. You're not one."), Tr.T("Nothing. You get nothing. Except a problem."));
        }

        return One(Tr.T("No. Shoot me or don't, you're getting nothing."), Tr.T("You won't do it. I can see it in your hands."), Tr.T("Not a chance. Everyone in this corridor will hear about this."), Tr.T("I'd rather take the shot."), Tr.T("You want it? Come and take it off me."), Tr.T("No. And you just lost a customer, and all of mine."));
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
    private static List<string> TakeGoods(StoreClient c)
    {
        EmporiumEntry e = EmporiumEntry.Instance;
        List<GameItem> goods = e.GetAllNonOwnedItem();
        foreach (GameItem item in goods)
        {
            GeneralHelper.SetItemOwned(item);
            ModSafety.Try("Gunpoint.MoveGoods", () => GraphUtils.TryAcceptAll(e.invElement, item));
        }

        return goods.Select(i => i.GetDisplayName()).ToList();
    }

    // "7 Nutrifruit, a Jug of Water and 44₵".
    private static string Loot(List<string> goods, int cash, string fallback)
    {
        List<string> all = goods != null ? new List<string>(goods) : new List<string>();
        if (all.Count == 0 && cash <= 0)
        {
            return fallback;
        }

        List<string> parts = Parts(all);
        if (cash > 0)
        {
            parts.Add(cash + "₵");
        }

        return News.JoinNames(parts);
    }

    private static List<string> Parts(List<string> names)
    {
        return names.GroupBy(n => n).Select(g => g.Count() > 1 ? g.Count() + " " + g.Key : g.Key).ToList();
    }

    // "7 Nutrifruit, 2 Bottle of Water (Large) and a Wire Cutter".
    public static string Counted(List<string> names)
    {
        return News.JoinNames(Parts(names));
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

    // A report or a reprisal, settled once they've walked out: nobody runs to
    // Security with a shotgun still on them.
    private sealed class Aftershock
    {
        public string PersonId;
        public string Name;
        public string Faction;
        public bool Robbery;
        public int Amount;
        public int ReportPct;
        public bool Criminal;
        // What the corridor hears once they're out of the door.
        public string Outcome;
        public int Rep;
        public string What;
        public string Describe;
    }

    // Augs you robbed at gunpoint: kill one and Security pays no bounty.
    public static readonly System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, object> RobbedAugs = new System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, object>();
    public const int WitnessPct = 30;

    private static readonly List<Aftershock> Pending = new List<Aftershock>();

    // Their grudge now. Faction, ties, fear and news only once they walk out
    // and tell people (or someone outside saw the shotgun); Security or a
    // reprisal after that.
    public static void Consequences(StoreClient c, Person p, string outcome, bool robbery, int cash = 0, List<string> goods = null)
    {
        string faction = People.FactionOf(c);
        string name = p != null ? p.Name : c.displayName;
        bool connected = p != null && p.Trait == "connected";
        bool took = outcome == "robbed" || outcome == "goods";
        int rep = took ? -3 : outcome == "defied" ? -2 : outcome == "discount" ? -2 : -1;
        if (connected) rep -= 1;
        if (People.Stature(c, p) >= 1) rep -= 1;
        rep = Math.Max(-4, rep);

        string what = outcome == "robbed" ? string.Format(Pron.Fill(p, Tr.T("robbed {them} of {0}₵")), cash)
            : outcome == "goods" ? Tr.T("took ") + Loot(goods, cash, Pron.Fill(p, Tr.T("{their} goods")))
            : outcome == "discount" ? Tr.T("forced a better price out of ") + Pron.Fill(p, "{them}")
            : outcome == "defied" ? Tr.T("tried to rob ") + Pron.Fill(p, "{them}") + Tr.T(" and got nothing")
            : Pron.Fill(p, Tr.T("ran {them} out of the shop"));

        if (p != null)
        {
            // Kept with plain "them": the card shows it, and they say it in the first person.
            // Kept in English: the record is checked for "gunpoint" (People.WhyText shows it translated).
            string plain = outcome == "robbed" ? "took their money"
                : outcome == "goods" ? "took their goods" + (cash > 0 ? " and money" : "")
                : outcome == "discount" ? "forced a better price out of them"
                : outcome == "defied" ? "tried to rob them"
                : "ran them out of the shop";
            People.Hate(p, "you held them at gunpoint and " + plain);
            p.GoodTrades = Math.Max(0, p.GoodTrades - (robbery ? 3 : 1));
            p.TrustXp = 0;
        }

        bool real = robbery && outcome != "defied";
        if (real && c.isAug)
        {
            object mark;
            if (!RobbedAugs.TryGetValue(c, out mark))
            {
                RobbedAugs.Add(c, new object());
            }
        }

        if (p != null)
        {
            p.HeldUp++;
        }

        Pending.Add(new Aftershock
        {
            PersonId = p != null ? p.Id : null,
            Name = name,
            Faction = faction,
            Robbery = real,
            Amount = Severity.Scale(real ? 100 + cash / 3 + 10 * (goods != null ? goods.Count : 0) : 60),
            ReportPct = Severity.Against(ReportChance(c, p, real)),
            Criminal = Criminal(c),
            Outcome = outcome,
            Rep = rep,
            What = what,
            Describe = p != null ? People.Describe(p) : name
        });
    }

    // The corridor hears about it: faction, their people, fear, the paper.
    private static void Spread(Aftershock a, Person p, bool witnessed)
    {
        if (!string.IsNullOrEmpty(a.Faction))
        {
            Rep.Mod(a.Faction, a.Rep);
        }

        string heard = p != null ? Ties(p, a.Outcome) : "";
        string facName = !string.IsNullOrEmpty(a.Faction) ? People.RepName(a.Faction) : Tr.T("The corridor");

        string body = witnessed
            ? Tr.T("Someone outside saw you hold ") + a.Name + Tr.T(" at gunpoint before you shot ") + Pron.Fill(p, "{them}") + ". " + facName + Tr.T(" reputation ") + a.Rep + "." + heard
            : Tr.T("You held ") + a.Name + Tr.T(" at gunpoint and ") + a.What + ". " + facName + Tr.T(" reputation ") + a.Rep + "." + heard;
        Notice.Post(witnessed ? Tr.T("Someone saw the hold-up.") : a.Name + (a.Outcome == "defied" ? Tr.T(" called your bluff.") : Tr.T(" won't forget the shotgun.")),
            body, a.Outcome == "defied" || witnessed ? Notice.Bad : Notice.Neutral);

        if (a.Robbery)
        {
            Confiscation.State.Robberies.Add(People.Today());
            Confiscation.State.LastVictim = a.Name;
            RobberyNews(a.Describe);
        }
    }

    // One article for the day's hold-ups, naming everyone, not one each.
    private static string RobTitleOne { get { return Tr.T("Shopkeeper robs customer at gunpoint"); } }
    private static string RobTitleMany { get { return Tr.T("Shopkeeper robs customers at gunpoint"); } }

    // One story for every hold-up still in the news (a story runs 3 days):
    // a robbery the next day joins the earlier names instead of running as a
    // second story beside it.
    private const int RobNewsDays = 3;

    private static void RobberyNews(string who)
    {
        int today = People.Today();
        GunpointState st = Confiscation.State;
        if (st.RobLog == null)
        {
            st.RobLog = new List<string>();
        }

        // A story from before the log existed: take its names from the text.
        foreach (Headline h in Aftermath.State.News)
        {
            if ((h.Title == RobTitleOne || h.Title == RobTitleMany) && h.Until >= today && !string.IsNullOrEmpty(h.Body))
            {
                int end = h.Body.IndexOf(" all say", StringComparison.Ordinal);
                if (end < 0)
                {
                    end = h.Body.IndexOf(" says", StringComparison.Ordinal);
                }

                if (end > 0)
                {
                    foreach (string name in h.Body.Substring(0, end).Replace(" and ", ", ").Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (!st.RobLog.Any(e => e.EndsWith("|" + name, StringComparison.Ordinal)))
                        {
                            st.RobLog.Add(h.Day + "|" + name);
                        }
                    }
                }
            }
        }

        st.RobLog.Add(today + "|" + who);
        List<string> victims = new List<string>();
        HashSet<int> days = new HashSet<int>();
        List<string> keep = new List<string>();
        foreach (string entry in st.RobLog)
        {
            int bar = entry.IndexOf('|');
            int day;
            if (bar <= 0 || !int.TryParse(entry.Substring(0, bar), out day) || today - day >= RobNewsDays)
            {
                continue;
            }

            keep.Add(entry);
            days.Add(day);
            string name = entry.Substring(bar + 1);
            if (!victims.Contains(name))
            {
                victims.Add(name);
            }
        }

        st.RobLog = keep;
        // The earlier story gives way to the combined one. One already in this
        // morning's paper stays in it (a trailing space keeps it apart so it isn't merged
        // into) and ends tonight.
        foreach (Headline h in Aftermath.State.News)
        {
            if ((h.Title == RobTitleOne || h.Title == RobTitleMany) && h.Until >= today && h.Printed == today)
            {
                h.Title += " ";
                h.Until = today;
            }
        }

        Aftermath.State.News.RemoveAll(h => (h.Title == RobTitleOne || h.Title == RobTitleMany) && h.Until >= today);
        bool many = victims.Count > 1;
        string when = days.Count > 1 ? Tr.T(" over the last few days.") : Tr.T(" one after another, on the same day.");
        News.Add(many ? RobTitleMany : RobTitleOne,
            News.JoinNames(victims) + (many ? Tr.T(" all say the same Lower Levels shopkeeper held them up at the counter with a Security-issue shotgun") + when
                : Tr.T(" says a Lower Levels shopkeeper held them up at the counter with a Security-issue shotgun and took what they had.")), RobNewsDays);
    }

    // Debug: robnews <name> [days ago]. A past robbery only goes in the log;
    // today's runs the story. Returns the robbery story as it stands.
    public static string DebugRobNews(string who, int daysAgo)
    {
        if (daysAgo > 0)
        {
            Confiscation.State.RobLog.Add((People.Today() - daysAgo) + "|" + who);
        }
        else
        {
            RobberyNews(who);
        }

        return string.Join("\n", Aftermath.State.News.Where(h => h.Title != null && h.Title.StartsWith("Shopkeeper robs")).Select(h => "[" + h.Title + "] day " + h.Day + " until " + h.Until + " edition " + h.Edition + " printed " + h.Printed + ": " + h.Body).ToArray());
    }

    // They're gone: now they decide what to do about it.
    public static void Settle()
    {
        Action after = _clerkAfter;
        _clerkAfter = null;
        if (after != null && Clerk.State.Fate == 0)
        {
            ModSafety.Try("Gunpoint.ClerkAfter", after);
        }

        List<Aftershock> due = new List<Aftershock>(Pending);
        Pending.Clear();
        foreach (Aftershock a in due)
        {
            Person p = null;
            if (a.PersonId != null && People.State.All.TryGetValue(a.PersonId, out p) && p.Fate != People.Alive)
            {
                // They never left the counter. Unless someone outside saw the
                // shotgun, nobody knows there was a hold-up at all.
                // An aug's family grieves it, they don't mind that you robbed it first.
                if (p.Fate == People.Dead && p.AugDay < 0 && Rng.Next(100) < Severity.Against(WitnessPct))
                {
                    Person dead = p;
                    ModSafety.Try("Gunpoint.Witness", () => Spread(a, dead, true));
                }
                else if (p.Fate == People.Dead && p.GrudgeWhy != null && p.GrudgeWhy.Contains("gunpoint"))
                {
                    p.GrudgeWhy = null;
                }

                continue;
            }

            Person who = p;
            ModSafety.Try("Gunpoint.Spread", () => Spread(a, who, false));
            if (a.Outcome != "fled")
            {
                ModSafety.Try("Gunpoint.Settle", () => React(a, who));
            }
        }
    }

    private static void React(Aftershock a, Person p)
    {
        int today = People.Today();
        if (a.Criminal || a.Faction == StoreClient.FACTION_CRIME)
        {
            // Never Security. They get even their own way.
            if (a.Robbery && !People.State.RetaliationDay.ContainsKey(StoreClient.FACTION_CRIME) && Rng.Next(100) < Severity.Against(45))
            {
                People.State.RetaliationDay[StoreClient.FACTION_CRIME] = today + 1 + Rng.Next(3);
                Notice.Log(a.Name + Tr.T(" didn't go to Security. People like ") + Pron.Fill(p, "{them}") + Tr.T(" send friends instead: expect them at the storefront one of these nights."), Notice.Bad);
            }
            else
            {
                Rep.Mod(StoreClient.FACTION_CRIME, -1);
                Notice.Log(a.Name + Tr.T(" didn't go to Security, but the Black Market heard: your name is worth a little less there."), Notice.Bad);
            }

            return;
        }

        if (a.Faction == "FACTION_REVOLUTION")
        {
            // The Revolution doesn't trust Security either: they tell their cell.
            Rep.Mod("FACTION_REVOLUTION", -1);
            if (a.Robbery && Rng.Next(100) < Severity.Against(30))
            {
                People.StartVendetta("FACTION_REVOLUTION", today, 5, false);
                Notice.Log(a.Name + Tr.T(" told the cell, not Security. The Revolution is keeping its people away from your counter for a while."), Notice.Bad);
            }
            else
            {
                Notice.Log(a.Name + Tr.T(" told the cell, not Security. The Revolution thinks less of you."), Notice.Bad);
            }

            return;
        }

        if (Rng.Next(100) >= a.ReportPct)
        {
            return;
        }

        int amount = a.Amount;
        int pressure = 3;
        string how = Tr.T(" went straight to Security about the shotgun.");
        if (a.Faction == StoreClient.FACTION_SECURITY)
        {
            amount *= 2;
            pressure = 6;
            Rep.Mod(StoreClient.FACTION_SECURITY, -2);
            how = Tr.T(" is Security. The report was on the desk before you'd lowered the gun.");
        }
        else if (a.Faction == "FACTION_UPPER_LEVEL")
        {
            pressure = 6;
            how = Tr.T(" reported it, and sent a lawyer after the report.");
        }

        Report(a.Name + how, a.Robbery, Math.Min(600, amount), pressure);
    }

    private static void Report(string line, bool robbery, int amount, int pressure)
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null || store.secData == null)
        {
            return;
        }

        store.secData.CommitCrime(robbery ? ArmedRobbery : Threatening, amount);
        Aftermath.AddInspectionPressure(pressure);
        Confiscation.State.Reported.Add(People.Today());
        Notice.Post(Tr.T("Someone reported you to Security."), line + " " + (robbery ? Tr.T("Armed robbery") : Tr.T("Threatening a customer")) + Tr.T(" is on your file now, and inspections come sooner."), Notice.Bad);
        SentenceWarning();
    }

    // The game sentences you by your record's total when Security finally
    // arrests you: a fine under 300, prison under 1500, execution above. It
    // only showed on the Status tab, so the first sign of the top band could be
    // the arrest itself. Say it once each time the record moves up a band.
    public static void SentenceWarning()
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null || store.secData == null)
        {
            return;
        }

        // A charge waiting on the morgue isn't settled yet.
        int pending = 0;
        ModSafety.Try("SentenceWarning.Pending", () => { int n; pending = MorgueHold.Enabled() ? MorgueHold.PendingCharge(out n) : 0; });
        int total = Math.Max(0, store.secData.GetTotalCrimeValue() - pending);
        int band = total >= 1500 ? 3 : total >= 300 ? 2 : total >= 100 ? 1 : 0;
        GunpointState st = Confiscation.State;
        if (band > st.SentenceBand && band >= 2)
        {
            // In Wild's voice in the Nightly Report, not a game-rule popup.
            Notice.Log(band == 3
                ? Tr.T("Wild sent word: \"Your file at Security is past anything they lock up. If they pick you up now, you don't come back. Stay clean and it thins, slowly.\"")
                : Tr.T("Wild sent word: \"Your file at Security is thick enough now. If they pick you up, it's a cell, not a fine. Stay clean and it thins, slowly.\""),
                Notice.Bad);
        }

        st.SentenceBand = band;
    }

    public const string ArmedRobbery = "MC_ARMED_ROBBERY";
    // The mod's crimes each under their own name on the file (1.0.98): they
    // were booked as the game's Consumer Endangerment, which is about selling
    // dangerous goods.
    public const string Threatening = "MC_THREATENING";
    public const string WitnessIntimidation = "MC_WITNESS_INTIMIDATION";

    // The people tied to them hear about it. One sentence for all of them.
    private static string Ties(Person p, string outcome)
    {
        if (p == null || p.Links == null)
        {
            return "";
        }

        bool serious = outcome != "fled" && outcome != "discount";
        List<string> cold = new List<string>();
        List<string> glad = new List<string>();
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

                People.Hate(q, "you pulled a gun on " + p.Name);
                Kin.RevealLater(p, q);
                string rel = Kin.Relation(p, link, q);
                cold.Add(rel != null ? q.Name + " (" + rel + ")" : q.Name);
            }
            else if (link.Kind == "rival" && serious)
            {
                q.GoodTrades += 1;
                Kin.RevealLater(p, q);
                glad.Add(q.Name);
            }
        }

        string said = "";
        if (cold.Count > 0)
        {
            said += " " + News.JoinNames(cold) + (cold.Count == 1 ? " has" : " have") + Tr.T(" heard and will deal with you coldly.");
        }

        if (glad.Count > 0)
        {
            said += " " + News.JoinNames(glad) + (glad.Count == 1 ? Tr.T(", a rival, enjoyed") : Tr.T(", rivals, enjoyed")) + Tr.T(" hearing it.");
        }

        return said;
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
            DialogUIManager.Instance.StartDialogue(new Dialogue().SetText("CLIENT", One(Tr.T("...Right. Let's get this over with."), Tr.T("Your prices, then. Quickly."), Tr.T("Fine. Let's trade. Carefully."), Tr.T("I'm still here. Don't make me regret it."), Tr.T("Business. Just business. Okay."))), forcedStart: true);
            return true;
        }

        string line = LeaveLine(s);

        Dialogue d = new Dialogue();
        d.SetText("CLIENT", line).SetEndAction(() =>
        {
            DialogUIManager.Instance.CurrentClientLeave();
            ModSafety.Try("Gunpoint.SettleOnLeave", Settle);
        });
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

// While the standoff talk is going, the trigger finger is busy: a click moves
// the conversation on (or picks a card) instead of firing. Once they've said
// their piece the gun works as usual; right click still lowers it.
[HarmonyLib.HarmonyPatch(typeof(StoreUIManager), "CanShoot")]
public static class GunpointChoiceClickPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(ref bool __result)
    {
        bool blocked = ModSafety.TryGet("GunpointChoiceClickPatch.Prefix", () =>
        {
            DialogUIManager ui = DialogUIManager.Instance;
            StoreUIManager store = StoreUIManager.Instance;
            if (ui == null || ui.currentDialog == null || store == null || store.isShot)
            {
                return false; // after a shot it's the game's scene (the officer), untouched
            }

            Gunpoint.Standoff s = Gunpoint.Of(Gunpoint.Current());
            if (s == null || !s.Raised)
            {
                // The game's own scenes: only a click on a card is spared.
                return ChoiceHover.Hovered > 0 && ui.IsChoice();
            }

            // A click on a speech bubble already moves the talk on: don't do it twice.
            bool onUi = UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
            if (!ui.IsChoice() && !onUi)
            {
                ui.OnAdvancePressed();
            }

            return true;
        }, false);
        if (blocked)
        {
            __result = false;
            return false;
        }

        return true;
    }
}

// The Security file names the mod's crime.
[HarmonyLib.HarmonyPatch(typeof(SecData), "GetCrimeString")]
public static class GunpointCrimeNamePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(string crimeID, ref string __result)
    {
        if (crimeID == Gunpoint.ArmedRobbery)
        {
            __result = Tr.T("Armed robbery");
        }
        else if (crimeID == Gunpoint.Threatening)
        {
            __result = Tr.T("Threatening a customer");
        }
        else if (crimeID == Gunpoint.WitnessIntimidation)
        {
            __result = Tr.T("Witness intimidation");
        }
        else if (crimeID == Bulletins.Crime)
        {
            __result = Tr.T("Breaking a Security bulletin");
        }
    }
}

// An aug you robbed at gunpoint and then shot: what it carried was your
// payout, so Security pays no cash bounty (reputation and the drop in aug
// presence still count). The slip says why.
[HarmonyLib.HarmonyPatch(typeof(AugHelper), "OnGoodKill")]
public static class RobbedAugBountyPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool NoBounty;

    public static void Prefix()
    {
        NoBounty = false;
        ModSafety.Try("RobbedAugBounty.Prefix", () =>
        {
            StoreClientInstance shot = AugHelper.GetShotClient();
            StoreClient c = shot != null ? shot.GetClientBlueprint() : null;
            object mark;
            NoBounty = c != null && Gunpoint.RobbedAugs.TryGetValue(c, out mark);
        });
    }

    public static void Postfix()
    {
        NoBounty = false;
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "ModCash")]
public static class RobbedAugCashPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(int value)
    {
        return !(RobbedAugBountyPatch.NoBounty && value > 0);
    }
}

[HarmonyLib.HarmonyPatch(typeof(LocHelper), "GetLocalizedMechanic")]
public static class RobbedAugSlipPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(string key, ref string __result)
    {
        if (RobbedAugBountyPatch.NoBounty && key == "mech_aug_kill_slip")
        {
            __result = Tr.T("Aug confirmed and neutralized. No bounty is paid: you robbed it at gunpoint before you shot it, and what it carried is already in your till.");
        }
    }
}

// The lottery rep is an ordinary vendor: the game protected him from the
// shotgun like a story character. Story characters stay protected.
[HarmonyLib.HarmonyPatch(typeof(StoreClientList), "CreateLotteryRep")]
public static class LotteryRepShootablePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient __result)
    {
        if (__result != null)
        {
            __result.nonShootable = false;
            __result.forceShootable = true;
        }
    }
}

// One hold-up per visit: once the gun has gone down on someone (they're
// leaving, or finishing the trade at your price), it can't come back up at
// them.
[HarmonyLib.HarmonyPatch(typeof(Shotgun), "CanPickup")]
public static class GunpointOncePatchCanPickup
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ref bool __result)
    {
        if (!__result)
        {
            return;
        }

        bool lowered = false;
        ModSafety.Try("GunpointOncePatchCanPickup.Postfix", () =>
        {
            Gunpoint.Standoff s = Gunpoint.Of(Gunpoint.Current());
            lowered = s != null && s.LeaveLinePlayed && !StoreUIManager.Instance.isShootingMode;
        });
        if (lowered)
        {
            __result = false;
        }
    }
}

// Once the gun is up, you answer with it: right click doesn't back out of
// the hold-up while they wait for what you want. (If no talk is showing, it
// still lowers, so the gun can never get stuck up.)
[HarmonyLib.HarmonyPatch(typeof(Arm), "Update")]
public static class GunpointNoBackOutPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix()
    {
        if (!UnityEngine.Input.GetMouseButtonDown(1))
        {
            return true;
        }

        return ModSafety.TryGet("GunpointNoBackOutPatch.Prefix", CanBackOut, true);
    }

    public static bool CanBackOut()
    {
        StoreUIManager store = StoreUIManager.Instance;
        DialogUIManager ui = DialogUIManager.Instance;
        Gunpoint.Standoff s = Gunpoint.Of(Gunpoint.Current());
        bool waiting = s != null && s.Raised && s.Outcome == null && store != null && !store.isShot
            && ui != null && ui.currentDialog != null;
        return !waiting;
    }
}
