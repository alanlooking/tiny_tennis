using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Собирает ресурс с текстом истории:
///   • Story.txt в корне проекта — вступление (секции ru/en);
///   • Assets/adding_to_the_story.txt — вставки с метками before2_ru/before2_en,
///     before9_ru/before9_en, ending_ru/ending_en.
/// </summary>
public static class StoryTextBuilder
{
    private const string AssetPath = "Assets/Resources/StoryTextData.asset";

    private static readonly string[] AdditionLabels =
    {
        "before2_ru", "before2_en",
        "before9_ru", "before9_en",
        "ending_ru", "ending_en"
    };

    private static string PrologueSourcePath =>
        Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Story.txt"));

    private static string AdditionsSourcePath =>
        Path.Combine(Application.dataPath, "adding_to_the_story.txt");

    [MenuItem("Tools/Tiny Tennis/Rebuild Story Text")]
    public static void BuildFromMenu()
    {
        Build();
    }

    public static void BuildBatch()
    {
        bool ok = Build();
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }

    private static bool Build()
    {
        try
        {
            ParsePrologue(PrologueSourcePath, out string prologueRu, out string prologueEn);
            if (prologueRu.Length == 0 || prologueEn.Length == 0)
                throw new Exception("В Story.txt должны быть непустые секции ru и en");

            Dictionary<string, string> additions = ParseAdditions(AdditionsSourcePath);

            string before2Ru = Require(additions, "before2_ru");
            string before2En = Require(additions, "before2_en");
            string before9Ru = Require(additions, "before9_ru");
            string before9En = Require(additions, "before9_en");
            string endingRu = Require(additions, "ending_ru");
            string endingEn = Require(additions, "ending_en");

            StoryTextData asset = AssetDatabase.LoadAssetAtPath<StoryTextData>(AssetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<StoryTextData>();
                AssetDatabase.CreateAsset(asset, AssetPath);
            }

            asset.russian = prologueRu;
            asset.english = prologueEn;
            asset.beforeLevel2Russian = before2Ru;
            asset.beforeLevel2English = before2En;
            asset.beforeLevel9Russian = before9Ru;
            asset.beforeLevel9English = before9En;
            asset.endingRussian = endingRu;
            asset.endingEnglish = endingEn;

            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[StoryText] Текст истории собран: вступление + 3 вставки, RU/EN -> {AssetPath}");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError("[StoryText] " + e);
            return false;
        }
    }

    private static void ParsePrologue(string path, out string russian, out string english)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("Не найден файл Story.txt", path);

        var ru = new StringBuilder();
        var en = new StringBuilder();
        string section = null;

        foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
        {
            string line = raw.Trim();

            if (line.Equals("ru", StringComparison.OrdinalIgnoreCase))
            {
                section = "ru";
                continue;
            }

            if (line.Equals("en", StringComparison.OrdinalIgnoreCase))
            {
                section = "en";
                continue;
            }

            if (line.Length == 0 || section == null) continue;

            StringBuilder target = section == "ru" ? ru : en;
            if (target.Length > 0) target.Append(' ');
            target.Append(line);
        }

        russian = ru.ToString().Trim();
        english = en.ToString().Trim();
    }

    private static Dictionary<string, string> ParseAdditions(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("Не найден файл adding_to_the_story.txt", path);

        var labels = new HashSet<string>(AdditionLabels, StringComparer.OrdinalIgnoreCase);
        var sections = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        string current = null;

        foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
        {
            string line = raw.Trim();
            if (line.StartsWith("#")) continue;

            if (labels.Contains(line))
            {
                current = line.ToLowerInvariant();
                sections[current] = new List<string>();
                continue;
            }

            if (current == null) continue;
            sections[current].Add(raw);
        }

        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string label in AdditionLabels)
        {
            List<string> lines;
            sections.TryGetValue(label, out lines);
            result[label] = BuildParagraphText(lines);
        }

        return result;
    }

    private static string BuildParagraphText(List<string> lines)
    {
        if (lines == null) return string.Empty;

        var paragraphs = new List<string>();
        var current = new StringBuilder();

        foreach (string raw in lines)
        {
            string line = raw.Trim();
            if (line.Length == 0)
            {
                if (current.Length > 0)
                {
                    paragraphs.Add(current.ToString());
                    current.Clear();
                }
                continue;
            }

            if (current.Length > 0) current.Append(' ');
            current.Append(line);
        }

        if (current.Length > 0) paragraphs.Add(current.ToString());
        return string.Join("\n\n", paragraphs);
    }

    private static string Require(Dictionary<string, string> sections, string label)
    {
        string text;
        if (!sections.TryGetValue(label, out text) || string.IsNullOrWhiteSpace(text))
            throw new Exception("В adding_to_the_story.txt не заполнена секция " + label);
        return text.Trim();
    }
}
