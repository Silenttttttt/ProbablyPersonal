using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The Nightly Report shrank every line to the smallest size any line needed
// to fit its box, down to 11pt: on a busy morning the whole report became
// unreadable. Lines now keep a readable size and the list scrolls (1.0.98).
[HarmonyLib.HarmonyPatch(typeof(StartOfDayUIManager), "InitPanel")]
public static class ReportScrollPatch
{
    private const float Size = 20f;

    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StartOfDayUIManager __instance)
    {
        Apply(__instance);
    }

    public static void Apply(StartOfDayUIManager __instance)
    {
        ModSafety.Try("ReportScroll", () =>
        {
            GameObject group = __instance.contentGroupObject;
            if (group == null)
            {
                return;
            }

            ScrollRect scroll = Scrollable(group.GetComponent<RectTransform>());
            foreach (TextMeshProUGUI t in group.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                t.enableAutoSizing = false;
                t.fontSize = Size;
                t.overflowMode = TextOverflowModes.Overflow;
            }

            if (scroll != null)
            {
                Canvas.ForceUpdateCanvases();
                scroll.verticalNormalizedPosition = 1f;
            }
        });
    }

    // Puts the line list in a scroll view the size of the box it had.
    private static ScrollRect Scrollable(RectTransform content)
    {
        if (content == null)
        {
            return null;
        }

        ScrollRect existing = content.GetComponentInParent<ScrollRect>();
        if (existing != null && existing.content == content)
        {
            return existing;
        }

        RectTransform box = new GameObject("pp_report_scroll", typeof(RectTransform)).GetComponent<RectTransform>();
        box.SetParent(content.parent, false);
        box.SetSiblingIndex(content.GetSiblingIndex());
        box.anchorMin = content.anchorMin;
        box.anchorMax = content.anchorMax;
        box.pivot = content.pivot;
        box.anchoredPosition = content.anchoredPosition;
        box.sizeDelta = content.sizeDelta;
        LayoutElement keep = content.GetComponent<LayoutElement>();
        if (keep != null)
        {
            LayoutElement copy = box.gameObject.AddComponent<LayoutElement>();
            copy.minHeight = keep.minHeight;
            copy.preferredHeight = keep.preferredHeight;
            copy.flexibleHeight = keep.flexibleHeight;
            copy.minWidth = keep.minWidth;
            copy.preferredWidth = keep.preferredWidth;
            copy.flexibleWidth = keep.flexibleWidth;
        }

        box.gameObject.AddComponent<RectMask2D>();
        // A raycast target so the wheel scrolls anywhere over the list.
        Image hit = box.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);

        content.SetParent(box, false);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0f, content.sizeDelta.y);
        ContentSizeFitter fit = content.GetComponent<ContentSizeFitter>() ?? content.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

        ScrollRect scroll = box.gameObject.AddComponent<ScrollRect>();
        scroll.content = content;
        scroll.viewport = box;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;

        // A thin bar on the right, so a longer report shows there's more.
        content.sizeDelta = new Vector2(-14f, content.sizeDelta.y);
        content.anchoredPosition = new Vector2(-7f, 0f);
        RectTransform track = new GameObject("pp_report_bar", typeof(RectTransform)).GetComponent<RectTransform>();
        track.SetParent(box, false);
        track.anchorMin = new Vector2(1f, 0f);
        track.anchorMax = new Vector2(1f, 1f);
        track.pivot = new Vector2(1f, 0.5f);
        track.sizeDelta = new Vector2(6f, 0f);
        track.anchoredPosition = Vector2.zero;
        track.gameObject.AddComponent<Image>().color = new Color(0.55f, 0.2f, 0.15f, 0.15f);
        RectTransform handle = new GameObject("handle", typeof(RectTransform)).GetComponent<RectTransform>();
        handle.SetParent(track, false);
        handle.anchorMin = Vector2.zero;
        handle.anchorMax = Vector2.one;
        handle.sizeDelta = Vector2.zero;
        Image grip = handle.gameObject.AddComponent<Image>();
        grip.color = new Color(0.62f, 0.2f, 0.12f, 0.85f);
        Scrollbar bar = track.gameObject.AddComponent<Scrollbar>();
        bar.handleRect = handle;
        bar.targetGraphic = grip;
        bar.direction = Scrollbar.Direction.BottomToTop;
        scroll.verticalScrollbar = bar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        return scroll;
    }
}

// Loading a save made after the morning (102-Rev2 autosaves) rebuilds the
// report already shown that day through its own path; it gets the same
// readable lines and scroll.
[HarmonyLib.HarmonyPatch]
public static class ReportScrollRestorePatch
{
    public static bool Prepare() { return ModPatches.Open && TargetMethod() != null; }

    public static System.Reflection.MethodBase TargetMethod()
    {
        return HarmonyLib.AccessTools.Method(typeof(StartOfDayUIManager), "RestoreShownReport");
    }

    public static void Postfix(StartOfDayUIManager __instance)
    {
        ReportScrollPatch.Apply(__instance);
    }
}
