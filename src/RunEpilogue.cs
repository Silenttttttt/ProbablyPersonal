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

        CustomUIManager manager = CustomUIManager.Instance;
        RectTransform host = pages[0].transform.parent as RectTransform;
        RectTransform tabRow = tabs[0].root != null ? tabs[0].root.transform.parent as RectTransform : null;
        if (manager == null || host == null || tabRow == null)
        {
            return;
        }

        GameObject page = new GameObject("page_people", typeof(RectTransform));
        page.transform.SetParent(host, false);
        VerticalLayoutGroup layout = page.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 10f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        pages.Add(page);
        CustomUIBuilder pb = new CustomUIBuilder(manager, any.Handle, (RectTransform)page.transform);
        try
        {
            Fill(pb);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[MoreConsequences] run summary People page: " + ex.Message);
        }

        page.SetActive(false);
        int index = pages.Count - 1;
        CustomUIBuilder tb = new CustomUIBuilder(manager, any.Handle, tabRow);
        tb.AddButton(Tr.T("People"), () => Select(index));
        CustomUIElement tab = tb.Last;
        tabs.Add(tab);
        sprites.Add(tab != null && tab.button != null && tab.button.image != null ? tab.button.image.sprite : null);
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
