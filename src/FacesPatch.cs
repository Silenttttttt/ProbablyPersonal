using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

// More faces. The game's random customer faces come from numbered pools
// (maleLower1, maleLower2, ...): SpriteDict.GetPool counts up from 1 until a
// key is missing. This mod carries 83 extra portraits made from the game's
// own art (heads and bodies recombined, hair, skin and
// clothes recoloured) packed into the DLL as one resource, "mc_faces".
// They are appended after each pool's last number, so every random draw can
// now land on them, and everything that reads a face's pool (names by gender,
// roles, people keyed by face) treats them like the originals.
//
// Portrait mods: both kinds of face can be turned off in the mod's settings,
// and both step aside on their own when another mod has replaced the game's
// portraits, so its art is never mixed with ours.
public static class Faces
{
    // The dictionary the faces went into, and its size after: back at the
    // main menu the game builds a new one (or refills it), and the faces must
    // go in again. A plain "done" flag lost them on every reload.
    private static Dictionary<string, Sprite> _addedTo;
    private static int _addedCount;
    internal static readonly Dictionary<string, byte[]> AugPng = new Dictionary<string, byte[]>();
    private static readonly HashSet<Sprite> Ours = new HashSet<Sprite>();
    // The key each made-up portrait got this session, by its file number (debug).
    public static readonly Dictionary<string, string> KeyOf = new Dictionary<string, string>();
    private static ConfigEntry<bool> _extraSetting;
    private static ConfigEntry<bool> _augSetting;

    // Called from OnEnable. Nothing here runs while the game builds its
    // sprites: that happens inside the first frame, where blocking freezes the game.
    public static void DefineSettings()
    {
        if (_extraSetting != null)
        {
            return;
        }

        try
        {
            ModConfig cfg = ModConfig.For("local.silent.moreconsequences");
            _extraSetting = cfg.Define("extra_faces", true, "Faces", () => Tr.T("Extra customer faces"),
                () => Tr.T("83 more faces for random customers, made from the game's own portraits. Turn off if you use a portrait mod. Takes effect after a restart."), true);
            _augSetting = cfg.Define("aug_faces", true, "Faces", () => Tr.T("Implant on taken faces"),
                () => Tr.T("Someone taken over by an aug shows the game's green implant near the ear on their own face. Off: they keep their usual face and only the other tells give them away."));
        }
        catch (Exception ex)
        {
            UnityEngine.Debug.LogWarning("[MoreConsequences] face settings unavailable: " + ex.Message);
        }
    }

    private static bool ExtraOn
    {
        get { return _extraSetting == null || _extraSetting.Value; }
    }

    private static bool AugOn
    {
        get { return _augSetting == null || _augSetting.Value; }
    }

    // Whether this portrait shows: the game has it, or another mod supplies
    // it. Before 1.0.81 only the game's own list counted, so a portrait mod's
    // or a character mod's own faces (VA-11 characters, a modded merchant)
    // looked missing and the mod gave those people an ordinary face.
    public static bool Exists(string key)
    {
        SpriteDict dict = SpriteDict.Instance;
        if (dict == null || dict.spriteDictionary == null || string.IsNullOrEmpty(key) || dict.spriteDictionary.ContainsKey(key))
        {
            return true;
        }

        return Supplied(key);
    }

    // The game hands back one of its own random faces for a name it doesn't
    // have; a mod that supplies the portrait hands back its own picture.
    private static readonly Dictionary<string, bool> SuppliedCache = new Dictionary<string, bool>();

    // A face in the game's list that another mod put there. The game's own
    // portraits are loaded from its files; a mod builds its pictures while
    // the game runs, and Unity gives objects made that way negative ids.
    // Ours are known. Works for any mod, with no list of mods.
    public static bool ModArt(string key)
    {
        SpriteDict dict = SpriteDict.Instance;
        Sprite s;
        return dict != null && dict.spriteDictionary != null && !string.IsNullOrEmpty(key)
            && dict.spriteDictionary.TryGetValue(key, out s) && Runtime(s) && !Ours.Contains(s);
    }

    private static bool Runtime(Sprite s)
    {
        return s != null && (s.GetInstanceID() < 0 || (s.texture != null && s.texture.GetInstanceID() < 0));
    }

