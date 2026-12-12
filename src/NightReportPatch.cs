using System.Collections.Generic;
using System.Text.RegularExpressions;

// The morning report shrinks every line to fit the longest list, so a bloody
// night (three deaths, each with people who now know who did it) left the
// whole report in tiny print. Lines of the same kind are folded into one:
// "A, B and C are dead and will not be back."
public static class NightReport
{
    private static readonly Regex Dead = new Regex(@"^<color=(#[0-9A-Fa-f]+)>(.+?) is dead\. (?:He|She|They) will not be back\.</color>$");
    private static readonly Regex Knows = new Regex(@"^<color=(#[0-9A-Fa-f]+)>(.+?) knows? who killed (?:him|her|them)\. Expect a visit\.</color>$");

    public static void Condense(List<string> logs)
    {
        if (logs == null || logs.Count < 2)
        {
            return;
        }

        Fold(logs, Dead, names => Join(names) + (names.Count == 1 ? " is" : " are") + " dead and will not be back.");
        Fold(logs, Knows, names => Join(names) + (names.Count == 1 ? " knows who did it. Expect a visit." : " know who did it. Expect visits."));
    }

    private static void Fold(List<string> logs, Regex pattern, System.Func<List<string>, string> say)
    {
        List<string> names = new List<string>();
        string color = null;
        int first = -1;
        for (int i = 0; i < logs.Count; i++)
        {
            Match m = pattern.Match(logs[i] ?? "");
            if (!m.Success)
            {
                continue;
            }

            if (first < 0)
            {
                first = i;
                color = m.Groups[1].Value;
            }

            names.Add(m.Groups[2].Value);
        }

        if (names.Count < 2)
        {
            return;
        }

        logs.RemoveAll(l => pattern.IsMatch(l ?? ""));
        logs.Insert(System.Math.Min(first, logs.Count), "<color=" + color + ">" + say(names) + "</color>");
    }

    private static string Join(List<string> names)
    {
        return names.Count == 1 ? names[0] : string.Join(", ", names.GetRange(0, names.Count - 1).ToArray()) + " and " + names[names.Count - 1];
    }
}

[HarmonyLib.HarmonyPatch(typeof(StartOfDayUIManager), "InitPanel")]
public static class NightReportPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    // The game then sizes every line down to the smallest; a long line that
    // shrank to fit on one row took the whole report with it. Lines wrap
    // instead, at a size you can read.

    public static void Postfix(StartOfDayUIManager __instance)
    {
        ModSafety.Try("NightReport.Readable", () =>
        {
            if (__instance != null && __instance.contentGroupObject != null)
            {
                __instance.contentGroupObject.AddComponent<NightReportSizer>();
            }
        });
    }

    public static void Prefix()
    {
        ModSafety.Try("NightReport.Condense", () =>
        {
            if (PlayerStore.Instance != null)
            {
                NightReport.Condense(PlayerStore.Instance.nightLogs);
            }
        });
    }
}

// Runs once, after the game has sized the report's lines.
public class NightReportSizer : UnityEngine.MonoBehaviour
{
    private const float Readable = 16f;
    private int _frames;

    private void Update()
    {
        if (++_frames < 3)
        {
            return;
        }

        ModSafety.Try("NightReport.Resize", () =>
        {
            foreach (TMPro.TextMeshProUGUI t in GetComponentsInChildren<TMPro.TextMeshProUGUI>(true))
            {
                t.enableAutoSizing = false;
                t.enableWordWrapping = true;
                if (t.fontSize < Readable)
                {
                    t.fontSize = Readable;
                }

                // A line that wraps needs the height of all its rows, or it
                // runs into the next one.
                float width = t.rectTransform.rect.width;
                if (width > 10f)
                {
                    float h = t.GetPreferredValues(t.text, width, 0f).y;
                    UnityEngine.UI.LayoutElement le = t.GetComponent<UnityEngine.UI.LayoutElement>() ?? t.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                    le.minHeight = h;
                    le.preferredHeight = h;
                }
            }

            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate((UnityEngine.RectTransform)transform);
        });
        Destroy(this);
    }
}
