using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

// Filament makes the Bottle Printer cheaper. Without it the printer works as
// in the game (4, 5 and 9 kJ a bottle, more than buying the bottle costs).
// Drop 3D Printing Filament (48 units) or a Filament Spool (48 per filament
// wound on it) on the printer to load it: while it has enough, a print draws
// 1, 1 or 2 kJ and uses 3, 6 or 13 units (0.25 credits each), so a printed
// bottle costs about 70% of buying one through a Current Converter. Filament
// is scarce, so it is never required.
//
// Power: a Current Converter pays for the print with your cash (or your
// reactor's stored charge). Whatever a print drew through a converter that
// nobody paid for goes on a tab, billed when the night passes.
public static class BottleFilament
{
    public const string Tag = "PP_BOTTLE_FILAMENT_INT";
    public const int PerPlastic = 48;   // 0.25 credits a unit
    public const int Capacity = 2400;   // 50 filament

    public static bool On { get { return Features.Enabled("bottle_filament"); } }

    public static bool IsPrinter(GameItem item)
    {
        return item != null && item.identifier == "bottle_printer";
    }

    // On the reel.
    public static int Units(GameItem printer)
    {
        return printer == null ? 0 : printer.GetTagReadonly(Tag).GetInt();
    }

    // On the reel plus what's waiting in the Filament box.
    public static int Total(GameItem printer)
    {
        int n = Units(printer);
        GameGridInventory box = FilamentBox.Box(printer);
        if (box != null)
        {
            foreach (GameItem it in box.childItems)
            {
                n += UnitsIn(it);
            }
        }

        return n;
    }

    public static void Set(GameItem printer, int units)
    {
        printer.ModifyTag(Tag, s => s.Enable().SetInt(Math.Max(0, Math.Min(Capacity, units))), false);
    }

    public static int CostOf(string bottleId)
    {
        return bottleId == "large_bottled_water" ? 13 : bottleId == "bottled_water" ? 6 : 3;
    }

    // Power per print with filament. A converter rounds each print up to a
    // whole credit (1 kJ = 2, 2 kJ = 3): small 2 + 0.75 = 2.75 of 4, standard
    // 2 + 1.5 = 3.5 of 5, large 3 + 3.25 = 6.25 of 9, about 70%.
    public static int PowerOf(string bottleId)
    {
        return bottleId == "large_bottled_water" ? 2 : 1;
    }

    // What one dropped item loads.
    public static int UnitsIn(GameItem item)
    {
        if (item == null)
        {
            return 0;
        }

        if (item.identifier == "printer_plastic")
        {
            return PerPlastic * Math.Max(1, item.unitCount);
        }

        if (item.identifier == "filament_spool")
        {
            return PerPlastic * MaterialCompactorHelper.GetCount(item);
        }

        return 0;
    }

    public static bool CanLoad(GameItem material, GameItem printer)
    {
        if (!On || !IsPrinter(printer))
        {
            return false;
        }

        int add = UnitsIn(material);
        return add > 0 && Units(printer) + add <= Capacity;
    }

    public static void Load(GameItem material, GameItem printer)
    {
        if (!CanLoad(material, printer))
        {
            return;
        }

        Set(printer, Units(printer) + UnitsIn(material));
        material.Destroy();
    }

    // Drop handlers, added beside the item's own.
    public static void Wire(GameItem material)
    {
        if (material == null)
        {
            return;
        }

        material.mayThisTargetItemFunc = (Func<GameItem, GameItem, bool>)Delegate.Combine(material.mayThisTargetItemFunc, new Func<GameItem, GameItem, bool>(CanLoad));
        material.canThisTargetItemFunc = (Func<GameItem, GameItem, bool>)Delegate.Combine(material.canThisTargetItemFunc, new Func<GameItem, GameItem, bool>(CanLoad));
        material.onThisTargetItemFunc = (Action<GameItem, GameItem>)Delegate.Combine(material.onThisTargetItemFunc, new Action<GameItem, GameItem>(Load));
    }

