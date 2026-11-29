using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Матч: счёт, подача, старт/финиш. Скины применяются здесь же:
/// игрок получает North-клипы, соперник — South.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    // Матч начался? До выбора персонажа — false
    public bool MatchStarted { get; private set; }

    public CharacterSkin PlayerSkin { get; private set; }
    public CharacterSkin BotSkin { get; private set; }

    [Header("Счёт Матча")]
    public int playerScore = 0;
    public int botScore = 0;
    public int pointsToWin = 11;

    [Header("Подачи")]
    public bool isPlayerServing;
    private int totalPointsPlayed = 0;

    [Header("UI Ссылки")]
    [SerializeField] private Text scoreText;
    [SerializeField] private Text rallyText;
    [SerializeField] private Text serveIndicatorText;

    [Header("Аниматоры персонажей")]
    [SerializeField] private Animator playerAnimator;
    [SerializeField] private Animator botAnimator;

    /// <summary>Вызывается, когда матч закончился. true — победил игрок.</summary>
    public event Action<bool> MatchFinished;

    private Ball ball;
    private RuntimeAnimatorController baseController;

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
            var bot = FindFirstObjectByType<BotController>();
            if (bot != null) botAnimator = bot.GetComponent<Animator>();
        }

        if (baseController == null && playerAnimator != null)
            baseController = SkinApplier.GetBaseController(playerAnimator);
    }

    /// <summary>
    /// Главная точка входа: выбрали персонажей — начинаем матч.
    /// ✅ игрок = north-клипы, 🤖 бот = south-клипы.
    /// </summary>
    public void StartMatch(CharacterSkin playerSkin, CharacterSkin botSkin)
    {
        ResolveAnimators();

        PlayerSkin = playerSkin;
        BotSkin = botSkin;

        SkinApplier.Apply(playerAnimator, baseController, playerSkin, south: false);
        SkinApplier.Apply(botAnimator, baseController, botSkin, south: true);

        StartNewMatch();
    }

    public void StartNewMatch()
    {
        MatchStarted = true;
        playerScore = 0;
        botScore = 0;
        totalPointsPlayed = 0;

        // Жребий: случайно определяем, кто подает первым
        isPlayerServing = UnityEngine.Random.value > 0.5f;

        UpdateUI();

        if (ball == null) ball = FindFirstObjectByType<Ball>();
        if (ball != null)
        {
            ball.ResetForServe(isPlayerServing);
        }
    }

    public void StopMatch()
    {
        MatchStarted = false;

        if (ball == null) ball = FindFirstObjectByType<Ball>();
        if (ball != null) ball.StopAndHide();
    }

    public void ScorePoint(bool playerWonPoint)
    {
        if (playerWonPoint) playerScore++;
        else botScore++;

        totalPointsPlayed++;

        // Логика смены подачи и правил "Больше/Меньше" (Deuce)
        bool isDeuce = (playerScore >= 10 && botScore >= 10);

        if (isDeuce)
        {
            // При 10:10 и выше — подача меняется КАЖДЫЙ ход
            isPlayerServing = !isPlayerServing;
        }
        else
        {
            // До 10:10 — подача меняется каждые 2 сыгранных очка
            if (totalPointsPlayed % 2 == 0)
            {
                isPlayerServing = !isPlayerServing;
            }
        }

        UpdateUI();

        // Проверка на победу с разницей в 2 очка
        if (CheckWinCondition())
        {
            StartCoroutine(FinishMatchRoutine());
        }
        else
        {
            StartCoroutine(ResetRoundWithDelay(1.0f));
        }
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
            rallyText.text = hits > 0 ? LanguageManager.Get("rally") + hits : string.Empty;
        }
    }

    private IEnumerator ResetRoundWithDelay(float delay)
    {
        yield return new WaitForSeconds(delay);

        if (ball == null) ball = FindFirstObjectByType<Ball>();
        if (ball != null)
        {
            ball.ResetForServe(isPlayerServing);
        }
    }

    private IEnumerator FinishMatchRoutine()
    {
        bool playerWon = playerScore > botScore;

        if (scoreText != null)
            scoreText.text = LanguageManager.Get(playerWon ? "player_won" : "bot_won");

        MatchFinished?.Invoke(playerWon);

        yield return new WaitForSeconds(2.5f);

        MatchStarted = false;

        if (ball == null) ball = FindFirstObjectByType<Ball>();
        if (ball != null) ball.StopAndHide();

        // Возврат в меню; если менеджера меню нет — просто перезапускаем матч
        if (MainMenuManager.Instance != null) MainMenuManager.Instance.ReturnToMenu();
        else StartNewMatch();
    }

    private bool CheckWinCondition()
    {
        // Стандартная победа (например 11:9)
        if (playerScore >= pointsToWin && (playerScore - botScore) >= 2)
        {
            Debug.Log("ИГРОК ПОБЕДИЛ В МАТЧЕ!");
            return true;
        }
        if (botScore >= pointsToWin && (botScore - playerScore) >= 2)
        {
            Debug.Log("БОТ ПОБЕДИЛ В МАТЧЕ!");
            return true;
        }
        return false;
    }

    private void UpdateUI()
    {
        if (scoreText != null)
        {
            scoreText.text = $"{playerScore} : {botScore}";
        }

        if (serveIndicatorText != null)
        {
            serveIndicatorText.text = LanguageManager.Get(isPlayerServing ? "serve_player" : "serve_bot");
        }
    }
}
