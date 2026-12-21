using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;

// Which mod made a customer (1.0.97). The game only marks customers a mod adds
// through its own hooks (sourceModId); mods that build their customers
// themselves (AI Emporium's DeepSeek, The Admirer, Gunsmith's Vex) leave it
// empty and give them ids that look like anyone's ("ai_deepseek"). So every
// customer is traced to the code that built it, the way the game itself finds
// a calling mod (ModLoader.CallingModId): the first mod on the stack when it is
// created. What a mod's customer types are called is kept in the save, for
// customers that come back from a save (they are rebuilt by the save, not by
// their mod). A one-face customer with a mod's portrait counts too.
public static class ModClients
{
    private const string Ours = "local.silent.moreconsequences";

    // "" = built by the game itself.
    private static readonly ConditionalWeakTable<StoreClient, string> Made = new ConditionalWeakTable<StoreClient, string>();

    // Customer types the game itself has built this session.
    private static readonly HashSet<string> GameTypes = new HashSet<string>();

    private static Dictionary<string, string> Known
    {
        get
        {
            PeopleState s = People.State;
            if (s == null)
            {
                return null;
            }

            if (s.ModClients == null)
            {
                s.ModClients = new Dictionary<string, string>();
            }

            return s.ModClients;
        }
    }

    public static void Created(StoreClient c)
    {
        string mod = Caller();
        if (mod == null)
        {
            return;
        }

        Made.Remove(c);
        Made.Add(c, mod);
    }

    // The mod that owns this customer, or null for the game's (and ours).
    public static string Of(StoreClient c)
    {
        if (c == null)
        {
            return null;
        }

        if (!string.IsNullOrEmpty(c.sourceModId))
        {
            return c.sourceModId == Ours ? null : c.sourceModId;
        }

        string id = c.identifier;
        if (!string.IsNullOrEmpty(id) && id.StartsWith(Ours, StringComparison.Ordinal))
        {
            return null;
        }

        Dictionary<string, string> known = Known;
        string made;
        if (Made.TryGetValue(c, out made))
        {
            if (made.Length == 0)
            {
                if (!string.IsNullOrEmpty(id))
                {
                    GameTypes.Add(id);
                    if (known != null)
                    {
                        known.Remove(id);
                    }
                }

                return null;
            }

            if (!string.IsNullOrEmpty(id) && !GameTypes.Contains(id))
            {
                if (known != null)
                {
                    known[id] = made;
                }

                return made;
            }
        }

        string typed = OfType(id);
        if (typed != null)
        {
            return typed;
        }

        if (!string.IsNullOrEmpty(id) && !GameTypes.Contains(id) && (c.possibleSprites == null || c.possibleSprites.Count <= 1)
            && !string.IsNullOrEmpty(c.spriteName) && (Faces.ModArt(c.spriteName) || Faces.Supplied(c.spriteName)))
        {
            return "mod";
        }

        return null;
    }

    // A portrait of someone's own ("portrait_deepseek"), not a numbered crowd face ("maleLower3").
    public static bool NamedFace(string sprite)
    {
        return !string.IsNullOrEmpty(sprite) && sprite.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9') == sprite;
    }

    // For records in a save: a customer type known to be a mod's.
    public static string OfType(string identifier)
    {
        if (string.IsNullOrEmpty(identifier) || identifier.StartsWith(Ours, StringComparison.Ordinal) || GameTypes.Contains(identifier))
        {
            return null;
        }

        Dictionary<string, string> known = Known;
        string saved;
        if (known != null && known.TryGetValue(identifier, out saved) && !string.IsNullOrEmpty(saved))
        {
            return saved;
        }

        int dot = identifier.IndexOf('.');
        return dot > 0 ? identifier.Substring(0, dot) : null;
    }

    // A record from a save, before its mod has built any customer this
    // session: its type known to be a mod's, or a portrait of its own (a
    // name, not a numbered crowd face) that a mod supplies, worn by every
    // record of its type. "mod" when only the portrait tells.
    public static string OfRecord(Person p, IEnumerable<Person> all)
    {
        string mod = OfType(p.Archetype);
        if (mod != null)
        {
            return mod;
        }

        string sprite = p.Sprite;
        if (string.IsNullOrEmpty(sprite) || string.IsNullOrEmpty(p.Archetype) || GameTypes.Contains(p.Archetype)
            || p.Archetype.StartsWith(Ours, StringComparison.Ordinal)
            || !NamedFace(sprite)
            || !(Faces.ModArt(sprite) || Faces.Supplied(sprite)))
        {
            return null;
        }

        foreach (Person q in all)
        {
            if (q != p && q.Archetype == p.Archetype && q.Sprite != sprite)
            {
                return null;
            }
        }

        return "mod";
    }

    public static string Trace()
    {
        StackTrace trace = new StackTrace(0, false);
        List<string> parts = new List<string>();
        for (int i = 0; i < trace.FrameCount && i < 14; i++)
        {
            MethodBase m = trace.GetFrame(i)?.GetMethod();
            Type t = m?.DeclaringType;
            parts.Add((t == null ? "?" : t.Name + "@" + t.Assembly.GetName().Name + (t.Assembly.IsDynamic ? "(dyn)" : "") + ":" + (ModLoader.ModIdOfAssembly(t.Assembly) ?? "-")) + "." + (m == null ? "?" : m.Name));
        }

        return string.Join(" < ", parts.ToArray());
    }

    // The first mod (not this one) with code on the stack; "" when only the
    // game built it; null while a save is being read (unknown).
    private static string Caller()
    {
        string found = "";
        ModSafety.Try("ModClients.Caller", () =>
        {
            StackTrace trace = new StackTrace(2, false);
            Assembly mine = typeof(ModClients).Assembly;
            Assembly game = typeof(StoreClient).Assembly;
            for (int i = 0; i < trace.FrameCount; i++)
            {
                MethodBase m = trace.GetFrame(i)?.GetMethod();
                Type t = m?.DeclaringType;
                if (t == null)
                {
                    continue;
                }

                if (t.FullName != null && t.FullName.StartsWith("ES3", StringComparison.Ordinal))
                {
                    found = null;
                    return;
                }

                Assembly a = t.Assembly;
                if (a == mine || a == game || a.IsDynamic)
                {
                    continue;
                }

                string mod = ModLoader.ModIdOfAssembly(a);
                if (!string.IsNullOrEmpty(mod) && mod != Ours)
                {
                    found = mod;
                    return;
                }
            }
        });
        return found;
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClient), HarmonyLib.MethodType.Constructor, new Type[0])]
public static class ModClientsMadePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(StoreClient __instance)
    {
        ModClients.Created(__instance);
    }
}
