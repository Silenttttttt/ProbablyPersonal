using System.Linq;
using System;
using System.Collections.Generic;

// Nobody is just "Security Officer". Officers, inspectors and the mod's own
// one-off visitors (Revolution Contact, Lower Levels Neighbor...) get a real
// name. An officer's name follows their face, so the same officer is always
// the same person. Their job stays visible under the name on the tablet, and
// every line they speak (and the recorder) uses the new name.
public static class Names
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, string> Roles =
        new System.Runtime.CompilerServices.ConditionalWeakTable<StoreClient, string>();

    public static string RoleOf(StoreClient c)
    {
        string role;
        return c != null && Roles.TryGetValue(c, out role) ? role : null;
    }

    private static uint Hash(string s)
    {
        uint h = 2166136261u;
        foreach (char ch in s ?? "")
        {
            h = (h ^ ch) * 16777619u;
        }

        return h;
    }

    private static string Loc(string key)
    {
        try
        {
            return LocHelper.GetLocalizedClientName(key);
        }
        catch (Exception)
        {
            return null;
        }
    }

    // Rank for an officer-type generic name, or null if it isn't one.
    private static string Rank(StoreClient c, string name)
    {
        if (c.identifier == "securityInspector" || name == Loc("name_security_inspector") || name == Loc("name_shady_security_inspector"))
        {
            return "Inspector";
        }

        if (name == Loc("name_security_requisition_officer"))
        {
            return "Requisition Officer";
        }

        if (name == Loc("name_security_officer") || name == "Security Officer" || (c.isSecurity && name.IndexOf(' ') < 0))
        {
            return "Officer";
        }

        return null;
    }

    private static readonly HashSet<string> Generic = new HashSet<string>
    {
        "Revolution Contact", "Lower Levels Neighbor", "Customer", "Stranger"
    };

    public static void Apply(StoreClient c)
    {
        if (c == null || string.IsNullOrEmpty(c.displayName) || RoleOf(c) != null)
        {
            return;
        }

        string old = c.displayName;
        string sprite = c.spriteName ?? c.identifier ?? old;
        bool female = sprite.IndexOf("female", StringComparison.OrdinalIgnoreCase) >= 0;
        string rank = Rank(c, old);
        string fresh;
        if (rank != null)
        {
            fresh = rank + " " + People.StableLast(Hash("sec:" + sprite));
        }
        else if (Generic.Contains(old))
        {
            uint h = Hash("md:" + sprite + ":" + c.identifier);
            fresh = People.StableFirst(female, h) + " " + People.StableLast(h);
        }
        else
        {
            return;
        }

        Roles.Add(c, old);
        c.displayName = fresh;
        Retitle(c.mainDialogue, old, fresh);
        if (rank != null)
        {
            ModSafety.Try("Names.OfficerTalk", () => OfficerTalk(c, fresh));
        }
    }

    private static readonly Random Rng = ModRandom.New();

    private static string Pick(string[] lines)
    {
        return lines[Rng.Next(lines.Length)];
    }

    public static string First(string name)
    {
        int sp = name.IndexOf(' ');
        return sp > 0 ? name.Substring(0, sp) : name;
    }

    // Officers know this corridor, and they know what has happened in it.
    private static void OfficerTalk(StoreClient c, string name)
    {
        Dialogue first = c.mainDialogue;
        // Only into an ordinary chat: never before a choice or a scripted step.
        if (first == null || first.nextDialogue == null || first.endAction != null || (first.choices != null && first.choices.Count > 0) || Rng.Next(100) >= 75)
        {
            return;
        }

        int today = People.Today();
        Dictionary<string, int> seen = Aftermath.State.OfficerSeen;
        int lastSeen;
        bool met = seen.TryGetValue(name, out lastSeen);
        seen[name] = today;

        FateEvent arrested = null, wrong = null, killed = null;
        int kills = 0;
        foreach (FateEvent e in People.State.Ledger)
        {
            if (today - e.Day > 14)
            {
                continue;
            }

            if (e.Kind == "killed")
            {
                if (today - e.Day <= 7)
                {
                    killed = e;
                }
            }
            else if (e.Kind == "arrested" && today - e.Day <= 7)
            {
                arrested = e;
            }
            else if (e.Kind == "wrongly reported" && today - e.Day <= 7)
            {
                wrong = e;
            }
        }

        // Bodies Security counts against you: non-aug killings (shooting
        // augs is what they want from you).
        if (Confiscation.State != null)
        {
            kills = Confiscation.State.Kills.Count(day => today - day <= 14);
        }

        List<string> options = new List<string>();
        if (kills >= 3)
        {
            options.Add(Pick(new[]
            {
                "That's " + kills + " bodies near this counter in two weeks. People upstairs are starting to say your shop's name.",
                kills + " dead in two weeks, shopkeeper. I don't care if every one of them had it coming. It's paperwork, and it's noticed.",
                "Do you know what they call this corridor at the precinct now? I'll give you a hint. It isn't your shop's name."
            }));
        }

        if (killed != null)
        {
            string who = First(killed.Name);
            options.Add(Pick(new[]
            {
                killed.Name + ". Your counter, your gun. I'm still writing that one up.",
                "I knew " + who + ". Not well. Well enough to want to know what happened here.",
                "We bagged " + who + " out of your doorway. Whatever the reason, I hope it was a good one.",
                "Someone's going to come asking about " + killed.Name + " one day. It won't be me. Be ready for it."
            }));
        }

        if (arrested != null)
        {
            string who = First(arrested.Name);
            options.Add(Pick(new[]
            {
                "Your call on " + arrested.Name + " came across my desk. Clean collar. Noted.",
                who + " is still in holding, cursing your name. I'd keep the shutter down early for a while.",
                "Good tip on " + who + ". Don't let it go to your head. Half the corridor saw us take " + Pron.Fill(arrested.Name, "{them}") + " out of here.",
                "The " + (string.IsNullOrEmpty(arrested.Role) ? "one" : arrested.Role.ToLowerInvariant()) + " you turned in? Sang like a bird. You did us a favour."
            }));
        }

        if (wrong != null)
        {
            string who = First(wrong.Name);
            options.Add(Pick(new[]
            {
                "You called us on " + wrong.Name + ". " + Pron.Fill(wrong.Name, "{They} {were} clean. Don't make that a habit."),
                "We let " + who + " go. " + Pron.Fill(wrong.Name, "Nothing on {them}.") + " You wasted a squad's afternoon, shopkeeper.",
                "Next time you hit that button, be sure. " + who + " wasn't worth the trip."
            }));
        }

        if (met && today - lastSeen <= 30)
        {
            options.Add(Pick(new[]
            {
                "Shopkeeper. We keep running into each other.",
                "Back on this corridor again. Lucky me.",
                "You again. Or me again, I suppose. Business good?",
                "Same counter, same face. Try not to make me write anything today.",
                "We've got to stop meeting like this. Literally. It's my route."
            }));
        }
        else if (!met)
        {
            options.Add(Pick(new[]
            {
                name + ". I've got this corridor for a while. Get used to my face.",
                "New on this route. " + name + ". I hear your shop is... interesting.",
                "Name's " + name + ". Keep your permits current and we'll get along fine.",
                name + ". I read your file on the way down. It's thicker than I'd like."
            }));
        }

        options.Add(Pick(new[]
        {
            "Double shift. Third this week. Don't ask.",
            "Lower Levels air. I'll be coughing until Thursday.",
            "Quiet day. I hate quiet days. Something always follows them.",
            "My sergeant wants numbers. Try not to be one of them.",
            "Coffee up here tastes like coolant. Down here it IS coolant.",
            "Everyone's selling something. I just want to know what.",
            "They cut the patrol budget again. So it's me, and it's you, and that's it.",
            "If anyone asks, I was here, I looked, it was fine."
        }));

        // Most pressing first: history over small talk.
        string said = options[0];
        if (options.Count > 1 && Rng.Next(100) < 25)
        {
            said = options[Rng.Next(options.Count)];
        }

        Dialogue d = new Dialogue();
        d.SetText(c.displayName, said);
        d.nextDialogue = first.nextDialogue;
        first.nextDialogue = d;
    }

    // Lines built with the old name baked in as the speaker.
    public static void Retitle(Dialogue start, string old, string fresh)
    {
        Stack<Dialogue> todo = new Stack<Dialogue>();
        HashSet<Dialogue> seen = new HashSet<Dialogue>();
        if (start != null)
        {
            todo.Push(start);
        }

        while (todo.Count > 0 && seen.Count < 300)
        {
            Dialogue d = todo.Pop();
            if (d == null || !seen.Add(d))
            {
                continue;
            }

            if (d.title == old)
            {
                d.title = fresh;
            }

            if (d.nextDialogue != null)
            {
                todo.Push(d.nextDialogue);
            }

            if (d.choices != null)
            {
                foreach (var choice in d.choices)
                {
                    if (choice.Item2 != null)
                    {
                        todo.Push(choice.Item2);
                    }
                }
            }
        }
    }

    // The arrest squad's lines in the recorder: the officer on duty today.
    public static bool InSecLine;

    // The officer who speaks in the Security bubble: named by the face on
    // screen, like officers who walk in, so a face keeps its name.
    public static string DutyOfficer()
    {
        string sprite = null;
        StoreUIManager ui = StoreUIManager.Instance;
        if (ui != null && ui.secGameObject != null && ui.secGameObject.gameObject.activeInHierarchy && ui.secGameObject.image != null && ui.secGameObject.image.sprite != null)
        {
            sprite = ui.secGameObject.image.sprite.name;
        }

        return "Officer " + People.StableLast(Hash(string.IsNullOrEmpty(sprite) ? "duty:" + People.Today() : "sec:" + sprite));
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientManager), "AddClient")]
public static class NamesAddPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(StoreClient storeClient)
    {
        ModSafety.Try("NamesAddPatch.Prefix", () => Names.Apply(storeClient));
    }
}

