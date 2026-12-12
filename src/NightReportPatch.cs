using System.Collections.Generic;
using System.Text.RegularExpressions;

// The morning report shrinks every line to fit the longest list, so a bloody
// night (three deaths, each with people who now know who did it) left the
// whole report in tiny print. Lines of the same kind are folded into one:
// "You shot A, B and C dead at your counter. They will not be back."
public static class NightReport
{
    private static readonly Regex Dead = new Regex(@"^<color=(#[0-9A-Fa-f]+)>You shot (.+?) dead at your counter\. (?:He|She|They) will not be back\.</color>$");
    private static readonly Regex Knows = new Regex(@"^<color=(#[0-9A-Fa-f]+)>(.+?) knows? who killed (?:him|her|them)\. Expect a visit\.</color>$");

    public static void Condense(List<string> logs)
    {
        if (logs == null || logs.Count < 2)
        {
            return;
        }

        Fold(logs, Dead, names => Tr.T("You shot ") + News.JoinNames(names) + Tr.T(" dead at your counter. None of them will be back."));
        Fold(logs, Knows, names => News.JoinNames(names) + (names.Count == 1 ? Tr.T(" knows who did it. Expect a visit.") : Tr.T(" know who did it. Expect visits.")));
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
            // Another mod (Pen's QoL Tweaks) already made the report scroll:
            // its lines don't need to fit the box, so leave its layout alone.
            if (GetComponentInParent<UnityEngine.UI.ScrollRect>() != null)
            {
                return;
            }

            // The game gives every line an equal share of a fixed box and shrinks
            // them all to the smallest. Instead: lines stack at their own wrapped
            // height, at the biggest size (16 down to 11) where they all fit.
            UnityEngine.RectTransform area = (UnityEngine.RectTransform)transform;
            UnityEngine.UI.VerticalLayoutGroup vlg = GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            float pad = vlg != null ? vlg.padding.left + vlg.padding.right : 0f;
            float gap = vlg != null ? vlg.spacing : 0f;
            float width = area.rect.width - pad;
            float room = area.rect.height - (vlg != null ? vlg.padding.top + vlg.padding.bottom : 0f);
            System.Collections.Generic.List<TMPro.TextMeshProUGUI> lines = new System.Collections.Generic.List<TMPro.TextMeshProUGUI>();
            foreach (UnityEngine.Transform child in transform)
            {
                TMPro.TextMeshProUGUI t = child.GetComponent<TMPro.TextMeshProUGUI>();
                if (t != null && child.gameObject.activeSelf)
                {
                    lines.Add(t);
                }
            }

            if (lines.Count == 0 || width < 50f || room < 20f)
            {
                return;
            }

            float size = Readable;
            float[] heights = new float[lines.Count];
            for (; size >= 11f; size -= 0.5f)
            {
                float total = gap * (lines.Count - 1);
                for (int i = 0; i < lines.Count; i++)
                {
                    lines[i].enableAutoSizing = false;
                    lines[i].enableWordWrapping = true;
                    lines[i].fontSize = size;
                    heights[i] = lines[i].GetPreferredValues(lines[i].text, width, 0f).y;
                    total += heights[i];
                }

                if (total <= room)
                {
                    break;
                }
            }

            if (vlg != null)
            {
                vlg.childForceExpandHeight = false;
                vlg.childControlHeight = true;
            }

            for (int i = 0; i < lines.Count; i++)
            {
                UnityEngine.UI.LayoutElement le = lines[i].GetComponent<UnityEngine.UI.LayoutElement>() ?? lines[i].gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                le.minHeight = heights[i];
                le.preferredHeight = heights[i];
                le.flexibleHeight = 0f;
            }

            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(area);
        });
        Destroy(this);
    }
}