    // ---- the power tab ----
    public static int Tab;   // credits owed for unpaid converter draw, billed overnight

    public static void Save(Dictionary<string, string> d) { d["MoreConsequences.BottleTab"] = Tab.ToString(); }

    public static void Load(Dictionary<string, string> d)
    {
        string v;
        Tab = d != null && d.TryGetValue("MoreConsequences.BottleTab", out v) && int.TryParse(v, out Tab) ? Tab : 0;
    }

    public static void Reset() { Tab = 0; }

    public static void BillNight()
    {
        if (Tab <= 0)
        {
            return;
        }

        int bill = Tab;
        Tab = 0;
        Aftermath.TakeCash(bill);
        Notice.Log(string.Format(Tr.T("The power company billed {0}₵ for what your Bottle Printer drew through the Current Converter."), bill), Notice.Neutral);
    }
}

// The print button. The printer asks its power source whether it can draw
// the print's cost, prints, then draws it (PowerHelper.CanDrawPowerSource,
// then DrawPowerSource). Both are patched for a power source sitting in a
// Bottle Printer: with enough filament the cost drops; after the draw the
// filament is used and any unpaid converter draw goes on the tab.
public static class BottlePrintPower
{
    public static GameItem PrinterOf(GameItem source)
    {
        if (source == null || source.parentInventory == null)
        {
            return null;
        }

        GameItem p = source.parentInventory.GetParentItem();
        return BottleFilament.IsPrinter(p) ? p : null;
    }

    // The game's own print costs (current and older builds).
    public static string BottleFor(int cost)
    {
        switch (cost)
        {
            case 4: return "small_bottled_water";
            case 5:
            case 6: return "bottled_water";
            case 9:
            case 11: return "large_bottled_water";
            default: return null;
        }
    }

    // The cost to use instead, or -1 when this is not a filament print.
    public static int Cheap(GameItem source, int cost, out GameItem printer, out string bottle)
    {
        printer = null;
        bottle = null;
        if (!BottleFilament.On)
        {
            return -1;
        }

        printer = PrinterOf(source);
        bottle = printer != null ? BottleFor(cost) : null;
        if (bottle == null)
        {
            return -1;
        }

        return BottleFilament.Total(printer) >= BottleFilament.CostOf(bottle) ? BottleFilament.PowerOf(bottle) : -1;
    }
}

[HarmonyLib.HarmonyPatch(typeof(PowerHelper), "CanDrawPowerSource")]
public static class BottleFilamentCanDrawPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(GameItem gameItem, ref int amount, ref bool __result)
    {
        int cost = amount;
        int cheap = -1;
        bool refuse = false;
        ModSafety.Try("BottleFilamentCanDrawPatch.Prefix", () =>
        {
            GameItem printer;
            string bottle;
            cheap = BottlePrintPower.Cheap(gameItem, cost, out printer, out bottle);
            // A print needs its filament: without enough, nothing comes out.
            refuse = bottle != null && cheap < 0;
            if (refuse)
            {
                Notice.Toast(string.Format(Tr.T("Not enough filament ({0} of {1} units). Put 3D Printing Filament or a Filament Spool in the printer's Filament box."), BottleFilament.Total(printer), BottleFilament.CostOf(bottle)));
            }
        });
        if (refuse)
        {
            __result = false;
            return false;
        }

        if (cheap >= 0)
        {
            amount = cheap;
        }

        return true;
    }
}

[HarmonyLib.HarmonyPatch(typeof(PowerHelper), "DrawPowerSource")]
public static class BottleFilamentPrintPatch
{
    public sealed class State
    {
        public GameItem Printer;
        public string Bottle;
        public long Cash;
        public int Reactor;
        public bool Filament;
    }

    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(GameItem gameItem, ref int amount, out State __state)
    {
        State st = null;
        int cost = amount;
        int cheap = -1;
        ModSafety.Try("BottleFilamentPrintPatch.Prefix", () =>
        {
            GameItem printer;
            string bottle;
            cheap = BottlePrintPower.Cheap(gameItem, cost, out printer, out bottle);
            if (bottle != null)
            {
                st = new State
                {
                    Printer = printer,
                    Bottle = bottle,
                    Cash = PlayerStore.Instance.playerCash,
                    Reactor = ReactorHelper.GetStoreEnergy(),
                    Filament = cheap >= 0,
                };
            }
        });

        if (cheap >= 0)
        {
            amount = cheap;
        }

        __state = st;
    }

