using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

// Security taking the shotgun away.
//
// After a non-aug kill the game's officer always said the same thing and
// always let you keep the gun ("We can't afford missing out on taking out the
// Augs"). Now the officer's words vary, and Security weighs your record: other
// recent non-aug killings, gunpoint robberies (Gunpoint), robberies reported
// to them, the investigation already running on you and how they feel about
// you. A bad enough record and they take the shotgun there and then.
//
// They give it back when their investigation into you is under 20% (the
// evidence meter on the Security file; no open case counts as 0) and at least
// a few days have passed: an officer brings it in the morning.
public sealed class GunpointState
{
    public List<int> Kills = new List<int>();      // days of non-aug kills
    public List<int> Robberies = new List<int>();  // days of gunpoint robberies
    public List<int> Reported = new List<int>();   // days a robbery or threat was reported
    public bool Confiscated;
    public int ConfiscatedDay = -1;
    public int ReturnQueuedDay = -1;
    public bool Cleared;                           // the autopsy cleared you: an officer brings it, no waiting (1.0.61)
    public int ReturnTries;                        // mornings an officer was sent and never reached the counter
    public int TimesTaken;
    public int HoldDays = 3;
    public string LastVictim;                      // the latest person you held up (people talk about it)
    public string LastKilled;                      // the latest non-aug you shot dead
    public List<string> RobLog = new List<string>(); // "day|name" of recent gunpoint victims (one newspaper story)
    public int SentenceBand;                         // last warned sentence band (2 prison, 3 execution)
    public int CalmDay = -1;                         // Wild calmed the corridor: older shootings and robberies scare nobody
}

public static class Confiscation
{
    private const string SaveKey = "MoreConsequences.Gunpoint";
    private static readonly Random Rng = ModRandom.New();
    public const int RecordDays = 20;
    public const int ReturnBelow = 20;
    public const int MinHoldDays = 3;

    public static GunpointState State = new GunpointState();
    private static bool _returning;

    public static void Save(Dictionary<string, string> modData)
    {
        modData[SaveKey] = JsonConvert.SerializeObject(State);
    }

    public static void Load(Dictionary<string, string> modData)
    {
        State = new GunpointState();
        string json;
        if (modData.TryGetValue(SaveKey, out json) && !string.IsNullOrEmpty(json))
        {
            GunpointState restored = JsonConvert.DeserializeObject<GunpointState>(json);
            if (restored != null)
            {
                State = restored;
            }
        }
    }

    public static void Reset()
    {
        State = new GunpointState();
    }

    // A kill the autopsy cleared was an aug: it comes off the record, and so
    // does the confiscation it cost you (1.0.71).
    public static void ForgetKill(int day)
    {
        if (day < 0 || State.Kills == null || !State.Kills.Remove(day))
        {
            return;
        }

        if (State.ConfiscatedDay == day && State.TimesTaken > 0)
        {
            State.TimesTaken--;
        }
    }

    // Records from before 1.0.71 kept kills the autopsy later cleared.
    private static void Tidy()
    {
        if (State.Kills == null || State.Kills.Count == 0)
        {
            return;
        }

        foreach (int day in new List<int>(State.Kills))
        {
            bool cleared = People.State.All.Values.Any(p => p.Fate == People.Dead && p.FateDay == day && p.AugDay >= 0 && !p.AugMorgue && p.AugTruthDay < 0);
            if (cleared)
            {
                ForgetKill(day);
            }
        }
    }

    // Recent kills on the record, not counting the ones the morgue hasn't ruled on.
    public static int RecentKills()
    {
        Tidy();
        int today = People.Today();
        int pending = People.State.All.Values.Count(p => p.Fate == People.Dead && today - p.FateDay <= RecordDays && MorgueHold.IsPending(p));
        return Math.Max(0, Recent(State.Kills) - pending);
    }

    private static int Recent(List<int> days)
    {
        int today = People.Today();
        return days == null ? 0 : days.Count(d => today - d <= RecordDays);
    }

