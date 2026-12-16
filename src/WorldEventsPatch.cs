using System;
using HarmonyLib;

// Feature 6: Ambient world events - "the station feels alive".
//
// Two fully-written but completely unreferenced cut systems
// in Assembly-CSharp:
//
//  1. FactionStatusList - 10 public static
//     factory methods, each building a fully-populated FactionStatus
//     (fields: identifier, displayName,
//     duration, description, strengthModifier, orderModifier,
//     happinessModifier - all confirmed directly from the IL, NOT the prior
//     pass's approximate guesses). Every one of the 10 methods has real,
//     finished flavor text AND real numeric modifiers:
//       MartialLaw            id=martial_law            dur=6  str=-7  ord=+5  hap=-3
//       SecurityCrackdown     id=security_crackdown      dur=2  str=-14 ord=+8  hap=-4
//       SecurityCheckpoint    id=security_checkpoint     dur=4  str=-3  ord=+3  hap=-1
//       SecurityBudgetCut     id=security_budget_cut     dur=5  str=-3  ord=-3  hap=0
//       SecurityBudgetIncrease id=security_budget_increase dur=5 str=+3 ord=+3  hap=0
//       ReducedPatrol         id=reduced_patrol          dur=5  str=+1  ord=-2  hap=0
//       ExtraPatrol           id=extra_patrol            dur=5  str=-1  ord=+2  hap=+2
//       SurveillanceUpgrade   id=surveillance_upgrade    dur=-1 str=0   ord=+2  hap=0
//       EmergencyLockdown     id=emergency_lockdown      dur=2  str=-15 ord=+30 hap=-8
//       TacticalDeployment    id=tactical_deployment     dur=4  str=-5  ord=+5  hap=+2
//     FactionStatus objects are ONLY ever constructed here (no other
//     construction sites and no reads of these three
//     modifier fields anywhere in Assembly-CSharp) - this is dead data with a
//     finished design behind it, never wired to anything live.
//
//  2. EventUnused - a cut city-news
//     generator, also zero call edges. Of its ~24 methods, most are
//     unfinished stubs (identifier/newsName/newsDescription all literally
//     "" in the IL - e.g. FoodShortage, Outbreak, SerialKiller, CivilUnrest,
//     Protest, CoupEtat, TerrorAttack never got their text written). Only
//     three actually carry real, finished text: MartialLaw(), MartialLawLifted()
//     and SecurityBudgetCut(). Those three
//     happen to overlap thematically with three of FactionStatusList's events,
//     so their real text is layered into this system too (see BuildStartMessage
//     / BuildEndMessage below) instead of being left on the floor - the rest of
//     EventUnused (empty stubs) genuinely has nothing to reuse.
//
// Both classes' methods/fields are public, so this patch calls the REAL
// factory methods directly (FactionStatusList.MartialLaw(), etc.) and reads
// the real returned FactionStatus's fields at runtime, rather than copying
// the string literals/numbers into this file by hand - the actual compiled
// cut content is what ships the flavor text and numbers here, verbatim.
//
// ---------------------------------------------------------------------------
// Day-tick / activity tracking (step 2):
// Hooked the same confirmed-real PlayerStore.BeginDay() Postfix point
// EarlyGameOverWarningPatch.cs already uses (;
// Harmony supports multiple Postfixes on one method, so this coexists with
// that patch with no conflict). State lives in this class's own static fields
// (no shared dependency on the other patch), ticked once per BeginDay call:
//   - if an event is active: count down its remaining days; when it hits 0,
//     announce it ending and start a cooldown before another can start.
//   - else if on cooldown: count the cooldown down.
//   - else: roll a flat 7%/day chance (RNG.Roll(int) - the real game RNG
//     helper already used by StoreClientManager.ResetInspection() for this
//     exact kind of day-based probability roll,
//     570765) to kick off a new event, picked uniformly from all 10 real
//     FactionStatusList entries via RNG.GetRandomIntExculsive (also real,
//). 7%/day plus a 5-9 day post-event
//     cooldown nets roughly one event every few weeks of play - occasional
//     station-wide pressure, not daily spam.
// SurveillanceUpgrade's real duration is -1 (intentionally permanent in the
// cut design), which would otherwise wedge this system's single-active-event
// slot open forever; it's clamped to a finite 10-day window here instead so
// the ambient system keeps rolling over the course of a playthrough.
//
// ---------------------------------------------------------------------------
// Live mechanical hook (step 3):
// StoreClientManager.ComputeInspectionCooldownRange(out int min, out int max)
// (private instance) is the REAL, confirmed,
// currently-live method that computes the inclusive day range
// RNG.GetRandomInt(min, max) is rolled against, in both
// StoreClientManager.ResetInspection() and HandleInspectionClient()
// (HandleInspectionClient is called every
// day from StoreClientManager.GenerateClient(), itself called every day from
// PlayerStore.OnShutterOpened()), to decide
// StoreClientManager.dayUntilInspection - literally, how many days until the
// next real inspection client shows up (the same dayUntilInspection field
// InformantPartialWarningPatch.cs already reads). This is the game's real
// inspection-frequency source.
//
// FactionStatus.orderModifier is the natural, already-numeric knob for
// "security is cracking down" vs "security eased off" - its sign is
// consistent across all 10 real events: positive for every crackdown/
// checkpoint/lockdown/deployment/budget-increase event, negative only for
// ReducedPatrol and SecurityBudgetCut (the two
// "lenient" events). So this patch's Postfix on
// ComputeInspectionCooldownRange shifts the returned [min,max] range by a
// value derived from the active event's real orderModifier: a positive
// modifier shrinks the range (inspections become more frequent/imminent - a
// real swing in whether HandleInspectionClient actually spawns an inspection
// client that day), a negative one widens it (inspections become rarer).
// This is a genuine mechanical effect on an already-live system, not a
// cosmetic status effect layered on top.
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class WorldEventsDayTickPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(PlayerStore __instance)
    {
        WorldEventsState.Tick();
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientManager), "ComputeInspectionCooldownRange")]
public static class WorldEventsInspectionCadencePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ref int min, ref int max)
    {
        FactionStatus active = WorldEventsState.ActiveStatus;
        if (active == null)
        {
            return;
        }

        int shift = WorldEventsState.GetInspectionCadenceShift(active.orderModifier);
        if (shift == 0)
        {
            return;
        }

        int newMin = Math.Max(1, min - shift);
        int newMax = Math.Max(newMin + 1, max - shift);
        min = newMin;
        max = newMax;
    }
}

