using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Собирает ресурс с репликами соперника из Assets/entries.txt.
/// Файл-источник: строки вида «номер|русская реплика|English line», строки с # — комментарии.
/// </summary>
public static class MatchEntriesBuilder
{
    private const string SourcePath = "Assets/entries.txt";
    private const string AssetPath = "Assets/Resources/MatchEntriesData.asset";
    private const string ReportPath = "Logs/tt-match-entries-build.log";

    [MenuItem("Tools/Tiny Tennis/Rebuild Match Entries")]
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
        var report = new StringBuilder();
        bool ok = false;

        try
        {
            if (!File.Exists(SourcePath))
                throw new FileNotFoundException("Не найден файл реплик: " + SourcePath);

            string[] lines = File.ReadAllLines(SourcePath, Encoding.UTF8);
            var russian = new List<string>();
            var english = new List<string>();
            int lineNumber = 0;

            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;

                lineNumber++;
                string[] parts = line.Split(new[] { '|' }, 3);
                if (parts.Length < 3)
                {
                    report.AppendLine($"  [WARN] строка {lineNumber}: нужно три части (номер|RU|EN): {line}");
                    continue;
                }

                string ru = parts[1].Trim();
                string en = parts[2].Trim();
                if (ru.Length == 0 || en.Length == 0)
                {
                    report.AppendLine($"  [WARN] строка {lineNumber}: пустая реплика");
                    continue;
                }

                russian.Add(ru);
                english.Add(en);
            }

            if (russian.Count == 0)
                throw new Exception("В файле не найдено ни одной корректной реплики");

            MatchEntriesData asset = AssetDatabase.LoadAssetAtPath<MatchEntriesData>(AssetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<MatchEntriesData>();
                AssetDatabase.CreateAsset(asset, AssetPath);
            }

            asset.russian = russian.ToArray();
            asset.english = english.ToArray();
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (russian.Count != 32)
                report.AppendLine($"  [WARN] реплик {russian.Count}, ожидалось 32");
            report.AppendLine($"  Loaded {russian.Count} entries");
            report.AppendLine("=== DONE ===");
            Debug.Log($"[MatchEntries] Собрано реплик: {russian.Count} -> {AssetPath}");
            ok = true;
        }
        catch (Exception e)
        {
            report.AppendLine("!!! FAILED: " + e);
            Debug.LogError("[MatchEntries] " + e);
        }
        finally
        {
            try
            {
                Directory.CreateDirectory("Logs");
                File.WriteAllText(ReportPath, report.ToString(), Encoding.UTF8);
            }
            catch { /* ignore */ }
        }

        return ok;
    }
}
