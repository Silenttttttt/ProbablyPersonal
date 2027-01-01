using System;
using UnityEngine;

// Time to read what people say (1.3.4). With the typewriter effect off the
// game keeps every line up for the same few seconds, however long it is, and
// takes the last one away after 1.1 seconds, because that's when it opens the
// trade. What the mod adds usually is that last line, so it was gone before
// anyone could read it. Now a line stays up for as long as it takes to read,
// at the player's own dialogue speed. The trade still opens when the game
// wants it to (goods never arrive late, or in front of the next customer):
// only the bubble stays, until it has been read, clicked away or replaced.
// Someone who only came to talk leaves when their last line is done, so they
// wait for it to be read; sent away sooner, what it was going to do happens
// right then.
// With the typewriter on nothing changes: the line is read while it types.
public static class ReadingTime
{
    private const float LettersPerSecond = 14f;
    private const float Longest = 12f;

    private static Dialogue _timed;    // the line whose pauses the game is working out now
    private static Dialogue _last;     // the last line shown at the counter, and until when it should stay
    private static float _until;
    private static bool _clicked;      // the player is closing it
    private static bool _keep;         // the conversation ends, the bubble stays
    private static bool _lingering;
    private static Dialogue _waiting;  // a last line that does its part later than in the game

    public static bool DebugOff; // the game's own timing, to compare

    private static bool Typewriter()
    {
        return DebugOff || EmporiumOption.Instance == null || EmporiumOption.Instance.enableTypewriterEffect;
    }

    // Seconds a line should stay up, before the player's dialogue speed.
    public static float Seconds(string text)
    {
        float letters = 0f;
        bool tag = false;
        foreach (char ch in text ?? "")
        {
            if (ch == '<') tag = true;
            else if (ch == '>') tag = false;
            else if (!tag) letters += ch >= 0x1100 && char.IsLetter(ch) ? 2f : 1f; // Chinese, Korean, Japanese say more per letter
        }

        return Mathf.Clamp(1f + letters / LettersPerSecond, 2.99f, Longest); // 2.99: what the game gives every line
    }

    // The game is about to work out how long this line stays.
    public static void Shown(Dialogue line, bool counter)
    {
        _timed = line;
        if (counter)
        {
            _lingering = false; // it took the bubbles over: nothing left to hide
            _last = line;
            _until = line == null || Typewriter() ? 0f : Time.time + DialogUIManager.ScaleByDialogSpeed(Seconds(line.plainText));
            _waiting = null;
            if (_until > 0f && line.endAction != null && !line.isEndActionExecuted && line.endActionDelay > 0f && line.nextDialogue == null
                && (line.choices == null || line.choices.Count == 0) && OnlyTalks())
            {
                line.endActionDelay = Mathf.Max(line.endActionDelay, _until - Time.time);
                _waiting = line;
            }
        }
    }

    private static bool OnlyTalks()
    {
        StoreClientInstance c = PlayerStore.Instance != null ? PlayerStore.Instance.currentClientInstance : null;
        return c != null && c.GetClientBlueprint() != null && c.GetClientBlueprint().clientIntent == StoreClient.ClientIntent.DIALOGUE;
    }

    // They're leaving before their last line was done.
    public static void Leaving()
    {
        Dialogue line = _waiting;
        _waiting = null;
        if (line != null && !line.isEndActionExecuted && PlayerStore.Instance.currentClientInstance != null && DialogUIManager.Instance != null)
        {
            DialogUIManager.Instance.FlushScheduledEndActions();
        }
    }

    public static void Timed()
    {
        _timed = null;
    }

    // The game's pause, longer when the line needs it. Answers don't wait:
    // the question stays on screen with them.
    public static float Pause(float games)
    {
        if (_timed == null || Typewriter() || (_timed.choices != null && _timed.choices.Count > 0))
        {
            return games;
        }

        return Mathf.Max(games, DialogUIManager.ScaleByDialogSpeed(Seconds(_timed.plainText) - 0.99f));
    }

