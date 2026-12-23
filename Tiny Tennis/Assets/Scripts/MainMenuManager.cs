using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Навигация по меню + запуск матча.
///
/// Дерево панелей (все — дочерние объекты Canvas'а MainMenu):
///   MainMenuRoot → StartGamePanel → SingleplayerPanel → StoryPanel
///                                                   → TournamentPanelSP / VersusPanelSP
///                                → MultiplayerPanel  → TournamentPanelMP / VersusPanelMP
///   DifficultyPanel   (уровень сложности — для всех режимов, кроме Story)
///   CharacterSelectPanel (общий экран выбора персонажа)
///   SettingsPanel → ControlsSettingsPanel, PlaceholderPanel
///
/// В каждый момент активна ровно одна панель, «Назад» ходит по стеку.
/// </summary>
public class MainMenuManager : MonoBehaviour
{
    public static MainMenuManager Instance { get; private set; }

    [Header("Корни")]
    [Tooltip("Canvas всего меню — скрывается на время матча")]
    [SerializeField] private GameObject menuRoot;
    [Tooltip("HUD, который показывается только в матче")]
    [SerializeField] private GameObject hudRoot;

    [Header("Панели меню")]
    [SerializeField] private GameObject rootPanel;
    [SerializeField] private GameObject startGamePanel;
    [SerializeField] private GameObject singleplayerPanel;
    [SerializeField] private GameObject multiplayerPanel;
    [SerializeField] private GameObject storyPanel;
    [SerializeField] private GameObject tournamentPanelSP;
    [SerializeField] private GameObject versusPanelSP;
    [SerializeField] private GameObject tournamentPanelMP;
    [SerializeField] private GameObject versusPanelMP;
    [SerializeField] private GameObject difficultyPanel;
    [SerializeField] private GameObject storyLevelPanel;
    [SerializeField] private GameObject characterSelectPanel;
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private GameObject controlsSettingsPanel;
    [SerializeField] private GameObject placeholderPanel;

    [Header("Компоненты")]
    [SerializeField] private CharacterSelectScreen characterSelect;
    [SerializeField] private PauseMenu pauseMenu;
    [SerializeField] private Text placeholderText;
    [SerializeField] private ControlsBindingUI controlsBindingUI;

    private readonly Stack<GameObject> history = new Stack<GameObject>();
    private GameObject currentPanel;

    private GameMode pendingMode = GameMode.SingleplayerVersus;
    private Difficulty pendingDifficulty = Difficulty.Medium;
    private CharacterSkin pendingSkin;
    private CharacterSkin pendingOpponent;
    private bool pauseSettings;

    public bool InMatch { get; private set; }
    public Difficulty PendingDifficulty => pendingDifficulty;
    public GameMode PendingMode => pendingMode;
    public CharacterSkin PendingOpponent => pendingOpponent;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    private void Start()
    {
        if (menuRoot != null) menuRoot.SetActive(true);
        if (hudRoot != null) hudRoot.SetActive(false);

        ShowOnly(rootPanel);
    }

