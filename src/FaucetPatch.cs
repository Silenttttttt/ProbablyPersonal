using System;

// The tap isn't a free water mine.
//
// Vanilla: the faucet fills any container, any number of times, every day.
// With a purifier that's endless water to sell. Now the line gives a daily
// allowance (6 standard bottles' worth on the gutterflow line, 10 on the
// rustwater line, 4 more for each water purifier you've set up, up to 3), and
// nothing at all while the treatment plant is down.
public static class Faucet
{
    public const int GutterflowBottles = 6;
    public const int RustwaterBottles = 10;
    private const int FaucetFill = 9999999; // only the faucet asks for this much

    private static int _day = -1;
    private static int _used;
    private static int _bottle;

    public static bool IsFaucetFill(int addAmount)
    {
        return addAmount == FaucetFill;
    }

    private static int Today()
    {
        StoreStation s = StoreStation.Instance;
        return s != null ? s.dayCounter : -1;
    }

    private static int Bottle()
    {
        if (_bottle <= 0)
        {
            GameItem b = ModHelper.SpawnItem("bottled_water");
            _bottle = b != null ? Math.Max(1, b.ReadTagInt("LIQUID_CONTAINER_CAPACITY")) : 500;
            if (b != null)
            {
                b.Destroy();
            }
        }

        return _bottle;
    }

    // The December update added switching the tap between lines; older game
    // versions don't have these, so they're looked up by name.
    private static readonly System.Reflection.MethodInfo OnGutterflowM = HarmonyLib.AccessTools.Method(typeof(WaterHelper), "IsFaucetOnGutterflow");
    public static readonly System.Reflection.MethodInfo RefreshM = HarmonyLib.AccessTools.Method(typeof(WaterHelper), "RefreshFaucetDescription");

    private static bool OnGutterflow()
    {
        try
        {
            return OnGutterflowM != null && (bool)OnGutterflowM.Invoke(null, null);
        }
        catch (Exception)
        {
            return false;
        }
    }

    // Puts today's allowance on the faucet's tooltip.
    public static void UpdateTooltip()
    {
        if (RefreshM != null)
        {
            RefreshM.Invoke(null, null); // FaucetTooltipPatch appends the status
            return;
        }

        GameItem f = EmporiumEntry.Instance != null ? EmporiumEntry.Instance.faucet : null;
        if (f == null || string.IsNullOrEmpty(f.shortDescription))
        {
            return;
        }

        string d = f.shortDescription;
        int cut = d.IndexOf("\nToday:", StringComparison.Ordinal);
        if (cut < 0) cut = d.IndexOf("\nThe line is dry", StringComparison.Ordinal);
        f.shortDescription = (cut >= 0 ? d.Substring(0, cut) : d) + Status();
    }

    // Each water purifier you've set up raises the line's allowance: a shop
    // that invests in treating water gets more of it (Kai: two purifiers was
    // the most the old 10 bottles could keep running).
    public const int BottlesPerPurifier = 4;
    public const int MaxPurifiers = 3;
    private static int _purifierDay = -1;
    private static int _purifiers;

    public static int Purifiers()
    {
        if (_purifierDay != Today())
        {
            _purifierDay = Today();
            _purifiers = 0;
            ModSafety.Try("Faucet.Purifiers", () =>
            {
                if (GameMaster.current != null && GameMaster.current.shipManager != null && GameMaster.current.shipManager.ship != null)
                {
                    foreach (GameItem g in GraphUtils.FindAllChildrenType<GameItem>(GameMaster.current.shipManager.ship))
                    {
                        if (g != null && g.identifier == "water_purifier")
                        {
                            _purifiers++;
                        }
                    }
                }
            });
        }

        return Math.Min(MaxPurifiers, _purifiers);
    }

    public static int Allowance()
    {
        bool rust = !OnGutterflow() && Unlocked("RUSTWATER_TAP");
        return ((rust ? RustwaterBottles : GutterflowBottles) + BottlesPerPurifier * Purifiers()) * Bottle();
    }

