using UnityEngine;

// The game's Scavenge panel sits at a fixed spot in the corner. At some
// resolutions (and with a second pocket open) the Ground / Pocket / Backpack
// windows reach under it and it covers Pocket #2. While the panel is up,
// it moves above those windows whenever they overlap.
public class ScavPanelKeeper : MonoBehaviour
{
    private const string WindowsPath = "WindowUICanvas/WindowRootObject/Node/Window (Ground) Node";
    private float _next;

    private void Update()
    {
        if (Time.unscaledTime < _next)
        {
            return;
        }

        _next = Time.unscaledTime + 0.5f;
        ModSafety.Try("ScavPanelKeeper", Keep);
    }

    private void Keep()
    {
        // The visible box is the "Panel" child; the windows' own root has no
        // size, so measure everything drawn under it.
        Transform box = transform.Find("Panel");
        RectTransform panel = (box != null ? box : transform) as RectTransform;
        GameObject win = GameObject.Find(WindowsPath);
        if (panel == null || win == null || !win.activeInHierarchy)
        {
            return;
        }

        Rect p = ScreenRect(panel);
        Rect w = new Rect();
        bool any = false;
        foreach (RectTransform rt in win.GetComponentsInChildren<RectTransform>())
        {
            if (rt.rect.width < 1f || rt.rect.height < 1f)
            {
                continue;
            }

            Rect r = ScreenRect(rt);
            w = any ? Rect.MinMaxRect(Mathf.Min(w.xMin, r.xMin), Mathf.Min(w.yMin, r.yMin), Mathf.Max(w.xMax, r.xMax), Mathf.Max(w.yMax, r.yMax)) : r;
            any = true;
        }

        if (!any || !p.Overlaps(w))
        {
            return;
        }

        // Up until its bottom clears the top of the windows, if the screen has room.
        float lift = w.yMax + 8f - p.yMin;
        if (p.yMax + lift > Screen.height)
        {
            return;
        }

        Camera cam = CameraOf(panel);
        RectTransform parent = panel.parent as RectTransform;
        Vector2 from = new Vector2(p.xMin, p.yMin);
        Vector3 a, b;
        if (parent == null
            || !RectTransformUtility.ScreenPointToWorldPointInRectangle(parent, from, cam, out a)
            || !RectTransformUtility.ScreenPointToWorldPointInRectangle(parent, from + new Vector2(0f, lift), cam, out b))
        {
            return;
        }

        panel.position += b - a;
    }

    private static Camera CameraOf(RectTransform rt)
    {
        Canvas canvas = rt.GetComponentInParent<Canvas>();
        return canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
    }

    private static Rect ScreenRect(RectTransform rt)
    {
        Vector3[] c = new Vector3[4];
        rt.GetWorldCorners(c);
        Camera cam = CameraOf(rt);
        Vector2 lo = RectTransformUtility.WorldToScreenPoint(cam, c[0]);
        Vector2 hi = RectTransformUtility.WorldToScreenPoint(cam, c[2]);
        return Rect.MinMaxRect(Mathf.Min(lo.x, hi.x), Mathf.Min(lo.y, hi.y), Mathf.Max(lo.x, hi.x), Mathf.Max(lo.y, hi.y));
    }
}

[HarmonyLib.HarmonyPatch(typeof(MapUIManager), "UpdateScavUI")]
public static class ScavPanelPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(MapUIManager __instance)
    {
        ModSafety.Try("ScavPanelPatch.Postfix", () =>
        {
            GameObject panel = __instance != null ? __instance.UIScavengingPanel : null;
            if (panel != null && panel.GetComponent<ScavPanelKeeper>() == null)
            {
                panel.AddComponent<ScavPanelKeeper>();
            }
        });
    }
}