    // The game's investigation meter, as the Security file shows it.
    public static int Investigation()
    {
        PlayerStore store = PlayerStore.Instance;
        SecData sec = store != null ? store.secData : null;
        if (sec == null || sec.GetTotalCrimeValue() < 100 || sec.evidenceLevel < 0)
        {
            return 0;
        }

        return sec.evidenceLevel;
    }

    // Percent chance Security takes the gun after this kill.
    public static int Score()
    {
        int score = RecentKills() * 40 + Recent(State.Robberies) * 15 + Recent(State.Reported) * 15 + Investigation() * 6 / 10 + State.TimesTaken * 10;
        if (StoreReputation.GetSecReputation() < 0)
        {
            score += 15;
        }

        return Math.Max(0, Math.Min(100, score));
    }

    private static string One(params string[] lines)
    {
        return lines[Rng.Next(lines.Length)];
    }

    // Rebuild the officer's speech after a non-aug kill.
    public static void OnShootoutDialog(int situation, Dialogue head)
    {
        if (situation == 0 || situation == 2 || head == null)
        {
            return;
        }

        // The first four lines are the call, the aug check and the two pauses.
        Dialogue pause = head;
        for (int i = 0; i < 3 && pause != null; i++)
        {
            pause = pause.nextDialogue;
        }

        if (pause == null)
        {
            return;
        }

        StoreClientInstance shotAt = AugHelper.GetShotClient();
        StoreClient shot = shotAt != null ? shotAt.GetClientBlueprint() : null;
        Person dead = People.Of(shot);
        string killed = dead != null ? dead.Name : shot != null ? shot.displayName : null;
        int priorKills = RecentKills();
        int priorRobs = Recent(State.Robberies);
        int score = Score();
        bool take = score >= 60 || Rng.Next(100) < score;
        const string sec = "SEC";

        // NextDialogue() would reuse the game's lines: drop them first.
        pause.nextDialogue = null;
        Dialogue d;
        bool morgue = Infection.FieldScanUnsure(shot);
        bool chip = morgue && Infection.ChipShowing(shot);
        if (chip)
        {
            // The chip is right there on the face: Security sees it too. Only
            // the morgue can make it official, but nobody takes your gun for it.
            take = false;
            d = pause.NextDialogue().SetText(sec, One(
                Tr.T("That's a chip by the ear. Looks like an implant to me."),
                Tr.T("See that, behind the ear? I'd bet my badge that's an implant."),
                Tr.T("Twitching, and a chip on the side of the head. I've seen enough augs to know one.")))
                .NextDialogue().SetText(sec, One(
                Tr.T("The morgue still has to confirm it. Paperwork. Keep your gun, you'll hear from them tomorrow."),
                Tr.T("I can't sign it off until the morgue opens it up. Should be quick with that chip showing.")));
        }
        else if (morgue)
        {
            // The field scan can't tell a person from a hidden takeover: not
            // a certainty, a ruling, and the morgue has the last word.
            d = pause.NextDialogue().SetText(sec, One(
                Tr.T("Scanner reads nothing. No implants I can see."),
                Tr.T("Field scan's clean. That doesn't mean much, but it's what I've got."),
                Tr.T("Nothing on the scanner. Looks like a person to me."),
                Tr.T("I can't find a thing on this scan. No implants, no aug.")))
                .NextDialogue().SetText(sec, One(
                Tr.T("If it was an aug, the morgue will find it. Until then, it's a dead citizen on your floor."),
                Tr.T("The body goes to the morgue. They'll open it up. Until they say otherwise, this is a killing."),
                Tr.T("Autopsy will settle it. Today, as far as I'm concerned, you shot a person.")));
        }
        else
        {
            d = pause.NextDialogue().SetText(sec, One(
            Tr.T("Hey, what the hell?! You just killed a real person!"),
            Tr.T("That's... that's not an Aug. That's a citizen. You shot a citizen!"),
            Tr.T("No implants. No nothing. This was a person, Shopkeeper!"),
            Tr.T("Scanner's clean. You just put down an innocent customer."),
            Tr.T("Oh, for... That's blood. Real blood. What have you done?"),
            Tr.T("Not an Aug. Not even close. You just murdered someone in your own shop."),
            Tr.T("Stop. Put it down. That was a human being.")));
        }

        // A chip in plain sight: no lecture about manslaughter or the gun.
        if (!chip)
        {
            if (priorKills > 0)
            {
                d = d.NextDialogue().SetText(sec, One(
                    Tr.T("And this isn't the first body out of this shop, is it?"),
                    Tr.T("Again. Your name is already on my screen for the last one."),
                    Tr.T("How many is that now? Don't answer."),
                    Tr.T("We just finished the paperwork on your last 'mistake'."),
                    Tr.T("Twice in a few days. That's not an accident, that's a habit."),
                    Tr.T("The morgue knows your address by now.")));
            }
            else if (priorRobs > 0)
            {
                d = d.NextDialogue().SetText(sec, One(
                    Tr.T("First the hold-ups, now this. We've heard about your counter."),
                    Tr.T("People say you've been waving that thing at customers for their wallets."),
                    Tr.T("We had complaints about you and that shotgun. Now we have a corpse."),
                    Tr.T("Robbing people wasn't enough, then?"),
                    Tr.T("I read the complaints about you this morning. I should have come sooner."),
                    Tr.T("Customers have been reporting you. Now I see why.")));
            }

            d = d.NextDialogue().SetText(sec, One(
                Tr.T("We will start a manslaughter investigation on you."),
                Tr.T("There'll be a manslaughter case. Don't leave the station."),
                Tr.T("This goes on your file as manslaughter. Expect questions."),
                Tr.T("I'm opening a manslaughter investigation. Effective now."),
                Tr.T("Manslaughter. That's the word that'll be on the report."),
                Tr.T("Someone upstairs will want to know about this. Manslaughter, at least.")));

            if (take)
            {
                d = d.NextDialogue().SetText(sec, One(
                    Tr.T("Hand over the shotgun. You'll get it back when this is cleared up."),
                    Tr.T("The gun. Now. Security property, Security decides who holds it."),
                    Tr.T("Give me the shotgun. Slowly. Stock first."),
                    Tr.T("That weapon is evidence now. Hand it over."),
                    Tr.T("You're done carrying that. Hand it here."),
                    Tr.T("Shotgun on the counter. You've lost the right to it for now.")))
                    .NextDialogue().SetText(sec, One(
                    Tr.T("When the investigation cools off, an officer will bring it back."),
                    Tr.T("Keep your nose clean and you'll see it again."),
                    Tr.T("Augs or not, we're not arming a killer."),
                    Tr.T("If the Augs come knocking, call us. Like everyone else."),
                    Tr.T("It comes back when your file says you can be trusted with it."),
                    Tr.T("Don't make me come back for anything else.")));
            }
            else
            {
                d = d.NextDialogue().SetText(sec, One(
                    Tr.T("You can keep the gun for now. We can't afford missing out on taking out the Augs."),
                    Tr.T("Keep the shotgun. For now. The Augs are a bigger problem than you."),
                    Tr.T("I should take that gun off you. But we need every barrel pointed at the Augs."),
                    Tr.T("The shotgun stays with you. Make sure the next one you shoot is an Aug."),
                    Tr.T("We're stretched thin. Keep the weapon. Don't make me regret it."),
                    Tr.T("Orders say armed shopkeepers stay armed while the Augs are out there. Lucky you."),
                    Tr.T("Hold on to it. But next time, scan before you shoot.")));
            }
        }

        d.SetEndAction(() =>
        {
            AugHelper.CleanupKill();
            ModSafety.Try("Confiscation.AfterKill", () => AfterKill(take, killed, morgue));
        });
    }