public static class WorldEventsState
{
    // All 10 real, confirmed FactionStatusList factory methods - called
    // directly so their real text/numbers are read from the actual compiled
    // cut content at runtime, never duplicated by hand.
    private static readonly Func<FactionStatus>[] AllEvents = new Func<FactionStatus>[]
    {
        FactionStatusList.MartialLaw,
        FactionStatusList.SecurityCrackdown,
        FactionStatusList.SecurityCheckpoint,
        FactionStatusList.SecurityBudgetCut,
        FactionStatusList.SecurityBudgetIncrease,
        FactionStatusList.ReducedPatrol,
        FactionStatusList.ExtraPatrol,
        FactionStatusList.SurveillanceUpgrade,
        FactionStatusList.EmergencyLockdown,
        FactionStatusList.TacticalDeployment,
    };

    private const int DailyStartChancePercent = 7;
    private const int MinCooldownDays = 5;
    private const int MaxCooldownDays = 9;
    private const int PermanentEventFallbackDurationDays = 10;
    private const int MaxInspectionCadenceShiftDays = 4;

    // Integration pass (RevivedLoreAndScrapPatch.cs hookup): index-aligned
    // with AllEvents above. true = this event's real, confirmed orderModifier
    // (listed in the table at the top of this file) is >= 0, i.e. it's one of
    // the harsh/crackdown-flavored events, same "harsh" classification
    // DialogueVariationHelper.DetermineMood already uses
    // (`orderModifier >= 0`). Hardcoded from the already-verified real values
    // instead of invoking every factory just to read one field off each -
    // MartialLaw(+5) SecurityCrackdown(+8) SecurityCheckpoint(+3)
    // SecurityBudgetCut(-3) SecurityBudgetIncrease(+3) ReducedPatrol(-2)
    // ExtraPatrol(+2) SurveillanceUpgrade(+2) EmergencyLockdown(+30)
    // TacticalDeployment(+5).
    private static readonly bool[] IsHarshByIndex =
    {
        true, true, true, false, true, false, true, true, true, true
    };