[HarmonyLib.HarmonyPatch(typeof(StoreClientManager), "AddNextClient")]
public static class NamesAddNextPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(StoreClient storeClient)
    {
        ModSafety.Try("NamesAddNextPatch.Prefix", () => Names.Apply(storeClient));
    }
}

[HarmonyLib.HarmonyPatch(typeof(DialogUIManager), "DisplaySecText")]
public static class NamesSecLinePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix()
    {
        Names.InSecLine = true;
    }

    // The bubble's own label is a fixed "Security Officer": give it the name.
    public static void Postfix(DialogUIManager __instance)
    {
        ModSafety.Try("NamesSecLinePatch.Postfix", () =>
        {
            if (__instance != null && __instance.secNameBubble != null)
            {
                TMPro.TextMeshProUGUI label = __instance.secNameBubble.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
                if (label != null)
                {
                    UiText.KeepText(label);
                    label.text = Names.DutyOfficer();
                }
            }
        });
    }

    public static void Finalizer()
    {
        Names.InSecLine = false;
    }
}

// With nobody at the counter (the shooting scene) the game logs the officer
// as "Customer :". Name them in the recorder too.
[HarmonyLib.HarmonyPatch(typeof(DialogUIManager), "UpdateDialogHistory")]
public static class NamesSecHistoryPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(ref string text)
    {
        const string generic = "<color=#eb4034>Customer :</color>";
        if (Names.InSecLine && text != null && text.StartsWith(generic, StringComparison.Ordinal))
        {
            try
            {
                text = "<color=#eb4034>" + Names.DutyOfficer() + ":</color>" + text.Substring(generic.Length);
            }
            catch (Exception)
            {
            }
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(LocHelper), "GetLocalizedClientName")]
public static class NamesSecTitlePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(string key, ref string __result)
    {
        if (Names.InSecLine && key == "name_security_officer")
        {
            try
            {
                __result = Names.DutyOfficer();
            }
            catch (Exception)
            {
            }
        }
    }
}