    private static void AfterKill(bool take, string killed, bool morgue)
    {
        int today = People.Today();
        State.Kills.Add(today);
        State.LastKilled = killed;
        foreach (List<int> days in new[] { State.Kills, State.Robberies, State.Reported })
        {
            days.RemoveAll(k => today - k > 60);
        }
        if (take)
        {
            Confiscate(morgue);
        }

        if (morgue)
        {
            MorgueHold.Recall();
        }
    }

    public static void Confiscate(bool morgue = false)
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null || !store.isShootingUnlocked)
        {
            return;
        }

        Shotgun.LockShotgun();
        State.Confiscated = true;
        State.ConfiscatedDay = People.Today();
        State.ReturnQueuedDay = -1;
        State.TimesTaken++;
        RunTally.Inc("confiscated");
        // A worse record, a longer wait: 3 days, 3 more per recent killing
        // (this one included), 1 per robbery, 2 more each time it's been taken.
        State.HoldDays = Math.Max(MinHoldDays, Severity.Scale(MinHoldDays + 3 * Math.Max(1, Recent(State.Kills)) + Recent(State.Robberies) + 2 * (State.TimesTaken - 1)));
        Notice.Post(Tr.T("Security took your shotgun."),
            Tr.T("Security confiscated your shotgun pending the investigation. ") + (Investigation() < ReturnBelow
                ? Tr.T("They'll bring it back in ") + State.HoldDays + Tr.T(" days if the investigation on you stays under ") + ReturnBelow + Tr.T("% (now ") + Investigation() + "%)."
                : Tr.T("It comes back once the investigation on you is under ") + ReturnBelow + Tr.T("% (now ") + Investigation() + Tr.T("%), and not before ") + State.HoldDays + Tr.T(" days have passed."))
            + (morgue ? Tr.T(" If the autopsy finds implants, it comes back right away, and the manslaughter charge comes off the investigation.") : ""),
            Notice.Bad);
        News.Add(Tr.T("Shopkeeper disarmed after shooting"), Tr.T("Security has confiscated the shotgun of a Lower Levels shopkeeper after a customer was shot dead at the counter. A manslaughter investigation is under way."), 3);
    }

    // Each morning: is it time to give it back?
    public static void OnDayStart()
    {
        if (!State.Confiscated)
        {
            return;
        }

        PlayerStore store = PlayerStore.Instance;
        if (store == null)
        {
            return;
        }

        if (store.isAugEnded && !PermitHelper.IsGunPermitI())
        {
            State.Confiscated = false;
            State.ReturnQueuedDay = -1;
            Notice.Log(Tr.T("The Aug emergency is over. Security is keeping your shotgun for good."), Notice.Neutral);
            return;
        }

        int today = People.Today();
        if (!State.Cleared && (today - State.ConfiscatedDay < Math.Max(MinHoldDays, State.HoldDays) || Investigation() >= ReturnBelow))
        {
            return;
        }

        if (State.ReturnQueuedDay >= 0 && State.ReturnQueuedDay < today)
        {
            // The officer never made it to the counter (closed early, a busy
            // day): another one comes. After a few tries it's left at the shutter.
            State.ReturnTries++;
            if (State.ReturnTries >= 3)
            {
                GiveBack(Tr.T("An officer left your shotgun at the shutter overnight with a note: \"Investigation cooled off. Behave.\""));
                return;
            }

            State.ReturnQueuedDay = -1;
        }

        if (State.ReturnQueuedDay < 0)
        {
            SendOfficer(false);
        }
    }

    // An officer joins the front of today's line with the shotgun.
    public static bool SendOfficer(bool now)
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null || store.storeClientManager == null)
        {
            return false;
        }

        store.storeClientManager.AddNextClient(ReturnOfficer());
        State.ReturnQueuedDay = People.Today();
        if (!State.Cleared && !now)
        {
            Notice.Log(Tr.T("Security's investigation on you is down to ") + Investigation() + Tr.T("%. An officer is bringing your shotgun back today."), Notice.Good);
        }

        return true;
    }

    // The autopsy cleared you: an officer brings it back, today or first thing tomorrow.
    public static void ClearedByAutopsy()
    {
        State.Cleared = true;
        State.ReturnTries = 0;
        if (State.ReturnQueuedDay < 0)
        {
            SendOfficer(true);
        }
    }

    public static void GiveBack(string why, string title = null, bool quiet = false)
    {
        State.Confiscated = false;
        State.ReturnQueuedDay = -1;
        State.Cleared = false;
        State.ReturnTries = 0;
        _returning = true;
        try
        {
            Shotgun.ReturnIfLost();
        }
        finally
        {
            _returning = false;
        }

        if (quiet)
        {
            Notice.Log(why, Notice.Good);
            return;
        }

        Notice.Post(title ?? Tr.T("Security returned your shotgun."), why, Notice.Good);
    }

    // The game's own permit and all-clear code hands the gun back on its own; not while it's held.
    // The game hands the gun back through Shotgun.ReturnIfLost, which is
    // small enough for the runtime to inline into its callers, and an
    // inlined copy skips the patch above: Muni opened the shutter and the
    // confiscated gun was back on its rack. So the callers check too
    // (1.0.98): while Security holds it, it stays off the rack.
    public static void Enforce()
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null || !Blocks() || !store.isShootingUnlocked)
        {
            return;
        }

        store.isShootingUnlocked = false;
        if (StoreUIManager.Instance != null && StoreUIManager.Instance.shotgun != null)
        {
            StoreUIManager.Instance.shotgun.SetActive(false);
        }
    }

    public static bool Blocks()
    {
        return State.Confiscated && !_returning;
    }

    public static StoreClient ReturnOfficer()
    {
        StoreClient c = new StoreClient
        {
            identifier = "mcShotgunReturnOfficer",
            displayName = LocHelper.GetLocalizedClientName("name_security_officer"),
            spriteName = SpriteDict.GetRandomSecSpriteName(),
            clientFaction = StoreClient.FACTION_SECURITY,
            dismissable = false,
            clientIntent = StoreClient.ClientIntent.DIALOGUE
        };
        bool cleared = State.Cleared;
        Dialogue first = cleared
            ? c.mainDialogue.SetText("CLIENT", One(
                Tr.T("Morgue report came in. Your customer was an Aug after all."),
                Tr.T("The autopsy found the implants. You shot an Aug, not a citizen."),
                Tr.T("Shopkeeper. The morgue cleared you. This is yours.")))
            : c.mainDialogue;
        if (cleared)
        {
            first.NextDialogue().SetText("CLIENT", One(
                Tr.T("Manslaughter's off your file. Here's your shotgun."),
                Tr.T("Case closed. The shotgun goes back to you."),
                Tr.T("No hard feelings. We had to be sure.")))
                .SetEndAction(() =>
                {
                    ModSafety.Try("Confiscation.OfficerReturn", () => GiveBack(Tr.T("An officer brought your shotgun back: the autopsy cleared you."), null, true));
                    DialogUIManager.Instance.CurrentClientLeave();
                });
            c.CompleteSecClient();
            return c;
        }

        c.mainDialogue.SetText("CLIENT", One(
            Tr.T("Shopkeeper. I've got something of yours."),
            Tr.T("Morning. Your file's gone quiet, so this goes back to you."),
            Tr.T("Investigation's cooled off. Here's your shotgun."),
            Tr.T("The sergeant signed off on it. One shotgun, returned to owner."),
            Tr.T("You've kept your head down. Credit where it's due. Here."),
            Tr.T("Evidence locker needed the space. Take it.")))
            .NextDialogue().SetText("CLIENT", One(
            Tr.T("Point it at Augs. Only Augs."),
            Tr.T("Scan first. Shoot second. Got it?"),
            Tr.T("Next body that isn't an Aug, you won't see it again."),
            Tr.T("We'll be watching what you do with it."),
            Tr.T("Don't make me write this report twice."),
            Tr.T("Try to keep the bodies in the right column this time.")))
            .SetEndAction(() =>
            {
                ModSafety.Try("Confiscation.OfficerReturn", () => GiveBack(Tr.T("An officer brought your shotgun back: Security's investigation on you is under ") + ReturnBelow + "%.", null, true));
                DialogUIManager.Instance.CurrentClientLeave();
            });
        c.CompleteSecClient();
        return c;
    }

    public static string Status()
    {
        return "shotgun " + (PlayerStore.Instance != null && PlayerStore.Instance.isShootingUnlocked ? "held" : Tr.T("not held"))
            + Tr.T(", confiscated ") + State.Confiscated + (State.Confiscated ? Tr.T(" since day ") + State.ConfiscatedDay + (State.ReturnQueuedDay >= 0 ? Tr.T(", return officer queued day ") + State.ReturnQueuedDay : "") : "")
            + Tr.T("; investigation ") + Investigation() + Tr.T("%; record ") + (PlayerStore.Instance != null && PlayerStore.Instance.secData != null ? PlayerStore.Instance.secData.GetTotalCrimeValue() : -1) + Tr.T(" (warned band ") + State.SentenceBand + Tr.T("); severity x") + Severity.Factor + Tr.T("; Security rep ") + StoreReputation.GetSecReputation() + (StoreReputation.IsPerkUnlocked("SEC_ALARM_IGNORED") ? Tr.T(" (ignores calls)") : "") + Tr.T("; recent kills ") + Recent(State.Kills) + Tr.T(", robberies ") + Recent(State.Robberies) + Tr.T(", reported ") + Recent(State.Reported) + Tr.T(", times taken ") + State.TimesTaken
            + Tr.T("; next non-aug kill: ") + Score() + Tr.T("% chance they take it");
    }

    // Debug: confiscate | gunback [force] | investigation [n]
    public static string DebugCmd(string verb, string rest)
    {
        switch (verb)
        {
            case "confiscate":
                Confiscate();
                return Status();
            case "gunback":
                if ((rest ?? "").Trim() == "force")
                {
                    GiveBack("Debug: returned.");
                }
                else
                {
                    OnDayStart();
                }

                return Status();
            case "investigation":
            {
                int n;
                if (int.TryParse((rest ?? "").Trim(), out n) && PlayerStore.Instance != null)
                {
                    PlayerStore.Instance.secData.evidenceLevel = Math.Max(0, Math.Min(100, n));
                }

                return Status();
            }
            default:
                return null;
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientDialogList), "SecShootoutDialog")]
public static class ConfiscationShootoutPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(int situation, Dialogue __result)
    {
        ModSafety.Try("ConfiscationShootoutPatch.Postfix", () => Confiscation.OnShootoutDialog(situation, __result));
    }
}

