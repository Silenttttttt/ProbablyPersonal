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
            t.text = Tr.T("People");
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

    // The tab row is narrower than its buttons: with People and the game's
    // Decoration tab (102-Rev2) the last one stuck out past the tablet. The
    // row is made as wide as its buttons, still centred.
    public static void FitTabs(AdvCalendarUIManager m)
    {
        RectTransform row = m != null && m.statusButton != null ? m.statusButton.transform.parent as RectTransform : null;
        HorizontalLayoutGroup h = row != null ? row.GetComponent<HorizontalLayoutGroup>() : null;
        if (h == null || row.anchorMin.x != row.anchorMax.x)
        {
            return;
        }

        float total = 0f;
        int n = 0;
        foreach (Transform c in row)
        {
            if (c.gameObject.activeSelf)
            {
                total += ((RectTransform)c).rect.width;
                n++;
            }
        }

        total += h.spacing * Math.Max(0, n - 1) + h.padding.left + h.padding.right;
        if (total > row.rect.width + 0.5f)
        {
            row.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, total);
        }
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
            case "owes": return Tr.T("lent them money");
            case "owed": return Tr.T("owes them money");
            // Under the other person's face: what they are to the one in the middle.
            case "follows": return Tr.T("boss");
            case "leads": return Tr.T("works for them");
            case "family": return Tr.T("family");
            case "partner": return Tr.T("partner");
            case "ex": return Tr.T("ex");
            case "friend": return Tr.T("friend");
            case "crew": return Tr.T("crew");
            case "rival": return Tr.T("rival");
            default: return Tr.T("knows");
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

    private sealed class Tie
    {
        public Person Who;
        public string Kind;
        public string Label;
    }

    // Their ties to people you have met or heard of, one per person.
    private static List<Tie> Ties(Person p, Dictionary<string, Person> all)
    {
        List<Tie> ties = new List<Tie>();
        HashSet<string> seen = new HashSet<string>();
        foreach (Link l in p.Links ?? new List<Link>())
        {
            Person q;
            if (l != null && l.To != null && seen.Add(l.To) && all.TryGetValue(l.To, out q) && (Seen(q) || q.OffScreen) && Kin.Known(p, q))
            {
                ties.Add(new Tie { Who = q, Kind = l.Kind, Label = Kin.RoleName(l, q) ?? Label(l.Kind) });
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
        // Chinese, Japanese and Korean need the game's font for that script:
        // the tablet's own font has no such glyphs and the text came out blank.
        TMP_FontAsset script = null;
        ModSafety.Try("People.ScriptFont", () => script = ScriptFont());
        if (script != null)
        {
            _font = script;
        }
        ModSafety.Try("People.DedupeFaces", People.DedupeFaces);
        Dictionary<string, Person> all = People.State.All;
        GameObject area = New("Area", _section.transform, AreaTopLeft, AreaSize, centred: true);

        List<Person> met = all.Values.Where(Seen).OrderByDescending(p => p.Visits).ThenBy(p => p.Name).ToList();
        List<Person> heard = all.Values.Where(p => p.OffScreen && !string.IsNullOrEmpty(p.Name) && Ties(p, all).Count > 0).OrderBy(p => p.Name).ToList();
        if (met.Count == 0)
        {
            Text(area.transform, Tr.T("You haven't met anyone yet."), 18f, Ink, new Vector2(0f, -20f), new Vector2(AreaSize.x, 30f), TextAlignmentOptions.Center);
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
        string word = Gossip.Summary();
        if (word != null)
        {
            Text(area.transform, word, 17f, Ink, new Vector2(2f, 56f), new Vector2(AreaSize.x - 4f, 50f), TextAlignmentOptions.BottomLeft);
        }

        Filters(area.transform);
        Grid(area.transform, Filtered(met, all), _filter == 0 || _filter == 1 ? heard.Where(Matches).ToList() : new List<Person>(), all);

        Panel(area.transform, new Vector2(WebX - 6f, 0f), new Vector2(WebW + 6f, AreaSize.y), 0.05f);
        _web = New("Web", area.transform, new Vector2(WebX, 0f), new Vector2(WebW, AreaSize.y));

        GameObject info = Panel(area.transform, new Vector2(InfoX, 0f), new Vector2(InfoW, AreaSize.y), 0.09f);
        _info = Text(info.transform, "", 14f, Ink, new Vector2(12f, -12f), new Vector2(InfoW - 24f, AreaSize.y - 24f), TextAlignmentOptions.TopLeft);
        _info.overflowMode = TextOverflowModes.Ellipsis;

        Focus(focus.Id);
    }

    // Filters over the grid.
    private static readonly string[] FilterNames = Tr.L(new[] { "All", "Tied", "Regulars", "Grudges", "Owe you", "Gone" });
    private static int _filter;
    private static List<Person> _met, _heard;
    private static Transform _area;
    private static readonly List<Image> Chips = new List<Image>();

    private static string _search = "";

    private static bool Matches(Person p)
    {
        return _search.Length == 0 || (p.Name != null && p.Name.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0)
            || (p.Role != null && p.Role.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0);
    }

    private static List<Person> Filtered(List<Person> met, Dictionary<string, Person> all)
    {
        return ByFilter(met, all).Where(Matches).ToList();
    }

    private static List<Person> ByFilter(List<Person> met, Dictionary<string, Person> all)
    {
        switch (_filter)
        {
            case 1: return met.Where(p => Ties(p, all).Count > 0).ToList();
            case 2: return met.Where(p => p.Visits >= 3 && !p.Grudge).ToList();
            case 3: return met.Where(p => p.Grudge).ToList();
            case 4: return met.Where(p => p.FakeDebt + p.TabDebt > 0).ToList();
            case 5: return met.Where(p => p.Fate == People.Dead || InHolding(p)).ToList();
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
        Search(parent);
    }

    // A name (or job) search under the filters.
    private static void Search(Transform parent)
    {
        GameObject box = New("Search", parent, new Vector2(1f, -28f), new Vector2(GridW - 2f, 24f));
        Image bg = box.AddComponent<Image>();
        bg.color = new Color(0.2f, 0.15f, 0.1f, 0.15f);
        GameObject area = New("TextArea", box.transform, new Vector2(8f, 0f), new Vector2(GridW - 18f, 24f));
        area.AddComponent<RectMask2D>();
        TextMeshProUGUI hint = Text(area.transform, Tr.T("Search by name or job..."), 13f, Soft, Vector2.zero, new Vector2(GridW - 18f, 24f), TextAlignmentOptions.Left);
        hint.fontStyle = FontStyles.Italic;
        TextMeshProUGUI text = Text(area.transform, "", 13f, Ink, Vector2.zero, new Vector2(GridW - 18f, 24f), TextAlignmentOptions.Left);
        TMP_InputField field = box.AddComponent<TMP_InputField>();
        field.textViewport = (RectTransform)area.transform;
        field.textComponent = text;
        field.placeholder = hint;
        field.targetGraphic = bg;
        field.text = _search;
        field.onValueChanged.AddListener(v => ModSafety.Try("PeopleNetwork.Search", () => { _search = (v ?? "").Trim(); SetFilter(_filter); }));
        field.onSelect.AddListener(v => { if (StoreUIManager.Instance != null) { StoreUIManager.Instance.StartTyping(); SearchTyping.On = true; } });
        field.onDeselect.AddListener(v => SearchTyping.Stop());
        box.AddComponent<SearchTyping>().Field = field;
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
        Grid(_area, Filtered(_met, all), f == 0 || f == 1 ? _heard.Where(Matches).ToList() : new List<Person>(), all);
        Focus(_focus);
    }

    // Story characters met before their portrait was kept: ask the game
    // which face that character wears.
    private static readonly HashSet<string> Looked = new HashSet<string>();

    // The faces the game's story characters are written with (client type ->
    // portrait), read from the game's code, plus Eleanor (built elsewhere).
    private static readonly Dictionary<string, string> StoryFaces = new Dictionary<string, string>
    {
        { "billy1", "billy" }, { "billy2", "billy" }, { "billy3", "billy" }, { "billy4", "billy" }, { "billy5", "billy" }, { "cultistTrailer", "cul1" },
        { "eleanor5", "eleanor_scav" }, { "eleanor9", "eleanor_rev" }, { "eleanorThreat", "maleBM5" }, { "eleanorUncle", "maleBM5" },
        { "georgio1", "george" }, { "georgio1_1", "george" }, { "georgio2", "george" }, { "georgio3", "george" },
        { "georgio4", "george" }, { "georgioLoan", "george" }, { "georgioLoanPayback", "george" }, { "georgioSerpicoLetter", "george" },
        { "georgio_assistance", "george" }, { "georgio_backpack", "george" }, { "georgio_luck_intro", "george" }, { "georgio_luck_sale", "george" },
        { "georgio_nuclear_waste", "george" }, { "grandpa_cheng_2", "grandpa_cheng" }, { "grandpa_cheng_3", "grandpa_cheng" }, { "grandpa_cheng_ill", "grandpa_cheng" },
        { "grandpa_cheng_intro", "grandpa_cheng" }, { "gunBuyerTrader", "wanted3" }, { "insuranceIntroduction", "joe" }, { "janitorIntroduction", "sawyer" },
        { "janitorUEIntroduction", "sawyer" }, { "janitorUEIntroductionFence", "sawyer" }, { "landlord", "landlord" }, { "landlordVending", "landlord" },
        { "landlord_wholesale", "landlord" }, { "louBombVisit", "wanted5" }, { "louDisguise", "lou_sec" }, { "mentor_bargain", "mentor" },
        { "mentor_display_case", "mentor" }, { "mentor_display_case_reminder", "mentor" }, { "mentor_outro", "mentor" }, { "mentor_permit", "mentor" },
        { "mentor_sec_record", "mentor" }, { "mentor_visual_inspection", "mentor" }, { "nellis1", "nellis" }, { "nellis2", "nellis" },
        { "nellis3", "nellis" }, { "nellis4", "nellis" }, { "officerLunBackOnDuty", "officer_lun" }, { "officerLunInspection", "officer_lun" },
        { "officerLunShot", "officer_lun" }, { "officerLunSurplus", "officer_lun" }, { "officerLunVisit", "officer_lun" }, { "sawyerButcherOffer", "sawyer" },
        { "sawyer_grandpa_cheng", "sawyer" }, { "serpico1", "serpico" }, { "serpico3", "serpico" }, { "serpico4", "serpico" },
        { "serpico6", "serpico" }, { "serpico7", "serpico_scav" }, { "serpicoConclusion", "serpico_scav" }, { "shadyBuyerStory", "sha3" },
        { "wanted1", "wanted1" }, { "wanted1_return", "wanted1" }, { "wanted2", "wanted2" }, { "wanted2_return", "wanted2" },
        { "wanted3", "wanted3" }, { "wanted4", "wanted4" }, { "wanted4Normal", "wanted4" }, { "wanted5", "wanted5" },
        { "wanted5morning", "wanted5" }, { "wanted6", "wanted6" }, { "wanted7", "wanted7" }, { "wanted8", "wanted8" },
        { "wanted8_return", "wanted8" }, { "wanted8_vandal", "wanted8" }, { "wanted8_weekly", "wanted8" }, { "wanted9", "wanted9" },
        { "wantedBait", "wanted_bait1" }, { "wanted_intro", "officer_lun" }, { "wanted_intro2", "officer_lun" }, { "wild2", "joe" },
        { "wildMarketplaceIntro", "joe" }, { "wild_bailout", "joe" }, { "wild_deed_visit", "joe" }, { "wild_grandpa_cheng", "joe" },
        { "wild_network_reminder", "joe" }, { "wild_upgrade_reminder", "joe" },
    };

    private static readonly Dictionary<string, string> KnownPortraits = new Dictionary<string, string>
    {
        { "Eleanor", "eleanor1" }
    };

    private static void FindPortrait(Person p)
    {
        if (!string.IsNullOrEmpty(p.Sprite) || string.IsNullOrEmpty(p.Archetype) || !Looked.Add(p.Id))
        {
            return;
        }

        // The Trade Board clerk: the first wears the game's "admin" face, each
        // replacement the face kept for her.
        int gen;
        if (p.Id.StartsWith("o:clerk:", StringComparison.Ordinal) && int.TryParse(p.Id.Substring(8), out gen))
        {
            p.Sprite = gen == 0 ? "admin" : Clerk.State.FaceGen == gen ? Clerk.State.Face : null;
            return;
        }


        string token = p.Archetype.Split('_')[0].TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
        string story, named;
        foreach (string guess in new[] { StoryFaces.TryGetValue(p.Archetype, out story) ? story : null, p.Name != null && KnownPortraits.TryGetValue(p.Name, out named) ? named : null, p.Archetype, token })
        {
            if (!string.IsNullOrEmpty(guess) && SpriteDict.Instance != null && SpriteDict.Instance.spriteDictionary != null && SpriteDict.Instance.spriteDictionary.ContainsKey(guess))
            {
                p.Sprite = guess;
                return;
            }
        }

        // Otherwise the face the game would give that kind of client, or one
        // like it that nobody else wears.
        string drawn = null;
        ModSafety.Try("PeopleNetwork.FindPortrait", () =>
        {
            Func<StoreClient> make;
            if (StoreClientListDict.storeClientDict.TryGetValue(p.Archetype, out make))
            {
                StoreClient c = make();
                drawn = c != null ? c.GetSprite() : null;
            }
        });

        ModSafety.Try("PeopleNetwork.OwnFace", () =>
        {
            if (p.Unique && !string.IsNullOrEmpty(drawn) && Faces.Exists(drawn))
            {
                p.Sprite = drawn;
            }
            else
            {
                People.GiveOwnFace(p, drawn ?? p.Archetype);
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
        GameObject view = New("View", parent, new Vector2(0f, -58f), new Vector2(GridW, AreaSize.y - 58f));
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
        y = Section(content.transform, (_filter == 0 ? Tr.T("People you've met") : FilterNames[_filter]) + " (" + met.Count + ")", met, all, y);
        if (heard.Count > 0)
        {
            y = Section(content.transform, Tr.T("Heard of, never met (") + heard.Count + ")", heard, all, y - 8f);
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
            // Two lines at most: dead and jailed show by colour, not a suffix.
            Text(parent, string.IsNullOrEmpty(p.Name) ? "?" : p.Name, 11f, NameColor(p), at + new Vector2(2f, -FaceH - 2f), new Vector2(CellW - 4f, 30f), TextAlignmentOptions.Top);
        }

        return y - ((people.Count + perRow - 1) / perRow) * CellH;
    }

    private static string Name(Person p)
    {
        string name = string.IsNullOrEmpty(p.Name) ? "?" : p.Name;
        return p.Fate == People.Dead ? name + Tr.T(" (dead)") : InHolding(p) ? name + Tr.T(" (in holding)") : name;
    }

    private static readonly Color Held = new Color32(176, 122, 22, 255);

    private static Color NameColor(Person p)
    {
        return p.Fate == People.Dead || p.Grudge ? Bad : InHolding(p) ? Held : Seen(p) ? Ink : Soft;
    }

    // Jailed and not yet due out (their release only happens when they next come by).
    private static bool InHolding(Person p)
    {
        return p.Fate == People.Jailed && (p.ReleaseDay <= 0 || People.Today() < p.ReleaseDay);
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
        List<Tie> ties = Ties(p, all);
        int shown = Math.Min(ties.Count, MaxSpokes);
        Text(w, ties.Count == 0 ? Tr.T("No known ties.") : Tr.T("Click a face to follow their ties."), 13f, Soft, new Vector2(0f, -8f), new Vector2(WebW, 20f), TextAlignmentOptions.Center);

        List<Vector2> at = new List<Vector2>();
        for (int i = 0; i < shown; i++)
        {
            float a = Mathf.PI / 2f - i * 2f * Mathf.PI / shown;
            at.Add(centre + new Vector2(Mathf.Cos(a) * 190f, Mathf.Sin(a) * 215f));
            Vector2 dir = (at[i] - centre).normalized;
            // A face above the centre has its name and tie under it, facing
            // the line: stop the line below that label instead of crossing it.
            // Off to the side, that would leave a stub: end it beside the label.
            if (dir.y > 0.2f && dir.y <= 0.6f)
            {
                Vector2 side = at[i] + new Vector2(-Mathf.Sign(dir.x) * 68f, -FaceH / 2f - 14f);
                Vector2 start = centre + (side - centre).normalized * 72f;
                Line(w, start, side, KindColor(ties[i].Kind));
                continue;
            }

            float stop = dir.y > 0.2f ? Math.Max(44f, (FaceH / 2f + 38f) / dir.y) : 44f;
            stop = Math.Min(stop, Vector2.Distance(centre, at[i]) - 80f);
            Line(w, centre + dir * 72f, at[i] - dir * stop, KindColor(ties[i].Kind));
        }

        for (int i = 0; i < shown; i++)
        {
            Person q = ties[i].Who;
            Face(w, q, all, at[i] + new Vector2(-FaceW / 2f, FaceH / 2f), new Vector2(FaceW, FaceH));
            Text(w, Name(q) + "\n<color=" + Hex(KindColor(ties[i].Kind)) + ">" + ties[i].Label + "</color>", 12f, NameColor(q),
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
            Text(w, "+" + (ties.Count - shown) + Tr.T(" more (see right)"), 12f, Soft, new Vector2(0f, -AreaSize.y + 22f), new Vector2(WebW, 18f), TextAlignmentOptions.Center);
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
        // Looked up directly: the game's GetSprite hands back a random face for
        // a key it doesn't have, which would change on every redraw.
        Sprite s = null;
        if (Seen(p) && !string.IsNullOrEmpty(p.Sprite) && SpriteDict.Instance != null && SpriteDict.Instance.spriteDictionary != null)
        {
            SpriteDict.Instance.spriteDictionary.TryGetValue(p.Sprite, out s);
        }

        if (s != null && s.texture != null)
        {
            tile.color = new Color32(206, 188, 146, 255);
            // The crop is in the portrait's full frame. A packed sprite can be
            // stored trimmed (empty margins cut off), so map the crop through
            // the trim and only draw the part that has pixels.
            Rect full = s.rect;
            Rect r = s.textureRect;
            Vector2 off = s.textureRectOffset;
            float tw = s.texture.width, th = s.texture.height;
            Rect crop = new Rect(HeadCrop.x * full.width, HeadCrop.y * full.height, HeadCrop.width * full.width, HeadCrop.height * full.height);
            float x0 = Mathf.Max(crop.xMin, off.x), x1 = Mathf.Min(crop.xMax, off.x + r.width);
            float y0 = Mathf.Max(crop.yMin, off.y), y1 = Mathf.Min(crop.yMax, off.y + r.height);
            if (x1 <= x0 || y1 <= y0)
            {
                x0 = crop.xMin; x1 = crop.xMax; y0 = crop.yMin; y1 = crop.yMax;
            }

            // Where that part sits in the tile (y runs up in the sprite, down from the tile's top).
            Vector2 at = new Vector2((x0 - crop.xMin) / crop.width * size.x, -(crop.yMax - y1) / crop.height * size.y);
            Vector2 part = new Vector2((x1 - x0) / crop.width * size.x, (y1 - y0) / crop.height * size.y);
            RawImage head = New("Head", face.transform, at, part).AddComponent<RawImage>();
            head.texture = s.texture;
            head.uvRect = new Rect((r.x + x0 - off.x) / tw, (r.y + y0 - off.y) / th, (x1 - x0) / tw, (y1 - y0) / th);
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

        // Dead: a red cross over the face.
        if (p.Fate == People.Dead)
        {
            float diag = Mathf.Sqrt(size.x * size.x + size.y * size.y) * 0.8f;
            float angle = Mathf.Atan2(size.y, size.x) * Mathf.Rad2Deg;
            foreach (float a in new[] { angle, -angle })
            {
                GameObject bar = new GameObject("Cross", typeof(RectTransform));
                RectTransform rt = (RectTransform)bar.transform;
                rt.SetParent(face.transform, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(diag, Mathf.Max(3f, size.y * 0.07f));
                rt.localRotation = Quaternion.Euler(0f, 0f, a);
                Image img = bar.AddComponent<Image>();
                img.color = new Color32(176, 40, 36, 220);
                img.raycastTarget = false;
            }
        }

        // In holding: bars over the face.
        if (InHolding(p))
        {
            int bars = 5;
            float w = Mathf.Max(2f, size.x * 0.05f);
            for (int i = 0; i < bars; i++)
            {
                float x = size.x * (i + 0.5f) / bars - w / 2f;
                Image bar = New("Bar", face.transform, new Vector2(x, 0f), new Vector2(w, size.y)).AddComponent<Image>();
                bar.color = new Color32(48, 46, 52, 230);
                bar.raycastTarget = false;
            }

            Image rail = New("Rail", face.transform, new Vector2(0f, -size.y * 0.12f), new Vector2(size.x, w)).AddComponent<Image>();
            rail.color = new Color32(48, 46, 52, 230);
            rail.raycastTarget = false;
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

    // From the counter: open the calendar on this person's page.
    public static void Open(string id)
    {
        AdvCalendarUIManager m = AdvCalendarUIManager.Instance;
        if (m == null || id == null || !People.State.All.ContainsKey(id))
        {
            return;
        }

        if (!m.UIPanel.activeSelf)
        {
            m.OpenUI();
        }

        Ensure(m);
        if (_section == null)
        {
            return;
        }

        _focus = id;
        Show(m);
        Focus(id);
    }

    private static string PleaMemory(Person p)
    {
        string from = p.PleaWordFrom ?? Tr.T("someone");
        switch (p.PleaWord)
        {
            case "broke": return Red(Tr.T("You promised to help them and didn't."));
            case "short": return Red(Tr.T("You promised help and gave them next to nothing."));
            case "kept": return Tr.T("You kept your promise to help them.");
            case "cold": return Red(Tr.T("You told them their trouble was not your problem."));
            case "honest": return Tr.T("You told them honestly you couldn't help.");
            case "heard_broke": return Red(string.Format(Tr.T("Heard from {0} that you break promises."), from));
            case "heard_cold": return Red(string.Format(Tr.T("Heard how you turned {0} away."), from));
            case "heard_kept": return string.Format(Tr.T("Heard from {0} that you keep your word."), from);
            default: return null;
        }
    }

    private static void ShowInfo(Person p)
    {
        if (_info != null)
        {
            _info.text = Info(p, People.State.All);
        }
    }

    // The station's record of what happened to someone, in words.
    private static string Happened(string kind)
    {
        switch (kind)
        {
            case "killed": return Tr.T("you killed them");
            case "arrested": return Tr.T("arrested on your report");
            case "wrongly reported": return Tr.T("you reported them; they'd done nothing");
            case "released": return Tr.T("out of holding");
        }

        if (kind != null && kind.StartsWith("killed by ", StringComparison.Ordinal))
        {
            return string.Format(Tr.T("killed by {0}"), kind.Substring(10));
        }

        if (kind != null && kind.StartsWith("arrested for killing ", StringComparison.Ordinal))
        {
            return string.Format(Tr.T("arrested for killing {0}"), kind.Substring(21));
        }

        switch (kind)
        {
            default: return kind;
        }
    }

    private static string Red(string text)
    {
        return "<color=" + Hex(Bad) + ">" + text + "</color>";
    }

    private static string Ago(int day)
    {
        int d = People.Today() - day;
        return string.Format(Tr.T("day {0}"), day) + (d <= 0 ? Tr.T(" (today)") : d == 1 ? Tr.T(" (yesterday)") : " (" + d + Tr.T(" days ago)"));
    }

    // The tablet header's hover: the card without what the header already
    // shows (name, job, faction), and how to get to their page.
    public static string Brief(Person p)
    {
        string card = Info(p, People.State.All, false).Trim('\n');
        return card + Tr.T("\n\n<i>Click the name to open their page in People.</i>");
    }

    private static string Info(Person p, Dictionary<string, Person> all, bool header = true)
    {
        List<string> lines = new List<string>();
        if (header)
        {
            lines.Add("<size=19><b>" + (p.Name ?? "?") + "</b></size>");
        }


        string who = !p.Unique && !string.IsNullOrEmpty(p.Role) && p.Role != p.Name ? p.Role : null;
        string side = !string.IsNullOrEmpty(p.Faction) && People.FactionName(p.Faction) != Tr.T("their people") ? People.RepName(p.Faction) : null;

        if (header && (who != null || side != null))
        {
            lines.Add(who != null && side != null ? who + " · " + side : who ?? side);
        }

        if (!Seen(p))
        {
            lines.Add(Tr.T("<i>Heard of, never met.</i>"));
        }
        else
        {
            lines.Add("");
            lines.Add(People.Capital(People.Standing(p)) + ".");
            string visits = p.Visits == 1 ? Tr.T("1 visit") : string.Format(Tr.T("{0} visits"), p.Visits);
            if (p.GoodTrades > 0)
            {
                visits += ", " + (p.GoodTrades == 1 ? Tr.T("1 good trade") : string.Format(Tr.T("{0} good trades"), p.GoodTrades));
            }

            lines.Add(visits + ".");
            if (p.LastDay >= 0)
            {
                lines.Add(Tr.T("Last seen ") + Ago(p.LastDay) + (p.FirstDay >= 0 && p.FirstDay != p.LastDay ? Tr.T(", first on day ") + p.FirstDay : "") + ".");
            }

            if (!string.IsNullOrEmpty(p.Trait))
            {
                string meaning = People.TraitMeaning(p.Trait);
                lines.Add(People.TraitLabel(p.Trait) + (meaning.Length > 0 ? ": " + meaning : "") + ".");
            }
        }

        // Between the two of you.
        List<string> you = new List<string>();
        Referrals.Card(p, you);
        string favour = Favours.Card(p);
        if (favour != null)
        {
            you.Add(favour);
        }

        string heard = Gossip.Card(p);
        if (heard != null)
        {
            you.Add(heard);
        }

        if (p.PlainClothes)
        {
            you.Add(Tr.T("Works for Security, in plain clothes."));
        }

        if (p.Favoured > 0 || p.Squeezed > 0)
        {
            List<string> deals = new List<string>();
            if (p.Favoured > 0) deals.Add(Tr.T("gave them ") + p.Favoured + (p.Favoured == 1 ? Tr.T(" good deal") : Tr.T(" good deals")));
            if (p.Squeezed > 0) deals.Add(Tr.T("squeezed them ") + p.Squeezed + (p.Squeezed == 1 ? Tr.T(" time") : Tr.T(" times")));
            you.Add(People.Capital(Tr.T("you ") + News.JoinNames(deals)) + ".");
        }

        if (p.CaughtLying > 0)
        {
            you.Add(Red(Tr.T("Caught you lying about what you sold them") + (p.CaughtLying > 1 ? " " + p.CaughtLying + Tr.T(" times") : "") + "."));
        }

        if (p.Shot > 0)
        {
            you.Add(Red(Tr.T("You shot them") + (p.Shot > 1 ? " " + p.Shot + Tr.T(" times") : "") + "."));
        }

        if (p.FakeCount > 0)
        {
            you.Add(Red(Tr.T("Sold you ") + (p.FakeCount == 1 ? Tr.T("a fake") : string.Format(Tr.T("{0} fakes"), p.FakeCount)) + (string.IsNullOrEmpty(p.FakeWhat) ? "" : " (" + p.FakeWhat + ")") + "."));
        }

        if (p.FakeDenied)
        {
            you.Add(Red(Tr.T("Denied it to your face: reportable as fraud.")));
        }

        if (p.FakeDebt > 0)
        {
            you.Add(Tr.T("Owes you ") + p.FakeDebt + Tr.T("₵ for the fake") + (p.FakeDueDay >= 0 ? Tr.T(", due day ") + p.FakeDueDay : "") + (p.FakeMisses > 0 ? Tr.T(", paid short ") + p.FakeMisses + "×" : "") + ".");
        }

        if (p.TabDebt > 0)
        {
            you.Add(Tr.T("Owes you ") + p.TabDebt + Tr.T("₵ on tab") + (p.TabDueDay >= 0 ? Tr.T(", due day ") + p.TabDueDay : "") + (p.TabMisses > 0 ? Tr.T(", came back without it ") + p.TabMisses + "×" : "") + ".");
        }

        if (p.Grudge)
        {
            // Older records have no reason kept: name the likeliest one you know of.
            string why = p.GrudgeWhy;
            if (string.IsNullOrEmpty(why))
            {
                why = p.Shot > 0 ? "you shot them" : !string.IsNullOrEmpty(p.BloodFor) ? null : p.Squeezed > 0 ? "you squeezed them on price" : null;
            }

            you.Add(Red(Tr.T("Holds a grudge against you") + (string.IsNullOrEmpty(why) ? "." : ": " + People.WhyText(why, false) + ".")));
        }

        if (!string.IsNullOrEmpty(p.BloodFor) && !p.Settled)
        {
            you.Add(Red(Tr.T("Blames you for ") + p.BloodFor + Tr.T("'s death.")));
        }

        if (p.ConDay >= 0)
        {
            you.Add(Red(Tr.T("Conned you with a hard-luck story on day ") + p.ConDay + "."));
        }

        string plea = PleaMemory(p);
        if (plea != null)
        {
            you.Add(plea);
        }

        if (!string.IsNullOrEmpty(p.FavorFor))
        {
            you.Add(Tr.T("Glad ") + p.FavorFor + Tr.T(" is gone."));
        }

        // Nobody can tell from across the counter: only a body shows it.
        if (p.AugDay >= 0 && p.Fate == People.Dead)
        {
            you.Add(Red(Tr.T("Had been taken over by an aug (day ") + p.AugDay + ")."));
        }

        if (p.Fate == People.Dead)
        {
            FateEvent death = People.State.Ledger.LastOrDefault(e => e != null && e.Name == p.Name && e.Kind != null && (e.Kind == "killed" || e.Kind.StartsWith("killed by")));
            string how = death == null ? Tr.T("Dead") : death.Kind == "killed" ? Pron.Fill(p, Tr.T("You killed {them}")) : string.Format(Tr.T("Killed by {0}"), death.Kind.Substring(10));
            you.Add(Red(how + (p.FateDay > 0 ? Tr.T(" on day ") + p.FateDay : death != null ? Tr.T(" on day ") + death.Day : "") + "."));
        }
        else if (p.Fate == People.Jailed)
        {
            you.Add(InHolding(p)
                ? Red(Tr.T("In holding") + (p.ReleaseDay > 0 ? Tr.T(" until day ") + p.ReleaseDay : "") + ".")
                : Tr.T("Out of holding since day ") + p.ReleaseDay + ".");
        }

        if (you.Count > 0)
        {
            lines.Add("");
            lines.AddRange(you);
        }

        // What happened to them, from the station's records.
        List<FateEvent> past = People.State.Ledger.Where(e => e != null && e.Name == p.Name).OrderByDescending(e => e.Day).Take(3).ToList();
        if (past.Count > 0)
        {
            lines.Add("");
            lines.Add("<b>" + Tr.T("History") + "</b>");
            foreach (FateEvent e in past)
            {
                lines.Add(Slip.DayLabel(e.Day) + ": " + Happened(e.Kind));
            }
        }

        List<Tie> ties = Ties(p, all);
        if (ties.Count > 0)
        {
            lines.Add("");
            lines.Add("<b>" + Tr.T("Ties") + "</b>");
            foreach (Tie t in ties)
            {
                lines.Add("<color=" + Hex(KindColor(t.Kind)) + ">" + t.Label + "</color>  " + t.Who.Name + (Seen(t.Who) ? "" : " ?"));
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

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static TMP_FontAsset ScriptFont()
    {
        UnityEngine.Localization.Locale locale = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale;
        string code = locale != null ? locale.Identifier.Code : null;
        if (FontLoader.Instance == null || string.IsNullOrEmpty(code) || !(code.StartsWith("zh") || code.StartsWith("ja") || code.StartsWith("ko")))
        {
            return null;
        }

        return FontLoader.Instance.GetFontByRole(FontLoader.FontRole.Noto_Sans, locale);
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
        ModSafety.Try("PeopleNetwork.FitTabs", () => PeopleNetwork.FitTabs(__instance));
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

// The search box tells the game you're typing (hotkeys off) when you click
// it. If it loses focus without a deselect (the calendar closes with it
// selected, alt-tab), that never got undone and hotkeys stayed off until you
// clicked the box again (1.0.77). Now it's undone as soon as the box isn't
// focused or goes away.
public class SearchTyping : MonoBehaviour
{
    public static bool On;
    public TMP_InputField Field;

    public static void Stop()
    {
        if (!On)
        {
            return;
        }

        On = false;
        if (StoreUIManager.Instance != null)
        {
            StoreUIManager.Instance.StopTyping();
        }
    }

    private void Update()
    {
        if (On && (Field == null || !Field.isFocused))
        {
            ModSafety.Try("SearchTyping.Update", Stop);
        }
    }

    private void OnDisable()
    {
        ModSafety.Try("SearchTyping.OnDisable", Stop);
    }

    private void OnApplicationFocus(bool focus)
    {
        if (!focus)
        {
            ModSafety.Try("SearchTyping.Focus", Stop);
        }
    }
}