    public static void Postfix(GameItem gameItem, int amount, State __state)
    {
        if (__state == null)
        {
            return;
        }

        ModSafety.Try("BottleFilamentPrintPatch.Postfix", () =>
        {
            if (__state.Filament)
            {
                int need = BottleFilament.CostOf(__state.Bottle);
                if (BottleFilament.Units(__state.Printer) < need)
                {
                    FilamentBox.WindAll(__state.Printer);
                }

                BottleFilament.Set(__state.Printer, BottleFilament.Units(__state.Printer) - need);
                FilamentBox.Refresh(__state.Printer);
            }

            if (CurrentConverterHelper.IsCurrentConverter(gameItem))
            {
                float rate = CurrentConverterHelper.GetRate(gameItem);
                int due = CurrentConverterHelper.ToCredits(amount, rate);
                long paid = Math.Max(0, __state.Cash - PlayerStore.Instance.playerCash);
                int fromReactor = Math.Max(0, __state.Reactor - ReactorHelper.GetStoreEnergy());
                int unpaid = due - (int)paid - CurrentConverterHelper.ToCredits(fromReactor, rate);
                if (unpaid > 0)
                {
                    BottleFilament.Tab += unpaid;
                }
            }
        });
    }
}

// 3D Printing Filament and Filament Spools can be dropped on the printer.
[HarmonyLib.HarmonyPatch(typeof(MaterialDirectory), "PrinterPlastic")]
public static class BottleFilamentPlasticPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(GameItem __result)
    {
        ModSafety.Try("BottleFilamentPlasticPatch.Postfix", () => BottleFilament.Wire(__result));
    }
}

[HarmonyLib.HarmonyPatch(typeof(MaterialCompactorHelper), "CreateCompacted")]
public static class BottleFilamentSpoolPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(string compactedId, GameItem __result)
    {
        if (compactedId == "filament_spool")
        {
            ModSafety.Try("BottleFilamentSpoolPatch.Postfix", () => BottleFilament.Wire(__result));
        }
    }
}

// The printer's tooltip: the game's lines with the new power, and the filament.
[HarmonyLib.HarmonyPatch(typeof(MachineBottlePrinter), "CreateTooltip")]
public static class BottleFilamentTooltipPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(RichTextBuilder builder, GameItem item)
    {
        return ModSafety.TryGet("BottleFilamentTooltipPatch.Prefix", () =>
        {
            if (!BottleFilament.On || !BottleFilament.IsPrinter(item) || builder == null)
            {
                return true;
            }

            int up = MachineBottlePrinter.GetUpgradeCount(item);
            Func<string, int, int> kj = (id, game) => BottleFilament.PowerOf(id);
            builder.AddLine(" ");
            builder.AddLine(LocHelper.GetLocalizedMechanic("mech_bottle_printer_tooltip_print_small", kj("small_bottled_water", 4)), true, RenderHandler.ColorPalette.LightCyan);
            if (MachineBottlePrinter.IsNormalUnlocked(item))
            {
                builder.AddLine(LocHelper.GetLocalizedMechanic("mech_bottle_printer_tooltip_print_normal", kj("bottled_water", 5)), true, RenderHandler.ColorPalette.LightCyan);
            }
            else
            {
                builder.AddLine(LocHelper.GetLocalizedMechanic("mech_bottle_printer_tooltip_upgrade", up, 3), true, RenderHandler.ColorPalette.LightOrange);
            }

            if (MachineBottlePrinter.IsLargeUnlocked(item))
            {
                builder.AddLine(LocHelper.GetLocalizedMechanic("mech_bottle_printer_tooltip_print_large", kj("large_bottled_water", 9)), true, RenderHandler.ColorPalette.LightCyan);
            }
            else if (MachineBottlePrinter.IsNormalUnlocked(item))
            {
                builder.AddLine(LocHelper.GetLocalizedMechanic("mech_bottle_printer_tooltip_upgrade", up - 3, 6), true, RenderHandler.ColorPalette.LightOrange);
            }

            builder.AddLine(string.Format(Tr.T("Filament: {0}/{1} units. Each print uses 3, 6 or 13 units and draws 1, 1 or 2 kJ. Load it in the printer's Filament box: 48 units per 3D Printing Filament."), BottleFilament.Total(item), BottleFilament.Capacity), true, RenderHandler.ColorPalette.LightOrange);
            return false;
        }, true);
    }
}

