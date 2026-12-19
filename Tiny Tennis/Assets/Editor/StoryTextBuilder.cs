using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Собирает ресурс с вступительным текстом истории из Story.txt в корне проекта.
/// Секции файла начинаются строками ru и en.
/// </summary>
public static class StoryTextBuilder
{
    private const string AssetPath = "Assets/Resources/StoryTextData.asset";

    private static string SourcePath =>
        Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Story.txt"));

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
            if (!File.Exists(SourcePath))
                throw new FileNotFoundException("Не найден файл Story.txt", SourcePath);

            string section = null;
            var russian = new StringBuilder();
            var english = new StringBuilder();

            foreach (string raw in File.ReadAllLines(SourcePath, Encoding.UTF8))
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

                StringBuilder target = section == "ru" ? russian : english;
                if (target.Length > 0) target.Append(' ');
                target.Append(line);
            }

            string ru = russian.ToString().Trim();
            string en = english.ToString().Trim();
            if (ru.Length == 0 || en.Length == 0)
                throw new Exception("В Story.txt должны быть непустые секции ru и en");

            StoryTextData asset = AssetDatabase.LoadAssetAtPath<StoryTextData>(AssetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<StoryTextData>();
                AssetDatabase.CreateAsset(asset, AssetPath);
            }

            asset.russian = ru;
            asset.english = en;
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[StoryText] Загружен Story.txt: RU {ru.Length} символов, EN {en.Length} символов -> {AssetPath}");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError("[StoryText] " + e);
            return false;
        }
    }
}
