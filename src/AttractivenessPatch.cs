using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

// People stay away from a counter where customers get shot or robbed, and from
// a wrecked storefront. The game's attractiveness only counted trash and the
// projector, so the morning report could say "neighbours will shop elsewhere"
// while the meter didn't move. Fear fades over a week.
public static class Fear
{
    public const int PerKill = 40;
    public const int PerRobbery = 15;
    public const int Wrecked = 40;
    public const int Max = 200;
    private const int Days = 7;

    public static int Penalty()
    {
        PlayerStore store = PlayerStore.Instance;
        if (store == null || Confiscation.State == null)
        {
            return 0;
        }

        int today = People.Today();
        double fear = 0;
        int calm = Confiscation.State.CalmDay;
        foreach (int d in Confiscation.State.Kills)
        {
            if (d > calm) fear += PerKill * Fade(today - d);
        }

        foreach (int d in Confiscation.State.Robberies)
        {
            if (d > calm) fear += PerRobbery * Fade(today - d);
        }

        if (store.isVandalized)
        {
            fear += Wrecked;
        }

        return Math.Min(Max, (int)Math.Round(fear * Severity.Factor * Features.FearPercent / 100.0));
    }

    // Shootings and robberies still scaring people off (Wild can calm them).
    public static bool Scared()
    {
        if (Confiscation.State == null) return false;
        int today = People.Today();
        return Confiscation.State.Kills.Concat(Confiscation.State.Robberies).Any(d => d > Confiscation.State.CalmDay && Fade(today - d) > 0);
    }

    // Full on the day, gone after a week.
    private static double Fade(int ago)
    {
        return ago < 0 || ago >= Days ? 0 : 1.0 - (double)ago / Days;
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "GetCurrentStoreAttractiveness")]
public static class FearAttractivenessPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix(ref int __result)
    {
        int fear = 0;
        ModSafety.Try("Fear.Penalty", () => fear = Fear.Penalty());
        __result = Math.Max(0, __result - fear);
    }
}

// The meter gets a dark red "Fear" piece next to the game's trash piece.
[HarmonyLib.HarmonyPatch(typeof(AdvCalendarUIManager), "UpdateAttractivenessSubsection")]
public static class FearMeterPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    private static Image _meter;

    public static void Postfix(AdvCalendarUIManager __instance)
    {
        ModSafety.Try("FearMeterPatch.Postfix", () =>
        {
            if (__instance == null || __instance.trashMeter == null)
            {
                return;
            }

            int fear = Fear.Penalty();
            if (_meter == null)
            {
                GameObject copy = UnityEngine.Object.Instantiate(__instance.trashMeter.gameObject, __instance.trashMeter.transform.parent);
                copy.name = "mcFearMeter";
                copy.transform.SetSiblingIndex(__instance.trashMeter.transform.GetSiblingIndex() + 1);
                _meter = copy.GetComponent<Image>();
                _meter.color = new Color32(122, 30, 30, 255);
                foreach (TMPro.TextMeshProUGUI t in copy.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true))
                {
                    UiText.KeepText(t);
                    t.text = Tr.T("Fear");
                    t.color = Color.white;
                }
            }

            int shown = Math.Min(fear, 1000);
            _meter.gameObject.SetActive(shown > 0);
            _meter.rectTransform.sizeDelta = new Vector2(shown, _meter.rectTransform.sizeDelta.y);
        });
    }
}

public static class UiText
{
    // A localiser on a label would put the game's own text back over ours.
    public static void KeepText(TMPro.TMP_Text t)
    {
        foreach (Behaviour loc in t.GetComponents<Behaviour>())
        {
            if (loc != null && loc.GetType().Name.Contains("Locali"))
            {
                loc.enabled = false;
            }
        }
    }
}