    // Seeded by RevivedLoreAndScrapPatch.cs when the player actually finds
    // "revived_intel_watch_1" (IntelUnusedHelper.InitWatchW1's real,
    // unused flavor text). That text
    // describes "The Neural Watch" as a violent extremist splinter faction of
    // the Neural Church that has "made attacks with goal to destabilize the
    // Subspace until people turn to their AI God" - i.e. real, finished,
    // already-shipped-as-dead-content lore about an active violent threat,
    // not a guess. That is a genuine, honest reason security would plausibly
    // tighten up station-wide for a while after this intel surfaces - this
    // only ever BIASES which of the 10 real events gets picked on the next
    // natural roll toward the harsh/crackdown-flavored half (never forces
    // one, never shortens the cooldown, never skips the DailyStartChancePercent
    // roll itself), same "nudge a weight, never a hard gate" principle every
    // other probabilistic system in this mod already follows.
    //
    // The other 9 intel notes were re-read the same way and genuinely don't
    // hold up for this: Pastel/Neural/Republic are corporate/religious/navy
    // lore with no live-system tie, and Republic R1/R2's own `content` field
    // is confirmed to literally still be the Pastel placeholder paragraph
    // ("pastel deserve its title of Megacorp...") - a real, shipped copy-paste
    // bug in the source, left exactly as written per this mod's own
    // "real existing text, not rewritten" rule elsewhere, but not something to
    // build a new mechanic on top of either. So only Watch gets this hookup.
    private const int HarshEventBiasDays = 14;
    private const double HarshEventBiasMultiplier = 2.5;
    // Counters and the running event live in the save (Aftermath state), so
    // loading mid-event keeps it running and cooldowns survive a restart.
    private static int _harshEventBiasDaysRemaining { get { return Aftermath.State.WorldEventBias; } set { Aftermath.State.WorldEventBias = value; } }

    public static void OnWatchIntelFound()
    {
        _harshEventBiasDaysRemaining = HarshEventBiasDays;
    }

    private static FactionStatus _active;
    private static string _activeId;

    public static FactionStatus ActiveStatus
    {
        get
        {
            string id = Aftermath.State.WorldEventId;
            if (id != _activeId)
            {
                _activeId = id;
                _active = null;
                if (!string.IsNullOrEmpty(id))
                {
                    foreach (Func<FactionStatus> make in AllEvents)
                    {
                        FactionStatus st = make();
                        if (st != null && st.identifier == id)
                        {
                            _active = st;
                            break;
                        }
                    }

                    if (_active == null)
                    {
                        Aftermath.State.WorldEventId = null;
                        _activeId = null;
                    }
                }
            }

            return _active;
        }
        private set
        {
            _active = value;
            _activeId = value != null ? value.identifier : null;
            Aftermath.State.WorldEventId = _activeId;
        }
    }

    private static int _daysRemaining { get { return Aftermath.State.WorldEventDays; } set { Aftermath.State.WorldEventDays = value; } }

    public static int DaysRemaining { get { return _daysRemaining; } }

    // Newspaper copy for the running event: the cut narrative where the game
    // wrote one, otherwise the event's own description.
    public static Headline CurrentHeadline()
    {
        FactionStatus status = ActiveStatus;
        if (status == null)
        {
            return null;
        }

        string body = null;
        if (status.identifier == "martial_law")
        {
            body = MartialLawNews();
        }
        else if (status.identifier == "security_budget_cut")
        {
            body = BudgetCutNews();
        }

        if (string.IsNullOrEmpty(body))
        {
            body = Desc(status);
        }

        int today = People.Today();
        return new Headline { Day = today, Until = today + Math.Max(0, _daysRemaining - 1), Title = Name(status), Key = status.identifier, Body = body, Countdown = true };
    }
    private static int _cooldownDaysRemaining { get { return Aftermath.State.WorldEventCooldown; } set { Aftermath.State.WorldEventCooldown = value; } }

    public static void Tick()
    {
        if (_harshEventBiasDaysRemaining > 0)
        {
            _harshEventBiasDaysRemaining--;
        }

        if (ActiveStatus != null)
        {
            _daysRemaining--;
            if (_daysRemaining <= 0)
            {
                EndActiveEvent();
            }

            return;
        }

        if (_cooldownDaysRemaining > 0)
        {
            _cooldownDaysRemaining--;
            return;
        }

        if (!RNG.Roll(DailyStartChancePercent))
        {
            return;
        }

        StartRandomEvent();
    }