// The tab is billed when the night passes.
[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class BottleFilamentBillPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix()
    {
        ModSafety.Try("BottleFilamentBillPatch.Prefix", BottleFilament.BillNight);
    }
}

public static class BottleFilamentDebug
{
    // Builds a printer with a Current Converter and runs the printer's own
    // sequence (can draw, print, draw) without filament, then with one
    // filament loaded.
    public static string Run()
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        GameItem printer = DirectoryMaster.Item("bottle_printer", true);
        sb.AppendLine("printer id " + printer.identifier + ", is printer " + BottleFilament.IsPrinter(printer));
        GameSlotInventory slot = GraphUtils.FindChildrenType<GameSlotInventory>(printer).FirstOrDefault();
        GameGridInventory output = MachineHelper.GetBodyStorage(printer, 1) as GameGridInventory;
        if (slot == null || output == null)
        {
            return "printer inventories not found";
        }

        GameItem conv = DirectoryMaster.Item("current_converter", true);
        CurrentConverterHelper.SetOn(conv, true);
        GraphUtils.TryAcceptAll(slot, conv);
        sb.AppendLine("converter in slot: " + (slot.childItem == conv) + ", printer found " + (BottlePrintPower.PrinterOf(conv) == printer) + ", night flag " + CurrentConverterHelper.isNightCycle + ", reactor " + ReactorHelper.GetStoreEnergy() + ", rate " + CurrentConverterHelper.GetRate(conv));
        Action round = () =>
        {
            foreach (KeyValuePair<string, int> b in new[] { new KeyValuePair<string, int>("small_bottled_water", 4), new KeyValuePair<string, int>("bottled_water", 5), new KeyValuePair<string, int>("large_bottled_water", 9) })
            {
                foreach (GameItem old in output.childItems.ToList())
                {
                    old.Destroy();
                }

                long cash = PlayerStore.Instance.playerCash;
                bool printed = false;
                bool can = PowerHelper.CanDrawPowerSource(slot.childItem, b.Value);
                bool fits = false;
                if (can)
                {
                    GameItem item = DirectoryMaster.Item(b.Key, true);
                    fits = GraphUtils.CanAccept(output, item);
                    if (fits)
                    {
                        GraphUtils.TryAcceptAll(output, item);
                        PowerHelper.DrawPowerSource(slot.childItem, b.Value);
                        printed = true;
                    }
                }

                sb.AppendLine("  " + b.Key + ": can draw " + can + ", fits " + fits + ", printed " + printed + ", filament " + BottleFilament.Units(printer) + ", cash -" + (cash - PlayerStore.Instance.playerCash) + ", tab " + BottleFilament.Tab);
            }
        };
        sb.AppendLine("no filament:");
        round();
        GameItem plastic = DirectoryMaster.Item("printer_plastic", true);
        GameGridInventory box = FilamentBox.Box(printer);
        sb.AppendLine("filament box: " + (box != null) + ", accepts: " + (box != null && GraphUtils.CanAccept(box, plastic)));
        if (box != null)
        {
            GraphUtils.TryAcceptAll(box, plastic);
        }

