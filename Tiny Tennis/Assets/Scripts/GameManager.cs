using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Матч: очки в сете, сеты (матч до 2 побед), подача, старт/финиш.
/// Скины применяются здесь же: игрок получает North-клипы, соперник — South.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    // Матч начался? До выбора персонажа — false
    public bool MatchStarted { get; private set; }

    public CharacterSkin PlayerSkin { get; private set; }
    public CharacterSkin BotSkin { get; private set; }
    public Difficulty MatchDifficulty { get; private set; } = Difficulty.Medium;

    [Header("Счёт Сета")]
    public int playerScore = 0;
    public int botScore = 0;
    public int pointsToWin = 11;

    [Header("Сеты: матч до 2 побед")]
    public int setsToWin = 2;
    public int playerSets = 0;
    public int botSets = 0;

    [Header("Подачи")]
    public bool isPlayerServing;
    private int totalPointsPlayed = 0;

    [Header("UI Ссылки")]
    [SerializeField] private Text scoreText;
    [SerializeField] private Text setsText;
    [SerializeField] private Text rallyText;
    [SerializeField] private Text serveIndicatorText;

    [Header("Аниматоры персонажей")]
    [SerializeField] private Animator playerAnimator;
    [SerializeField] private Animator botAnimator;

    /// <summary>Вызывается, когда матч закончился. true — победил игрок.</summary>
    public event Action<bool> MatchFinished;

    /// <summary>Кому передать управление после матча (история). null — обычный возврат в меню.</summary>
    public Action<bool> MatchFlowHandler;

    private Ball ball;
    private BotController bot;
    private RuntimeAnimatorController baseController;
    private bool isSetEnding;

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
        StartMatch(playerSkin, botSkin, Difficulty.Medium);
    }

    public void StartMatch(CharacterSkin playerSkin, CharacterSkin botSkin, Difficulty difficulty)
    {
        ResolveAnimators();

        PlayerSkin = playerSkin;
        BotSkin = botSkin;
        MatchDifficulty = difficulty;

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
        MatchStarted = true;
        isSetEnding = false;

        playerScore = 0;
        botScore = 0;
        playerSets = 0;
        botSets = 0;
        totalPointsPlayed = 0;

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
        MatchStarted = false;
        isSetEnding = false;

        if (ball == null) ball = FindFirstObjectByType<Ball>();
        if (ball != null) ball.StopAndHide();

        UpdateUI();
    }

    public void ScorePoint(bool playerWonPoint)
    {
        if (!MatchStarted || isSetEnding) return;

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

        if (IsSetWon(out bool playerWonSet))
        {
            StartCoroutine(FinishSetRoutine(playerWonSet));
        }
        else
        {
            StartCoroutine(ResetRoundWithDelay(1.0f));
        }
    }

    /// <summary>Сет выигран: 11+ очков и разница минимум 2.</summary>
    public bool IsSetWon(out bool playerWonSet)
    {
        playerWonSet = false;

        if (playerScore >= pointsToWin && (playerScore - botScore) >= 2)
        {
            playerWonSet = true;
            Debug.Log($"ИГРОК ВЗЯЛ СЕТ ({playerScore}:{botScore})");
            return true;
        }

        if (botScore >= pointsToWin && (botScore - playerScore) >= 2)
        {
            Debug.Log($"БОТ ВЗЯЛ СЕТ ({botScore}:{playerScore})");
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

        if (!MatchStarted) yield break;

        if (ball == null) ball = FindFirstObjectByType<Ball>();
        if (ball != null)
        {
            ball.ResetForServe(isPlayerServing);
        }
    }

    /// <summary>Сет закончился: считаем сет, при 2 победах — конец матча, иначе новый сет.</summary>
    private IEnumerator FinishSetRoutine(bool playerWonSet)
    {
        isSetEnding = true;

        if (playerWonSet) playerSets++;
        else botSets++;

        UpdateUI();

        if (scoreText != null)
            scoreText.text = LanguageManager.Upper(LanguageManager.Get(playerWonSet ? "set_player" : "set_bot"));

        yield return new WaitForSeconds(1.6f);

        bool matchOver = playerSets >= setsToWin || botSets >= setsToWin;

        if (matchOver)
        {
            yield return FinishMatchRoutine();
            yield break;
        }

        // Новый сет: очки с нуля, подаёт другой игрок
        playerScore = 0;
        botScore = 0;
        totalPointsPlayed = 0;
        isPlayerServing = !isPlayerServing;

        UpdateUI();

        yield return new WaitForSeconds(0.8f);

        if (!MatchStarted) yield break;

        isSetEnding = false;

        if (ball == null) ball = FindFirstObjectByType<Ball>();
        if (ball != null) ball.ResetForServe(isPlayerServing);
    }

    private IEnumerator FinishMatchRoutine()
    {
        bool playerWon = playerSets > botSets;

        if (scoreText != null)
            scoreText.text = LanguageManager.Upper(LanguageManager.Get(playerWon ? "match_player_won" : "match_bot_won"));

        MatchFinished?.Invoke(playerWon);

        yield return new WaitForSeconds(2.5f);

        MatchStarted = false;
        isSetEnding = false;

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

    private void UpdateUI()
    {
        if (scoreText != null)
        {
            scoreText.text = $"{playerScore} : {botScore}";
        }

        if (setsText != null)
        {
            setsText.text = $"{playerSets} : {botSets}";
        }

        if (serveIndicatorText != null)
        {
            serveIndicatorText.text = LanguageManager.Upper(LanguageManager.Get(isPlayerServing ? "serve_player" : "serve_bot"));
        }
    }
}
