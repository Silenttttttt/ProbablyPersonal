using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The people of the run (1.0.72).
//
// The game's run summary (shown when a run ends) has tabs for money, the
// station and Security. A "People" tab is added: what became of the people
// you dealt with, from the mod's records. Who trusted you, who held a grudge,
// who you killed (and which of them were augs), who went to holding on your
// word, and the taken still out there.
public static class RunEpilogue
{
    private static CustomUIBuilder _pageBuilder;
    private static readonly Color Cream = new Color(0.82f, 0.78f, 0.65f);
    private static readonly Color Grey = new Color(0.66f, 0.68f, 0.65f);
    private static readonly Color Teal = new Color(0.54f, 0.75f, 0.73f);
    private static readonly Color Rust = new Color(0.78f, 0.42f, 0.36f);

    public static void Capture(CustomUIBuilder b)
    {
        _pageBuilder = b;
    }

    public static void AddTab(List<GameObject> pages, List<CustomUIElement> tabs, List<Sprite> sprites)
    {
        CustomUIBuilder any = _pageBuilder;
        _pageBuilder = null;
        if (any == null || pages == null || pages.Count == 0 || tabs == null || tabs.Count == 0 || !Features.Enabled("run_epilogue"))
        {
            return;
        }

        AddPage(any, pages, tabs, sprites, Tr.T("Your Run"), FillRun);
        AddPage(any, pages, tabs, sprites, Tr.T("People"), Fill);
    }

    private static void AddPage(CustomUIBuilder any, List<GameObject> pages, List<CustomUIElement> tabs, List<Sprite> sprites, string title, Action<CustomUIBuilder> fill)
    {
        CustomUIManager manager = CustomUIManager.Instance;
        RectTransform host = pages[0].transform.parent as RectTransform;
        RectTransform tabRow = tabs[0].root != null ? tabs[0].root.transform.parent as RectTransform : null;
        if (manager == null || host == null || tabRow == null)
        {
            return;
        }

        GameObject page = new GameObject("page_mc", typeof(RectTransform));
        page.transform.SetParent(host, false);
        VerticalLayoutGroup layout = page.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 14f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        pages.Add(page);
        CustomUIBuilder pb = new CustomUIBuilder(manager, any.Handle, (RectTransform)page.transform);
        try
        {
            fill(pb);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[MoreConsequences] run summary page " + title + ": " + ex.Message);
        }

        page.SetActive(false);
        int index = pages.Count - 1;
        CustomUIBuilder tb = new CustomUIBuilder(manager, any.Handle, tabRow);
        tb.AddButton(title, () => Select(index));
        CustomUIElement tab = tb.Last;
        tabs.Add(tab);
        sprites.Add(tab != null && tab.button != null && tab.button.image != null ? tab.button.image.sprite : null);
    }

    private static void Call(string method, params object[] args)
    {
        HarmonyLib.AccessTools.Method(typeof(RunSummaryUI), method).Invoke(null, args);
    }

    private static void Stat(CustomUIBuilder b, string label, string value, Color color)
    {
        Call("StatPanel", b, label, value, color);
    }

