using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

/// <summary>
/// Инициализирует Steamworks и связывает локальные достижения игры со Steam.
/// При отсутствии Steam или steam_api64.dll игра продолжает работать локально.
/// </summary>
public class SteamManager : MonoBehaviour
{
    public static SteamManager Instance { get; private set; }
    public static bool IsSteamAvailable => Instance != null && Instance.IsInitialized;

    public const string SteamAppIdFileName = "steam_appid.txt";

    /// <summary>
    /// App ID из Steamworks нужен для SteamAPI_RestartAppIfNecessary.
    /// Оставьте 0, если запускаете игру через Steam-клиент или используете steam_appid.txt.
    /// </summary>
    public const uint AppId = 0;

    private const int ErrorBufferSize = 1024;

    private IntPtr userStats;
    private bool steamApiStarted;
    private bool achievementsSynced;
    private bool shutdownDone;
    private bool callbacksErrorLogged;

    public bool IsInitialized { get; private set; }
    public bool InitAttempted { get; private set; }
    public int InitResultCode { get; private set; } = -1;
    public string InitMessage { get; private set; } = string.Empty;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<SteamManager>() != null) return;

        var managerObject = new GameObject("SteamManager");
        DontDestroyOnLoad(managerObject);
        managerObject.AddComponent<SteamManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        InitializeSteam();
    }

    private void Update()
    {
        if (!IsInitialized) return;

        try
        {
            SteamNative.SteamAPI_RunCallbacks();
        }
        catch (Exception e)
        {
            if (!callbacksErrorLogged)
            {
                callbacksErrorLogged = true;
                Debug.LogWarning("[Steam] Ошибка SteamAPI_RunCallbacks: " + e.Message);
            }
        }

        if (!achievementsSynced && AchievementManager.Instance != null)
            SyncAchievements();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        ShutdownSteam();
    }

    private void OnApplicationQuit()
    {
        ShutdownSteam();
    }

    private void InitializeSteam()
    {
        if (IsInitialized || InitAttempted) return;
        InitAttempted = true;

        if (Application.platform != RuntimePlatform.WindowsEditor &&
            Application.platform != RuntimePlatform.WindowsPlayer)
        {
            InitMessage = "Интеграция Steam настроена только для Windows x64.";
            Debug.LogWarning("[Steam] " + InitMessage);
            return;
        }

        uint restartAppId = AppId != 0 ? AppId : ReadDevAppId();
        if (!Application.isEditor && restartAppId != 0)
        {
            try
            {
                if (SteamNative.SteamAPI_RestartAppIfNecessary(restartAppId))
                {
                    Debug.Log("[Steam] Игра перезапускается через Steam.");
                    Application.Quit();
                    return;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Steam] SteamAPI_RestartAppIfNecessary недоступен: " + e.Message);
            }
        }

        IntPtr errorBuffer = Marshal.AllocHGlobal(ErrorBufferSize);
        try
        {
            for (int i = 0; i < ErrorBufferSize; i++)
                Marshal.WriteByte(errorBuffer, i, 0);

            SteamNative.InitResult result = SteamNative.SteamAPI_InitFlat(errorBuffer);
            InitResultCode = (int)result;
            InitMessage = ReadUtf8(errorBuffer, ErrorBufferSize);

            if (result != SteamNative.InitResult.Ok)
            {
                if (result == SteamNative.InitResult.NoSteamClient)
                    Debug.Log("[Steam] Steam не запущен, игра продолжит работать локально. " + InitMessage);
                else
                    Debug.LogWarning($"[Steam] Steamworks не инициализирован ({result}): {InitMessage}");
                return;
            }

            steamApiStarted = true;
            userStats = SteamNative.SteamAPI_SteamUserStats_v013();
            if (userStats == IntPtr.Zero)
            {
                InitMessage = "Не удалось получить интерфейс ISteamUserStats.";
                Debug.LogWarning("[Steam] " + InitMessage);
                ShutdownSteam();
                return;
            }

            IsInitialized = true;
            InitMessage = "OK";
            Debug.Log("[Steam] Steamworks инициализирован.");
        }
        catch (DllNotFoundException)
        {
            InitMessage = "Не найден steam_api64.dll.";
            Debug.LogWarning("[Steam] " + InitMessage + " Игра продолжит работать локально.");
        }
        catch (BadImageFormatException)
        {
            InitMessage = "steam_api64.dll не подходит по разрядности (нужна 64-битная сборка).";
            Debug.LogWarning("[Steam] " + InitMessage);
        }
        catch (EntryPointNotFoundException)
        {
            InitMessage = "В steam_api64.dll не найдена нужная функция.";
            Debug.LogWarning("[Steam] " + InitMessage);
        }
        catch (Exception e)
        {
            InitMessage = e.Message;
            Debug.LogWarning("[Steam] Ошибка инициализации Steamworks: " + e);
        }
        finally
        {
            if (errorBuffer != IntPtr.Zero) Marshal.FreeHGlobal(errorBuffer);
        }
    }

    /// <summary>Отправляет достижение в Steam и сохраняет статистику.</summary>
    public bool UnlockAchievement(string id)
    {
        if (!IsInitialized || userStats == IntPtr.Zero || string.IsNullOrEmpty(id))
            return false;

        if (!TrySetAchievement(id)) return false;
        return StoreStats();
    }

    private void SyncAchievements()
    {
        AchievementManager local = AchievementManager.Instance;
        if (local == null || userStats == IntPtr.Zero) return;

        int pushed = 0;

        foreach (string id in AchievementManager.AllIds)
        {
            if (!local.IsUnlocked(id)) continue;

            if (TrySetAchievement(id)) pushed++;
        }

        if (pushed > 0) StoreStats();

        foreach (string id in AchievementManager.AllIds)
        {
            bool steamUnlocked;
            if (!SteamNative.SteamAPI_ISteamUserStats_GetAchievement(userStats, id, out steamUnlocked))
                continue;

            if (steamUnlocked)
                local.ImportUnlockedFromSteam(id);
        }

        achievementsSynced = true;
        if (pushed > 0)
            Debug.Log($"[Steam] Локальные достижения отправлены в Steam: {pushed}.");
    }

    private bool TrySetAchievement(string id)
    {
        try
        {
            bool ok = SteamNative.SteamAPI_ISteamUserStats_SetAchievement(userStats, id);
            if (!ok)
                Debug.LogWarning("[Steam] Steam не принял достижение: " + id);
            return ok;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Steam] Ошибка отправки достижения '" + id + "': " + e.Message);
            return false;
        }
    }

    private bool StoreStats()
    {
        try
        {
            bool ok = SteamNative.SteamAPI_ISteamUserStats_StoreStats(userStats);
            if (!ok)
                Debug.LogWarning("[Steam] Не удалось сохранить статистику Steam.");
            return ok;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Steam] Ошибка StoreStats: " + e.Message);
            return false;
        }
    }

    private void ShutdownSteam()
    {
        if (!steamApiStarted || shutdownDone) return;

        shutdownDone = true;
        steamApiStarted = false;
        IsInitialized = false;
        userStats = IntPtr.Zero;

        try
        {
            SteamNative.SteamAPI_Shutdown();
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Steam] Ошибка завершения Steamworks: " + e.Message);
        }
    }

    /// <summary>
    /// Необязательный App ID из steam_appid.txt рядом с исполняемым файлом
    /// или в корне проекта (для запуска из редактора).
    /// </summary>
    private static uint ReadDevAppId()
    {
        string gameDirectory = Path.GetDirectoryName(Application.dataPath);
        string[] candidates =
        {
            Path.Combine(Directory.GetCurrentDirectory(), SteamAppIdFileName),
            string.IsNullOrEmpty(gameDirectory)
                ? string.Empty
                : Path.Combine(gameDirectory, SteamAppIdFileName)
        };

        foreach (string path in candidates)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) continue;

            try
            {
                string text = File.ReadAllText(path).Trim().TrimStart('\uFEFF');
                if (uint.TryParse(text, out uint appId) && appId != 0)
                    return appId;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Steam] Не удалось прочитать steam_appid.txt: " + e.Message);
            }
        }

        return 0;
    }

    private static string ReadUtf8(IntPtr buffer, int capacity)
    {
        int length = 0;
        while (length < capacity && Marshal.ReadByte(buffer, length) != 0)
            length++;

        if (length == 0) return string.Empty;

        var bytes = new byte[length];
        Marshal.Copy(buffer, bytes, 0, length);
        return Encoding.UTF8.GetString(bytes);
    }
}