    // orderModifier is the real, confirmed numeric field this is read from
    //.
    // Dividing by 3 keeps most events to a 1-2 day shift; nonzero modifiers
    // that would otherwise truncate to 0 (e.g. ReducedPatrol's -2, ExtraPatrol/
    // SurveillanceUpgrade's +2) still get a minimum 1-day shift in the right
    // direction, since every one of these 10 events is meant to be felt.
    public static int GetInspectionCadenceShift(int orderModifier)
    {
        if (orderModifier == 0)
        {
            return 0;
        }

        int shift = orderModifier / 3;
        if (shift == 0)
        {
            shift = Math.Sign(orderModifier);
        }

        if (shift > MaxInspectionCadenceShiftDays)
        {
            shift = MaxInspectionCadenceShiftDays;
        }
        else if (shift < -MaxInspectionCadenceShiftDays)
        {
            shift = -MaxInspectionCadenceShiftDays;
        }

        return shift;
    }

    // Debug: worldevent <identifier> starts that Security status now.
    public static string DebugStart(string id)
    {
        foreach (Func<FactionStatus> make in AllEvents)
        {
            FactionStatus status = make();
            if (status != null && status.identifier == id)
            {
                ActiveStatus = status;
                _daysRemaining = status.duration > 0 ? status.duration : PermanentEventFallbackDurationDays;
                Announce(BuildStartMessage(status), status.orderModifier >= 0);
                Headline h = CurrentHeadline();
                return h.Title + " | " + h.Body + "\n" + BuildStartMessage(status) + "\n" + BuildEndMessage(status);
            }
        }

        return "no status " + id;
    }

    private static void StartRandomEvent()
    {
        int index = _harshEventBiasDaysRemaining > 0 ? PickHarshBiasedIndex() : RNG.GetRandomIntExculsive(0, AllEvents.Length);
        FactionStatus status = AllEvents[index]();
        if (status == null)
        {
            return;
        }

        ActiveStatus = status;
        _daysRemaining = status.duration > 0 ? status.duration : PermanentEventFallbackDurationDays;

        Announce(BuildStartMessage(status), status.orderModifier >= 0);
    }

    // Hand-rolled weighted pick over plain ints rather than the real game's
    // RNG.GetOdd<T>(ValueTuple<T,int>[] options) - see
    // RevivedCustomersPatch.cs's BuildWeights/PickWeightedIndex for the full
    // reasoning (a confirmed, real mcs cross-assembly ValueTuple
    // type-identity quirk in this exact build, already documented in
    // RevivedLoreAndScrapPatch.cs, with no safe non-tuple overload to fall
    // back to for an arbitrary-T weighted pick). Same base-weight-10 /
    // cumulative-sum shape as that file, reused here rather than a third
    // variant.
    private static int PickHarshBiasedIndex()
    {
        const int baseWeight = 10;
        int[] weights = new int[AllEvents.Length];
        int total = 0;
        for (int i = 0; i < AllEvents.Length; i++)
        {
            double multiplier = IsHarshByIndex[i] ? HarshEventBiasMultiplier : 1.0;
            weights[i] = Math.Max(1, (int)Math.Round(baseWeight * multiplier));
            total += weights[i];
        }

        int roll = RNG.GetRandomInt(0, total - 1);
        int cumulative = 0;
        for (int i = 0; i < weights.Length; i++)
        {
            cumulative += weights[i];
            if (roll < cumulative)
            {
                return i;
            }
        }

        return weights.Length - 1;
    }

    private static void EndActiveEvent()
    {
        FactionStatus endedStatus = ActiveStatus;
        ActiveStatus = null;
        _cooldownDaysRemaining = RNG.GetRandomInt(MinCooldownDays, MaxCooldownDays);

        if (endedStatus == null)
        {
            return;
        }

        Announce(BuildEndMessage(endedStatus), false);
        News.Add(string.Format(Tr.T("{0} is over"), Name(endedStatus)), BuildEndMessage(endedStatus), 1);
    }

    // Layers in EventUnused's own real text
    // for the three events where it actually wrote one, on top of
    // FactionStatusList's own real description - both are genuine cut content,
    // neither is invented here.
    private static string BuildStartMessage(FactionStatus status)
    {
        string narrative = null;
        switch (status.identifier)
        {
            case "martial_law":
                narrative = MartialLawNews();
                break;
            case "security_budget_cut":
                narrative = BudgetCutNews();
                break;
        }

        string durationNote = status.duration > 0
            ? Tr.T(" (expected to last about ") + status.duration + Tr.T(" day(s).)")
            : Tr.T(" (no fixed end in sight.)");

        if (!string.IsNullOrEmpty(narrative))
        {
            return Name(status) + ": " + narrative + "\n" + Desc(status) + durationNote;
        }

        return Name(status) + ": " + Desc(status) + durationNote;
    }

