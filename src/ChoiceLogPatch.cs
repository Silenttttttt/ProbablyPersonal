// What you answer goes into the dialogue log. The game shows a choice's first
// line in the choice bubble and then skips it when the conversation goes on,
// so the log only ever had the other side of the conversation.
[HarmonyLib.HarmonyPatch(typeof(DialogUIManager), "SelectChoice")]
public static class ChoiceLogPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(DialogUIManager __instance, int index)
    {
        ModSafety.Try("ChoiceLogPatch", () =>
        {
            Dialogue d = __instance != null ? __instance.currentDialog : null;
            if (d == null || d.choices == null || index < 0 || index >= d.choices.Count || !d.IsChoiceEnabledAt(index))
            {
                return;
            }

            Dialogue said = d.choices[index].Item2;
            if (said != null && said.title == DialogUIManager.PLAYER && !string.IsNullOrEmpty(said.plainText))
            {
                __instance.UpdateDialogHistory(Tr.T("<color=#6ecf5f>Player:</color> ") + said.plainText);
            }
        });
    }
}
