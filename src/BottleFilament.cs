using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

// The Bottle Printer runs on filament (the game's own cost was 4, 5 and 9 kJ a
// bottle, more than buying the bottle costs).
// Drop 3D Printing Filament (48 units) or a Filament Spool (48 per filament
// wound on it) on the printer to load it: while it has enough, a print draws
// 1, 1 or 2 kJ and uses 3, 6 or 13 units (0.25 credits each), so a printed
// bottle costs about 70% of buying one through a Current Converter. Filament
// is required: without enough, nothing prints.
//
// Power: a Current Converter pays for the print with your cash (or your
// reactor's stored charge). Short on cash, it goes on the power bill
// (PowerBillPatch), paid when the night passes.
public static class BottleFilament
{
    public const string Tag = "PP_BOTTLE_FILAMENT_INT";
    public const int PerPlastic = 48;   // 0.25 credits a unit
    public const int Capacity = 96;     // the reel: two filaments (the box holds one more item)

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
        // Older versions let the reel hold up to 2400: a reel already past
        // the cap keeps what it has and just isn't topped up.
        int cap = Math.Max(Capacity, Units(printer));
        printer.ModifyTag(Tag, s => s.Enable().SetInt(Math.Max(0, Math.Min(cap, units))), false);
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

    // ---- the power bill ----
    // Power a Current Converter supplies while you're short on cash goes on
    // the bill (PowerBillPatch); it's paid when the night passes. Whatever
    // can't be paid stays on it, and the power company cuts the converter
    // off until a night when it's paid in full.
    public static int Tab;      // credits owed
    public static bool CutOff;  // a night's bill went unpaid

    public static void Save(Dictionary<string, string> d)
    {
        d["MoreConsequences.BottleTab"] = Tab.ToString();
        d["MoreConsequences.PowerCutOff"] = CutOff ? "1" : "0";
    }

    public static void Load(Dictionary<string, string> d)
    {
        string v;
        Tab = d != null && d.TryGetValue("MoreConsequences.BottleTab", out v) && int.TryParse(v, out Tab) ? Tab : 0;
        CutOff = d != null && d.TryGetValue("MoreConsequences.PowerCutOff", out v) && v == "1" && Tab > 0;
    }

    public static void Reset() { Tab = 0; CutOff = false; }

    public static void BillNight()
    {
        if (Tab <= 0)
        {
            CutOff = false;
            return;
        }

        int bill = Tab;
        int took = Aftermath.TakeCash(bill);
        Tab = bill - took;
        if (Tab <= 0)
        {
            Tab = 0;
            bool was = CutOff;
            CutOff = false;
            Notice.Log(string.Format(Tr.T("The power company billed {0}₵ for power your Current Converter drew on credit."), bill)
                + (was ? Tr.T(" Your converter is back on.") : ""), Notice.Neutral);
            return;
        }

        CutOff = true;
        Notice.Log(string.Format(Tr.T("The power company billed {0}₵ for power your Current Converter drew on credit. You paid {1}₵; {2}₵ is still owed, and your converter is cut off until a night when it's paid."), bill, took, Tab), Notice.Bad);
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
                FilamentBox.Wind(__state.Printer, need);

                BottleFilament.Set(__state.Printer, BottleFilament.Units(__state.Printer) - need);
                FilamentBox.Refresh(__state.Printer);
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

            builder.AddLine(string.Format(Tr.T("Filament: {0}/{1} units. Each print uses 3, 6 or 13 units and draws 1, 1 or 2 kJ. Load it in the printer's Filament box: 48 units per 3D Printing Filament."), BottleFilament.Units(item), BottleFilament.Capacity), true, RenderHandler.ColorPalette.LightOrange);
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

    public static string Label(int reel)
    {
        return string.Format(Tr.T("Filament: {0}/{1}"), reel, BottleFilament.Capacity);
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
        // The game greys these out until the printer is upgraded and never
        // says why on the button itself.
        normal.SetDescription(Tr.T("Unlocked by upgrading the printer: drop 3 Common Electronics on it."));
        large.SetDescription(Tr.T("Unlocked by upgrading the printer: drop 9 Common Electronics on it (3 for the Bottle, 6 more for this)."));
        GameGridInventory box = new GameGridInventory(3, 3); // a Filament Spool is 3x3 (3D Printing Filament 2x2)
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
            label.SetText(Label(BottleFilament.Units(printer)));
        }
    }

