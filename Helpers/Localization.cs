using System.Collections.Generic;
using TeamCherry.Localization;

namespace DebugMod.Helpers;

public enum LanguageSetting
{
    Default,
    En,
    Zh,
}

internal static class Localization
{
    private static readonly Dictionary<LanguageSetting, Dictionary<string, string>> loadedSheets = [];

    internal static LanguageSetting CurrentLanguage
    {
        get
        {
            if (DebugMod.settings.Language != LanguageSetting.Default) return DebugMod.settings.Language;

            return TeamCherry.Localization.Language.CurrentLanguage() switch
            {
                LanguageCode.ZH or LanguageCode.ZH_TW => LanguageSetting.Zh,
                _ => LanguageSetting.En,
            };
        }
    }

    private static Dictionary<string, string> Sheet(LanguageSetting language)
    {
        if (!loadedSheets.TryGetValue(language, out Dictionary<string, string> sheet))
        {
            sheet = JsonUtil.Deserialize<Dictionary<string, string>>($"DebugMod.languages.{language.ToString().ToLowerInvariant()}.json");
            loadedSheets.Add(language, sheet);
        }

        return sheet;
    }

    internal static string Get(string key)
    {
        if (Sheet(CurrentLanguage).TryGetValue(key, out string value) || Sheet(LanguageSetting.En).TryGetValue(key, out value))
        {
            return value;
        }

        DebugMod.LogError($"'{key}' is not a valid key in the language sheet.");
        return key;
    }
}