using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// A "People" tab next to Calendar / Nightly Report / Status: everyone you
// have met, the web of ties around whoever you pick, and what you know about
// them. People you have only heard about (mentioned at the counter, never
// walked in) show as a "?" with their name. The dead and the jailed are marked.
public static class PeopleNetwork
{
    private static Button _button;
    private static GameObject _section;
    private static readonly Color Ink = new Color32(43, 47, 58, 255);
    private static readonly Color Soft = new Color32(94, 90, 82, 255);
    private static readonly Color Bad = new Color32(156, 55, 56, 255);
    private static readonly Color Unknown = new Color32(58, 52, 64, 255);

    public static void Ensure(AdvCalendarUIManager m)
    {
        if (m == null || m.statusButton == null || m.statusSection == null)
        {
            return;
        }

        if (_button != null && _section != null)
        {
            return;
        }

        // The button: a copy of Status, one step to the right.
        Button status = m.statusButton;
        GameObject b = UnityEngine.Object.Instantiate(status.gameObject, status.transform.parent);
        b.name = "PeopleButton";
        foreach (Component comp in b.GetComponentsInChildren<Component>(true))
        {
            // A localiser on the copy would put "Status" back on its label.
            if (comp != null && !(comp is Transform) && !(comp is Graphic) && !(comp is Button) && !(comp is CanvasRenderer)
                && !(comp is LayoutElement) && comp.GetType().Name.IndexOf("Loc", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                UnityEngine.Object.Destroy(comp);
            }
        }

        foreach (TextMeshProUGUI t in b.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            t.text = "People";
        }

        if (status.transform.parent.GetComponent<LayoutGroup>() == null && m.nightlyReportButton != null)
        {
            RectTransform s = (RectTransform)status.transform;
            float step = s.anchoredPosition.x - ((RectTransform)m.nightlyReportButton.transform).anchoredPosition.x;
            ((RectTransform)b.transform).anchoredPosition = s.anchoredPosition + new Vector2(step, 0f);
        }

        _button = b.GetComponent<Button>();
        _button.onClick = new Button.ButtonClickedEvent();
        _button.onClick.AddListener(() => ModSafety.Try("PeopleNetwork.Show", () => Show(m)));
        _button.image.color = m.normalColor;

        // The section: same place and size as Status.
        RectTransform src = (RectTransform)m.statusSection.transform;
        _section = new GameObject("PeopleSection", typeof(RectTransform));
        RectTransform rt = (RectTransform)_section.transform;
        rt.SetParent(src.parent, false);
        rt.anchorMin = src.anchorMin;
        rt.anchorMax = src.anchorMax;
        rt.pivot = src.pivot;
        rt.anchoredPosition = src.anchoredPosition;
        rt.sizeDelta = src.sizeDelta;
        _section.SetActive(false);
    }

    public static void Hide(AdvCalendarUIManager m)
    {
        if (_section != null)
        {
            _section.SetActive(false);
        }

        if (_button != null && m != null)
        {
            _button.image.color = m.normalColor;
        }
    }

    private static void Show(AdvCalendarUIManager m)
    {
        m.OnAnySectionButtonClicked();
        _button.image.color = m.selectedColor;
        _section.SetActive(true);
        Build(m);
    }

    // --- layout ---
    // Three columns on the paper: everyone you've met (and, below, people you've
    // only heard of) as a grid of faces; the selected person's web, them in the
    // middle and their ties around, coloured by kind; and a details card for
    // whoever is under the mouse (or the selected person). Clicking a face,
    // in the grid or in the web, makes them the centre, so you can walk the
    // network from person to person.

    private static bool Seen(Person p)
    {
        return p != null && p.Visits > 0 && !p.OffScreen;
    }

    private static string Label(string kind)
    {
        switch (kind)
        {
            case "owes": return "owes them";
            case "owed": return "owed by them";
            case "family": case "partner": case "ex": case "friend": case "crew":
            case "rival": case "follows": case "leads": return kind;
            default: return "knows";
        }
    }

    private static Color KindColor(string kind)
    {
        switch (kind)
        {
            case "family": return new Color32(62, 118, 58, 255);
            case "partner": return new Color32(176, 66, 118, 255);
            case "ex": return new Color32(140, 100, 120, 255);
            case "friend": return new Color32(52, 98, 164, 255);
            case "crew": return new Color32(126, 92, 40, 255);
            case "rival": return Bad;
            case "owes": case "owed": return new Color32(176, 122, 22, 255);
            case "follows": case "leads": return new Color32(108, 72, 150, 255);
            default: return Soft;
        }
    }

    private static string Hex(Color c)
    {
        return "#" + ColorUtility.ToHtmlStringRGB(c);
    }

    // Their ties to people you have met or heard of, one per person.
    private static List<KeyValuePair<Person, string>> Ties(Person p, Dictionary<string, Person> all)
    {
        List<KeyValuePair<Person, string>> ties = new List<KeyValuePair<Person, string>>();
        HashSet<string> seen = new HashSet<string>();
        foreach (Link l in p.Links ?? new List<Link>())
        {
            Person q;
            if (l != null && l.To != null && seen.Add(l.To) && all.TryGetValue(l.To, out q) && (Seen(q) || q.OffScreen) && Kin.Known(p, q))
            {
                ties.Add(new KeyValuePair<Person, string>(q, l.Kind));
            }
        }

        return ties;
    }

    // The paper area of the calendar panel, under the tab buttons.
    private static readonly Vector2 AreaTopLeft = new Vector2(-590f, 262f);
    private static readonly Vector2 AreaSize = new Vector2(1180f, 640f);
    private const float GridW = 400f, WebX = 412f, WebW = 500f, InfoX = 924f, InfoW = 256f;
    private const float CellW = 78f, CellH = 92f, FaceW = 66f, FaceH = 49f;
    private const int MaxSpokes = 10;

    private static TMP_FontAsset _font;
    private static string _focus;
    private static GameObject _web;
    private static TextMeshProUGUI _info;
    private static readonly List<KeyValuePair<string, Image>> Frames = new List<KeyValuePair<string, Image>>();

    private static void Build(AdvCalendarUIManager m)
    {
        foreach (Transform child in _section.transform)
        {
            UnityEngine.Object.Destroy(child.gameObject);
        }

        Frames.Clear();
        _font = m.totalWealthTMP != null ? m.totalWealthTMP.font : null;
        ModSafety.Try("People.DedupeFaces", People.DedupeFaces);
        Dictionary<string, Person> all = People.State.All;
        GameObject area = New("Area", _section.transform, AreaTopLeft, AreaSize, centred: true);

        List<Person> met = all.Values.Where(Seen).OrderByDescending(p => p.Visits).ThenBy(p => p.Name).ToList();
        List<Person> heard = all.Values.Where(p => p.OffScreen && !string.IsNullOrEmpty(p.Name) && Ties(p, all).Count > 0).OrderBy(p => p.Name).ToList();
        if (met.Count == 0)
        {
            Text(area.transform, "You haven't met anyone yet.", 18f, Ink, new Vector2(0f, -20f), new Vector2(AreaSize.x, 30f), TextAlignmentOptions.Center);
            return;
        }

        Person focus;
        if (_focus == null || !all.TryGetValue(_focus, out focus) || !(Seen(focus) || focus.OffScreen))
        {
            focus = met.OrderByDescending(p => Ties(p, all).Count).First();
            _focus = focus.Id;
        }

        foreach (Person p in met)
        {
            FindPortrait(p);
        }

        _met = met;
        _heard = heard;
        _area = area.transform;
        Filters(area.transform);
        Grid(area.transform, Filtered(met, all), _filter == 0 || _filter == 1 ? heard : new List<Person>(), all);

        Panel(area.transform, new Vector2(WebX - 6f, 0f), new Vector2(WebW + 6f, AreaSize.y), 0.05f);
        _web = New("Web", area.transform, new Vector2(WebX, 0f), new Vector2(WebW, AreaSize.y));

        GameObject info = Panel(area.transform, new Vector2(InfoX, 0f), new Vector2(InfoW, AreaSize.y), 0.09f);
        _info = Text(info.transform, "", 15f, Ink, new Vector2(12f, -12f), new Vector2(InfoW - 24f, AreaSize.y - 24f), TextAlignmentOptions.TopLeft);
        _info.overflowMode = TextOverflowModes.Ellipsis;

        Focus(focus.Id);
    }

    // Filters over the grid.
    private static readonly string[] FilterNames = { "All", "Tied", "Regulars", "Grudges", "Owe you", "Gone" };
    private static int _filter;
    private static List<Person> _met, _heard;
    private static Transform _area;
    private static readonly List<Image> Chips = new List<Image>();

    private static List<Person> Filtered(List<Person> met, Dictionary<string, Person> all)
    {
        switch (_filter)
        {
            case 1: return met.Where(p => Ties(p, all).Count > 0).ToList();
            case 2: return met.Where(p => p.Visits >= 3 && !p.Grudge).ToList();
            case 3: return met.Where(p => p.Grudge).ToList();
            case 4: return met.Where(p => p.FakeDebt + p.TabDebt > 0).ToList();
            case 5: return met.Where(p => p.Fate != People.Alive).ToList();
            default: return met;
        }
    }

    private static void Filters(Transform parent)
    {
        Chips.Clear();
        float w = GridW / FilterNames.Length;
        for (int i = 0; i < FilterNames.Length; i++)
        {
            int f = i;
            GameObject chip = New("Filter", parent, new Vector2(i * w + 1f, 0f), new Vector2(w - 2f, 24f));
            Image img = chip.AddComponent<Image>();
            Chips.Add(img);
            Text(chip.transform, FilterNames[i], 13f, new Color32(240, 228, 196, 255), Vector2.zero, new Vector2(w - 2f, 24f), TextAlignmentOptions.Center);
            chip.AddComponent<PeopleClick>().Do = () => SetFilter(f);
        }

        PaintChips();
    }

    private static void PaintChips()
    {
        for (int i = 0; i < Chips.Count; i++)
        {
            Chips[i].color = i == _filter ? (Color)new Color32(150, 40, 30, 255) : (Color)new Color32(176, 66, 40, 255);
        }
    }

    private static void SetFilter(int f)
    {
        _filter = f;
        PaintChips();
        Transform old = _area != null ? _area.Find("View") : null;
        if (old != null)
        {
            UnityEngine.Object.DestroyImmediate(old.gameObject);
        }

        Frames.Clear();
        Dictionary<string, Person> all = People.State.All;
        Grid(_area, Filtered(_met, all), f == 0 || f == 1 ? _heard : new List<Person>(), all);
        Focus(_focus);
    }

    // Story characters met before their portrait was kept: ask the game
    // which face that character wears.
    private static readonly HashSet<string> Looked = new HashSet<string>();

    // Built outside the game's client list, so asked for by name.
    private static readonly Dictionary<string, string> KnownPortraits = new Dictionary<string, string>
    {
        { "Eleanor", "eleanor1" }, { "Billy", "billy" }
    };

    private static void FindPortrait(Person p)
    {
        if (!p.Unique || !string.IsNullOrEmpty(p.Sprite) || string.IsNullOrEmpty(p.Archetype) || !Looked.Add(p.Id))
        {
            return;
        }

        string known;
        if (p.Name != null && KnownPortraits.TryGetValue(p.Name, out known) && SpriteDict.Instance != null && SpriteDict.Instance.GetSprite(known) != null)
        {
            p.Sprite = known;
            return;
        }

        ModSafety.Try("PeopleNetwork.FindPortrait", () =>
        {
            Func<StoreClient> make;
            if (StoreClientListDict.storeClientDict.TryGetValue(p.Archetype, out make))
            {
                StoreClient c = make();
                string face = c != null ? c.GetSprite() : null;
                if (!string.IsNullOrEmpty(face) && SpriteDict.Instance != null && SpriteDict.Instance.GetSprite(face) != null)
                {
                    p.Sprite = face;
                }
            }
        });
    }

    private static GameObject Panel(Transform parent, Vector2 topLeft, Vector2 size, float shade)
    {
        GameObject go = New("Panel", parent, topLeft, size);
        Image img = go.AddComponent<Image>();
        img.color = new Color(0.2f, 0.15f, 0.1f, shade);
        img.raycastTarget = false;
        return go;
    }

    // Left column: faces in a scrolling grid.
    private static void Grid(Transform parent, List<Person> met, List<Person> heard, Dictionary<string, Person> all)
    {
        GameObject view = New("View", parent, new Vector2(0f, -32f), new Vector2(GridW, AreaSize.y - 32f));
        view.AddComponent<RectMask2D>();
        Image catcher = view.AddComponent<Image>();
        catcher.color = new Color(0f, 0f, 0f, 0f);
        GameObject content = New("Content", view.transform, Vector2.zero, new Vector2(GridW, 10f));
        ScrollRect scroll = view.AddComponent<ScrollRect>();
        scroll.content = (RectTransform)content.transform;
        scroll.viewport = (RectTransform)view.transform;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;

        float y = 0f;
        y = Section(content.transform, (_filter == 0 ? "People you've met" : FilterNames[_filter]) + " (" + met.Count + ")", met, all, y);
        if (heard.Count > 0)
        {
            y = Section(content.transform, "Heard of, never met (" + heard.Count + ")", heard, all, y - 8f);
        }

        ((RectTransform)content.transform).sizeDelta = new Vector2(GridW, -y + 10f);
    }

    private static float Section(Transform parent, string title, List<Person> people, Dictionary<string, Person> all, float y)
    {
        Text(parent, "<b>" + title + "</b>", 16f, Ink, new Vector2(4f, y), new Vector2(GridW - 8f, 22f), TextAlignmentOptions.Left);
        y -= 28f;
        int perRow = (int)(GridW / CellW);
        float gap = (GridW - perRow * CellW) / perRow;
        for (int i = 0; i < people.Count; i++)
        {
            Vector2 at = new Vector2((i % perRow) * (CellW + gap) + gap / 2f, y - (i / perRow) * CellH);
            Person p = people[i];
            GameObject frame = New("Frame", parent, at + new Vector2((CellW - FaceW) / 2f - 3f, 3f), new Vector2(FaceW + 6f, FaceH + 6f));
            Image fi = frame.AddComponent<Image>();
            fi.raycastTarget = false;
            Frames.Add(new KeyValuePair<string, Image>(p.Id, fi));
            Face(parent, p, all, at + new Vector2((CellW - FaceW) / 2f, 0f), new Vector2(FaceW, FaceH));
            Text(parent, Name(p), 11f, NameColor(p), at + new Vector2(2f, -FaceH - 2f), new Vector2(CellW - 4f, 30f), TextAlignmentOptions.Top);
        }

        return y - ((people.Count + perRow - 1) / perRow) * CellH;
    }

    private static string Name(Person p)
    {
        string name = string.IsNullOrEmpty(p.Name) ? "?" : p.Name;
        return p.Fate == People.Dead ? name + " (dead)" : p.Fate == People.Jailed ? name + " (jailed)" : name;
    }

    private static Color NameColor(Person p)
    {
        return p.Grudge ? Bad : Seen(p) ? Ink : Soft;
    }

    // Middle column: the selected person and their ties.
    private static void Focus(string id)
    {
        Dictionary<string, Person> all = People.State.All;
        Person p;
        if (_web == null || id == null || !all.TryGetValue(id, out p))
        {
            return;
        }

        _focus = id;
        foreach (KeyValuePair<string, Image> f in Frames)
        {
            f.Value.color = f.Key == id ? (Color)new Color32(176, 66, 40, 255) : new Color(0f, 0f, 0f, 0f);
        }

        foreach (Transform child in _web.transform)
        {
            UnityEngine.Object.Destroy(child.gameObject);
        }

        Transform w = _web.transform;
        Vector2 centre = new Vector2(WebW / 2f, -AreaSize.y / 2f - 10f);
        List<KeyValuePair<Person, string>> ties = Ties(p, all);
        int shown = Math.Min(ties.Count, MaxSpokes);
        Text(w, ties.Count == 0 ? "No known ties." : "Click a face to follow their ties.", 13f, Soft, new Vector2(0f, -8f), new Vector2(WebW, 20f), TextAlignmentOptions.Center);

        List<Vector2> at = new List<Vector2>();
        for (int i = 0; i < shown; i++)
        {
            float a = Mathf.PI / 2f - i * 2f * Mathf.PI / shown;
            at.Add(centre + new Vector2(Mathf.Cos(a) * 190f, Mathf.Sin(a) * 215f));
            Vector2 dir = (at[i] - centre).normalized;
            Line(w, centre + dir * 72f, at[i] - dir * 44f, KindColor(ties[i].Value));
        }

        for (int i = 0; i < shown; i++)
        {
            Person q = ties[i].Key;
            Face(w, q, all, at[i] + new Vector2(-FaceW / 2f, FaceH / 2f), new Vector2(FaceW, FaceH));
            Text(w, Name(q) + "\n<color=" + Hex(KindColor(ties[i].Value)) + ">" + Label(ties[i].Value) + "</color>", 12f, NameColor(q),
                at[i] + new Vector2(-62f, -FaceH / 2f - 1f), new Vector2(124f, 34f), TextAlignmentOptions.Top);
        }

        Vector2 big = new Vector2(FaceW * 1.7f, FaceH * 1.7f);
        GameObject ring = New("Ring", w, centre + new Vector2(-big.x / 2f - 4f, big.y / 2f + 4f), big + new Vector2(8f, 8f));
        Image ri = ring.AddComponent<Image>();
        ri.color = new Color32(176, 66, 40, 255);
        ri.raycastTarget = false;
        Face(w, p, all, centre + new Vector2(-big.x / 2f, big.y / 2f), big);
        Text(w, "<b>" + Name(p) + "</b>", 16f, NameColor(p), centre + new Vector2(-100f, -big.y / 2f - 6f), new Vector2(200f, 22f), TextAlignmentOptions.Top);
        if (ties.Count > shown)
        {
            Text(w, "+" + (ties.Count - shown) + " more (see right)", 12f, Soft, new Vector2(0f, -AreaSize.y + 22f), new Vector2(WebW, 18f), TextAlignmentOptions.Center);
        }

        ShowInfo(p);
    }

    private static void Line(Transform parent, Vector2 a, Vector2 b, Color color)
    {
        Vector2 d = b - a;
        GameObject go = New("Edge", parent, a, new Vector2(d.magnitude, 3f));
        RectTransform rt = (RectTransform)go.transform;
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = a;
        rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        Image img = go.AddComponent<Image>();
        img.color = new Color(color.r, color.g, color.b, 0.75f);
        img.raycastTarget = false;
    }

    // Portraits are the counter art (body, empty room around it); show the
    // head and shoulders only, on a tile.
    private static readonly Rect HeadCrop = new Rect(84f / 288f, 66f / 211f, 120f / 288f, 90f / 211f);

    private static void Face(Transform parent, Person p, Dictionary<string, Person> all, Vector2 topLeft, Vector2 size)
    {
        GameObject face = New("Face", parent, topLeft, size);
        Image tile = face.AddComponent<Image>();
        Sprite s = Seen(p) && !string.IsNullOrEmpty(p.Sprite) && SpriteDict.Instance != null ? SpriteDict.Instance.GetSprite(p.Sprite) : null;
        if (s != null && s.texture != null)
        {
            tile.color = new Color32(206, 188, 146, 255);
            Rect r = s.textureRect;
            float tw = s.texture.width, th = s.texture.height;
            RawImage head = New("Head", face.transform, Vector2.zero, size).AddComponent<RawImage>();
            head.texture = s.texture;
            head.uvRect = new Rect((r.x + HeadCrop.x * r.width) / tw, (r.y + HeadCrop.y * r.height) / th, HeadCrop.width * r.width / tw, HeadCrop.height * r.height / th);
            head.color = p.Fate == People.Dead ? new Color(0.5f, 0.5f, 0.5f, 1f) : Color.white;
            head.raycastTarget = false;
        }
        else if (Seen(p))
        {
            // Met, but the game has no portrait for them (story characters).
            tile.color = new Color32(150, 128, 98, 255);
            Text(face.transform, string.IsNullOrEmpty(p.Name) ? "?" : p.Name.Substring(0, 1), size.y * 0.55f, new Color32(240, 228, 196, 255), Vector2.zero, size, TextAlignmentOptions.Center);
        }
        else
        {
            tile.color = Unknown;
            Text(face.transform, "?", size.y * 0.6f, new Color32(226, 214, 180, 255), Vector2.zero, size, TextAlignmentOptions.Center);
        }

        PeopleHover hover = face.AddComponent<PeopleHover>();
        hover.Id = p.Id;
    }

    // Right column.
    public static void Hover(string id)
    {
        Person p;
        if (id != null && People.State.All.TryGetValue(id, out p))
        {
            ShowInfo(p);
        }
    }

    public static void Unhover()
    {
        Hover(_focus);
    }

    public static void Click(string id)
    {
        Focus(id);
    }

    private static void ShowInfo(Person p)
    {
        if (_info != null)
        {
            _info.text = Info(p, People.State.All);
        }
    }

    private static string Info(Person p, Dictionary<string, Person> all)
    {
        List<string> lines = new List<string>();
        lines.Add("<size=19><b>" + (p.Name ?? "?") + "</b></size>");
        if (!Seen(p))
        {
            lines.Add("<i>Heard of, never met.</i>");
        }
        else
        {
            if (!p.Unique && !string.IsNullOrEmpty(p.Role) && p.Role != p.Name)
            {
                lines.Add(p.Role);
            }

            lines.Add("");
            lines.Add(People.Capital(People.Standing(p)) + ".");
            lines.Add(p.Visits + (p.Visits == 1 ? " visit" : " visits"));
            if (!string.IsNullOrEmpty(p.Trait))
            {
                string meaning = People.TraitMeaning(p.Trait);
                lines.Add(People.TraitLabel(p.Trait) + (meaning.Length > 0 ? ": " + meaning : ""));
            }
        }

        if (p.Grudge)
        {
            lines.Add("<color=" + Hex(Bad) + ">Holds a grudge against you.</color>");
        }

        if (p.Fate == People.Dead)
        {
            lines.Add("<color=" + Hex(Bad) + ">Dead.</color>");
        }
        else if (p.Fate == People.Jailed)
        {
            lines.Add("<color=" + Hex(Bad) + ">In jail.</color>");
        }

        if (p.FakeDebt > 0 || p.TabDebt > 0)
        {
            lines.Add("Owes you " + (p.FakeDebt + p.TabDebt) + "₵.");
        }

        List<KeyValuePair<Person, string>> ties = Ties(p, all);
        if (ties.Count > 0)
        {
            lines.Add("");
            lines.Add("<b>Ties</b>");
            foreach (KeyValuePair<Person, string> t in ties)
            {
                lines.Add("<color=" + Hex(KindColor(t.Value)) + ">" + Label(t.Value) + "</color>  " + t.Key.Name + (Seen(t.Key) ? "" : " ?"));
            }
        }

        return string.Join("\n", lines.ToArray());
    }

    private static GameObject New(string name, Transform parent, Vector2 topLeft, Vector2 size, bool centred = false)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = centred ? new Vector2(0.5f, 0.5f) : new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = topLeft;
        rt.sizeDelta = size;
        return go;
    }