    // Real "lifted" text only exists for martial_law (EventUnused.MartialLawLifted,
    //) - every other event genuinely has no cut
    // "ended" text to reuse, so a short new generic line is used for those, per
    // the task's own carve-out for exactly this case.
    private static string BuildEndMessage(FactionStatus status)
    {
        if (status.identifier == "martial_law")
        {
            return Tr.T("Martial law has been lifted and the station return back to normal");
        }

        return string.Format(Tr.T("{0} is over. Things on the station return to normal."), Name(status));
    }

    // The game's Security statuses and their news are written in English with
    // no translation keys, so the mod carries their text (1.0.80: the paper
    // said "Martial Law: ..." in English in every language). Thanks to Senpai.
    private static string Name(FactionStatus status)
    {
        switch (status.identifier)
        {
            case "martial_law": return Tr.T("Martial Law");
            case "security_crackdown": return Tr.T("Security Crackdown");
            case "security_checkpoint": return Tr.T("Security Checkpoint");
            case "security_budget_cut": return Tr.T("Security Budget Cut");
            case "security_budget_increase": return Tr.T("Security Budget Increase");
            case "reduced_patrol": return Tr.T("Reduced Patrol");
            case "extra_patrol": return Tr.T("Extra Patrol");
            case "surveillance_upgrade": return Tr.T("Surveillance Upgrade");
            case "emergency_lockdown": return Tr.T("Emergency Lockdown");
            case "tactical_deployment": return Tr.T("ERT Deployment");
            default: return status.displayName;
        }
    }

    private static string Desc(FactionStatus status)
    {
        switch (status.identifier)
        {
            case "martial_law": return Tr.T("Martial Law has been declared on the station, giving Security significantly more power by suspending individual rights and freedoms.");
            case "security_crackdown": return Tr.T("Security has launched a station-wide crackdown, increasing detentions and searches, but stretching resources thin.");
            case "security_checkpoint": return Tr.T("Security has set up checkpoints on the station, slowing down movement through key areas.");
            case "security_budget_cut": return Tr.T("Security is facing budget cuts, reducing their resource, which embolden criminal on the Station.");
            case "security_budget_increase": return Tr.T("Security has received a budget increase, causing some criminals to lay low.");
            case "reduced_patrol": return Tr.T("Security has reduced patrol coverage, leading to increased criminal activity and disorder.");
            case "extra_patrol": return Tr.T("Security has increased patrol coverage, discouraging criminal activity and improving order.");
            case "surveillance_upgrade": return Tr.T("New surveillance systems have been installed, improving security response times and reducing criminal activity.");
            case "emergency_lockdown": return Tr.T("An emergency lockdown has been initiated, cutting off movement and forcing order, at a heavy cost to resources.");
            case "tactical_deployment": return Tr.T("Security has deployed Emergency Response Teams, increasing security presence and maintaining order.");
            default: return status.description;
        }
    }

    private static string MartialLawNews()
    {
        return Tr.T("Martial law has been declared to reestablish order on the station. Businesses can expect less customer as resident must stay home except for essential activities. Security checkpoint will be established over every level.");
    }

    private static string BudgetCutNews()
    {
        return Tr.T("Significant budget cuts has been implemented on the station's security. These measures aims to improve the cost effectiveness. All schedules inspections has been pushed back. All actives investigation will be impacted by the budget cut.");
    }

    private static void Announce(string message, bool isHarsh)
    {
        StoreUIManager ui = StoreUIManager.Instance;
        if (ui != null)
        {
            ui.Notify(Notice.Shorten(message), "default");
        }

        PlayerStore player = PlayerStore.Instance;
        if (player != null)
        {
            // AddNightLog(string, string) takes a hex color - confirmed real
            // usage e.g. NightLog.AugLeftAlive() passing "cc7755"
            //. Reused here just to tint
            // harsher-security vs more-lenient entries differently in the log.
            player.AddNightLog(message, isHarsh ? "d9534f" : "5cb85c");
        }
    }
}
