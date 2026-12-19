using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Настройка native-плагина Steamworks и сборка Windows x64 для Steam.
/// </summary>
public static class SteamBuildTools
{
    private const string PluginAssetPath = "Assets/Plugins/x86_64/steam_api64.dll";
    private const string BuildDirectory = "Builds/Windows64";
    private const string ExecutableName = "Tiny Tennis.exe";
    private const string SteamAppIdFile = "steam_appid.txt";

    [MenuItem("Tools/Tiny Tennis/Steam/Configure Steam Plugin")]
    public static void ConfigureSteamPlugin()
    {
        var importer = AssetImporter.GetAtPath(PluginAssetPath) as PluginImporter;
        if (importer == null)
        {
            Debug.LogError("[SteamBuild] Не найден " + PluginAssetPath);
            return;
        }

        bool configured = !importer.GetCompatibleWithAnyPlatform() &&
                          importer.GetCompatibleWithEditor() &&
                          importer.GetCompatibleWithPlatform(BuildTarget.StandaloneWindows64) &&
                          !importer.GetCompatibleWithPlatform(BuildTarget.StandaloneWindows) &&
                          !importer.GetCompatibleWithPlatform(BuildTarget.StandaloneLinux64) &&
                          !importer.GetCompatibleWithPlatform(BuildTarget.StandaloneOSX) &&
                          importer.GetPlatformData(BuildTarget.StandaloneWindows64, "CPU") == "x86_64";

        if (!configured)
        {
            importer.SetCompatibleWithAnyPlatform(false);
            importer.SetCompatibleWithEditor(true);
            importer.SetCompatibleWithPlatform(BuildTarget.StandaloneWindows64, true);
            importer.SetCompatibleWithPlatform(BuildTarget.StandaloneWindows, false);
            importer.SetCompatibleWithPlatform(BuildTarget.StandaloneLinux64, false);
            importer.SetCompatibleWithPlatform(BuildTarget.StandaloneOSX, false);
            importer.SetPlatformData(BuildTarget.StandaloneWindows64, "CPU", "x86_64");
            importer.SaveAndReimport();
            Debug.Log("[SteamBuild] steam_api64.dll настроен для Windows x64 и редактора.");
        }
        else
        {
            Debug.Log("[SteamBuild] steam_api64.dll уже настроен.");
        }
    }

    [MenuItem("Tools/Tiny Tennis/Steam/Build Windows x64 Release")]
    public static void BuildWindows64Release()
    {
        BuildWindows64(false);
    }

    [MenuItem("Tools/Tiny Tennis/Steam/Build Windows x64 for Local Steam Test")]
    public static void BuildWindows64LocalTest()
    {
        BuildWindows64(true);
    }

    private static void BuildWindows64(bool copyDevAppId)
    {
        int exitCode = 0;

        try
        {
            ConfigureSteamPlugin();

            if (!File.Exists(PluginAssetPath))
                throw new Exception("Не найден плагин " + PluginAssetPath);

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string buildDirectory = Path.Combine(projectRoot, BuildDirectory);
            Directory.CreateDirectory(buildDirectory);

            string exePath = Path.Combine(buildDirectory, ExecutableName);
            string[] scenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled && !string.IsNullOrEmpty(scene.path))
                .Select(scene => scene.path)
                .ToArray();

            if (scenes.Length == 0)
                throw new Exception("В EditorBuildSettings нет активных сцен для сборки.");

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception("Сборка не удалась: " + report.summary.result);

            string outputPlugin = Path.Combine(buildDirectory, "steam_api64.dll");
            string dataPlugin = Path.Combine(buildDirectory, "Tiny Tennis_Data", "Plugins", "x86_64", "steam_api64.dll");
            if (!File.Exists(outputPlugin) && !File.Exists(dataPlugin))
                throw new Exception("В сборку не попал steam_api64.dll");

            string buildAppId = Path.Combine(buildDirectory, SteamAppIdFile);
            if (copyDevAppId)
            {
                string sourceAppId = Path.Combine(projectRoot, SteamAppIdFile);
                if (File.Exists(sourceAppId))
                {
                    File.Copy(sourceAppId, buildAppId, true);
                    Debug.Log("[SteamBuild] steam_appid.txt скопирован в сборку для локального теста.");
                }
                else
                {
                    Debug.LogWarning("[SteamBuild] " + SteamAppIdFile +
                                     " не найден в корне проекта. Сборка создана без него.");
                }
            }
            else if (File.Exists(buildAppId))
            {
                File.Delete(buildAppId);
                Debug.Log("[SteamBuild] Из релизной сборки удалён steam_appid.txt.");
            }

            foreach (string debugDirectory in Directory.GetDirectories(
                         buildDirectory, "*_BurstDebugInformation_DoNotShip", SearchOption.TopDirectoryOnly))
            {
                Directory.Delete(debugDirectory, true);
                Debug.Log("[SteamBuild] Удалена техническая папка " + Path.GetFileName(debugDirectory));
            }

            Debug.Log("[SteamBuild] Готово: " + exePath +
                      " (" + report.summary.totalSize + " байт)");
        }
        catch (Exception e)
        {
            exitCode = 1;
            Debug.LogError("[SteamBuild] " + e);
        }

        if (Application.isBatchMode)
            EditorApplication.Exit(exitCode);
    }
}
