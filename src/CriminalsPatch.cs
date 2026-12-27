using System;
using System.Collections.Generic;

// Street standing: how the underworld sees you.
//
// Thieves, the black market and wanted people talk to each other. Buying from
// them, buying stolen goods and selling to criminal buyers makes you a fence
// (+, at most 3 a day). Calling Security on people makes you a rat (-4, or -12
// when it's one of theirs); turning in a wanted fugitive alive costs -15,
// shooting one -6, shooting a thief -5. It drifts back toward neutral by 1
// every other day.
//
//   fence (30+)   thieves give you a friends' price (10% off what they sell),
//                 criminal buyers bring 25% more money, and they say so
//   rat (-30-)    thieves charge you a risk premium (10% more), criminal
//                 buyers bring 20% less, and they say what they think of you
//   rat (-40-)    4 in 10 thieves and criminal buyers stay away
//   rat (-50-)    some nights someone makes a point at your shutter
//
// Wanted fugitives also arrive with a crew from their faction: arrest one and
// the crew holds it against you (the same reactions as anyone's kin).
public static class Street
{
    private static readonly Random Rng = ModRandom.New();

    private static readonly HashSet<string> CriminalIds = new HashSet<string>
    {
        "thief", "pettyThief", "foodThief", "criminalBuyerThief"
    };

    public static int Cred
    {
        get { return Aftermath.State.StreetCred; }
    }

    public static bool IsCriminal(StoreClient c)
    {
        return c != null && !c.isSecurity && !c.isSentenceOfficer
            && (c.clientFaction == "FACTION_BLACK_MARKET"
                || (c.identifier != null && (CriminalIds.Contains(c.identifier) || c.identifier.StartsWith("thief", StringComparison.Ordinal)))
                || !string.IsNullOrEmpty(c.wantedPosterId));
    }

    private static int Band(int cred)
    {
        return cred >= 50 ? 2 : cred >= 30 ? 1 : cred <= -50 ? -2 : cred <= -30 ? -1 : 0;
    }

    private static void Change(int delta)
    {
        AftermathState s = Aftermath.State;
        s.StreetCred = Math.Max(-100, Math.Min(100, s.StreetCred + delta));
        int band = Band(s.StreetCred);
        if (band == s.StreetBand)
        {
            return;
        }

        bool worse = band < s.StreetBand;
        s.StreetBand = band;
        switch (band)
        {
            case 2:
                Notice.Post(Tr.T("The street calls you a fence."), Tr.T("Thieves and the black market trust you now: friends' prices from thieves, deeper pockets from criminal buyers."), Notice.Good);
                break;
            case 1:
                if (!worse)
                {
                    Notice.Post(Tr.T("Thieves are starting to trust you."), Tr.T("You buy what they bring and you don't call Security. Thieves give you a friends' price; criminal buyers bring more money."), Notice.Good);
                }

                break;
            case 0:
                Notice.Log(worse ? Tr.T("Thieves don't count you as a friend any more.") : Tr.T("The street has stopped calling you a rat. Mostly."), Notice.Neutral);
                break;
            case -1:
                if (worse)
                {
                    Notice.Post(Tr.T("Word on the street: you're a rat."), Tr.T("You've been calling Security on people. Thieves charge you a risk premium, criminal buyers bring less, and some of them say so to your face."), Notice.Bad);
                }

                break;
            case -2:
                Notice.Post(Tr.T("The whole corridor knows you talk to Security."), Tr.T("Many thieves and criminal buyers stay away, and some nights someone makes a point at your shutter."), Notice.Bad);
                break;
        }

        ModSafety.Try("Teach.street", () => FieldManualHelper.Teach("street", Tr.T("The underworld is watching how you treat it.")));
    }

    // ----- what changes it ------------------------------------------------

    public static void OnTrade(StoreClient c, bool playerSold, GameItem item)
    {
        if (c == null || c == Gift.GiftTo)
        {
            return;
        }

        bool fence = IsCriminal(c) || (!playerSold && item != null && StolenHelper.IsStolenItem(item));
        if (!fence)
        {
            return;
        }

        AftermathState s = Aftermath.State;
        int today = People.Today();
        if (s.StreetGainDay != today)
        {
            s.StreetGainDay = today;
            s.StreetGainToday = 0;
        }

        if (s.StreetGainToday >= 3)
        {
            return;
        }

        s.StreetGainToday++;
        Change(1);
    }

    public static void OnReported(StoreClient c)
    {
        // A wanted fugitive counts when Security takes them (OnWantedCaptured).
        if (c == null || c.isAug || !string.IsNullOrEmpty(c.wantedPosterId))
        {
            return;
        }

        Change(IsCriminal(c) || c.IsSellingStolen() || c.IsSellingContraband() ? -12 : -4);
    }

    // You gave Security a name, or told them who was signing what.
    public static void Named()
    {
        Change(-8);
    }