    // The run in numbers: the same boxes and highlights as the game's Overview.
    private static void FillRun(CustomUIBuilder b)
    {
        List<Person> all = People.State.All.Values.Where(p => !p.OffScreen && p.Visits > 0).ToList();
        List<FateEvent> ledger = People.State.Ledger ?? new List<FateEvent>();
        int trusted = all.Count(p => p.Fate == People.Alive && !p.Grudge && p.GoodTrades >= 6);
        int grudges = all.Count(p => p.Fate == People.Alive && p.Grudge);
        List<string> killed = ledger.Where(e => e.Kind == "killed").Select(e => e.Name).Distinct().ToList();
        int augKills = killed.Count(n => all.Any(p => p.Name == n && p.AugDay >= 0));
        int heldUp = Math.Max(all.Sum(p => p.HeldUp), Confiscation.State.Robberies != null ? Confiscation.State.Robberies.Count : 0);
        int reported = ledger.Where(e => e.Kind == "arrested").Select(e => e.Name).Distinct().Count();
        int wrong = ledger.Where(e => e.Kind == "wrongly reported").Select(e => e.Name).Distinct().Count();
        // Saves from before the tally: what each person remembers of your last answer.
        int helped = Math.Max(RunTally.Get("plea_kept"), all.Count(p => p.PleaWord == "kept" && p.PleaWordFrom == null));
        int refused = Math.Max(RunTally.Get("plea_cold") + RunTally.Get("plea_honest"), all.Count(p => (p.PleaWord == "cold" || p.PleaWord == "honest") && p.PleaWordFrom == null));
        int broke = Math.Max(RunTally.Get("plea_broke") + RunTally.Get("plea_short"), all.Count(p => (p.PleaWord == "broke" || p.PleaWord == "short") && p.PleaWordFrom == null));
        PlayerStore store = PlayerStore.Instance;

        b.BeginRow(14f);
        Stat(b, Tr.T("Regulars Who Trusted You"), trusted.ToString(), Teal);
        Stat(b, Tr.T("Holding a Grudge"), grudges.ToString(), grudges > trusted ? Rust : Cream);
        Stat(b, Tr.T("People Killed"), (killed.Count - augKills) + (augKills > 0 ? "  (+" + augKills + Tr.T(" taken") + ")" : ""), killed.Count - augKills > 0 ? Rust : Cream);
        Stat(b, Tr.T("Held Up at Gunpoint"), heldUp.ToString(), heldUp > 0 ? Rust : Cream);
        b.End();
        b.BeginRow(14f);
        Stat(b, Tr.T("Reported to Security"), reported + (wrong > 0 ? "  (" + wrong + Tr.T(" innocent") + ")" : ""), Cream);
        Stat(b, Tr.T("Pleas Helped / Refused"), helped + " / " + refused, helped >= refused ? Teal : Rust);
        Stat(b, Tr.T("Security Fines"), RunTally.Get("fines") + " ₵", Cream);
        Stat(b, Tr.T("Aug Presence"), (store != null ? store.augPresence : 0) + "%", store != null && store.augPresence >= 70 ? Rust : Cream);
        b.End();

        List<KeyValuePair<string, string>> hl = new List<KeyValuePair<string, string>>();
        Person friend = all.Where(p => p.Fate == People.Alive && !p.Grudge && p.GoodTrades >= 6).OrderByDescending(p => p.GoodTrades).FirstOrDefault();
        if (friend != null)
        {
            hl.Add(new KeyValuePair<string, string>(Tr.T("Closest Regular"), string.Format(Tr.T("{0}, trust {1}"), friend.Name, friend.GoodTrades)));
        }

        Person enemy = all.Where(p => p.Fate == People.Alive && p.Grudge).OrderByDescending(p => p.Fury * 10 + p.Shot * 5 + p.HeldUp * 3 + p.CaughtLying).FirstOrDefault();
        if (enemy != null)
        {
            hl.Add(new KeyValuePair<string, string>(Tr.T("Worst Enemy"), enemy.Name + (string.IsNullOrEmpty(enemy.GrudgeWhy) ? "" : ": " + People.WhyText(enemy.GrudgeWhy, false))));
        }

        FateEvent lastKill = ledger.LastOrDefault(e => e.Kind == "killed");
        if (lastKill != null)
        {
            hl.Add(new KeyValuePair<string, string>(Tr.T("Last Killing"), string.Format(Tr.T("{0}, day {1}"), lastKill.Name, lastKill.Day)));
        }

        if (broke > 0)
        {
            hl.Add(new KeyValuePair<string, string>(Tr.T("Broken Promises"), string.Format(Tr.T("\"I'll see what I can do\", then little or nothing: {0}"), broke)));
        }

        int taken = Confiscation.State.TimesTaken + RunTally.Get("autopsy_cleared");
        if (taken > 0 || RunTally.Get("confiscated") > 0)
        {
            hl.Add(new KeyValuePair<string, string>(Tr.T("Shotgun Confiscated"), string.Format(Tr.T("taken {0}, cleared by an autopsy {1}"), Math.Max(RunTally.Get("confiscated"), Confiscation.State.TimesTaken), RunTally.Get("autopsy_cleared"))));
        }

        int silenced = RunTally.Get("witness_withdrew"), talked = RunTally.Get("witness_refused");
        if (silenced + talked > 0)
        {
            hl.Add(new KeyValuePair<string, string>(Tr.T("Wild's Fixer"), string.Format(Tr.T("withdrew {0}, went to Security {1}"), silenced, talked)));
        }

        int lies = all.Sum(p => p.CaughtLying);
        if (lies > 0)
        {
            hl.Add(new KeyValuePair<string, string>(Tr.T("Lies Caught"), string.Format(Tr.T("false labels customers found: {0}"), lies)));
        }

        if (RunTally.Get("sold_out") > 0)
        {
            hl.Add(new KeyValuePair<string, string>(Tr.T("Given Up"), string.Format(Tr.T("detainees who named you: {0}"), RunTally.Get("sold_out"))));
        }

        int augCalls = RunTally.Get("aug_report_caught") + RunTally.Get("aug_report_escaped");
        if (augCalls > 0)
        {
            hl.Add(new KeyValuePair<string, string>(Tr.T("Security on Augs"), string.Format(Tr.T("taken away {0}, got out first {1}"), RunTally.Get("aug_report_caught"), RunTally.Get("aug_report_escaped"))));
        }

        if (RunTally.Get("bulletin_broken") > 0)
        {
            hl.Add(new KeyValuePair<string, string>(Tr.T("Security Bulletins"), string.Format(Tr.T("broken: {0}"), RunTally.Get("bulletin_broken"))));
        }

        if (RunTally.Get("citations") > 0)
        {
            hl.Add(new KeyValuePair<string, string>(Tr.T("Citations"), string.Format(Tr.T("slips from Security: {0}"), RunTally.Get("citations"))));
        }

        if (hl.Count == 0)
        {
            return;
        }

        Line(b, Tr.T("What Stood Out"), 22f, Cream, true);
        for (int i = 0; i < hl.Count && i < 9; i += 3)
        {
            b.BeginRow(36f);
            for (int j = i; j < Math.Min(i + 3, hl.Count); j++)
            {
                b.BeginColumn(2f);
                Call("FixedWidth", b.CurrentContainer, 376f);
                Call("ExpandChildrenWidth", b.CurrentContainer);
                Line(b, hl[j].Key, 16f, Teal);
                Line(b, hl[j].Value, 20f, Grey);
                b.End();
            }

            b.End();
        }
    }

