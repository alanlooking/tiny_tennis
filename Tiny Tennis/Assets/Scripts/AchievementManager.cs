using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Достижения игры. Пока хранятся в PlayerPrefs; идентификаторы готовы
/// для будущей привязки к Steam.
/// </summary>
public class AchievementManager : MonoBehaviour
{
    public static AchievementManager Instance { get; private set; }

    public const string StartStoryId = "start_story";
    public const string Hits100Id = "hits_100";
    public const string Hits1000Id = "hits_1000";
    public const string Hits10000Id = "hits_10000";
    public const string DefeatAlanFinalId = "defeat_alan_final";
    public const string StoryGoodEndingId = "story_good_ending";
    public const string StoryBadEndingId = "story_bad_ending";
    public const string TournamentEasyId = "tournament_easy";
    public const string TournamentMediumId = "tournament_medium";
    public const string TournamentHardId = "tournament_hard";
    public const string TournamentExtraHardId = "tournament_extra_hard";

    /// <summary>Стабильный порядок идентификаторов для будущего Steam-слоя.</summary>
    public static readonly string[] AllIds =
    {
        StartStoryId,
        Hits100Id,
        Hits1000Id,
        Hits10000Id,
        DefeatAlanFinalId,
        StoryGoodEndingId,
        StoryBadEndingId,
        TournamentEasyId,
        TournamentMediumId,
        TournamentHardId,
        TournamentExtraHardId
    };

    private const string LocalizationPrefix = "achievement_";
    private const string UnlockPrefsPrefix = "Achievement_";
    public const string PlayerHitCountPrefsKey = "Achievement_PlayerHits";

    public event Action<string> AchievementUnlocked;

    private Ball ball;
    private GameManager gameManager;
    private readonly Queue<string> notificationQueue = new Queue<string>();

    public int PendingNotificationCount => notificationQueue.Count;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<AchievementManager>() != null) return;
        new GameObject("AchievementManager").AddComponent<AchievementManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void Start()
    {
        ball = FindFirstObjectByType<Ball>();
        if (ball != null)
        {
            ball.OnPlayerHit += HandlePlayerHit;
        }
        else
        {
            Debug.LogWarning("[Achievement] Мяч не найден — подсчёт ударов недоступен");
        }

        gameManager = GameManager.Instance;
        if (gameManager == null) gameManager = FindFirstObjectByType<GameManager>();
        if (gameManager != null)
            gameManager.MatchFinished += HandleMatchFinished;
        else
            Debug.LogWarning("[Achievement] GameManager не найден — турнирные достижения недоступны");

        CheckHitMilestones();
    }

    private void OnDestroy()
    {
        if (ball != null) ball.OnPlayerHit -= HandlePlayerHit;
        if (gameManager != null) gameManager.MatchFinished -= HandleMatchFinished;
        if (Instance == this) Instance = null;
    }

    private void OnApplicationQuit()
    {
        PlayerPrefs.Save();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) PlayerPrefs.Save();
    }

    public int PlayerHits => PlayerPrefs.GetInt(PlayerHitCountPrefsKey, 0);

    public bool IsUnlocked(string id)
    {
        return !string.IsNullOrEmpty(id) && PlayerPrefs.GetInt(GetUnlockPrefsKey(id), 0) != 0;
    }

    public bool Unlock(string id)
    {
        if (string.IsNullOrEmpty(id) || IsUnlocked(id)) return false;

        PlayerPrefs.SetInt(GetUnlockPrefsKey(id), 1);
        PlayerPrefs.Save();
        notificationQueue.Enqueue(id);
        AchievementUnlocked?.Invoke(id);
        if (SteamManager.Instance != null)
            SteamManager.Instance.UnlockAchievement(id);
        Debug.Log("[Achievement] Получено: " + id);
        return true;
    }

    /// <summary>
    /// Переносит достижение из Steam в локальное состояние без уведомления
    /// и без повторной отправки в Steam.
    /// </summary>
    public void ImportUnlockedFromSteam(string id)
    {
        if (string.IsNullOrEmpty(id) || IsUnlocked(id)) return;

        PlayerPrefs.SetInt(GetUnlockPrefsKey(id), 1);
        PlayerPrefs.Save();
        Debug.Log("[Achievement] Импортировано из Steam: " + id);
    }

    public static string GetUnlockPrefsKey(string id)
    {
        return UnlockPrefsPrefix + id;
    }

    public static string GetLocalizationKey(string id)
    {
        return LocalizationPrefix + id;
    }

    /// <summary>Забрать следующее достижение для всплывающего уведомления.</summary>
    public bool TryDequeueNotification(out string id)
    {
        if (notificationQueue.Count > 0)
        {
            id = notificationQueue.Dequeue();
            return true;
        }

        id = null;
        return false;
    }

    private void HandlePlayerHit(HitType hitType)
    {
        int hits = PlayerHits + 1;
        PlayerPrefs.SetInt(PlayerHitCountPrefsKey, hits);

        bool unlocked = false;
        if (hits >= 100) unlocked |= Unlock(Hits100Id);
        if (hits >= 1000) unlocked |= Unlock(Hits1000Id);
        if (hits >= 10000) unlocked |= Unlock(Hits10000Id);

        // Если достижение не открылось, сохраняем счётчик не каждый удар,
        // а пачками. PlayerPrefs всё равно записывается при выходе из игры.
        if (!unlocked && hits % 50 == 0) PlayerPrefs.Save();
    }

    private void CheckHitMilestones()
    {
        int hits = PlayerHits;
        if (hits >= 100) Unlock(Hits100Id);
        if (hits >= 1000) Unlock(Hits1000Id);
        if (hits >= 10000) Unlock(Hits10000Id);
    }

    private void HandleMatchFinished(bool playerWon)
    {
        // Сохраняем накопленные удары даже без нового достижения.
        PlayerPrefs.Save();

        if (!playerWon || gameManager == null) return;
        if (gameManager.MatchFlowHandler != null) return; // Это сюжетный матч.

        MainMenuManager menu = MainMenuManager.Instance;
        if (menu == null || menu.PendingMode != GameMode.SingleplayerTournament) return;

        switch (gameManager.MatchDifficulty)
        {
            case Difficulty.Easy:
                Unlock(TournamentEasyId);
                break;
            case Difficulty.Medium:
                Unlock(TournamentMediumId);
                break;
            case Difficulty.Hard:
                Unlock(TournamentHardId);
                break;
            case Difficulty.ExtraHard:
                Unlock(TournamentExtraHardId);
                break;
        }
    }
}
