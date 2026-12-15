using System;
using System.Collections.Generic;
using UnityEngine;

// Which monitor the game window opens on. The game has no such option; with
// two screens it opens wherever the system puts it. Picked here, it moves
// right away and again at every start.
public static class MonitorSetting
{
    private static ConfigEntry<string> _entry;
    private static readonly List<DisplayInfo> Displays = new List<DisplayInfo>();
    private static string Default { get { return Tr.T("Wherever the system puts it"); } }

    public static void Define()
    {
        if (_entry != null)
        {
            return;
        }

        List<string> choices = new List<string> { Default };
        try
        {
            Screen.GetDisplayLayout(Displays);
            for (int i = 0; i < Displays.Count; i++)
            {
                choices.Add(Label(i));
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[MoreConsequences] Monitor list unavailable: " + e.Message);
        }

        ModConfig cfg = ModConfig.For("local.silent.moreconsequences");
        _entry = cfg.Define("monitor", Default, "Interface", () => Tr.T("Monitor"), choices.ToArray(),
            () => Tr.T("Which monitor the game opens on. It moves as soon as you pick one, and every time the game starts."));
        _entry.OnChanged += v => ModSafety.Try("MonitorSetting.Changed", Apply);

        // Also in the game's own Options, under Display, where you'd look for it.
        string[] list = choices.ToArray();
        ModHelper.AddGameOptionDropdown("local.silent.moreconsequences", "display", "monitor", () => Tr.T("Monitor"),
            () => list,
            () => Math.Max(0, Array.IndexOf(list, _entry.Value)),
            i => _entry.Set(i >= 0 && i < list.Length ? list[i] : Default),
            () => Tr.T("Which monitor the game opens on. It moves as soon as you pick one, and every time the game starts."));

        GameObject host = new GameObject("MoreConsequences_Monitor");
        UnityEngine.Object.DontDestroyOnLoad(host);
        host.AddComponent<MonitorPump>();
    }

    private static string Label(int i)
    {
        DisplayInfo d = Displays[i];
        string name = string.IsNullOrEmpty(d.name) ? "" : " " + d.name;
        return string.Format(Tr.T("Monitor {0}"), i + 1) + name + " (" + d.width + "x" + d.height + ")";
    }

    public static void Apply()
    {
        if (_entry == null || string.IsNullOrEmpty(_entry.Value) || _entry.Value == Default)
        {
            return;
        }

        Displays.Clear();
        Screen.GetDisplayLayout(Displays);
        for (int i = 0; i < Displays.Count; i++)
        {
            if (Label(i) != _entry.Value)
            {
                continue;
            }

            DisplayInfo target = Displays[i];
            DisplayInfo now = Screen.mainWindowDisplayInfo;
            if (now.name == target.name && now.width == target.width && now.height == target.height && now.workArea.x == target.workArea.x && now.workArea.y == target.workArea.y)
            {
                return;
            }

            // Centred on the new screen (in fullscreen it fills it).
            Vector2Int at = new Vector2Int(Math.Max(0, (target.width - Screen.width) / 2), Math.Max(0, (target.height - Screen.height) / 2));
            Screen.MoveMainWindowTo(ref target, at);
            Debug.Log("[MoreConsequences] Moved the game window to " + _entry.Value + ".");
            return;
        }
    }
}

// Applies the saved choice once the window exists.
public class MonitorPump : MonoBehaviour
{
    private int _frames;

    private void Update()
    {
        if (++_frames == 30)
        {
            ModSafety.Try("MonitorSetting.Startup", MonitorSetting.Apply);
            enabled = false;
        }
    }
}