    private static void Select(int index)
    {
        ModSafety.Try("RunEpilogue.Select", () =>
        {
            HarmonyLib.AccessTools.Method(typeof(RunSummaryUI), "SelectPage").Invoke(null, new object[] { index });
        });
    }

    private static void Line(CustomUIBuilder b, string text, float size, Color color, bool bold = false)
    {
        b.AddLabel(text ?? "");
        TextMeshProUGUI t = b.Last != null ? b.Last.text : null;
        if (t != null)
        {
            t.enableAutoSizing = false;
            t.fontSize = size;
            t.color = color;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.enableWordWrapping = true;
            t.raycastTarget = false;
        }
    }

    private static string Names(IEnumerable<string> names, int max)
    {
        List<string> all = names.Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList();
        if (all.Count == 0)
        {
            return "";
        }

        if (all.Count <= max)
        {
            return News.JoinNames(all);
        }

        return string.Format(Tr.T("{0} and {1} others"), string.Join(", ", all.Take(max).ToArray()), all.Count - max);
    }

    private static void Fill(CustomUIBuilder b)
    {
        Line(b, Tr.T("What became of them"), 24f, Cream, true);
        List<Person> all = People.State.All.Values.Where(p => !p.OffScreen && p.Visits > 0).ToList();
        List<FateEvent> ledger = People.State.Ledger ?? new List<FateEvent>();
        Line(b, string.Format(Tr.T("You dealt with {0} people at your counter."), all.Count), 20f, Grey);

        List<Person> trusted = all.Where(p => p.Fate == People.Alive && !p.Grudge && p.GoodTrades >= 6).OrderByDescending(p => p.GoodTrades).ToList();
        if (trusted.Count > 0)
        {
            Line(b, string.Format(Tr.T("{0} trusted you: {1}."), trusted.Count, Names(trusted.Select(p => p.Name), 5)), 20f, Teal);
        }

        List<Person> grudges = all.Where(p => p.Fate == People.Alive && p.Grudge).ToList();
        if (grudges.Count > 0)
        {
            Line(b, string.Format(Tr.T("{0} still hold a grudge: {1}."), grudges.Count, Names(grudges.Select(p => p.Name), 5)), 20f, Rust);
        }

        List<string> killed = ledger.Where(e => e.Kind == "killed").Select(e => e.Name).Distinct().ToList();
        if (killed.Count > 0)
        {
            List<string> augs = killed.Where(n => all.Any(p => p.Name == n && p.AugDay >= 0)).ToList();
            List<string> people = killed.Except(augs).ToList();
            if (augs.Count > 0)
            {
                Line(b, string.Format(Tr.T("You shot {0} people the augs had taken: {1}."), augs.Count, Names(augs, 5)), 20f, Teal);
            }

            if (people.Count > 0)
            {
                Line(b, string.Format(Tr.T("You killed {0} people who were no aug: {1}."), people.Count, Names(people, 5)), 20f, Rust);
            }
        }

        List<string> arrested = ledger.Where(e => e.Kind == "arrested").Select(e => e.Name).Distinct().ToList();
        if (arrested.Count > 0)
        {
            Line(b, string.Format(Tr.T("{0} went to Security holding on your word: {1}."), arrested.Count, Names(arrested, 5)), 20f, Grey);
        }

        List<string> wrong = ledger.Where(e => e.Kind == "wrongly reported").Select(e => e.Name).Distinct().ToList();
        if (wrong.Count > 0)
        {
            Line(b, string.Format(Tr.T("{0} you reported had done nothing: {1}."), wrong.Count, Names(wrong, 5)), 20f, Rust);
        }

        List<Person> taken = all.Where(p => p.Fate == People.Alive && p.AugDay >= 0).ToList();
        if (taken.Count > 0)
        {
            Line(b, string.Format(Tr.T("{0} people the augs took are still out there, wearing faces you knew: {1}."), taken.Count, Names(taken.Select(p => p.Name), 5)), 20f, Rust);
        }

        if (trusted.Count == 0 && grudges.Count == 0 && killed.Count == 0 && arrested.Count == 0)
        {
            Line(b, Tr.T("Nobody here will remember the shop for long, for better or worse."), 20f, Grey);
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(RunSummaryUI), "BuildCrime")]
public static class RunEpilogueCapturePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(CustomUIBuilder b)
    {
        RunEpilogue.Capture(b);
    }
}

[HarmonyLib.HarmonyPatch(typeof(RunSummaryUI), "Build")]
public static class RunEpiloguePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(List<GameObject> ___pages, List<CustomUIElement> ___tabs, List<Sprite> ___tabNormalSprites)
    {
        ModSafety.Try("RunEpiloguePatch.Postfix", () => RunEpilogue.AddTab(___pages, ___tabs, ___tabNormalSprites));
    }
}
