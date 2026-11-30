using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;

/// <summary>Display-only story/UI localization. Source dialogue IDs, actions and voice matching stay unchanged.</summary>
public static partial class I18n
{
    public static readonly string[] StoryLocales = { "zh_CN", "en", "ja", "ko" };

    private static void LoadStoryTranslations()
    {
        foreach (string locale in StoryLocales)
        {
            string path = $"res://Resources/Localization/allages.{locale}.json";
            if (!FileAccess.FileExists(path)) continue;
            try
            {
                var rows = JsonSerializer.Deserialize<Dictionary<string, string>>(FileAccess.GetFileAsString(path));
                if (rows == null) continue;
                foreach (var entry in rows)
                {
                    if (string.IsNullOrEmpty(entry.Key) || string.IsNullOrWhiteSpace(entry.Value)) continue;
                    Dictionaries[locale][entry.Key] = entry.Value;
                    string normalized = entry.Key.Replace("\uFE0F", "").Replace("❤️", "❤");
                    Dictionaries[locale][normalized] = entry.Value;
                }
            }
            catch (Exception error)
            {
                GD.PushError($"[Localization] {locale}: {error.Message}");
            }
        }
    }

    public static bool HasStoryTranslation(string source, string locale)
        => locale == "zh_TW" || Dictionaries.TryGetValue(locale, out var rows) && rows.ContainsKey(source);

    public static int TranslationCount(string locale)
        => Dictionaries.TryGetValue(locale, out var rows) ? rows.Count : 0;
}
