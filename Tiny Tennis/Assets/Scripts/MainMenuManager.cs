using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Управляет навигацией по главному меню.
///
/// Идея:
///   - Каждое "меню" в иерархии = отдельный GameObject-панель под Canvas.
///   - В каждый момент активна ровно одна панель (остальные SetActive(false)).
///   - Для кнопки "Назад" поддерживается стек истории.
///
/// ВАЖНО: панели TournamentPanelSP / VersusPanelSP / TournamentPanelMP /
/// VersusPanelMP теперь САМИ являются экранами выбора персонажа —
/// на каждой из них висит компонент SkinSelectionScreen. Кнопки внутри
/// этих панелей — это кнопки скинов (не кнопки "Select Character").
/// </summary>
public class MainMenuManager : MonoBehaviour
{
    [Header("Корневая панель (главное меню)")]
    [SerializeField] private GameObject rootPanel;

    [Header("Панель Start Game")]
    [SerializeField] private GameObject startGamePanel;

    [Header("Панели режимов")]
    [SerializeField] private GameObject singleplayerPanel;
    [SerializeField] private GameObject multiplayerPanel;

    [Header("Подпанели Singleplayer")]
    [SerializeField] private GameObject storyPanel;
    [Tooltip("Эта панель — экран выбора скина. На ней висит SkinSelectionScreen с mode = SingleplayerTournament.")]
    [SerializeField] private GameObject tournamentPanelSP;
    [Tooltip("Эта панель — экран выбора скина. На ней висит SkinSelectionScreen с mode = SingleplayerVersus.")]
    [SerializeField] private GameObject versusPanelSP;

    [Header("Подпанели Multiplayer")]
    [Tooltip("Эта панель — экран выбора скина. На ней висит SkinSelectionScreen с mode = MultiplayerTournament.")]
    [SerializeField] private GameObject tournamentPanelMP;
    [Tooltip("Эта панель — экран выбора скина. На ней висит SkinSelectionScreen с mode = MultiplayerVersus.")]
    [SerializeField] private GameObject versusPanelMP;

    [Header("Настройки")]
    [SerializeField] private GameObject settingsPanel;

    [Header("Заглушка для листьев")]
    [Tooltip("Показывается при нажатии кнопок Story, которые пока не реализованы (New Game, Select Level).")]
    [SerializeField] private GameObject placeholderPanel;

    // Стек для кнопки "Назад"
    private readonly Stack<GameObject> history = new Stack<GameObject>();
    private GameObject currentPanel;

    private void Start()
    {
        ShowOnly(rootPanel);
    }

    // ===== Навигация вперёд (повесить на onClick соответствующих кнопок) =====

    public void OpenStartGame() => PushAndShow(startGamePanel);
    public void OpenSingleplayer() => PushAndShow(singleplayerPanel);
    public void OpenMultiplayer() => PushAndShow(multiplayerPanel);
    public void OpenStory() => PushAndShow(storyPanel);
    public void OpenTournamentSP() => PushAndShow(tournamentPanelSP);
    public void OpenVersusSP() => PushAndShow(versusPanelSP);
    public void OpenTournamentMP() => PushAndShow(tournamentPanelMP);
    public void OpenVersusMP() => PushAndShow(versusPanelMP);
    public void OpenSettings() => PushAndShow(settingsPanel);

    // Листья Story — пока ведут на заглушку
    public void OpenNewGame() => PushAndShow(placeholderPanel);
    public void OpenSelectLevel() => PushAndShow(placeholderPanel);

    // ===== Назад =====

    public void GoBack()
    {
        if (history.Count == 0)
        {
            ShowOnly(rootPanel);
            return;
        }
        ShowOnly(history.Pop());
    }

    // ===== Выход =====

    public void ExitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
        Debug.Log("[MainMenu] Выход из игры");
    }

    // ===== Внутреннее =====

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
        SetActive(settingsPanel, false);
        SetActive(placeholderPanel, false);

        if (panel != null) panel.SetActive(true);
        currentPanel = panel;
    }

    private static void SetActive(GameObject go, bool value)
    {
        if (go != null) go.SetActive(value);
    }
}