    public static int Left()
    {
        if (_day != Today())
        {
            _day = Today();
            _used = 0;
        }

        return Math.Max(0, Allowance() - _used);
    }

    public static bool Shut()
    {
        StoreStation s = StoreStation.Instance;
        return s != null && s.storeEventManager != null && (s.storeEventManager.IsEventActive("water_treatment_breakdown") || s.storeEventManager.IsEventActive("scheduled_treatment_maintenance"));
    }

    public static void Use(int amount)
    {
        Left();
        _used += Math.Max(0, amount);
        UpdateTooltip();
    }

    private static bool Unlocked(string id)
    {
        NetworkUpgrade u = NetworkUpgrade.GetUpgradeById(id);
        return u != null && u.IsUnlocked();
    }

    public static string Status()
    {
        // No line connected yet: the game's own "No water..." text says it all.
        if (!Unlocked("GUTTERFLOW_TAP") && !Unlocked("RUSTWATER_TAP"))
        {
            return "";
        }

        if (Shut())
        {
            return "\nThe line is dry while the treatment plant is down.";
        }

        int b = Bottle();
        return "\nToday: about " + (Left() + b / 2) / b + " of " + Allowance() / b + " bottles' worth left." + (Purifiers() > 0 ? " Your " + (Purifiers() == 1 ? "purifier adds " : Purifiers() + " purifiers add ") + BottlesPerPurifier * Purifiers() + "." : " Each water purifier you set up adds " + BottlesPerPurifier + " (up to " + MaxPurifiers + ").");
    }
}

[HarmonyLib.HarmonyPatch(typeof(WaterHelper), "AddWater")]
public static class FaucetLimitPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(GameItem waterContainer, ref int addAmount, out int __state)
    {
        __state = -1;
        if (!Faucet.IsFaucetFill(addAmount))
        {
            return true;
        }

        int amount = addAmount;
        int before = -1;
        bool run = ModSafety.TryGet("FaucetLimitPatch.Prefix", () =>
        {
            if (Faucet.Shut())
            {
                Notice.Toast("Nothing comes out. The treatment plant is down, and so is your water line.");
                return false;
            }

            int left = Faucet.Left();
            if (left <= 0)
            {
                Notice.Toast("The tap sputters and stops. You've used today's water; the line comes back tomorrow.");
                return false;
            }

            amount = left;
            before = WaterHelper.GetTotalVolume(waterContainer);
            return true;
        }, true);

        addAmount = amount;
        __state = before;
        return run;
    }

    public static void Postfix(GameItem waterContainer, int __state)
    {
        if (__state < 0)
        {
            return;
        }

        ModSafety.Try("FaucetLimitPatch.Postfix", () => Faucet.Use(WaterHelper.GetTotalVolume(waterContainer) - __state));
    }
}

[HarmonyLib.HarmonyPatch(typeof(WaterHelper), "RefreshFaucetDescription")]
public static class FaucetTooltipPatch
{
    // Only on game versions that have it.
    public static bool Prepare()
    {
        return ModPatches.Open && Faucet.RefreshM != null;
    }

    public static void Postfix()
    {
        ModSafety.Try("FaucetTooltipPatch.Postfix", () =>
        {
            GameItem f = EmporiumEntry.Instance != null ? EmporiumEntry.Instance.faucet : null;
            if (f != null && !string.IsNullOrEmpty(f.shortDescription) && f.shortDescription.IndexOf("Today:", StringComparison.Ordinal) < 0 && f.shortDescription.IndexOf("The line is dry", StringComparison.Ordinal) < 0)
            {
                f.shortDescription += Faucet.Status();
            }
        });
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class FaucetDayPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        ModSafety.Try("FaucetDayPatch.Postfix", Faucet.UpdateTooltip);
    }
}
