using System;
using UnityEngine.Localization.Settings;

// Water buyers (and Security's water checks, the display case) compare a
// bottle's water, named in the current language, with names the game stored
// once, the first time anything touched WaterFeatureHelper. If the language
// changed after that (the game starting in the system language and switching
// to the one you picked, a language change from the menu, a table filled in
// later), the two never match again: every water buyer turns down every bottle
// ("I want Basewater"), whatever is in it, and the trade window says they'd
// buy nothing you have. The stored names now follow the language: after every
// load, every morning, and whenever the language changes (1.0.94).
public static class WaterNames
{
    private static bool _hooked;

    public static void Sync()
    {
        ModSafety.Try("WaterNames.Sync", () =>
        {
            LocalizedLines now = WaterFeatureHelper.WATER_DISPLAY_LOCALIZED;
            if (now == null || now.Count < 6)
            {
                return;
            }

            string[] names = new string[6];
            for (int i = 0; i < 6; i++)
            {
                names[i] = now[i];
                if (string.IsNullOrEmpty(names[i]))
                {
                    return;
                }
            }

            WaterFeatureHelper.PURE_WATER_DISPLAY = names[0];
            WaterFeatureHelper.HIGH_QUALITY_WATER_DISPLAY = names[1];
            WaterFeatureHelper.BASE_WATER_DISPLAY = names[2];
            WaterFeatureHelper.GHOSTWATER_DISPLAY = names[3];
            WaterFeatureHelper.RUST_WATER_DISPLAY = names[4];
            WaterFeatureHelper.GUTTERFLOW_WATER_DISPLAY = names[5];
            string[] arr = WaterFeatureHelper.WATER_DISPLAY;
            if (arr != null && arr.Length >= 6)
            {
                Array.Copy(names, arr, 6);
            }
            else
            {
                WaterFeatureHelper.WATER_DISPLAY = names;
            }
        });

        if (!_hooked)
        {
            _hooked = true;
            ModSafety.Try("WaterNames.Hook", () => LocalizationSettings.SelectedLocaleChanged += l => Sync());
        }
    }
}

[HarmonyLib.HarmonyPatch(typeof(PlayerStore), "BeginDay")]
public static class WaterNamesDayPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Postfix()
    {
        WaterNames.Sync();
    }
}