        sb.AppendLine("in the box: " + (box != null ? box.childItems.Count : -1) + ", reel " + BottleFilament.Units(printer) + ", total " + BottleFilament.Total(printer));
        Kept = printer;
        KeptRound = round;
        KeptLog = () => sb.ToString();
        return sb.ToString();
    }

    private static GameItem Kept;
    private static Action KeptRound;
    private static Func<string> KeptLog;

    public static string Run2()
    {
        if (Kept == null)
        {
            return "run bottletest first";
        }

        GameItem printer = Kept;
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        GameGridInventory box = FilamentBox.Box(printer);
        sb.AppendLine("before printing: reel " + BottleFilament.Units(printer) + ", total " + BottleFilament.Total(printer) + ", box holds " + (box != null ? box.childItems.Count : -1));
        Action round = KeptRound;
        Func<string> log = KeptLog;
        int start = log().Length;
        sb.AppendLine("with filament:");
        round();
        bool night = CurrentConverterHelper.isNightCycle;
        CurrentConverterHelper.isNightCycle = true;
        sb.AppendLine("at night, with filament:");
        round();
        CurrentConverterHelper.isNightCycle = night;
        int tab = BottleFilament.Tab;
        long before = PlayerStore.Instance.playerCash;
        BottleFilament.BillNight();
        sb.AppendLine("bill: tab " + tab + ", cash -" + (before - PlayerStore.Instance.playerCash) + ", tab now " + BottleFilament.Tab);
        try
        {
            RichTextBuilder rb = new RichTextBuilder();
            MachineBottlePrinter.CreateTooltip(rb, printer);
            sb.AppendLine("tooltip: " + rb.Build().nakedText.Replace("\n", " / "));
        }
        catch (Exception e)
        {
            sb.AppendLine("tooltip threw: " + e.GetType().Name + " " + e.StackTrace);
        }
        return sb.ToString() + log().Substring(start);
    }
}

