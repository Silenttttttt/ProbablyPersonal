using System;

// The tap isn't a free water mine.
//
// Vanilla: the faucet fills any container, any number of times, every day.
// With a purifier that's endless water to sell. Now the line gives a daily
// allowance in liters that changes with the pressure (2-7 L on the
// gutterflow line, 6-11 L on the cleaner rustwater line, more with the Water
// card's amount upgrades), and nothing at all while the treatment plant is
// down.
public static class Faucet
{
    private const int FaucetFill = 9999999; // only the faucet asks for this much

    private static int _day = -1;
    private static int _used;

    public static bool IsFaucetFill(int addAmount)
    {
        return addAmount == FaucetFill;
    }

    private static int Today()
    {
        StoreStation s = StoreStation.Instance;
        return s != null ? s.dayCounter : -1;
    }

    // The game keeps volumes in thousandths of a milliliter.
    public const int Liter = 1000000;

    public static string Liters(int units)
    {
        double l = units / (double)Liter;
        return (l >= 10 || Math.Abs(l - Math.Round(l)) < 0.05 ? Math.Round(l).ToString("0") : l.ToString("0.0")) + " L";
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

        Apply(EmporiumEntry.Instance != null ? EmporiumEntry.Instance.faucet : null);
    }

    // The status line goes on the end of the tooltip. What was appended last
    // time is remembered and taken off first, so it never stacks up (and
    // nothing has to search the text for English words).
    private static string _appended;

    public static void Apply(GameItem f)
    {
        if (f == null || string.IsNullOrEmpty(f.shortDescription))
        {
            return;
        }

        string d = f.shortDescription;
        if (!string.IsNullOrEmpty(_appended) && d.EndsWith(_appended, StringComparison.Ordinal))
        {
            d = d.Substring(0, d.Length - _appended.Length);
        }

        _appended = Status();
        f.shortDescription = d + _appended;
    }

    // The line's pressure changes from day to day. Quality is the game's two
    // lines: the Rustwater upgrade is cleaner water and more of it. Amount is
    // three upgrades of ours on the same Water card in Wild's network: a roof
    // tank, a booster pump, then a wider main that also lifts the worst days.
    // Rolled from the day, so reloading doesn't change it.
    public static readonly string[] AmountIds = { "MC_ROOF_TANK", "MC_BOOSTER_PUMP", "MC_WIDER_MAIN" };
    public static readonly string[] AmountNames = Tr.L(new[] { "Roof Tank", "Booster Pump", "Wider Main" });
    public static readonly int[] AmountCosts = { 250, 400, 600 };
    public static readonly int[] AmountLiters = { 2, 2, 3 };

    private static int[] Range(bool rust)
    {
        return rust ? new[] { 6, 11 } : new[] { 2, 7 };
    }

    private static bool Rust()
    {
        return !OnGutterflow() && Unlocked("RUSTWATER_TAP");
    }

    private static int Roll()
    {
        int[] r = Range(Rust());
        uint h = (uint)(Today() * 2654435761u) ^ 0x5bd1e995u;
        h ^= h >> 15;
        h *= 0x27d4eb2du;
        h ^= h >> 13;
        int roll = r[0] + (int)(h % (uint)(r[1] - r[0] + 1));
        return Unlocked(AmountIds[2]) ? Math.Max(roll, (r[0] + r[1]) / 2) : roll;
    }

    private static int Extra()
    {
        int n = 0;
        for (int i = 0; i < AmountIds.Length; i++)
        {
            if (Unlocked(AmountIds[i])) n += AmountLiters[i];
        }

        return n;
    }

    private static string NextAmount()
    {
        for (int i = 0; i < AmountIds.Length; i++)
        {
            if (!Unlocked(AmountIds[i])) return AmountNames[i];
        }

        return null;
    }

    public static int TodayLiters()
    {
        return MoreEvents.TapLiters(Math.Max(1, (int)Math.Round((Roll() + Extra()) * Features.TapPercent / 100.0)));
    }

    public static int Allowance()
    {
        return TodayLiters() * Liter;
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
            return Tr.T("\nThe line is dry while the treatment plant is down.");
        }

        int[] r = Range(Rust());
        int roll = Roll();
        string pressure = roll <= r[0] + (r[1] - r[0]) / 3 ? Tr.T("Low pressure today") : roll >= r[1] - (r[1] - r[0]) / 3 ? Tr.T("Good pressure today") : Tr.T("Normal pressure today");
        string next = NextAmount();
        string hint = (!Rust() ? Tr.T(" The rustwater line gives cleaner water and more of it.") : "") + (next != null ? " A " + next.ToLowerInvariant() + Tr.T(" would give more (Wild's network).") : "");
        if (MoreEvents.Active(MoreEvents.Rationing))
        {
            pressure = Tr.T("Water rationing");
        }

        return "\n" + pressure + ": " + Liters(Left()) + Tr.T(" of ") + TodayLiters() + Tr.T(" L left.") + (Extra() > 0 ? Tr.T(" Your upgrades add ") + Extra() + " L." : "") + hint;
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
                Notice.Toast(Tr.T("Nothing comes out. The treatment plant is down, and so is your water line."));
                return false;
            }

            int left = Faucet.Left();
            if (left <= 0)
            {
                Notice.Toast(Tr.T("The tap sputters and stops. You've used today's water; the line comes back tomorrow."));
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
            Faucet.Apply(EmporiumEntry.Instance != null ? EmporiumEntry.Instance.faucet : null);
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

// The game's own tap texts promised unlimited water.
[HarmonyLib.HarmonyPatch(typeof(LocHelper), "Get")]
public static class FaucetTextPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(string table, string key, ref string __result)
    {
        // By key, so it works whatever language the game is in (1.0.80: it
        // matched the English text, so other languages still said unlimited).
        if (table == "NetworkUpgrade" && key == "network_GUTTERFLOW_TAP_desc")
        {
            __result = Tr.T("Wild will connect your water line to a sewer, giving you 2-7 liters of Gutterflow a day, depending on the line's pressure. The purity of the water changes every day.");
            return;
        }

        if (table == "NetworkUpgrade" && key == "network_RUSTWATER_TAP_desc")
        {
            __result = Tr.T("Wild will connect your water line to an industrial discharge pipe, giving you Rustwater: cleaner than Gutterflow, and 6-11 liters a day depending on the line's pressure. The purity of the water changes every day.");
            return;
        }

        if (table == "PerkTable" && key == "perk_working_pipes_desc")
        {
            __result = Tr.T("You will start with the water lines already connected to Rustwater (6-11 liters a day).");
            return;
        }

        if (__result == null || __result.IndexOf("unlimited ", StringComparison.Ordinal) < 0)
        {
            return;
        }

        __result = __result
            .Replace("allowing you access to unlimited Gutterflow.", "giving you 2-7 liters of Gutterflow a day, depending on the line's pressure.")
            .Replace("allowing you access to unlimited Rustwater.", "giving you Rustwater: cleaner than Gutterflow, and 6-11 liters a day depending on the line's pressure.")
            .Replace("already connected with unlimited Rustwater.", "already connected to Rustwater (6-11 liters a day).");
    }
}