    private static TextMeshProUGUI Text(Transform parent, string s, float size, Color color, Vector2 topLeft, Vector2 box, TextAlignmentOptions align)
    {
        GameObject go = New("Text", parent, topLeft, box);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (_font != null)
        {
            t.font = _font;
        }

        t.text = s;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.enableWordWrapping = true;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        return t;
    }
}

public class PeopleClick : MonoBehaviour, UnityEngine.EventSystems.IPointerClickHandler
{
    public Action Do;

    public void OnPointerClick(UnityEngine.EventSystems.PointerEventData eventData)
    {
        ModSafety.Try("PeopleClick", () => { if (Do != null) Do(); });
    }
}

public class PeopleHover : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler, UnityEngine.EventSystems.IPointerClickHandler
{
    public string Id;

    public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData eventData)
    {
        ModSafety.Try("PeopleHover.Enter", () => PeopleNetwork.Hover(Id));
    }

    public void OnPointerExit(UnityEngine.EventSystems.PointerEventData eventData)
    {
        ModSafety.Try("PeopleHover.Exit", PeopleNetwork.Unhover);
    }

    public void OnPointerClick(UnityEngine.EventSystems.PointerEventData eventData)
    {
        ModSafety.Try("PeopleHover.Click", () => PeopleNetwork.Click(Id));
    }
}

[HarmonyLib.HarmonyPatch(typeof(AdvCalendarUIManager), "OpenUI")]
public static class PeopleNetworkOpenPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(AdvCalendarUIManager __instance)
    {
        ModSafety.Try("PeopleNetwork.Ensure", () => PeopleNetwork.Ensure(__instance));
    }
}

[HarmonyLib.HarmonyPatch(typeof(AdvCalendarUIManager), "OnAnySectionButtonClicked")]
public static class PeopleNetworkHidePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(AdvCalendarUIManager __instance)
    {
        ModSafety.Try("PeopleNetwork.Hide", () => PeopleNetwork.Hide(__instance));
    }
}