    public static void Clicking(bool on)
    {
        _clicked = on;
    }

    public static void Ending(DialogUIManager ui)
    {
        Dialogue line = ui.currentDialog;
        _keep = !_clicked && line != null && ReferenceEquals(line, _last) && line.endAction != null && !line.isEndActionExecuted
            && _until - Time.time > 0.1f && PlayerStore.Instance != null && PlayerStore.Instance.currentClientInstance != null;
    }

    public static bool Keep { get { return _keep; } }

    public static void Ended(DialogUIManager ui)
    {
        if (!_keep)
        {
            return;
        }

        _keep = false;
        _lingering = true;
        if (ui.GetComponent<ReadingTimer>() == null)
        {
            ui.gameObject.AddComponent<ReadingTimer>();
        }
    }

    public static void Tick()
    {
        if (_lingering && Time.time >= _until)
        {
            Close(DialogUIManager.Instance);
        }
    }

    public static void Close(DialogUIManager ui)
    {
        if (!_lingering)
        {
            return;
        }

        _lingering = false;
        if (ui != null && ui.currentDialog == null)
        {
            ui.HideBubbles();
        }
    }
}

public class ReadingTimer : MonoBehaviour
{
    private void Update()
    {
        ReadingTime.Tick();
    }
}

[HarmonyLib.HarmonyPatch(typeof(DialogUIManager), "OnCurrentTextDisplayed")]
public static class ReadingTimeCounterPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(DialogUIManager __instance)
    {
        ModSafety.Try("ReadingTime.Shown", () => ReadingTime.Shown(__instance.currentDialog, true));
    }

    public static void Finalizer()
    {
        ReadingTime.Timed();
    }
}

[HarmonyLib.HarmonyPatch(typeof(DialoguePhoneUIManager), "OnCurrentTextDisplayed")]
public static class ReadingTimePhonePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(DialoguePhoneUIManager __instance)
    {
        ModSafety.Try("ReadingTime.Phone", () => ReadingTime.Shown(__instance.currentDialog, false));
    }

    public static void Finalizer()
    {
        ReadingTime.Timed();
    }
}

[HarmonyLib.HarmonyPatch(typeof(DialogUIManager), "GetTypewriterDelay")]
public static class ReadingTimePausePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ref float __result)
    {
        float pause = __result;
        ModSafety.Try("ReadingTime.Pause", () => pause = ReadingTime.Pause(pause));
        __result = pause;
    }
}

[HarmonyLib.HarmonyPatch(typeof(DialogUIManager), "EndConversation")]
public static class ReadingTimeEndPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(DialogUIManager __instance)
    {
        ModSafety.Try("ReadingTime.Ending", () => ReadingTime.Ending(__instance));
    }

    // A finalizer, so a failed ending can't leave the bubbles stuck on.
    public static void Finalizer(DialogUIManager __instance)
    {
        ModSafety.Try("ReadingTime.Ended", () => ReadingTime.Ended(__instance));
    }
}

[HarmonyLib.HarmonyPatch(typeof(DialogUIManager), "HideBubbles")]
public static class ReadingTimeHidePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static bool Prefix()
    {
        return !ReadingTime.Keep;
    }
}

[HarmonyLib.HarmonyPatch(typeof(DialogUIManager), "FinishConversationNow")]
public static class ReadingTimeFinishPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix()
    {
        ReadingTime.Clicking(true);
    }

    public static void Finalizer()
    {
        ReadingTime.Clicking(false);
    }
}

// A click on a line that is only waiting to be read puts it away.
[HarmonyLib.HarmonyPatch(typeof(DialogUIManager), "OnAdvancePressed")]
public static class ReadingTimeClickPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(DialogUIManager __instance)
    {
        ModSafety.Try("ReadingTime.Close", () => ReadingTime.Close(__instance));
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "DismissCurrentClient")]
public static class ReadingTimeLeavePatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix()
    {
        ModSafety.Try("ReadingTime.Leaving", ReadingTime.Leaving);
    }
}
