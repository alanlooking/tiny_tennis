using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Режим истории: 9 уровней подряд.
///   Уровень 0 и 8 — всегда Алан.
///   Уровни 1..7 — семь соперников, которые перемешиваются в каждой новой игре
///   без повторов.
/// Сложность выбирается один раз в начале истории и держится до новой игры.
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
    public Difficulty Difficulty { get; private set; } = Difficulty.Medium;
    public CharacterSkin PlayerSkin { get; private set; }

    /// <summary>Персонаж истории (Паша).</summary>
    public CharacterSkin StoryPlayer => storyPlayer;

    /// <summary>С какого уровня стартовать после выбора персонажа и сложности.</summary>
    public int PendingStartLevel { get; set; }

    /// <summary>Показывать вступление перед следующим запуском уровня (только новая игра).</summary>
    public bool PendingStoryPrologue { get; set; }

    private const string PrefsKey = "Story_MaxUnlockedLevel";

    private readonly int[] order = new int[LevelCount];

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
    }

    /// <summary>Готовит прохождение: фиксирует персонажа и сложность, перемешивает уровни 1..7.</summary>
    public void PrepareStory(CharacterSkin player, Difficulty difficulty, int startLevel)
    {
        Active = true;
        PlayerSkin = player;
        Difficulty = difficulty;
        CurrentLevel = Mathf.Clamp(startLevel, 0, LevelCount - 1);
        PendingStartLevel = 0;

        BuildOrder();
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

        if (transition != null)
        {
            System.Action beginMatch = () => targetMenu.StartStoryMatch(player, opponent, difficulty);
            bool started = withPrologue && transition.PlayStoryPrologue(beginMatch);
            if (!started) started = transition.PlayLevelTransition(beginMatch);
            if (!started)
                Debug.LogWarning("[Story] Переход уже выполняется — запуск уровня пропущен");
            return;
        }

        targetMenu.StartStoryMatch(player, opponent, difficulty);
    }

    /// <summary>Матч закончился: победа — следующий уровень, поражение — в меню.</summary>
    public void HandleMatchEnd(bool playerWon)
    {
        if (!playerWon)
        {
            Debug.Log($"[Story] Поражение на уровне {CurrentLevel} — прогресс сохранён");
            if (menu != null) menu.ReturnToMenu();
            return;
        }

        UnlockLevel(CurrentLevel + 1);

        if (CurrentLevel + 1 < LevelCount)
        {
            StartLevel(CurrentLevel + 1);
            return;
        }

        Active = false;
        Debug.Log("[Story] История пройдена");
        if (menu != null) menu.ReturnToMenu();
    }

    public void Abort()
    {
        Active = false;
    }
}