    public static void Wire(GameItem printer)
    {
        GameGridInventory box = Box(printer);
        if (box == null)
        {
            return;
        }

        // One item at a time (3D Printing Filament or a Filament Spool of any
        // size): a print unwinds it onto the reel a filament at a time.
        box.mayInventoryAddItemFunc = (GameItem item, GameInventory _) => GeneralHelper.IsItemOwned(item) && BottleFilament.UnitsIn(item) > 0
            && (box.childItems.Count == 0 || box.childItems.Contains(item));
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

    // A print needs more than the reel holds: unwind the box onto it, one
    // filament (48 units) at a time.
    public static void Wind(GameItem printer, int need)
    {
        GameGridInventory box = Box(printer);
        int guard = 0;
        while (box != null && BottleFilament.Units(printer) < need && guard++ < 30)
        {
            GameItem it = box.childItems.FirstOrDefault(x => BottleFilament.UnitsIn(x) > 0);
            if (it == null || !TakeOne(it))
            {
                return;
            }

            BottleFilament.Set(printer, BottleFilament.Units(printer) + BottleFilament.PerPlastic);
        }
    }

    // Everything in the box onto the reel (debug only).
    public static void WindAll(GameItem printer)
    {
        Wind(printer, int.MaxValue / 2);
    }

    // One filament off a stack of 3D Printing Filament or a spool.
    private static bool TakeOne(GameItem it)
    {
        if (it.identifier == "printer_plastic")
        {
            if (it.unitCount > 1)
            {
                it.unitCount--;
                it.Validate();
            }
            else
            {
                it.Destroy();
            }

            return true;
        }

        if (it.identifier == "filament_spool")
        {
            int n = MaterialCompactorHelper.GetCount(it);
            if (n > 1)
            {
                it.ModifyTag("COMPACTED_MATERIAL_COUNT_INT", st => st.Enable().SetInt(n - 1), false);
                it.Validate();
            }
            else
            {
                it.Destroy();
            }

            return true;
        }

        return false;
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


// The Current Converter on credit. The game makes you pay each draw in cash
// during the day and refuses when you can't. Now a draw you can't pay goes on
// the power bill, paid overnight (BottleFilament.BillNight); an unpaid bill
// cuts the converter off until it's paid.
[HarmonyLib.HarmonyPatch(typeof(CurrentConverterHelper), "CanSupply")]
public static class PowerBillCanPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(GameItem converter, int amount, ref bool __result)
    {
        if (!Features.Enabled("power_bill"))
        {
            return;
        }

        if (BottleFilament.CutOff)
        {
            __result = false;
            return;
        }

        if (!__result && converter != null && CurrentConverterHelper.IsOn(converter) && !CurrentConverterHelper.IsBlackedOut() && !CurrentConverterHelper.isNightCycle)
        {
            __result = true;
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(CurrentConverterHelper), "Supply")]
public static class PowerBillSupplyPatch
{
    private static float _toldAt = -100f;

    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix(GameItem converter, int amount, ref bool __result)
    {
        bool skip = false;
        bool ok = false;
        ModSafety.Try("PowerBillSupplyPatch.Prefix", () =>
        {
            if (!Features.Enabled("power_bill") || converter == null || CurrentConverterHelper.isNightCycle)
            {
                return;
            }

            if (BottleFilament.CutOff)
            {
                skip = true;
                Tell(string.Format(Tr.T("The power company cut off your Current Converter: {0}₵ unpaid. It's billed again tonight."), BottleFilament.Tab));
                return;
            }

            int due = CurrentConverterHelper.ToCredits(amount, CurrentConverterHelper.GetRate(converter));
            if (PlayerStore.Instance == null || PlayerStore.Instance.CanPay(due) || !CurrentConverterHelper.IsOn(converter) || CurrentConverterHelper.IsBlackedOut())
            {
                return;
            }

            skip = true;
            ok = true;
            BottleFilament.Tab += due;
            Tell(string.Format(Tr.T("Not enough cash: {0}₵ of power goes on your power bill ({1}₵ owed), paid tonight."), due, BottleFilament.Tab));
        });

        if (skip)
        {
            __result = ok;
            return false;
        }

        return true;
    }

    // Once every few seconds: machines draw often.
    private static void Tell(string text)
    {
        float now = UnityEngine.Time.realtimeSinceStartup;
        if (now - _toldAt < 5f)
        {
            return;
        }

        _toldAt = now;
        Notice.Toast(text);
    }
}
