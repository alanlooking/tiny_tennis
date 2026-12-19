using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Режим истории: 9 уровней подряд.
///   Уровень 0 и 8 — всегда Алан.
///   Уровни 1..7 — семь соперников, которые перемешиваются в каждой новой игре
///   без повторов.
/// Сложность задаётся уровнем: 0 — Hard, 8 — Medium, 1..7 — Easy.
/// Первый уровень всегда ведёт на второй. После девятого показывается финальный текст.
/// Карты фиксируются на одну историю и перемешиваются при начале новой игры.
/// </summary>
public class StoryManager : MonoBehaviour
{
    public const int LevelCount = 9;

    public static StoryManager Instance { get; private set; }

    [Tooltip("Соперники в эталонном порядке: 0 — Алан, 1..7 — перемешиваемые, 8 — Алан")]
    [SerializeField] private CharacterSkin[] opponents = new CharacterSkin[LevelCount];

    [Tooltip("Персонаж игрока в истории — выбирать нельзя, всегда один")]
    [SerializeField] private CharacterSkin storyPlayer;

    [SerializeField] private MainMenuManager menu;

    public bool Active { get; private set; }
    public int CurrentLevel { get; private set; }
    public Difficulty Difficulty { get; private set; } = Difficulty.Hard;
    public CharacterSkin PlayerSkin { get; private set; }

    /// <summary>Персонаж истории (Паша).</summary>
    public CharacterSkin StoryPlayer => storyPlayer;

    private const string PrefsKey = "Story_MaxUnlockedLevel";

    private readonly int[] order = new int[LevelCount];
    private readonly int[] themeOrder = new int[LevelCount];

    /// <summary>Самый дальний открытый уровень (0..8). Хранится между запусками.</summary>
    public int MaxUnlockedLevel { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        MaxUnlockedLevel = Mathf.Clamp(PlayerPrefs.GetInt(PrefsKey, 0), 0, LevelCount - 1);

        for (int i = 0; i < order.Length; i++) order[i] = i;
        for (int i = 0; i < themeOrder.Length; i++) themeOrder[i] = 0;
    }

    /// <summary>Сложность уровня: 1-й — тяжёлая, 9-й — средняя, 2–8 — лёгкая.</summary>
    public static Difficulty GetDifficultyForLevel(int level)
    {
        level = Mathf.Clamp(level, 0, LevelCount - 1);
        if (level == 0) return Difficulty.Hard;
        if (level == LevelCount - 1) return Difficulty.Medium;
        return Difficulty.Easy;
    }

    /// <summary>Готовит прохождение: фиксирует персонажа, перемешивает уровни 1..7.</summary>
    public void PrepareStory(CharacterSkin player, int startLevel)
    {
        Active = true;
        PlayerSkin = player;
        CurrentLevel = Mathf.Clamp(startLevel, 0, LevelCount - 1);
        Difficulty = GetDifficultyForLevel(CurrentLevel);

        BuildOrder();
        if (AchievementManager.Instance != null)
            AchievementManager.Instance.Unlock(AchievementManager.StartStoryId);
    }

    /// <summary>Сбросить открытые уровни истории — новая игра снова начинается с первого.</summary>
    public void ResetProgress()
    {
        MaxUnlockedLevel = 0;
        PlayerPrefs.SetInt(PrefsKey, 0);
        PlayerPrefs.Save();
        Debug.Log("[Story] Прогресс истории сброшен");
    }

    /// <summary>Перемешивает семь средних соперников без повторов.</summary>
    private void BuildOrder()
    {
        // 0 и 8 — фиксированные Аланы (индексы 0 и 8 в массиве opponents)
        order[0] = 0;
        order[LevelCount - 1] = LevelCount - 1;

        var middle = new List<int>();
        for (int i = 1; i < LevelCount - 1; i++) middle.Add(i);

        for (int i = 0; i < middle.Count; i++)
        {
            int j = Random.Range(i, middle.Count);
            (middle[i], middle[j]) = (middle[j], middle[i]);
        }

        for (int i = 0; i < middle.Count; i++) order[1 + i] = middle[i];

        Debug.Log("[Story] Порядок уровней: " + string.Join(", ", order));
        BuildCourtOrder();
    }

    /// <summary>Перемешивает карты на новую историю: все темы по разу и ещё одна для финала.</summary>
    private void BuildCourtOrder()
    {
        int themeCount = CourtThemeManager.Instance != null ? CourtThemeManager.Instance.ThemeCount : 8;
        if (themeCount <= 0) themeCount = 8;

        var themes = new List<int>(themeCount);
        for (int i = 0; i < themeCount; i++) themes.Add(i);

        for (int i = 0; i < themes.Count; i++)
        {
            int j = Random.Range(i, themes.Count);
            (themes[i], themes[j]) = (themes[j], themes[i]);
        }

        for (int level = 0; level < LevelCount; level++)
        {
            if (level < themes.Count)
            {
                themeOrder[level] = themes[level];
                continue;
            }

            int pick = themes[0];
            if (themeCount > 1)
            {
                do
                {
                    pick = Random.Range(0, themeCount);
                } while (pick == themeOrder[level - 1]);
            }

            themeOrder[level] = pick;
        }

        Debug.Log("[Story] Порядок карт: " + string.Join(", ", themeOrder));
    }

