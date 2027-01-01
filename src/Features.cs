using System;
using System.Collections.Generic;

// Per-feature switches in Mods → Probably Personal → settings.
//
// Each switch covers the patch classes of one self-contained feature; a
// feature that is off is simply not patched in (ModPatches.Apply asks here),
// so the game behaves as vanilla there. All on by default; a change takes
// effect after a restart, when the patches are applied.
public static class Features
{
    private sealed class Feature
    {
        public string Key;
        public string Section;
        public Func<string> Label;
        public Func<string> Tip;
        public string[] Classes;
        public ConfigEntry<bool> Entry;
        public bool Off;          // a switch that starts turned off
    }

    private const string Station = "Station and economy";
    private const string Customers = "Customers";
    private const string Violence = "Violence and Security";
    private const string Screen = "Interface";
    private const string Stories = "Character stories";

    private static string _section = Station;

    private static readonly List<Feature> All = new List<Feature>
    {
        // ---- Station and economy: the parts not about customers ----
        S(Station),
        F("tap_limit", () => Tr.T("Daily water from the tap"), () => Tr.T("The tap gives a few liters a day depending on the line's pressure, instead of unlimited water."),
            "FaucetLimitPatch", "FaucetTooltipPatch", "FaucetDayPatch", "FaucetTextPatch"),
        F("printed_bottles", () => Tr.T("Printed bottles aren't shabby"), () => Tr.T("Bottles from the Bottle Printer are ordinary bottles. Off: the game marks every printed bottle Shabby (-75%), which cuts the price of the water inside too."),
            "PrintedBottleShabbyPatch", "PrintedBottleRepairPatch", "PrintedBottleFeaturePatch", "PrintedBottleShutterPatch"),
        F("bottle_filament", () => Tr.T("Bottle Printer runs on filament"), () => Tr.T("The Bottle Printer needs filament: put 3D Printing Filament (48 units) or a Filament Spool in its Filament box. Each print uses 3, 6 or 13 units and draws only 1, 1 or 2 kJ, so a printed bottle costs about 70% of buying one. Power drawn through a Current Converter that nobody paid for is billed overnight. Off: it prints from power alone, as in the game."),
            "BottleFilamentPrintPatch", "BottleFilamentCanDrawPatch", "BottleFilamentPlasticPatch", "BottleFilamentSpoolPatch", "BottleFilamentTooltipPatch", "BottleFilamentBillPatch", "FilamentBoxWindowPatch", "FilamentBoxWirePatch"),
        F("more_events", () => Tr.T("More station events"), () => Tr.T("Four more events in the newspaper and calendar: security sweep, water rationing, payday at the docks and a corridor strike, each with its own effect."),
            "MoreEventsPaydayPatch"),
        F("station_news", () => Tr.T("Station news and Security mood"), () => Tr.T("Faction news (martial law, budget cuts, patrols) that changes how closely Security watches the shops."),
            "WorldEventsDayTickPatch", "WorldEventsInspectionCadencePatch"),
        F("food_supply", () => Tr.T("Food sellers when you run low"), () => Tr.T("A food seller is sent when nobody has offered food for a few days."),
            "FoodSupplyTradePatch", "FoodSupplyDayPatch", "FoodSupplyGeneratePatch", "FoodSupplyBarterPatch"),
        F("suppliers", () => Tr.T("Suppliers for your machines"), () => Tr.T("Owning a machine brings the trader who sells what it needs."),
            "FoodTraderUnlockPatch", "MedTraderUnlockPatch", "MaterialTraderUnlockPatch", "HouseholdTraderUnlockPatch", "LuxuryTraderUnlockPatch"),
        F("wholesale_all", () => Tr.T("Wholesale buys everything"), () => Tr.T("When a seller brings more than the counter holds, one press of the wholesale button buys all of it, as long as you can pay. What finds no room on your side or in your inventory stays on theirs, already yours. Off: one counter's worth per press, as in the game."),
            "WholesaleAllPatch", "WholesaleAllQuietPatch"),
        F("counter_room", () => Tr.T("Counter grows when full"), () => Tr.T("When a seller's goods don't fit on the front counter, it gets more room instead of losing the offer."),
            "CounterRoomIdPatch", "CounterRoomRescuePatch", "CounterRoomPageTurnPatch", "CounterRoomPagePurchasePatch", "CounterRoomShrinkPatch", "CounterRoomDayPatch"),
        F("rent_last", () => Tr.T("Rent collector comes last"), () => Tr.T("The landlord asking for rent is always the last customer of the day."),
            "RentLastPatch"),
        F("chem_batches", () => Tr.T("Bad chemistry batches come back to you"), () => Tr.T("A risky or impure batch you sold can bring complaints and a closer look from Security."),
            "ChemBatchConsequenceTradePatch", "ChemBatchRiskInspectionCadencePatch"),
        F("holiday", () => Tr.T("The holidays get talked about"), () => Tr.T("During the season customers talk about the holidays and notice your decorations, and what you gave to Santa's drive gets around: generous, a token, nothing, or goods with false labels passed off on the poor. Off: nobody mentions it."),
            "HolidayFinishedPatch"),
        F("shop_marks", () => Tr.T("Your shop shows what happened"), () => Tr.T("Vandals spray the wall in their colours until the store is cleaned, a shooting leaves blood on the counter for a day, and Security's notice hangs on the wall while they're building a case. Off: the store looks the same whatever happens."),
            "ShopMarksActivePatch"),
        F("seller_batches", () => Tr.T("Every cook has their own batches"), () => Tr.T("Who cooked the pills and powders a seller brings sets the odds for each batch: a sloppy cook gets a street-standard one about half the time, most cooks usually do, a careful one often does better, and anyone can have a bad batch. Off: every batch is street standard, as in the game."),
            "SellerBatchPatch"),
        F("chem_recipes", () => Tr.T("Street-Cut and Lab-Grade recipes"), () => Tr.T("The Chem Finisher gets two more recipes for each product: a cheap Street-Cut version that takes less and a Lab-Grade one that takes more and sells for more, 14 in all. Off: only the game's own recipes. Ones you already made stay."),
            "ChemRecipeEnsureNewGamePatch", "ChemRecipeEnsureBeginDayPatch", "ChemRecipeEnsureGameLoadedPatch"),

        // ---- Customers ----
        S(Customers),
        F("referrals", () => Tr.T("People send each other"), () => Tr.T("New people come at a pace instead of all at once, and many come because someone you know sent them. Win someone's trust, help them or keep your word and their family and friends turn up; wrong someone and their people stay away. How you treat whoever they sent gets back to them. Off: every new customer is a stranger until the faces run out.")),
        F("gossip", () => Tr.T("People talk about you"), () => Tr.T("Regulars and people with a grudge tell their family, friends and coworkers about you, and whoever believes them thinks better or worse of you before you've done a thing: they spend more or less, and are less or more likely to report you. Who trusts you won't turn on hearsay, and good dealings make bad talk wear off. Off: people only judge what you did.")),
        F("ask_around", () => Tr.T("Ask people around"), () => Tr.T("An Ask button beside the sale for anyone who knows you: what people are saying about you, whether they'd talk to someone for you, who has something to sell, what Security is up to. Off: no button."),
            "AskBuyingPatch", "AskSellingPatch", "AskRedrawPatch"),
        F("favours", () => Tr.T("Favours owed"), () => Tr.T("Someone you helped owes you one: ask, and they'll speak for you, tell Security you broke no order, or warn you before the next. Someone who did you a favour comes to collect: money, no service for a rival, or a lie to Security. Refuse and people hear you don't pay. Off: nobody keeps count.")),
        F("one_item", () => Tr.T("One-item buyers"), () => Tr.T("Some buyers only want one thing and leave once they have it."),
            "OneItemSellablePatch", "OneItemRefusalPatch", "OneItemBuyingPatch", "OneItemTradePatch", "OneItemDonePatch"),
        F("tabs", () => Tr.T("Credit for regulars"), () => Tr.T("Regulars who trust you can buy on a tab and pay it back later, or not."),
            "TabConfirmPatch", "TabDayPatch"),
        F("counterfeits", () => Tr.T("Fake goods and fake debts"), () => Tr.T("Sellers who sold you fakes owe you the difference and may come back to pay, refuse, or keep away."),
            "FakesNoticePatch", "FakesShrugPatch", "FakeOfferedPatch", "FakeBoughtPatch", "FakeReturnGeneratePatch", "FakeReturnDayPatch", "FakeExposedPatch", "FakeStreetPricePatch"),
        F("bargains", () => Tr.T("Bargaining remembered"), () => Tr.T("Squeezing customers on price, blackmail and threats change how they see you."),
            "BargainDiscountPatch", "BargainMarkupPatch", "BargainBuyingMarkupPatch", "BargainBuyingDiscountPatch", "BargainBlackmailPatch", "BargainThreatenPatch"),
        F("gifts", () => Tr.T("Gifts"), () => Tr.T("Give a customer something for free; they remember it."),
            "GiftButtonPatch", "GiftTradePatch", "GiftDayPatch"),
        F("naloxgone", () => Tr.T("Handed-out Naloxgone saves lives"), () => Tr.T("Naloxgone you hand out from the clinic volunteer can bring back someone who overdoses on what you sold, and whoever took it remembers you."),
            "NaloxgoneSoldPatch"),
        F("barter", () => Tr.T("Barter wishes"), () => Tr.T("Some customers would rather trade goods than pay, and bring the budget for it."),
            "BarterTradePatch", "BarterWishBudgetPatch"),
        F("feuds", () => Tr.T("Feuds between customers"), () => Tr.T("Serving one side of a feud is noticed by the other."),
            "FeudsTradePatch"),
        F("aug_upgrades", () => Tr.T("Upgrades against augs"), () => Tr.T("Three upgrades in Wild's network once the augs appear: Corridor ears (who you know has been taken), Aug hotline (Security comes faster and free) and Neighbourhood watch (regulars who trust you push the augs back each night). Off: they're hidden, as in the game.")),
        F("augs", () => Tr.T("Augs take people over"), () => Tr.T("During the aug phase, people you know can be taken over; the face is theirs, the voice isn't."),
            "InfectionLeftAlivePatch", "AugShakePatch", "MorgueVerdictPatch", "MorgueChargePatch"),
        F("wanted", () => Tr.T("Deeper wanted posters"), () => Tr.T("Wanted people have contacts, tip-offs and their own way of being caught."),
            "LafleurArrestDialoguePatch", "JuanArrestDialoguePatch", "WantedDepthCapturePatch", "WantedDepthSchedulePatch"),
        F("newspaper", () => Tr.T("Your deeds in the newspaper"), () => Tr.T("What you do at the counter makes the news, and the corridor reads it."),
            "NewsPaperHeadlinesPatch", "NewsPaperOverflowPatch", "NewsPaperOverflowListPatch"),

        // ---- Character stories: the ones the mod rewrites or extends ----
        S(Stories),
        F("story_billy", () => Tr.T("Billy's story"), () => Tr.T("Billy, the old pipe-fitter the game left unfinished, with his whole story: hungry, the reference, a Security job or the vents, the Medbay meds, his daughter. Off: he never comes, as in the game."),
            "BillyPatch", "BillyGivesOnlyFoodPatch", "BillyJobPatch", "BillyBonusPatch", "BillyOfficerPatch", "BillyTradePatch", "BillyNativePatch"),
        F("story_cheng", () => Tr.T("Grandpa Cheng's story"), () => Tr.T("Grandpa Cheng's story, which the game has written but never sends: his last food for the food bank, Sawyer's verdict, his regulars. Off: he never comes, as in the game."),
            "ChengIntroPatch", "ChengIllPatch", "ChengWildPatch", "ChengTradePatch"),
        F("story_blackmailer", () => Tr.T("The Blackmailer's story"), () => Tr.T("The Blackmailer from the Questionable Past start is a person: you can ask for two more days, buy your file, learn who she is from an informant and use it, or shoot her (her dead man's switch may be real). Her brother comes by after. Off: pay or refuse, as in the game."),
            "BlackmailerVisitPatch", "BlackmailerIntroPatch", "BlackmailerShotPatch", "BlackmailerCapturePatch"),
        F("story_mercer", () => Tr.T("Sergeant Mercer (the off-duty officer)"), () => Tr.T("The off-duty officer who buys snacks and beer is one man, Sgt. Dale Mercer, with his own lines, his fall and his visit from the docks. Off: an unnamed officer, as in the game."),
            "NightShiftSargePatch"),
        F("story_leroy", () => Tr.T("Leroy, the fake inspector"), () => Tr.T("Leroy is Mercer's son: lines at his arrest, and his return from holding to ask you for a reference. Off: the game's one-time impostor."),
            "NightShiftLeroyPatch"),
        F("story_serpico", () => Tr.T("Serpico's evidence changes the station"), () => Tr.T("Where Serpico's evidence goes has lasting effects: a task force, a Lower Levels sweep, or the Black Market holding Security's leash. Off: his ending is as in the game."),
            "NightShiftSerpicoEndPatch"),
        F("power_bill", () => Tr.T("Current Converter power on credit"), () => Tr.T("Short on cash, a Current Converter still runs: what it draws goes on the power bill, paid overnight. A bill you can't pay stays owed and the converter is cut off until a night when it's paid. Off: no cash, no power, as in the game."),
            "PowerBillCanPatch", "PowerBillSupplyPatch"),
        F("caught_lying", () => Tr.T("Caught lies are personal"), () => Tr.T("A regular who catches a false label (water purity, rust, freshness, a scam on the item) trusts you less and remembers it, instead of the whole faction losing reputation. Caught twice, or by someone sharp or already angry, they hold a grudge and tell people: then the faction loses what the game would take. Off: the faction loses it every time."),
            "CaughtLyingLabelPatch", "CaughtLyingExposePatch", "CaughtLyingRepPatch"),
        F("run_epilogue", () => Tr.T("People page in the run summary"), () => Tr.T("When a run ends, the game's run summary gets a People tab: who trusted you, who still holds a grudge, who you killed (and which were augs), who went to holding on your word, and the taken still out there. Off: the game's summary only."),
            "RunEpilogueCapturePatch", "RunEpiloguePatch"),
        F("georgio_friend", () => Tr.T("Georgio helps a friend"), () => Tr.T("When Georgio brings Serpico's letter and he trusts you (a regular who trusts you), you can ask him to feed Serpico as a friend instead of paying or calling in a Lower Levels favour. It costs some of his trust."),
            "GeorgioFavorPatch"),
        F("story_nellis", () => Tr.T("Nellis remembers Billy"), () => Tr.T("Chief Engineer Nellis adds a line about Billy, his old pipe-fitter, to his visits."),
            "NellisBillyPatch"),
        F("story_ties", () => Tr.T("Story characters know each other"), () => Tr.T("Story characters are tied the way the game's lines say (Cheng and Sawyer, Wild and Caulson...), plus the mod's own (Mercer and Leroy, Billy's daughter, Eleanor's mother, Revolution comrades). Off: only the random ties everyone gets."),
            "CastTiesMarker"),

        // ---- Violence and Security ----
        S(Violence),
        F("bulletins", () => Tr.T("Security bulletins"), () => Tr.T("When something happens on the station, Security may post an order for one to three days: no weapons except to Security, test all water, rationing, and so on. Keep it and they think better of you; break it and the people it shuts out pay extra and trust you more, but it may get back to Security. How much warning you get and what a breach costs depend on your standing. Off: no bulletins."),
            "BulletinSellPatch", "BulletinBuyPatch", "BulletinDayPatch"),
        F("order_visits", () => Tr.T("Visits about Security's orders"), () => Tr.T("While an order is up, an officer may ask for your word on it (or sell you an exception), and someone from the corridor may ask you to sign against it. Off: orders come only as a slip.")),
        F("order_events", () => Tr.T("Security's orders set off events"), () => Tr.T("When an order ends it leaves something behind: an event in the newspaper and calendar that moves prices, better or worse depending on whether the order held. Breaking it makes the worse one likelier. That event can bring on the next order. Off: orders end without one.")),
        F("citations", () => Tr.T("Security citations"), () => Tr.T("Each night something went on your Security file, a citation slip lists it crime by crime. Three or more offences in a day and Security fines you a fifth of it (25 to 200 credits) from the till, and the same amount comes off your file. Off: the file fills silently, as in the game."),
            "CitationsCrimePatch", "CitationsDayPatch"),
        F("witnesses", () => Tr.T("Crimes have witnesses; Wild's fixer works on them"), () => Tr.T("Shoot a person at the counter and the next customer sees the body; a buyer who reports your contraband is a witness too. Wild's fixer clears what nobody saw as in the game, but what a witness saw stays until the witness is dealt with: each night it leans on one witness per tier, who may withdraw their statements (most of those crimes come off) or refuse and report the threat. Off: the game's fixer."),
            "WitnessFixerPatch", "WitnessArrivePatch", "WitnessKillPatch"),
        F("sell_out", () => Tr.T("People you broke the law with can give you up"), () => Tr.T("Sell someone contraband, buy contraband or stolen goods from them, or hold them at gunpoint, and if they end up in Security holding they're questioned. A grudge or no reason to protect you and they'll likely give your name; a regular who trusts you rarely does, a loyal one almost never. What they tell goes on your Security file."),
            "SellOutMarker"),
        F("break_in", () => Tr.T("Find out who broke in"), () => Tr.T("The morning after a burglary, a corridor fixer offers to find a witness for 50 credits. Ask the witness, pay them or put the shotgun on them for a name; then, when the thief comes in, ask for your things back, threaten Security, take it at gunpoint or let it go."),
            "BreakInStealPatch"),
        F("aug_report", () => Tr.T("Security comes for augs"), () => Tr.T("Calling Security on an aug works: they usually catch it (aug presence drops by half of a kill, no bounty, and a 40 credit call-out fee) and sometimes it gets away first. The shotgun is still better. The mentor's warning says so. Off: as in the game, the aug always gets away."),
            "AugReportPatch", "AugReportLeftPatch", "AugReportScenePatch", "AugReportMentorPatch"),
        F("morgue_hold", () => Tr.T("Security waits for the morgue"), () => Tr.T("While an autopsy is pending, that killing's charge doesn't speed up the investigation, and no sentence officer comes until the morgue has reported. Shooting a hidden aug can't end the run before the autopsy clears you. A cleared kill also comes off the record Security weighs before taking the shotgun. Off: as in the game."),
            "MorgueHoldNightPatch", "MorgueHoldOfficerPatch"),
        F("holdups", () => Tr.T("Hold-ups at gunpoint"), () => Tr.T("Raising the shotgun opens a menu: rob them, make them pay what they owe, or let them go, with consequences. Off: the game's own holster/shoot."),
            "GunpointRaisePatch", "GunpointReactionPatch", "GunpointHolsterPatch", "GunpointOncePatchCanPickup", "GunpointNoBackOutPatch", "GunpointChoiceClickPatch", "GunpointCrimeNamePatch", "RobbedAugBountyPatch", "RobbedAugCashPatch", "RobbedAugSlipPatch", "DebtThreatenPatch"),
        F("shootings", () => Tr.T("Shooting someone has consequences"), () => Tr.T("Family, friends and factions react to a shooting at your counter, and survivors remember."),
            "ViolenceConsequencesShootPatch", "ViolenceConsequencesSurvivorPatch", "ViolenceHeatInspectionCadencePatch", "LotteryRepShootablePatch"),
        F("confiscation", () => Tr.T("Security takes your shotgun"), () => Tr.T("After a shooting, Security may confiscate the shotgun for a few days."),
            "ConfiscationShootoutPatch", "ConfiscationHoldPatch", "ConfiscationDayPatch"),
        F("fear", () => Tr.T("Fear keeps customers away"), () => Tr.T("Shootings and robberies at your counter scare customers off for a while."),
            "FearAttractivenessPatch", "FearMeterPatch"),
        F("contraband_reports", () => Tr.T("Contraband goes on file only if reported"), () => Tr.T("Selling contraband is booked by Security only when the buyer reports you, once they've walked out alive. Augs never report. Off: every sale is booked on the spot, as in the game."),
            "ReportSalePatch", "ReportLeftPatch", "ReportShotPatch", "ReportArrestPatch"),
        F("inspections", () => Tr.T("Inspections come sooner after trouble"), () => Tr.T("Shootings, reports and bad batches bring the next Security inspection forward."),
            "AftermathInspectionCadencePatch"),
        F("clerk", () => Tr.T("Permit clerk can be bribed"), () => Tr.T("The permit clerk has a price, and a memory."),
            "ClerkPermitDressPatch", "ClerkBoardDressPatch", "ClerkBribePatch", "ClerkGreedPatch", "ClerkPermitPricePatch"),
        F("board_patience", () => Tr.T("The Appraiser Board stops waiting"), () => Tr.T("Each time you ask the Board to come back later, the fee goes up 25%. The third time, they stop asking. Off: they come back every week, as in the game."),
            "BoardPatienceDialoguePatch", "BoardPatienceQueuePatch", "BoardPatiencePromoLaterPatch", "BoardPatiencePromotedPatch", "BoardPatienceJoinFeePatch", "BoardPatiencePromoFeePatch"),

        // ---- Interface ----
        S(Screen),
        Off(F("buyers_first", () => Tr.T("Buyers first in the line"), () => Tr.T("Each morning, customers who come to buy go ahead of the ones who come to sell, as you might expect. Story visits, Security, the landlord and anyone the game schedules keep their place. Off (the default): the game's own order, where event sellers and scheduled visits often come first."),
            "BuyersFirstMarker")),
        F("hide_mod_tag", () => Tr.T("No \"From: Probably Personal\" in the dialogue log"), () => Tr.T("The people the mod sends are the station's own, so the dialogue log doesn't label them. Customers other mods add keep their label. Off: the game's label, if its own option is on."),
            "ModSourceTagPatch"),
        F("exchange_warning", () => Tr.T("Warn when the Underground Exchange won't trade"), () => Tr.T("While the Black Market distrusts you (standing below -40) the exchange ignores your trash and the janitor throws it out. You're told when the shutter closes, while there's still time to take it back, and in the morning report."),
            "ExchangeWarningPatch"),
        F("trade_rows", () => Tr.T("Price changes on every trade row"), () => Tr.T("Each item in the trade list shows what changes its price, not only the one you open."),
            "TradeRowPatch"),
        F("reading_time", () => Tr.T("Time to read what people say"), () => Tr.T("With the typewriter effect off, a line stays up for as long as it takes to read, at your dialogue speed, and the last thing a customer says isn't taken away when the trade opens. Click to move on sooner. Off: every line gets the same few seconds and the last one about one, as in the game."),
            "ReadingTimeCounterPatch", "ReadingTimePhonePatch", "ReadingTimePausePatch", "ReadingTimeEndPatch", "ReadingTimeHidePatch", "ReadingTimeFinishPatch", "ReadingTimeClickPatch", "ReadingTimeLeavePatch"),
        F("line_repeats", () => Tr.T("No repeated lines back to back"), () => Tr.T("Two visitors in a row never open with the same line from the game's pools."),
            "LineRepeatPatch"),
        F("night_report", () => Tr.T("Readable morning report"), () => Tr.T("Morning report lines wrap at a readable size, and repeated lines are merged."),
            "NightReportPatch"),
        F("early_warning", () => Tr.T("Warning before you go broke"), () => Tr.T("The morning report warns a few days before rent or debts would end the run."),
            "EarlyGameOverWarningPatch"),
    };

