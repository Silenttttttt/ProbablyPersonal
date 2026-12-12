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
        int score = Recent(State.Kills) * 40 + Recent(State.Robberies) * 15 + Recent(State.Reported) * 15 + Investigation() * 6 / 10 + State.TimesTaken * 10;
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
        int priorKills = Recent(State.Kills);
        int priorRobs = Recent(State.Robberies);
        int score = Score();
        bool take = score >= 60 || Rng.Next(100) < score;
        const string sec = "SEC";

        // NextDialogue() would reuse the game's lines: drop them first.
        pause.nextDialogue = null;
        Dialogue d = pause.NextDialogue().SetText(sec, One(
            "Hey, what the hell?! You just killed a real person!",
            "That's... that's not an Aug. That's a citizen. You shot a citizen!",
            "No implants. No nothing. This was a person, Shopkeeper!",
            "Scanner's clean. You just put down an innocent customer.",
            "Oh, for... That's blood. Real blood. What have you done?",
            "Not an Aug. Not even close. You just murdered someone in your own shop.",
            "Stop. Put it down. That was a human being."));

        if (priorKills > 0)
        {
            d = d.NextDialogue().SetText(sec, One(
                "And this isn't the first body out of this shop, is it?",
                "Again. Your name is already on my screen for the last one.",
                "How many is that now? Don't answer.",
                "We just finished the paperwork on your last 'mistake'.",
                "Twice in a few days. That's not an accident, that's a habit.",
                "The morgue knows your address by now."));
        }
        else if (priorRobs > 0)
        {
            d = d.NextDialogue().SetText(sec, One(
                "First the hold-ups, now this. We've heard about your counter.",
                "People say you've been waving that thing at customers for their wallets.",
                "We had complaints about you and that shotgun. Now we have a corpse.",
                "Robbing people wasn't enough, then?",
                "I read the complaints about you this morning. I should have come sooner.",
                "Customers have been reporting you. Now I see why."));
        }

        d = d.NextDialogue().SetText(sec, One(
            "We will start a manslaughter investigation on you.",
            "There'll be a manslaughter case. Don't leave the station.",
            "This goes on your file as manslaughter. Expect questions.",
            "I'm opening a manslaughter investigation. Effective now.",
            "Manslaughter. That's the word that'll be on the report.",
            "Someone upstairs will want to know about this. Manslaughter, at least."));

        if (take)
        {
            d = d.NextDialogue().SetText(sec, One(
                "Hand over the shotgun. You'll get it back when this is cleared up.",
                "The gun. Now. Security property, Security decides who holds it.",
                "Give me the shotgun. Slowly. Stock first.",
                "That weapon is evidence now. Hand it over.",
                "You're done carrying that. Hand it here.",
                "Shotgun on the counter. You've lost the right to it for now."))
                .NextDialogue().SetText(sec, One(
                "When the investigation cools off, an officer will bring it back.",
                "Keep your nose clean and you'll see it again.",
                "Augs or not, we're not arming a killer.",
                "If the Augs come knocking, call us. Like everyone else.",
                "It comes back when your file says you can be trusted with it.",
                "Don't make me come back for anything else."));
        }
        else
        {
            d = d.NextDialogue().SetText(sec, One(
                "You can keep the gun for now. We can't afford missing out on taking out the Augs.",
                "Keep the shotgun. For now. The Augs are a bigger problem than you.",
                "I should take that gun off you. But we need every barrel pointed at the Augs.",
                "The shotgun stays with you. Make sure the next one you shoot is an Aug.",
                "We're stretched thin. Keep the weapon. Don't make me regret it.",
                "Orders say armed shopkeepers stay armed while the Augs are out there. Lucky you.",
                "Hold on to it. But next time, scan before you shoot."));
        }

        d.SetEndAction(() =>
        {
            AugHelper.CleanupKill();
            ModSafety.Try("Confiscation.AfterKill", () => AfterKill(take, killed));
        });
    }

    private static void AfterKill(bool take, string killed)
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
            Confiscate();
        }
    }

    public static void Confiscate()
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
        // A worse record, a longer wait: 3 days, 3 more per recent killing
        // (this one included), 1 per robbery, 2 more each time it's been taken.
        State.HoldDays = Math.Max(MinHoldDays, Severity.Scale(MinHoldDays + 3 * Math.Max(1, Recent(State.Kills)) + Recent(State.Robberies) + 2 * (State.TimesTaken - 1)));
        Notice.Post("Security took your shotgun.",
            "Security confiscated your shotgun pending the investigation. " + (Investigation() < ReturnBelow
                ? "They'll bring it back in " + State.HoldDays + " days if the investigation on you stays under " + ReturnBelow + "% (now " + Investigation() + "%)."
                : "It comes back once the investigation on you is under " + ReturnBelow + "% (now " + Investigation() + "%), and not before " + State.HoldDays + " days have passed."),
            Notice.Bad);
        News.Add("Shopkeeper disarmed after shooting", "Security has confiscated the shotgun of a Lower Levels shopkeeper after a customer was shot dead at the counter. A manslaughter investigation is under way.", 3);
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
            Notice.Log("The Aug emergency is over. Security is keeping your shotgun for good.", Notice.Neutral);
            return;
        }

        int today = People.Today();
        if (today - State.ConfiscatedDay < Math.Max(MinHoldDays, State.HoldDays) || Investigation() >= ReturnBelow)
        {
            return;
        }

        if (State.ReturnQueuedDay >= 0 && State.ReturnQueuedDay < today)
        {
            // The officer never made it to the counter: it was left at the shutter.
            GiveBack("An officer left your shotgun at the shutter overnight with a note: \"Investigation cooled off. Behave.\"");
            return;
        }

        if (State.ReturnQueuedDay < 0 && store.storeClientManager != null)
        {
            store.storeClientManager.AddNextClient(ReturnOfficer());
            State.ReturnQueuedDay = today;
            Notice.Log("Security's investigation on you is down to " + Investigation() + "%. An officer is bringing your shotgun back today.", Notice.Good);
        }
    }

    public static void GiveBack(string why, string title = "Security returned your shotgun.")
    {
        State.Confiscated = false;
        State.ReturnQueuedDay = -1;
        _returning = true;
        try
        {
            Shotgun.ReturnIfLost();
        }
        finally
        {
            _returning = false;
        }

        Notice.Post(title, why, Notice.Good);
    }

    // The game's own permit and all-clear code hands the gun back on its own; not while it's held.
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
        c.mainDialogue.SetText("CLIENT", One(
            "Shopkeeper. I've got something of yours.",
            "Morning. Your file's gone quiet, so this goes back to you.",
            "Investigation's cooled off. Here's your shotgun.",
            "The sergeant signed off on it. One shotgun, returned to owner.",
            "You've kept your head down. Credit where it's due. Here.",
            "Evidence locker needed the space. Take it."))
            .NextDialogue().SetText("CLIENT", One(
            "Point it at Augs. Only Augs.",
            "Scan first. Shoot second. Got it?",
            "Next body that isn't an Aug, you won't see it again.",
            "We'll be watching what you do with it.",
            "Don't make me write this report twice.",
            "Try to keep the bodies in the right column this time."))
            .SetEndAction(() =>
            {
                ModSafety.Try("Confiscation.OfficerReturn", () => GiveBack("An officer returned your shotgun: Security's investigation on you is under " + ReturnBelow + "%."));
                DialogUIManager.Instance.CurrentClientLeave();
            });
        c.CompleteSecClient();
        return c;
    }

    public static string Status()
    {
        return "shotgun " + (PlayerStore.Instance != null && PlayerStore.Instance.isShootingUnlocked ? "held" : "not held")
            + ", confiscated " + State.Confiscated + (State.Confiscated ? " since day " + State.ConfiscatedDay + (State.ReturnQueuedDay >= 0 ? ", return officer queued day " + State.ReturnQueuedDay : "") : "")
            + "; investigation " + Investigation() + "%; record " + (PlayerStore.Instance != null && PlayerStore.Instance.secData != null ? PlayerStore.Instance.secData.GetTotalCrimeValue() : -1) + " (warned band " + State.SentenceBand + "); severity x" + Severity.Factor + "; Security rep " + StoreReputation.GetSecReputation() + (StoreReputation.IsPerkUnlocked("SEC_ALARM_IGNORED") ? " (ignores calls)" : "") + "; recent kills " + Recent(State.Kills) + ", robberies " + Recent(State.Robberies) + ", reported " + Recent(State.Reported) + ", times taken " + State.TimesTaken
            + "; next non-aug kill: " + Score() + "% chance they take it";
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
    }
}