    /// <summary>Индекс карты (темы) для уровня истории.</summary>
    public int GetThemeForLevel(int level)
    {
        level = Mathf.Clamp(level, 0, LevelCount - 1);
        return themeOrder[level];
    }

    /// <summary>Уровень открыт? Выбирать можно только пройденные и следующий за ними.</summary>
    public bool IsLevelUnlocked(int level)
    {
        return level >= 0 && level <= MaxUnlockedLevel;
    }

    /// <summary>Открыть уровень (после победы на предыдущем).</summary>
    public void UnlockLevel(int level)
    {
        level = Mathf.Clamp(level, 0, LevelCount - 1);
        if (level <= MaxUnlockedLevel) return;

        MaxUnlockedLevel = level;
        PlayerPrefs.SetInt(PrefsKey, MaxUnlockedLevel);
        PlayerPrefs.Save();

        Debug.Log($"[Story] Открыт уровень {MaxUnlockedLevel}");
    }

    public CharacterSkin GetOpponent(int level)
    {
        if (opponents == null || opponents.Length == 0) return null;

        level = Mathf.Clamp(level, 0, LevelCount - 1);
        int index = Mathf.Clamp(order[level], 0, opponents.Length - 1);
        return opponents[index];
    }

    /// <summary>Запускает матч указанного уровня.</summary>
    public void StartLevel(int level, bool withPrologue = false)
    {
        // Выше открытого уровня не пускаем
        CurrentLevel = Mathf.Clamp(level, 0, Mathf.Max(0, MaxUnlockedLevel));
        Difficulty = GetDifficultyForLevel(CurrentLevel);
        CharacterSkin opponent = GetOpponent(CurrentLevel);

        Debug.Log($"[Story] Уровень {CurrentLevel} против {opponent?.displayName}");

        if (menu == null)
        {
            Debug.LogError("[Story] MainMenuManager не назначен");
            return;
        }

        MainMenuManager targetMenu = menu;
        CharacterSkin player = PlayerSkin;
        Difficulty difficulty = Difficulty;
        StoryTransitionManager transition = StoryTransitionManager.Instance;
        int themeIndex = GetThemeForLevel(CurrentLevel);

        System.Action beginMatch = () =>
        {
            if (CourtThemeManager.Instance != null)
                CourtThemeManager.Instance.SetNextTheme(themeIndex);
            targetMenu.StartStoryMatch(player, opponent, difficulty);
        };

        StoryTextKind textKind = StoryTextKind.None;
        if (withPrologue)
            textKind = StoryTextKind.Prologue;
        else if (CurrentLevel == 1)
            textKind = StoryTextKind.BeforeLevel2;
        else if (CurrentLevel == LevelCount - 1)
            textKind = StoryTextKind.BeforeLevel9;

        if (transition != null)
        {
            bool started = false;
            if (textKind != StoryTextKind.None)
                started = transition.PlayStoryText(textKind, beginMatch);
            if (!started) started = transition.PlayLevelTransition(beginMatch);
            if (!started)
                Debug.LogWarning("[Story] Переход уже выполняется — запуск уровня пропущен");
            return;
        }

        beginMatch();
    }

    /// <summary>Матч закончился: победа — следующий уровень, поражение — в меню (кроме первого). На 9-м уровне — завершение истории.</summary>
    public void HandleMatchEnd(bool playerWon)
    {
        if (CurrentLevel >= LevelCount - 1)
        {
            CompleteStory(playerWon);
            return;
        }

        bool canAdvance = playerWon || CurrentLevel == 0;
        if (!canAdvance)
        {
            Debug.Log($"[Story] Поражение на уровне {CurrentLevel} — прогресс сохранён");
            if (menu != null) menu.ReturnToMenu();
            return;
        }

        if (!playerWon)
            Debug.Log("[Story] Первый уровень засчитан независимо от результата");

        int nextLevel = CurrentLevel + 1;
        UnlockLevel(nextLevel);
        StartLevel(nextLevel);
    }

    private void CompleteStory(bool goodEnding)
    {
        AchievementManager achievements = AchievementManager.Instance;
        if (achievements != null)
        {
            if (goodEnding)
            {
                achievements.Unlock(AchievementManager.DefeatAlanFinalId);
                achievements.Unlock(AchievementManager.StoryGoodEndingId);
            }
            else
            {
                achievements.Unlock(AchievementManager.StoryBadEndingId);
            }
        }

        // После любой концовки история начинается заново с первого уровня.
        ResetProgress();
        Active = false;

        if (goodEnding)
        {
            Debug.Log("[Story] История пройдена (хорошая концовка)");
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlayFinalStoryApplause();
            ShowEnding();
        }
        else
        {
            Debug.Log("[Story] История пройдена (плохая концовка)");
            if (menu != null) menu.ReturnToMenu();
        }
    }

    private void ShowEnding()
    {
        MainMenuManager targetMenu = menu;
        StoryTransitionManager transition = StoryTransitionManager.Instance;

        if (transition != null)
        {
            System.Action returnToMenu = () =>
            {
                if (targetMenu != null) targetMenu.ReturnToMenu();
            };

            if (transition.PlayStoryText(StoryTextKind.Ending, returnToMenu)) return;
        }

        if (targetMenu != null) targetMenu.ReturnToMenu();
    }

    public void Abort()
    {
        Active = false;
    }
}