    private void Update()
    {
        // Пока игрок выбирает новую клавишу, Esc только отменяет захват.
        if (controlsBindingUI != null && controlsBindingUI.IsCapturing)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) controlsBindingUI.CancelCapture();
            return;
        }

        // Пока идёт вступительный текст или затемнение истории, меню не реагирует на Esc.
        if (StoryTransitionManager.Instance != null && StoryTransitionManager.Instance.IsBusy) return;

        // Пока идёт вступление соперника, Esc не должен открывать паузу.
        if (MatchIntroManager.Instance != null && MatchIntroManager.Instance.IsShowing) return;

        if (!Input.GetKeyDown(KeyCode.Escape)) return;

        // Настройки, открытые из паузы: Esc = назад в паузу
        if (pauseSettings)
        {
            GoBack();
            return;
        }

        if (InMatch)
        {
            if (pauseMenu == null)
            {
                ReturnToMenu();
                return;
            }

            if (pauseMenu.IsOpen) pauseMenu.Close();
            else pauseMenu.Open();

            return;
        }

        // В выборе персонажа для одиночного «Противостояния» Esc сначала
        // отменяет текущий выбор, а не выходит из экрана сразу.
        if (characterSelectPanel != null && currentPanel == characterSelectPanel &&
            characterSelect != null && characterSelect.HandleEscape())
            return;

        GoBack();
    }

    // ======================= навигация вперёд =======================

    public void OpenStartGame() => PushAndShow(startGamePanel);
    public void OpenSingleplayer() => PushAndShow(singleplayerPanel);
    public void OpenMultiplayer() => PushAndShow(multiplayerPanel);
    public void OpenStory() => PushAndShow(storyPanel);
    public void OpenSettings() => PushAndShow(settingsPanel);
    public void OpenControlsSettings() => PushAndShow(controlsSettingsPanel);

    public void OpenTournamentSP() => PushAndShow(tournamentPanelSP);
    public void OpenVersusSP() => PushAndShow(versusPanelSP);
    public void OpenTournamentMP() => PushAndShow(tournamentPanelMP);
    public void OpenVersusMP() => PushAndShow(versusPanelMP);

    /// <summary>Story → New Game: новая история с первого уровня, без выбора сложности.</summary>
    public void OpenNewGame()
    {
        StoryManager story = StoryManager.Instance;
        if (story == null) return;

        CharacterSkin player = story.StoryPlayer;
        if (player == null)
        {
            Debug.LogWarning("[MainMenu] Не назначен персонаж истории");
            return;
        }

        story.ResetProgress();
        story.PrepareStory(player, 0);
        story.StartLevel(0, true);
    }

    /// <summary>Story → Select Level: список уровней.</summary>
    public void OpenSelectLevel()
    {
        if (storyLevelPanel == null)
        {
            OpenPlaceholder("story_todo");
            return;
        }

        PushAndShow(storyLevelPanel);
    }

    /// <summary>Выбор уровня истории (кнопки панели).</summary>
    public void ChooseStoryLevel(int level)
    {
        StoryManager story = StoryManager.Instance;
        if (story == null) return;

        if (!story.Active)
        {
            CharacterSkin player = story.StoryPlayer;
            if (player == null)
            {
                Debug.LogWarning("[MainMenu] Не назначен персонаж истории");
                return;
            }

            story.PrepareStory(player, level);
        }

        story.StartLevel(level);
    }

    public void ChooseStoryLevel1() => ChooseStoryLevel(0);
    public void ChooseStoryLevel2() => ChooseStoryLevel(1);
    public void ChooseStoryLevel3() => ChooseStoryLevel(2);
    public void ChooseStoryLevel4() => ChooseStoryLevel(3);
    public void ChooseStoryLevel5() => ChooseStoryLevel(4);
    public void ChooseStoryLevel6() => ChooseStoryLevel(5);
    public void ChooseStoryLevel7() => ChooseStoryLevel(6);
    public void ChooseStoryLevel8() => ChooseStoryLevel(7);
    public void ChooseStoryLevel9() => ChooseStoryLevel(8);

    /// <summary>Запуск матча истории (меню скрывается, HUD показывается).</summary>
    public void StartStoryMatch(CharacterSkin player, CharacterSkin opponent, Difficulty difficulty)
    {
        InMatch = true;
        history.Clear();

        if (pauseMenu != null) pauseMenu.Close();
        Time.timeScale = 1f;

        if (menuRoot != null) menuRoot.SetActive(false);
        if (hudRoot != null) hudRoot.SetActive(true);

        if (GameManager.Instance == null)
        {
            Debug.LogError("[MainMenu] GameManager не найден на сцене");
            return;
        }

        GameManager.Instance.MatchFlowHandler = HandleStoryMatchEnd;
        GameManager.Instance.StartMatch(player, opponent, difficulty, GameMode.Story);
    }

    private void HandleStoryMatchEnd(bool playerWon)
    {
        if (StoryManager.Instance != null) StoryManager.Instance.HandleMatchEnd(playerWon);
        else ReturnToMenu();
    }

    public void OpenPlaceholder(string key)
    {
        if (placeholderText != null) placeholderText.text = LanguageManager.Upper(LanguageManager.Get(key));
        PushAndShow(placeholderPanel);
    }

    // ============ выбор персонажа ============

    public void OpenCharacterSelect(int modeIndex)
    {
        if (characterSelect == null || characterSelectPanel == null)
        {
            Debug.LogWarning("[MainMenu] Экран выбора персонажа не назначен");
            return;
        }

        pendingMode = (GameMode)modeIndex;
        pendingOpponent = null;
        characterSelect.Open((GameMode)modeIndex);
        PushAndShow(characterSelectPanel);
    }

    public void OpenCharacterSelectSPTournament() => OpenCharacterSelect((int)GameMode.SingleplayerTournament);
    public void OpenCharacterSelectSPVersus() => OpenCharacterSelect((int)GameMode.SingleplayerVersus);
    public void OpenCharacterSelectMPTournament() => OpenCharacterSelect((int)GameMode.MultiplayerTournament);
    public void OpenCharacterSelectMPVersus() => OpenCharacterSelect((int)GameMode.MultiplayerVersus);

    /// <summary>Вызывается экраном выбора персонажа → дальше выбор сложности.</summary>
    public void OnCharacterChosen(GameMode mode, CharacterSkin skin)
    {
        if (skin == null)
        {
            Debug.LogWarning("[MainMenu] Персонаж не выбран");
            return;
        }

        pendingMode = mode;
        pendingSkin = skin;
        pendingOpponent = null;

        OpenDifficultyPanel();
    }

    /// <summary>В одиночном «Противостоянии» игрок и компьютер выбираются вручную.</summary>
    public void OnVersusCharactersChosen(CharacterSkin playerSkin, CharacterSkin opponentSkin)
    {
        if (playerSkin == null || opponentSkin == null)
        {
            Debug.LogWarning("[MainMenu] Не выбраны оба персонажа для Противостояния");
            return;
        }

        if (playerSkin == opponentSkin)
        {
            Debug.LogWarning("[MainMenu] Нельзя выбрать двух одинаковых персонажей");
            return;
        }

        pendingMode = GameMode.SingleplayerVersus;
        pendingSkin = playerSkin;
        pendingOpponent = opponentSkin;

        OpenDifficultyPanel();
    }

    private void OpenDifficultyPanel()
    {
        if (difficultyPanel == null)
        {
            Debug.LogWarning("[MainMenu] Панель сложности не назначена — начинаю со средней");
            ChooseDifficulty((int)Difficulty.Medium);
            return;
        }

        PushAndShow(difficultyPanel);
    }

    // ============ выбор сложности ============

    /// <summary>Кнопки панели сложности вызывают этот метод.</summary>
    public void ChooseDifficulty(int index)
    {
        pendingDifficulty = (Difficulty)Mathf.Clamp(index, 0, 4);
        Debug.Log($"[MainMenu] Сложность: {pendingDifficulty}");

        switch (pendingMode)
        {
            case GameMode.SingleplayerTournament:
                StartMatch(pendingSkin);
                break;

            case GameMode.SingleplayerVersus:
                StartMatch(pendingSkin, pendingOpponent);
                break;

            case GameMode.MultiplayerTournament:
            case GameMode.MultiplayerVersus:
                // Мультиплеер ещё не сделан — честно говорим об этом
                OpenPlaceholder("multiplayer_todo");
                break;
        }
    }

    public void ChooseDifficultyBeginner() => ChooseDifficulty((int)Difficulty.Beginner);
    public void ChooseDifficultyEasy() => ChooseDifficulty((int)Difficulty.Easy);
    public void ChooseDifficultyMedium() => ChooseDifficulty((int)Difficulty.Medium);
    public void ChooseDifficultyHard() => ChooseDifficulty((int)Difficulty.Hard);
    public void ChooseDifficultyExtraHard() => ChooseDifficulty((int)Difficulty.ExtraHard);

    // ======================= матч =======================

    private void StartMatch(CharacterSkin playerSkin, CharacterSkin opponentSkin = null)
    {
        CharacterSkin botSkin = opponentSkin != null ? opponentSkin : PickOpponent(playerSkin);

        InMatch = true;
        history.Clear();

        if (pauseMenu != null) pauseMenu.Close();
        Time.timeScale = 1f;

        if (menuRoot != null) menuRoot.SetActive(false);
        if (hudRoot != null) hudRoot.SetActive(true);

        if (GameManager.Instance != null)
        {
            GameManager.Instance.MatchFlowHandler = null;
            GameManager.Instance.StartMatch(playerSkin, botSkin, pendingDifficulty, pendingMode);
        }
        else
            Debug.LogError("[MainMenu] GameManager не найден на сцене");
    }

    /// <summary>Соперник — случайный персонаж, отличный от выбранного.</summary>
    private CharacterSkin PickOpponent(CharacterSkin playerSkin)
    {
        CharacterSkin[] all = characterSelect != null ? characterSelect.AvailableSkins : null;
        if (all == null || all.Length == 0) return playerSkin;

        if (all.Length == 1) return all[0];

        for (int attempt = 0; attempt < 20; attempt++)
        {
            CharacterSkin candidate = all[Random.Range(0, all.Length)];
            if (candidate != null && candidate != playerSkin) return candidate;
        }

        return all[0];
    }

    public void ReturnToMenu()
    {
        InMatch = false;

        pauseSettings = false;
        if (pauseMenu != null) pauseMenu.Close();
        Time.timeScale = 1f;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.MatchFlowHandler = null;
            GameManager.Instance.StopMatch();
        }

        if (menuRoot != null) menuRoot.SetActive(true);
        if (hudRoot != null) hudRoot.SetActive(false);

        history.Clear();
        ShowOnly(rootPanel);
    }

    // ======================= пауза =======================

    /// <summary>Настройки из паузы: время остаётся остановленным.</summary>
    public void OpenPauseSettings()
    {
        pauseSettings = true;

        if (pauseMenu != null) pauseMenu.Hide();
        if (menuRoot != null) menuRoot.SetActive(true);

        ShowOnly(settingsPanel);
    }

    /// <summary>Из паузы — в главное меню, время возобновляется.</summary>
    public void PauseToMainMenu()
    {
        pauseSettings = false;
        if (pauseMenu != null) pauseMenu.Close();

        ReturnToMenu();
    }

    /// <summary>Перезапустить текущий матч из паузы: те же игроки, сложность и карта.</summary>
    public void RestartCurrentMatch()
    {
        if (!InMatch) return;

        GameManager game = GameManager.Instance;
        if (game == null || !game.CanRestartMatch) return;

        int theme = CourtThemeManager.Instance != null ? CourtThemeManager.Instance.CurrentThemeIndex : -1;

        pauseSettings = false;
        if (pauseMenu != null) pauseMenu.Close();
        Time.timeScale = 1f;

        if (theme >= 0 && CourtThemeManager.Instance != null)
            CourtThemeManager.Instance.SetNextTheme(theme);

        if (MatchIntroManager.Instance != null)
            MatchIntroManager.Instance.SkipNextIntro();

        if (!game.RestartMatch())
            Debug.LogWarning("[MainMenu] Не удалось перезапустить матч");
    }

    // ======================= назад / выход =======================

    public void GoBack()
    {
        // Вложенная панель управления из настроек паузы сначала возвращает
        // в сами настройки, а уже следующий «Назад» — в паузу.
        if (pauseSettings && currentPanel != controlsSettingsPanel)
        {
            pauseSettings = false;

            if (menuRoot != null) menuRoot.SetActive(false);
            if (pauseMenu != null) pauseMenu.Show();

            return;
        }

        if (characterSelectPanel != null && currentPanel == characterSelectPanel && characterSelect != null)
            characterSelect.Close();

        if (history.Count == 0)
        {
            ShowOnly(rootPanel);
            return;
        }

        ShowOnly(history.Pop());
    }

    public void ExitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
        Debug.Log("[MainMenu] Выход из игры");
    }

    // ======================= внутреннее =======================

    private void PushAndShow(GameObject next)
    {
        if (next == null)
        {
            Debug.LogWarning("[MainMenu] Целевая панель не назначена — проверь Инспектор");
            return;
        }

        if (currentPanel != null && currentPanel != next)
            history.Push(currentPanel);

        ShowOnly(next);
    }

    private void ShowOnly(GameObject panel)
    {
        SetActive(rootPanel, false);
        SetActive(startGamePanel, false);
        SetActive(singleplayerPanel, false);
        SetActive(multiplayerPanel, false);
        SetActive(storyPanel, false);
        SetActive(tournamentPanelSP, false);
        SetActive(versusPanelSP, false);
        SetActive(tournamentPanelMP, false);
        SetActive(versusPanelMP, false);
        SetActive(difficultyPanel, false);
        SetActive(storyLevelPanel, false);
        SetActive(characterSelectPanel, false);
        SetActive(settingsPanel, false);
        SetActive(controlsSettingsPanel, false);
        SetActive(placeholderPanel, false);

        if (panel != null) panel.SetActive(true);
        currentPanel = panel;
    }

    private static void SetActive(GameObject go, bool value)
    {
        if (go != null && go.activeSelf != value) go.SetActive(value);
    }
}