    private static Feature S(string section)
    {
        _section = section;
        return null;
    }

    private static Feature Off(Feature f)
    {
        f.Off = true;
        return f;
    }

    private static Feature F(string key, Func<string> label, Func<string> tip, params string[] classes)
    {
        return new Feature { Key = key, Section = _section, Label = label, Tip = tip, Classes = classes };
    }

    private static readonly Dictionary<string, Feature> ByClass = new Dictionary<string, Feature>();
    private static bool _defined;

    static Features()
    {
        All.RemoveAll(f => f == null);
    }

    // One switch for everything that isn't about customers (Workshop request:
    // "the people, without the water limits and the rest").
    private static ConfigEntry<bool> _station;

    // Strength sliders (live, no restart): percent of the mod's own value.
    private static ConfigEntry<string> _tapPct, _reportPct, _fearPct, _oneItemPct, _ordersPct, _peoplePct;

    public static int TapPercent { get { return Pct(_tapPct); } }
    public static int ReportPercent { get { return Pct(_reportPct); } }
    public static int FearPercent { get { return Pct(_fearPct); } }
    public static int OneItemPercent { get { return Pct(_oneItemPct); } }
    public static int OrdersPercent { get { return Pct(_ordersPct); } }
    public static int NewPeoplePercent { get { return Pct(_peoplePct); } }

