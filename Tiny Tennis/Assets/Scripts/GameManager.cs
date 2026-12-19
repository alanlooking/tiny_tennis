using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Матч: очки, подача, старт/финиш. Один сет до 11 очков — победа в матче.
/// Скины применяются здесь же: игрок получает North-клипы, соперник — South.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    // Матч начался? До выбора персонажа — false
    public bool MatchStarted { get; private set; }

    /// <summary>Номер матча с момента запуска. Увеличивается при каждом старте матча.</summary>
    public int MatchSerial { get; private set; }

    public CharacterSkin PlayerSkin { get; private set; }
    public CharacterSkin BotSkin { get; private set; }
    public Difficulty MatchDifficulty { get; private set; } = Difficulty.Medium;
    public GameMode CurrentMode { get; private set; } = GameMode.SingleplayerVersus;

    [Header("Счёт")]
    public int playerScore = 0;
    public int botScore = 0;
    public int pointsToWin = 11;

    [Header("Подачи")]
    public bool isPlayerServing;
    private int totalPointsPlayed = 0;

    [Header("UI Ссылки")]
    [SerializeField] private Text scoreText;
    [SerializeField] private Text resultText;
    [SerializeField] private Text rallyText;
    [SerializeField] private Text serveIndicatorText;

    [Header("Аниматоры персонажей")]
    [SerializeField] private Animator playerAnimator;
    [SerializeField] private Animator botAnimator;

    /// <summary>Вызывается, когда матч закончился. true — победил игрок.</summary>
    public event Action<bool> MatchFinished;

    /// <summary>Вызывается после начисления очка. true — очко игроку, false — сопернику.</summary>
    public event Action<bool> PointAwarded;

    /// <summary>Кому передать управление после матча (история). null — обычный возврат в меню.</summary>
    public Action<bool> MatchFlowHandler;

    private Ball ball;
    private BotController bot;
    private RuntimeAnimatorController baseController;
    private bool isRoundEnding;
    private Coroutine roundResetRoutine;
    private Coroutine finishMatchRoutine;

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

        ball = FindFirstObjectByType<Ball>();

        if (ball != null)
        {
            ball.OnRallyHit += HandleRallyHit;
            ball.OnRallyReset += HandleRallyReset;
        }

        ResolveAnimators();
    }

    private void ResolveAnimators()
    {
        if (playerAnimator == null)
        {
            var player = FindFirstObjectByType<PlayerController>();
            if (player != null) playerAnimator = player.GetComponent<Animator>();
        }

        if (botAnimator == null)
        {
            bot = FindFirstObjectByType<BotController>();
            if (bot != null) botAnimator = bot.GetComponent<Animator>();
        }

        if (bot == null) bot = FindFirstObjectByType<BotController>();

        if (baseController == null && playerAnimator != null)
            baseController = SkinApplier.GetBaseController(playerAnimator);
    }

    /// <summary>
    /// Главная точка входа: выбрали персонажей и сложность — начинаем матч.
    /// ✅ игрок = north-клипы, 🤖 бот = south-клипы.
    /// </summary>
    public void StartMatch(CharacterSkin playerSkin, CharacterSkin botSkin)
    {
        StartMatch(playerSkin, botSkin, Difficulty.Medium, GameMode.SingleplayerVersus);
    }

    public void StartMatch(CharacterSkin playerSkin, CharacterSkin botSkin, Difficulty difficulty,
        GameMode mode = GameMode.SingleplayerVersus)
    {
        ResolveAnimators();

        PlayerSkin = playerSkin;
        BotSkin = botSkin;
        MatchDifficulty = difficulty;
        CurrentMode = mode;

        SkinApplier.Apply(playerAnimator, baseController, playerSkin, south: false);
        SkinApplier.Apply(botAnimator, baseController, botSkin, south: true);

        if (bot != null) bot.ApplyDifficulty(DifficultySettings.Get(difficulty));

        if (ball == null) ball = FindFirstObjectByType<Ball>();
        if (ball != null) ball.Difficulty = difficulty;

        Debug.Log($"[Game] Старт матча: {playerSkin?.displayName} против {botSkin?.displayName}, сложность {difficulty}");

        StartNewMatch();
    }

    public void StartNewMatch()
    {
        StopPendingCoroutines();

        MatchStarted = true;
        MatchSerial++;
        isRoundEnding = false;

        playerScore = 0;
        botScore = 0;
        totalPointsPlayed = 0;
        ShowScoreText();

        // Жребий: случайно определяем, кто подает первым
        isPlayerServing = UnityEngine.Random.value > 0.5f;

        UpdateUI();

        if (ball == null) ball = FindFirstObjectByType<Ball>();
        if (ball != null)
        {
            ball.ResetSuperCharge();
            ball.ResetForServe(isPlayerServing);
        }
    }

    public void StopMatch()
    {
        StopPendingCoroutines();

        MatchStarted = false;
        isRoundEnding = false;
        ShowScoreText();

        if (ball == null) ball = FindFirstObjectByType<Ball>();
        if (ball != null) ball.StopAndHide();

        UpdateUI();
    }

    /// <summary>
    /// Отладка: мгновенно засчитать текущий сюжетный матч победой игрока
    /// и сразу передать управление StoryManager (без задержки финиша).
    /// </summary>
    public bool DebugCompleteStoryLevel()
    {
        if (!MatchStarted || isRoundEnding || MatchFlowHandler == null) return false;

        StopPendingCoroutines();
        MatchStarted = false;
        isRoundEnding = false;

        if (ball == null) ball = FindFirstObjectByType<Ball>();
        if (ball != null) ball.StopAndHide();

        Action<bool> handler = MatchFlowHandler;
        MatchFlowHandler = null;
        handler(true);
        return true;
    }

    /// <summary>Перезапустить текущий матч с теми же игроками и сложностью.</summary>
    public bool CanRestartMatch =>
        PlayerSkin != null && BotSkin != null && (MatchStarted || isRoundEnding);

    public bool RestartMatch()
    {
        if (!CanRestartMatch) return false;

        CharacterSkin player = PlayerSkin;
        CharacterSkin opponent = BotSkin;
        Difficulty difficulty = MatchDifficulty;
        StartMatch(player, opponent, difficulty, CurrentMode);
        return true;
    }

    private void StopPendingCoroutines()
    {
        if (roundResetRoutine != null)
        {
            StopCoroutine(roundResetRoutine);
            roundResetRoutine = null;
        }

        if (finishMatchRoutine != null)
        {
            StopCoroutine(finishMatchRoutine);
            finishMatchRoutine = null;
        }
    }

    public void ScorePoint(bool playerWonPoint)
    {
        if (!MatchStarted || isRoundEnding) return;

        if (playerWonPoint) playerScore++;
        else botScore++;

        totalPointsPlayed++;

        // Смена подачи: до 10:10 — каждые 2 очка, дальше — каждое очко
        bool isDeuce = (playerScore >= 10 && botScore >= 10);

        if (isDeuce)
        {
            isPlayerServing = !isPlayerServing;
        }
        else if (totalPointsPlayed % 2 == 0)
        {
            isPlayerServing = !isPlayerServing;
        }

        UpdateUI();

        PointAwarded?.Invoke(playerWonPoint);

        if (IsMatchWon(out bool playerWon))
        {
            isRoundEnding = true;
            finishMatchRoutine = StartCoroutine(FinishMatchRoutine(playerWon));
        }
        else
        {
            roundResetRoutine = StartCoroutine(ResetRoundWithDelay(1.0f));
        }
    }

    /// <summary>Матч выигран: 11+ очков и разница минимум 2.</summary>
    public bool IsMatchWon(out bool playerWon)
    {
        playerWon = false;

        if (playerScore >= pointsToWin && (playerScore - botScore) >= 2)
        {
            playerWon = true;
            Debug.Log($"ИГРОК ПОБЕДИЛ В МАТЧЕ ({playerScore}:{botScore})");
            return true;
        }

        if (botScore >= pointsToWin && (botScore - playerScore) >= 2)
        {
            Debug.Log($"БОТ ПОБЕДИЛ В МАТЧЕ ({botScore}:{playerScore})");
            return true;
        }

        return false;
    }

    private void OnDestroy()
    {
        if (ball != null)
        {
            ball.OnRallyHit -= HandleRallyHit;
            ball.OnRallyReset -= HandleRallyReset;
        }
    }

    // Мяч сообщает: в розыгрыше N-й удар
    private void HandleRallyHit(int hitNumber, float power01)
    {
        UpdateRallyText(hitNumber);
    }

    // Розыгрыш сброшен — счётчик в ноль
    private void HandleRallyReset()
    {
        UpdateRallyText(0);
    }

    private void UpdateRallyText(int hits)
    {
        if (rallyText != null)
        {
            rallyText.text = hits > 0 ? LanguageManager.Upper(LanguageManager.Get("rally")) + hits : string.Empty;
        }
    }

    private IEnumerator ResetRoundWithDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        roundResetRoutine = null;

        if (!MatchStarted) yield break;

        if (ball == null) ball = FindFirstObjectByType<Ball>();
        if (ball != null)
        {
            ball.ResetForServe(isPlayerServing);
        }
    }

    private IEnumerator FinishMatchRoutine(bool playerWon)
    {
        string result = LanguageManager.Upper(LanguageManager.Get(playerWon ? "match_player_won" : "match_bot_won"));
        if (resultText != null)
        {
            if (scoreText != null) scoreText.gameObject.SetActive(false);
            resultText.text = result;
            resultText.gameObject.SetActive(true);
        }
        else if (scoreText != null)
        {
            scoreText.text = result;
        }

        MatchFinished?.Invoke(playerWon);

        yield return new WaitForSeconds(2.5f);

        MatchStarted = false;
        isRoundEnding = false;
        finishMatchRoutine = null;

        if (ball == null) ball = FindFirstObjectByType<Ball>();
        if (ball != null) ball.StopAndHide();

        // История сама решает, что делать дальше
        if (MatchFlowHandler != null)
        {
            Action<bool> handler = MatchFlowHandler;
            MatchFlowHandler = null;
            handler(playerWon);
            yield break;
        }

        // Возврат в меню; если менеджера меню нет — просто перезапускаем матч
        if (MainMenuManager.Instance != null) MainMenuManager.Instance.ReturnToMenu();
        else StartNewMatch();
    }

    private void ShowScoreText()
    {
        if (scoreText != null) scoreText.gameObject.SetActive(true);
        if (resultText != null) resultText.gameObject.SetActive(false);
    }

    private void UpdateUI()
    {
        if (scoreText != null)
        {
            scoreText.text = $"{playerScore} : {botScore}";
        }

        if (serveIndicatorText != null)
        {
            serveIndicatorText.text = LanguageManager.Upper(LanguageManager.Get(isPlayerServing ? "serve_player" : "serve_bot"));
        }
    }
}