[HarmonyLib.HarmonyPatch(typeof(Shotgun), "ReturnIfLost")]
public static class ConfiscationHoldPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix()
    {
        return !ModSafety.TryGet("ConfiscationHoldPatch.Prefix", Confiscation.Blocks, false);
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class ConfiscationDayPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("ConfiscationDayPatch.Postfix", Confiscation.OnDayStart);
        ModSafety.Try("ConfiscationDayPatch.Enforce", Confiscation.Enforce);
        ModSafety.Try("SellOut.OnDayStart", SellOut.OnDayStart);
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreShutterButton), "HandlePermit")]
public static class ConfiscationShutterPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("ConfiscationShutterPatch", Confiscation.Enforce);
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "LoadGame")]
public static class ConfiscationLoadPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("ConfiscationLoadPatch", Confiscation.Enforce);
    }
}

// Whatever else gave it back: it can't be raised while Security holds it.
[HarmonyLib.HarmonyPatch(typeof(StoreUIManager), "EnterShootingMode")]
public static class ConfiscationAimPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix()
    {
        bool held = ModSafety.TryGet("ConfiscationAimPatch", Confiscation.Blocks, false);
        if (held)
        {
            ModSafety.Try("ConfiscationAimPatch.Enforce", Confiscation.Enforce);
        }

        return !held;
    }
}