    // Dropdowns of percentages: the game's slider doesn't show its value.
    private static int Pct(ConfigEntry<string> e)
    {
        int v;
        return e != null && e.Value != null && int.TryParse(e.Value.TrimEnd('%'), out v) ? Math.Max(0, v) : 100;
    }

    private static string[] Steps(params int[] pcts)
    {
        return Array.ConvertAll(pcts, x => x + "%");
    }

    public static void Define()
    {
        if (_defined)
        {
            return;
        }

        _defined = true;
        ModConfig cfg = ModConfig.For(Wild.ModId);
        string restart = " ";
        string section = null;
        foreach (Feature f in All)
        {
            Feature feature = f;
            if (feature.Section != section)
            {
                section = feature.Section;
                Master(cfg, section);
            }

            ModSafety.Try("Features.Define " + f.Key, () =>
            {
                feature.Entry = cfg.Define("feature_" + feature.Key, !feature.Off, feature.Section, feature.Label, () => feature.Tip() + restart + Tr.T("Takes effect after a restart."), true);
            });

            Slider(cfg, feature);
            foreach (string c in f.Classes)
            {
                ByClass[c] = f;
            }
        }
    }

    // The station section starts with one switch for all of it.
    private static void Master(ModConfig cfg, string section)
    {
        if (section != Station)
        {
            return;
        }

        ModSafety.Try("Features.Master", () =>
        {
            _station = cfg.Define("group_station", true, section, () => Tr.T("All station and economy changes"),
                () => Tr.T("Off: the mod only changes customers and the people you deal with. The tap, the counter, suppliers, events and prices play as in the game. Takes effect after a restart."), true);
        });
    }

