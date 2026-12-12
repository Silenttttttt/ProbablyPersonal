using HarmonyLib;

// Feature 3: Early game-over warning.
//
// PlayerStore.ExecuteGameOver(string ending) (
// public instance, default arg "rent") is the real game-over entry point.
// ExecuteGameOver is reached from several
// places (reactor explosion, aug presence, sentinel overdose, and - via
// dialogue callbacks like <>c.<CreateLandlordClient>b__64_13/b__64_8 and
// <>c.<CreateLoanSharkCollect>b__71_12/b__71_7 - unpaid rent/loan escalations
// reached only once a landlord/loan-shark NPC actually confronts the player).
//
// PlayerStore has real, actively-ticked threshold fields for this: dayUntilRent
// (decremented once per day in PlayerStore.BeginDay(),
// 440601) together with rentValue/temporaryRent, and PlayerStore.CanPayRent()
// (public instance bool) which checks
// playerCash >= rentValue + temporaryRent. There is a separate, newer debt
// system too (isPayingMortgage/mortgageWeekLeft/mortgageWeeklyPayment) used by
// AdvCalendarUIManager, and a legacy dayUntilLoan field that
// is written once at setup and never actually decremented/ticked anywhere else
// in this build - i.e. it isn't live, so it's not used as a trigger here.
//
// Today, a player only ever finds out they're in trouble via the on-screen
// calendar countdown text (AdvCalendarUIManager) or when the landlord/loan
// shark actually shows up and the dialogue decides there's no money - there is
// no proactive heads-up. This patch adds one: once dayUntilRent is down to the
// last couple of days AND the player currently can't cover rent, it fires a
// one-time-per-day warning through the game's own existing notification call,
// StoreUIManager.Notify(string message, string style) (public instance,
// already used elsewhere in the game - e.g. ContrabandHelper.StartInspection
// calls
// StoreUIManager.Instance.Notify(LocHelper.GetLocalizedMechanic("mech_inspection_luck_saved"), "default")
// when the player's luck saves an inspection).
// Harm-reduction pass: body wrapped with ModSafety.Try (see ModSafeExec.cs)
// so a bug in this mod's warning logic can never propagate back into
// PlayerStore.BeginDay() itself.
//
// Deepening pass: this now ALSO covers the separate, confirmed-live mortgage
// system, not just rent. Key finding, confirmed directly in the IL (not
// guessed): `dayUntilRent` is not rent-exclusive - it is PlayerStore's one
// shared "days until the next weekly financial obligation" countdown, reused
// for whichever track is currently active:
//   - PlayerStore.OnRentPaid() resets it to 7 on
//     every rent payment.
//   - PlayerStore.PayWeeklyMortgage() resets the
//     SAME field to 7 on every weekly mortgage payment.
//   - PlayerStore.BeginDay() decrements it by 1
//     once per day, unconditionally, regardless of which track is active.
//   - PlayerStore.IsPayingRent() is literally
//     `return !isPayingMortgage && !IsPropertyPaid;` - i.e. rent and mortgage
//     are mutually exclusive tracks (taking a mortgage ends the rent cycle;
//     paying off the mortgage, PlayerStore.OnMortgagePaidOff(), ends it
//     without reverting to rent).
// So the exact same dayUntilRent/WarningDaysThreshold check below already
// means the right thing for the mortgage track too - only the affordability
// test and the wording need to branch.
//
// Real mortgage affordability check: there is no dedicated
// CanPayMortgage()-style method on PlayerStore the way CanPayRent() exists
// for rent (confirmed absent) - but the real, live check the game itself uses
// to gate its own loan-shark "can I pay?" dialogue choice is right there in
// <>c.<CreateLoanSharkCollect>b__71_2:
// `playerCash >= mortgageWeeklyPayment`. That inline predicate is reused here
// directly instead of guessing at a method that doesn't exist. (PayWeeklyMortgage
// itself does not check affordability at all -
// shows it unconditionally subtracts mortgageWeeklyPayment from playerCash,
// which CAN go negative; the affordability gate lives entirely in the
// loan-shark dialogue layer that decides whether to call it versus calling
// PlayerStore.ExecuteGameOver("buyout_mortgage") instead, confirmed at
// <>c.<CreateLoanSharkCollect>b__71_7,i.e.
// missing a mortgage payment really is a distinct, real game-over path, same
// category of consequence as missing rent.)
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class EarlyGameOverWarningPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    private const int WarningDaysThreshold = 2;
    private static int _lastWarnedDayCounter = -1;

    private static string Days(int n)
    {
        return n == 1 ? Tr.T("1 day") : n + Tr.T(" days");
    }

    public static void Postfix(PlayerStore __instance)
    {
        ModSafety.Try("EarlyGameOverWarningPatch.Postfix", () => RunPostfix(__instance));
    }

    private static void RunPostfix(PlayerStore __instance)
    {
        if (__instance == null)
        {
            return;
        }

        if (__instance.dayUntilRent < 0 || __instance.dayUntilRent > WarningDaysThreshold)
        {
            return;
        }

        string message;
        if (__instance.isPayingMortgage)
        {
            if (__instance.playerCash >= __instance.mortgageWeeklyPayment)
            {
                return;
            }

            message = __instance.dayUntilRent <= 0
                ? Tr.T("The mortgage payment is due TODAY and you can't cover it yet. The loan shark doesn't take missed payments well.")
                : Tr.T("The mortgage payment is due in ") + Days(__instance.dayUntilRent) + Tr.T(" and you can't cover it yet. Missing it risks losing the shop.");
        }
        else
        {
            if (__instance.CanPayRent())
            {
                return;
            }

            message = __instance.dayUntilRent <= 0
                ? Tr.T("Rent is due TODAY and you can't cover it yet. Missing it risks losing the shop.")
                : Tr.T("Rent is due in ") + Days(__instance.dayUntilRent) + Tr.T(" and you can't cover it yet. Missing it risks losing the shop.");
        }

        StoreStation station = StoreStation.Instance;
        int today = station != null ? station.dayCounter : -1;
        if (today == _lastWarnedDayCounter)
        {
            return;
        }

        _lastWarnedDayCounter = today;

        StoreUIManager ui = StoreUIManager.Instance;
        if (ui == null)
        {
            return;
        }

        ui.Notify(message, "default");
    }
}