// The printer's Filament box, filled like the feed dispenser's container:
// put 3D Printing Filament or a Filament Spool in, and it's wound onto the
// printer's reel (units), shown under the box.
public static class FilamentBox
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GameGridInventory, MachineryText> Labels =
        new System.Runtime.CompilerServices.ConditionalWeakTable<GameGridInventory, MachineryText>();

    public static string Label(int units)
    {
        return string.Format(Tr.T("Filament: {0}/{1}"), units, BottleFilament.Capacity);
    }

    // The game's window plus a Filament panel (its storage comes after the
    // power slot and the output, so the game's own indexes are unchanged).
    public static ValueTuple<PixelWindow, GameSlotInventory, GameGridInventory, MachineryButton, MachineryButton, MachineryButton> Window(bool isDraggable)
    {
        GameSlotInventory power = new GameSlotInventory();
        GameGridInventory output = new GameGridInventory(4, 4);
        MachineryButton small = new MachineryButton(LocHelper.GetLocalizedMechanicOrDefault("mech_bottle_printer_btn_print_small", "Print Small Bottle"));
        MachineryButton normal = new MachineryButton(LocHelper.GetLocalizedMechanic("mech_bottle_printer_btn_print_normal"));
        MachineryButton large = new MachineryButton(LocHelper.GetLocalizedMechanic("mech_bottle_printer_btn_print_large"));
        GameGridInventory box = new GameGridInventory(3, 3);
        MachineryText label = new MachineryText(Label(0), 6, TMPro.HorizontalAlignmentOptions.Center, false);
        Labels.Add(box, label);
        PixelWindow w = MachineHelper.CreateMachineryWindow(isDraggable,
            MachineHelper.PowerPanel(power),
            MachineHelper.Panel(LocHelper.GetLocalizedMechanic("mech_bottle_printer_label_output"), output, "output"),
            MachineHelper.Panel(LocHelper.GetLocalizedMechanic("mech_bottle_printer_label_control"), MachineryStack.Vertical(small, normal, large), "control"),
            MachineHelper.Panel(Tr.T("Filament"), MachineryStack.Vertical(box, label), "filament"));
        return new ValueTuple<PixelWindow, GameSlotInventory, GameGridInventory, MachineryButton, MachineryButton, MachineryButton>(w, power, output, small, normal, large);
    }

    public static GameGridInventory Box(GameItem printer)
    {
        return printer == null ? null : MachineHelper.GetBodyStorage(printer, 2) as GameGridInventory;
    }

    public static void Refresh(GameItem printer)
    {
        GameGridInventory box = Box(printer);
        MachineryText label;
        if (box != null && Labels.TryGetValue(box, out label))
        {
            label.SetText(Label(BottleFilament.Total(printer)));
        }
    }

    public static void Wire(GameItem printer)
    {
        GameGridInventory box = Box(printer);
        if (box == null)
        {
            return;
        }

        box.mayInventoryAddItemFunc = (GameItem item, GameInventory _) => GeneralHelper.IsItemOwned(item) && BottleFilament.UnitsIn(item) > 0
            && BottleFilament.Total(printer) + BottleFilament.UnitsIn(item) <= BottleFilament.Capacity;
        box.onSlotAddItemEndFunc = (Action<GameItem, GameInventory, SlotMarker>)Delegate.Combine(box.onSlotAddItemEndFunc, (Action<GameItem, GameInventory, SlotMarker>)((GameItem added, GameInventory _, SlotMarker __) =>
        {
            // It stays in the box (you can take it back out) until a print
            // needs it; the label counts it already.
            ModSafety.Try("FilamentBox.Added", () => Refresh(printer));
        }));
        box.onSlotRemoveItemEndFunc = (Action<GameItem, GameInventory, SlotMarker>)Delegate.Combine(box.onSlotRemoveItemEndFunc, (Action<GameItem, GameInventory, SlotMarker>)((GameItem gone, GameInventory _, SlotMarker __) =>
            ModSafety.Try("FilamentBox.Removed", () => Refresh(printer))));
        printer.onLoaded = (Action<GameItem>)Delegate.Combine(printer.onLoaded, (Action<GameItem>)(loaded => ModSafety.Try("FilamentBox.Loaded", () => Refresh(loaded))));
        Refresh(printer);
    }

    // A print needs more than the reel holds: wind the box onto it.
    public static void WindAll(GameItem printer)
    {
        GameGridInventory box = Box(printer);
        if (box == null)
        {
            return;
        }

        foreach (GameItem it in box.childItems.ToList())
        {
            int add = BottleFilament.UnitsIn(it);
            if (add > 0)
            {
                BottleFilament.Set(printer, BottleFilament.Units(printer) + add);
                it.Destroy();
            }
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(MachineBottlePrinter), "CreateMachineInventoryWindow")]
public static class FilamentBoxWindowPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(bool isDraggable, ref ValueTuple<PixelWindow, GameSlotInventory, GameGridInventory, MachineryButton, MachineryButton, MachineryButton> __result)
    {
        if (!BottleFilament.On)
        {
            return true;
        }

        ValueTuple<PixelWindow, GameSlotInventory, GameGridInventory, MachineryButton, MachineryButton, MachineryButton> r = default(ValueTuple<PixelWindow, GameSlotInventory, GameGridInventory, MachineryButton, MachineryButton, MachineryButton>);
        bool ok = ModSafety.TryGet("FilamentBoxWindowPatch.Prefix", () => { r = FilamentBox.Window(isDraggable); return true; }, false);
        if (!ok)
        {
            return true;
        }

        __result = r;
        return false;
    }
}

[HarmonyLib.HarmonyPatch(typeof(MachineBottlePrinter), "BottlePrinter")]
public static class FilamentBoxWirePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(GameItem __result)
    {
        ModSafety.Try("FilamentBoxWirePatch.Postfix", () => { if (BottleFilament.On) FilamentBox.Wire(__result); });
    }
}