    // A strength setting right under the feature it tunes.
    private static void Slider(ModConfig cfg, Feature f)
    {
        ModSafety.Try("Features.Slider " + f.Key, () =>
        {
            switch (f.Key)
            {
                case "tap_limit":
                    _tapPct = cfg.Define("tap_pct", "100%", f.Section, () => Tr.T("Tap water per day"), Steps(25, 50, 75, 100, 150, 200, 300, 400),
                        () => Tr.T("How much of the daily tap allowance you get: 100 is the mod's 2-7 liters (6-11 on rustwater), 200 doubles it."));
                    break;
                case "one_item":
                    _oneItemPct = cfg.Define("one_item_pct", "100%", f.Section, () => Tr.T("How often buyers want one item"), Steps(0, 25, 50, 75, 100, 150, 200, 300),
                        () => Tr.T("How often a buyer only wants one thing: 100 is the mod's 15% (30% for broke customers), 0 never."));
                    break;
                case "contraband_reports":
                    _reportPct = cfg.Define("report_pct", "100%", f.Section, () => Tr.T("How often buyers report contraband"), Steps(0, 25, 50, 75, 100, 150, 200),
                        () => Tr.T("How likely buyers are to report contraband you sold them: 100 is the mod's odds, 0 nobody talks, 200 twice as likely."));
                    break;
                case "bulletins":
                    _ordersPct = cfg.Define("orders_pct", "100%", f.Section, () => Tr.T("How often Security posts orders"), Steps(0, 25, 50, 100, 200, 400),
                        () => Tr.T("How long Security waits after an order before it answers to something new: 100 is 2 to 5 days, 50 twice that, 400 about one. 0 stops the orders right away, without a restart."));
                    break;
                case "referrals":
                    _peoplePct = cfg.Define("new_people_pct", "100%", f.Section, () => Tr.T("How fast you meet new people"), Steps(25, 50, 75, 100, 150, 200, 400),
                        () => Tr.T("The station has about 130 faces to meet. 100 is a crowd in the first 10 days, then about one new person a day; 50 makes them last twice as long."));
                    break;
                case "fear":
                    _fearPct = cfg.Define("fear_pct", "100%", f.Section, () => Tr.T("Fear strength"), Steps(0, 25, 50, 75, 100, 150, 200),
                        () => Tr.T("How strongly shootings and robberies scare customers off: 100 is the mod's, 0 none."));
                    break;
            }
        });
    }