    // Vanilla calls this for both an arrest and a shootout.
    public static void OnWantedCaptured(StoreClient c, bool shot)
    {
        if (c == null || string.IsNullOrEmpty(c.wantedPosterId))
        {
            return;
        }

        Change(shot ? -6 : -15);
        if (shot)
        {
            return; // People.OnShot handles a killing, crew included.
        }

        // Taken in, a fugitive in disguise is known by their real name.
        Person p = People.Of(c);
        if (p != null && !string.IsNullOrEmpty(c.realName) && c.realName != c.displayName)
        {
            p.Name = c.realName;
        }

        string name = p != null ? p.Name : (string.IsNullOrEmpty(c.realName) ? c.displayName : c.realName);
        News.Add(Tr.T("Fugitive turned in at shop counter"), name + Tr.T(" was handed to Security at a Lower Levels shop yesterday. ") + (Cred <= -30 ? Tr.T("It is not the first time that shop has helped Security, people say.") : Tr.T("Thieves in the corridor are said to be asking who tipped the shopkeeper off.")), 3);
        if (p != null)
        {
            Kin.OnFate(p, "arrested");
        }
    }

    // Blackmailing a wanted fugitive: the street hears you shake down one of theirs.
    public static void OnShakedown()
    {
        Change(-6);
    }

    public static void OnShot(StoreClient c)
    {
        if (IsCriminal(c) && string.IsNullOrEmpty(c.wantedPosterId))
        {
            Change(-5);
        }
    }

    // ----- what it does -------------------------------------------------------

    // Optional criminal walk-ins keep away from a known rat.
    public static bool KeepsAway(StoreClient c)
    {
        return c != null && c.dismissable && IsCriminal(c) && string.IsNullOrEmpty(c.wantedPosterId) && Cred <= -40 && Rng.Next(100) < 40;
    }

    // At the counter: prices and a word about where you stand.
    public static void OnArrive(StoreClient c, Person p)
    {
        if (!IsCriminal(c))
        {
            return;
        }

        if (p != null && !string.IsNullOrEmpty(c.wantedPosterId))
        {
            Kin.GiveCrew(p);
        }

        int band = Band(Cred);
        if (band == 0)
        {
            return;
        }

        bool friend = band > 0;
        if (c.clientIntent == StoreClient.ClientIntent.SELL || c.clientIntent == StoreClient.ClientIntent.SELLNBUY)
        {
            // The game's own per-seller price line on each item (relabelled below).
            c.buyPriceModifier += friend ? -10 : 10;
            Priced.Add(c);
        }

        if (c.clientIntent == StoreClient.ClientIntent.BUY || c.clientIntent == StoreClient.ClientIntent.SELLNBUY)
        {
            int budget = c.GetBudget();
            if (budget > 0)
            {
                c.OverrideBudget((int)(budget * (friend ? 1.25 : 0.8)));
            }
        }
    }

    // Sellers whose prices street standing changed.
    private static readonly HashSet<StoreClient> Priced = new HashSet<StoreClient>();

    public static string PriceLabel()
    {
        StoreClient c = Supplier.AtCounter();
        return c != null && Priced.Contains(c) ? (c.buyPriceModifier < 0 ? Tr.T("Friends' price") : Tr.T("Risk premium")) : null;
    }

    public static string[] Lines(int band)
    {
        return band > 0 ? FenceLines : band < 0 ? RatLines : null;
    }

    private static readonly string[] FenceLines =
    Tr.L(new[] {
        "People say you don't ask questions. I like that.",
        "A friend of mine said you're straight with people like us.",
        "You're the one who doesn't call Security. Good. Friends' price, then.",
        "Word gets around. Yours is a good word, down here.",
        "I came here first. Everyone says you're safe."
    });

    private static readonly string[] RatLines =
    Tr.L(new[] {
        "I hear you talk to Security. So this costs you extra.",
        "Don't look at me like that. Everyone knows what you did.",
        "I wouldn't be here if I had anywhere else to sell.",
        "Keep your hands where I can see them, and your mouth shut.",
        "Funny how people end up in cells after shopping here."
    });

    // ----- nights ---------------------------------------------------------------

    public static void OnDay(int today)
    {
        Priced.Clear();
        AftermathState s = Aftermath.State;
        if (today % 2 == 0 && s.StreetCred != 0)
        {
            s.StreetCred += s.StreetCred > 0 ? -1 : 1;
            s.StreetBand = Band(s.StreetCred);
        }

        if (s.StreetCred > -50 || Rng.Next(100) >= 12)
        {
            return;
        }

        int took = Aftermath.TakeCash(20 + Rng.Next(41));
        if (took > 0)
        {
            Notice.Log(Tr.T("Someone jammed your shutter lock with glue overnight. The locksmith cost ") + took + Tr.T(" credits. Nobody saw anything."), Notice.Bad);
        }
        else
        {
            Notice.Log(Tr.T("Someone painted RAT across your shutter overnight. Nobody saw anything."), Notice.Bad);
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "GrantWantedCaptureReward")]
public static class StreetCapturePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient storeClient, bool isShot)
    {
        ModSafety.Try("StreetCapturePatch.Postfix", () => Street.OnWantedCaptured(storeClient, isShot));
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class StreetDayPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("StreetDayPatch.Postfix", () => Street.OnDay(People.Today()));
    }
}

// The price line those sellers' items show.
[HarmonyLib.HarmonyPatch(typeof(ItemFeatureList), "Discount")]
public static class StreetPriceLabelPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ItemFeature __result)
    {
        ModSafety.Try("StreetPriceLabelPatch.Postfix", () =>
        {
            string label = Street.PriceLabel();
            if (label != null && __result != null)
            {
                __result.SetPublicDisplay(label);
                __result.SetActualDisplay(label);
            }
        });
    }
}