    // Mods can add portraits after the first look: ask again each day.
    public static void ForgetSupplied()
    {
        SuppliedCache.Clear();
    }

    public static bool Supplied(string key)
    {
        SpriteDict dict = SpriteDict.Instance;
        if (dict == null || dict.spriteDictionary == null || string.IsNullOrEmpty(key) || dict.spriteDictionary.ContainsKey(key))
        {
            return false;
        }

        bool known;
        if (SuppliedCache.TryGetValue(key, out known))
        {
            return known;
        }

        bool supplied = false;
        try
        {
            Sprite s = dict.GetSprite(key);
            supplied = s != null && !dict.spriteDictionary.ContainsValue(s);
        }
        catch (Exception)
        {
            supplied = false;
        }

        SuppliedCache[key] = supplied;
        return supplied;
    }

    // The game's own portraits sit ten to a sheet. A portrait mod's are
    // usually one picture per texture: that face is theirs, not the game's.
    private static bool Replaced(Sprite s)
    {
        return s != null && s.texture != null && !Ours.Contains(s) && s.texture.width < s.rect.width * 2;
    }

    private static Sprite Make(byte[] png, Sprite like, string name)
    {
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!ImageConversion.LoadImage(tex, png))
        {
            return null;
        }

        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.name = name;
        Vector2 pivot = like != null && like.rect.width > 0
            ? new Vector2(like.pivot.x / like.rect.width, like.pivot.y / like.rect.height)
            : new Vector2(0.5f, 0.5f);
        float ppu = like != null ? like.pixelsPerUnit : 100f;
        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu, 0, SpriteMeshType.FullRect);
        sprite.name = name;
        return sprite;
    }

    // The same face, taken over by an aug. Returns the sprite key to use, or
    // null when this face has no aug version (masks, hoods).
    public static string AugKey(string key)
    {
        SpriteDict dict = SpriteDict.Instance;
        if (dict == null || dict.spriteDictionary == null || string.IsNullOrEmpty(key))
        {
            return null;
        }

        Dictionary<string, Sprite> d = dict.spriteDictionary;
        string augKey = key + "_aug";
        if (d.ContainsKey(augKey))
        {
            return augKey;
        }

        Sprite plain;
        byte[] png;
        if (!AugOn || !d.TryGetValue(key, out plain) || plain == null || Replaced(plain))
        {
            return null;
        }

        if (!AugPng.TryGetValue(plain.name, out png) && !AugPng.TryGetValue(key, out png))
        {
            return null;
        }

        Sprite aug = Make(png, plain, augKey);
        if (aug == null)
        {
            return null;
        }

        Ours.Add(aug);
        d[augKey] = aug;
        return augKey;
    }

    public static void AddTo(SpriteDict dict)
    {
        if (dict == null || dict.spriteDictionary == null || dict.spriteDictionary.Count == 0
            || (ReferenceEquals(dict.spriteDictionary, _addedTo) && dict.spriteDictionary.Count == _addedCount))
        {
            return;
        }

        // Same dictionary, grown by the game: ours are still in it.
        if (ReferenceEquals(dict.spriteDictionary, _addedTo) && Ours.Count > 0)
        {
            foreach (Sprite v in dict.spriteDictionary.Values)
            {
                if (Ours.Contains(v))
                {
                    _addedCount = dict.spriteDictionary.Count;
                    return;
                }
            }
        }

        Assembly asm = typeof(Faces).Assembly;
        List<string> names = new List<string>();
        foreach (string n in asm.GetManifestResourceNames())
        {
            if (n.StartsWith("mcf.", StringComparison.Ordinal) && n.EndsWith(".png", StringComparison.Ordinal))
            {
                names.Add(n);
            }
        }

        if (names.Count == 0)
        {
            return;
        }

        names.Sort(StringComparer.Ordinal);
        Ours.Clear();
        bool extra = ExtraOn;
        if (!extra)
        {
            UnityEngine.Debug.Log("[MoreConsequences] extra faces off (turned off in settings)");
        }

        Dictionary<string, Sprite> d = dict.spriteDictionary;
        Dictionary<string, int> next = new Dictionary<string, int>();
        Dictionary<string, Sprite> model = new Dictionary<string, Sprite>();
        int added = 0;
        string lastFace = null;

        // mcf.<order>.<kind>.<key>.png, one portrait per resource.
        foreach (string res in names)
        {
            string[] parts = res.Split('.');
            if (parts.Length < 5)
            {
                continue;
            }

            string kind = parts[2];
            string pool = string.Join(".", parts, 3, parts.Length - 4);
            byte[] png;
            using (Stream s = asm.GetManifestResourceStream(res))
            {
                if (s == null)
                {
                    continue;
                }

                png = new byte[s.Length];
                int read = 0;
                while (read < png.Length)
                {
                    int got = s.Read(png, read, png.Length - read);
                    if (got <= 0)
                    {
                        break;
                    }

                    read += got;
                }
            }

            // A repaint of a portrait (femaleEng8's hair stopped in a flat cut
            // above the shoulders; made-up faces whose head sat in the collar).
            // Never over a portrait mod's version. A repainted face with a
            // taken-over version (faceaug) needs that one redone from the
            // repaint too (repaint + the implant pixels), or a taken person
            // shows the old art (1.0.89: all 12 redone).
            if (kind == "fix")
            {
                Sprite orig;
                // Our own made-up faces are repainted the same way: they take
                // the number after the game's last, so the fix sorts after them.
                if (d.TryGetValue(pool, out orig) && orig != null && !Replaced(orig))
                {
                    Sprite fixedFace = Make(png, orig, orig.name);
                    if (fixedFace != null)
                    {
                        Ours.Add(fixedFace);
                        d[pool] = fixedFace;
                    }
                }

                lastFace = null;
                continue;
            }

            // A story character the game names a portrait for but never drew
            // (Billy): the face goes in under that exact key.
            if (kind == "named")
            {
                Sprite like;
                d.TryGetValue("maleLower12", out like);
                if (!d.ContainsKey(pool) && (like == null || !Replaced(like)))
                {
                    Sprite named = Make(png, like, pool);
                    if (named != null)
                    {
                        Ours.Add(named);
                        d[pool] = named;
                    }
                }

                lastFace = null;
                continue;
            }

            if (kind == "aug")
            {
                AugPng[pool] = png;
                continue;
            }

            if (kind == "faceaug")
            {
                if (lastFace != null)
                {
                    AugPng[lastFace] = png;
                }

                continue;
            }

            lastFace = null;
            if (!extra)
            {
                continue;
            }

            int n;
            if (!next.TryGetValue(pool, out n))
            {
                n = 1;
                while (d.ContainsKey(pool + n))
                {
                    n++;
                }

                if (n == 1 || Replaced(d[pool + "1"]))
                {
                    next[pool] = -1;
                    continue;
                }

                model[pool] = d[pool + "1"];
            }

            if (n < 0)
            {
                continue;
            }

            Sprite sprite = Make(png, model[pool], pool + n);
            if (sprite == null)
            {
                continue;
            }

            Ours.Add(sprite);
            d[pool + n] = sprite;
            KeyOf[parts[1]] = pool + n;
            next[pool] = n + 1;
            lastFace = pool + n;
            added++;
        }

        // Pools already built from the old numbers must be rebuilt.
        FieldInfo cache = typeof(SpriteDict).GetField("poolCache", BindingFlags.NonPublic | BindingFlags.Static);
        System.Collections.IDictionary pools = cache != null ? cache.GetValue(null) as System.Collections.IDictionary : null;
        if (pools != null)
        {
            pools.Clear();
        }

        _addedTo = d;
        _addedCount = d.Count;
        UnityEngine.Debug.Log("[MoreConsequences] added " + added + " extra customer faces");
    }
}

[HarmonyLib.HarmonyPatch(typeof(SpriteDict), "InitializeDictionary")]
public static class FacesInitPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(SpriteDict __instance)
    {
        Tr.Ready = true;
        ModSafety.Try("FacesInitPatch.Postfix", () => Faces.AddTo(__instance));
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class FacesDayPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix()
    {
        Tr.Ready = true;
        ModSafety.Try("FacesDayPatch.Prefix", () => Faces.AddTo(SpriteDict.Instance));
        Faces.ForgetSupplied();
    }
}