    private static bool StationOn
    {
        get { return _station == null || _station.Value; }
    }

    private static bool IsOn(Feature f)
    {
        return f == null || ((f.Entry == null ? !f.Off : f.Entry.Value) && (f.Section != Station || StationOn));
    }

    public static bool Enabled(string key)
    {
        return IsOn(All.Find(x => x.Key == key));
    }

    // False when the class belongs to a feature switched off.
    public static bool On(string patchClass)
    {
        Feature f;
        return !ByClass.TryGetValue(patchClass, out f) || IsOn(f);
    }

    public static string Off()
    {
        var off = new List<string>();
        foreach (Feature f in All)
        {
            if (!IsOn(f))
            {
                off.Add(f.Key);
            }
        }

        return string.Join(", ", off.ToArray());
    }
}

// The settings window shows each section's name as given when the entries
// were defined, before the mod's language is known, so they stayed in
// English (1.0.79). Translate them each time the window opens.
[HarmonyLib.HarmonyPatch(typeof(ModConfigWindow), "Open")]
public static class FeatureSectionNamesPatch
{
    private static readonly Dictionary<ConfigEntry, string> English = new Dictionary<ConfigEntry, string>();

    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(LoadedMod mod)
    {
        ModSafety.Try("FeatureSectionNames", () =>
        {
            if (mod == null || mod.Manifest == null || mod.Manifest.ID != Wild.ModId)
            {
                return;
            }

            ModConfig cfg = ModConfig.For(Wild.ModId);
            System.Reflection.PropertyInfo prop = HarmonyLib.AccessTools.Property(typeof(ConfigEntry), "Section");
            if (cfg == null || prop == null)
            {
                return;
            }

            foreach (ConfigEntry e in cfg.Entries)
            {
                string en;
                if (!English.TryGetValue(e, out en))
                {
                    en = e.Section;
                    English[e] = en;
                }

                prop.SetValue(e, Label(en), null);
            }
        });
    }

    private static string Label(string en)
    {
        switch (en)
        {
            case "Station and economy": return Tr.T("Station and economy");
            case "Customers": return Tr.T("Customers");
            case "Violence and Security": return Tr.T("Violence and Security");
            case "Interface": return Tr.T("Interface");
            case "Character stories": return Tr.T("Character stories");
            case "Faces": return Tr.T("Faces");
            default: return en;
        }
    }
}
