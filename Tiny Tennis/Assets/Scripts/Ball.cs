using System;
using System.Collections;
using UnityEngine;

// Тип удара — используется анимациями
public enum HitType { Primary, Alternate }

public class Ball : MonoBehaviour
{
    [Header("Настройки Скорости")]
    [SerializeField] private float serveSpeed = 5f;
    [SerializeField] private float initialHitSpeed = 7f;
    [SerializeField] private float speedIncrement = 0.5f;
    [SerializeField] private float maxSpeed = 16f;

    [Header("Задержка авто-подачи бота")]
    [SerializeField] private float botServeDelay = 1.2f;

    [Header("Ссылки на объекты")]
    [SerializeField] private Transform playerTransform;
    [SerializeField] private Transform botTransform;

    [Header("Зоны приземления (дочерние объекты Table)")]
    [SerializeField] private Collider2D playerTargetArea; // Зона на стороне бота
    [SerializeField] private Collider2D botTargetArea;    // Зона на стороне игрока

    [Header("Дистанция удара")]
    [SerializeField] private float playerHitRadius = 1.6f;
    [SerializeField] private float botHitRadius = 1f;

    [Header("Границы аута")]
    [SerializeField] private float outBoundsY = 7.5f;
    [SerializeField] private float outBoundsX = 9f;

    [Header("Страховка от зависания розыгрыша")]
    [SerializeField] private float roundTimeout = 8f;

    [Header("Кручение (альтернативный удар)")]
    [Tooltip("Сила закрутки: больше = круче дуга. 0 = выключить")]
    [SerializeField] private float spinAcceleration = 8f;

    [Header("Суперудар")]
    [Tooltip("Сколько ударов игрока нужно, чтобы зарядить суперудар")]
    [SerializeField] private int superChargeNeeded = 5;
    [Tooltip("Скорость мяча в суперударе")]
    [SerializeField] private float superSpeed = 22f;
    [Tooltip("С этого уровня сложности бот отбивает суперудар")]
    [SerializeField] private Difficulty botBlockFrom = Difficulty.Medium;
    [Tooltip("С этого уровня сложности бот сам бьёт суперудар")]
    [SerializeField] private Difficulty botSuperFrom = Difficulty.Hard;
    [SerializeField] private Color superColor = new Color(0.35f, 0.9f, 1f, 1f);

    // События для анимаций ракеток
    public event Action<HitType> OnPlayerHit;
    public event Action<HitType> OnBotHit;

    // Game feel: события для камеры, трейла и UI
    public event Action<int, float> OnRallyHit;
    public event Action OnRallyReset;
    /// <summary>Мяч впервые попал в целевую зону стороны: true — сторона бота (противника), false — наша.</summary>
    public event Action<bool> OnBallLanded;
    public event Action<int, int> OnSuperChargeChanged; // (заряд, максимум)

    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private BotController bot;
    private float currentSpeed;
    private float lastHitTime;
    private float spin;         // Текущая закрутка: 0 = мяч летит прямо
    private int hitsInRally;    // Счётчик ударов в текущем розыгрыше
    private int superCharge;    // Заряд суперудара игрока
    private int botCharge;      // Заряд суперудара бота (те же 5 ударов)

    private bool isServed = false;
    private bool isPlayerServing = true;
    private bool isHeadingToBot = true;
    private Coroutine botServeCoroutine;

    private bool isRoundEnding = false;
    private bool hasHitTargetArea = false;
    private bool isSuperShot = false;

    // Публичные свойства для BotController
    public bool IsServed => isServed;
    public bool IsHeadingToBot => isHeadingToBot;
    public Vector2 Velocity => rb.linearVelocity;
    public float Spin => spin;

    /// <summary>Текущий полёт — суперудар (мяч светится и летит очень быстро).</summary>
    public bool IsSuperShot => isSuperShot;

    public int SuperCharge => superCharge;
    public int BotCharge => botCharge;
    public bool IsBotSuperReady => botCharge >= superChargeNeeded;
    public int SuperChargeNeeded => superChargeNeeded;
    public bool IsSuperReady => isServed && !isRoundEnding && superCharge >= superChargeNeeded;

    /// <summary>Сложность текущего матча (бот отбивает/бьёт супер по-разному).</summary>
    public Difficulty Difficulty { get; set; } = Difficulty.Medium;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            Sprite pixelBall = Resources.Load<Sprite>("BallPixel");
            if (pixelBall != null) spriteRenderer.sprite = pixelBall;
        }
        bot = FindFirstObjectByType<BotController>();
    }

    private void Update()
    {
        if (isRoundEnding) return;

        // Пауза: время стоит, но Update продолжает идти — ввод игнорируем
        if (Time.timeScale <= 0f) return;

        // 1. Подача — анимация выбирается случайно
        if (!isServed)
        {
            Transform currentServer = isPlayerServing ? playerTransform : botTransform;
            float offsetYSide = isPlayerServing ? 0.6f : -0.6f;
            transform.position = currentServer.position + new Vector3(0f, offsetYSide, 0f);

            if (isPlayerServing && InputBindings.WasPressedThisFrame(InputBindings.GameAction.Serve) &&
                GameManager.Instance.MatchStarted)
            {
                HitType serveType = UnityEngine.Random.value > 0.5f ? HitType.Primary : HitType.Alternate;
                ExecuteServe(serveType);
            }
            return;
        }

        // 2. Удар Игрока (мяч летит к игроку)
        if (!isHeadingToBot)
        {
            float distanceToPlayer = Vector2.Distance(transform.position, playerTransform.position);
            if (distanceToPlayer <= playerHitRadius)
            {
                // Суперудар — отдельная клавиша, доступен только с полным зарядом
                if (IsSuperReady && InputBindings.WasPressedThisFrame(InputBindings.GameAction.Super))
                {
                    HitBallToCourt(true, HitType.Primary, isSuper: true, isServe: false);
                }
                else if (InputBindings.WasPressedThisFrame(InputBindings.GameAction.HitPrimary))
                {
                    HitBallToCourt(true, HitType.Primary);
                }
                else if (InputBindings.WasPressedThisFrame(InputBindings.GameAction.HitAlternate))
                {
                    HitBallToCourt(true, HitType.Alternate);
                }
            }
        }

        // 3. Удар Бота (мяч летит к боту)
        if (isHeadingToBot)
        {
            float distanceToBot = Vector2.Distance(transform.position, botTransform.position);
            if (distanceToBot <= botHitRadius)
            {
                if (isSuperShot && !CanBotBlockSuper())
                {
                    // Слабый бот суперудар не достаёт — мяч пролетает мимо
                }
                else if (isSuperShot)
                {
                    // Отбил супер: обычный ответный удар
                    HitBallToCourt(false, HitType.Primary);
                }
                else
                {
                    HitType botHitType = (bot != null) ? bot.ChooseHitType() : HitType.Primary;

                    // Те же правила, что у игрока: 5 своих ударов → суперудар
                    bool botSuper = CanBotHitSuper() && IsBotSuperReady;
                    HitBallToCourt(false, botHitType, isSuper: botSuper, isServe: false);
                }
            }
        }

        // 4. Проверка на вылет за границы ИЛИ зависание розыгрыша
        if (Mathf.Abs(transform.position.y) > outBoundsY ||
            Mathf.Abs(transform.position.x) > outBoundsX ||
            Time.time - lastHitTime > roundTimeout)
        {
            ProcessOutOrScore();
        }
    }

    private void FixedUpdate()
    {
        if (!isServed || isRoundEnding) return;
        if (Mathf.Abs(spin) < 0.01f) return;

        Vector2 vel = rb.linearVelocity;
        float speed = vel.magnitude;
        if (speed < 0.01f) return;

        // Перпендикуляр к текущей скорости (поворот на 90°)
        Vector2 perp = new Vector2(-vel.y, vel.x) / speed;

        // Поворачиваем вектор скорости, СОХРАНЯЯ его длину
        Vector2 newVel = vel + perp * (spin * Time.fixedDeltaTime);
        rb.linearVelocity = newVel.normalized * speed;
    }

    /// <summary>Бот отбивает суперудар начиная с определённой сложности.</summary>
    private bool CanBotBlockSuper()
    {
        return (int)Difficulty >= (int)botBlockFrom;
    }

    /// <summary>Бот сам бьёт суперудар начиная с определённой сложности.</summary>
    private bool CanBotHitSuper()
    {
        return (int)Difficulty >= (int)botSuperFrom;
    }

    /// <summary>Вызывается из TargetArea.cs при касании стола</summary>
    public void RegisterTargetHit(bool isBotSideArea)
    {
        if (isRoundEnding) return;

        if ((isHeadingToBot && isBotSideArea) || (!isHeadingToBot && !isBotSideArea))
        {
            if (!hasHitTargetArea) OnBallLanded?.Invoke(isBotSideArea);
            hasHitTargetArea = true;
            Debug.Log($"[TargetArea] Мяч попал в стол {(isBotSideArea ? "Бота" : "Игрока")}!");
        }
    }

    private void ProcessOutOrScore()
    {
        if (isRoundEnding) return;
        isRoundEnding = true;

        rb.linearVelocity = Vector2.zero;
        if (spriteRenderer != null) spriteRenderer.enabled = false;

        bool playerWonPoint;

        if (hasHitTargetArea)
        {
            playerWonPoint = isHeadingToBot;
        }
        else
        {
            playerWonPoint = !isHeadingToBot;
        }

        Debug.Log($"[Итог розыгрыша] Летел к боту: {isHeadingToBot} | Попадание в стол: {hasHitTargetArea} | Очко отдано: {(playerWonPoint ? "Игроку" : "Боту")}");

        GameManager.Instance.ScorePoint(playerWonPoint);
    }

    public void ExecuteServe(HitType hitType)
    {
        isServed = true;
        currentSpeed = serveSpeed;
        HitBallToCourt(isPlayerServing, hitType, isSuper: false, isServe: true);

        // Подача всегда прямая: гасим закрутку
        spin = 0f;
    }

    private IEnumerator BotServeRoutine()
    {
        yield return new WaitForSeconds(botServeDelay);
        if (!isServed && !isPlayerServing)
        {
            ExecuteServe(HitType.Primary);
        }
    }

    private void HitBallToCourt(bool headingToBot, HitType hitType, bool isSuper = false, bool isServe = false)
    {
        lastHitTime = Time.time;
        hasHitTargetArea = false;
        isHeadingToBot = headingToBot;
        isSuperShot = isSuper;

        // Закрутка: только у альтернативного удара и только не в супере
        spin = (!isSuper && hitType == HitType.Alternate)
            ? spinAcceleration * (UnityEngine.Random.value > 0.5f ? 1f : -1f)
            : 0f;

        if (isSuper)
        {
            currentSpeed = superSpeed;
        }
        else if (isServe || !isServed)
        {
            currentSpeed = serveSpeed;
        }
        else if (currentSpeed < initialHitSpeed)
        {
            currentSpeed = initialHitSpeed;
        }
        else
        {
            currentSpeed = Mathf.Min(currentSpeed + speedIncrement, maxSpeed);
        }

        Vector2 targetPosition;

        if (isSuper)
        {
            // Супер летит прямо в соперника
            Vector2 opponent = headingToBot ? botTransform.position : playerTransform.position;
            targetPosition = opponent + new Vector2(0f, headingToBot ? -0.4f : 0.4f);
        }
        else
        {
            float targetX = 0f;
            float targetY = 0f;
            Collider2D targetArea = headingToBot ? playerTargetArea : botTargetArea;

            if (targetArea != null)
            {
                Bounds bounds = targetArea.bounds;
                targetX = UnityEngine.Random.Range(bounds.min.x, bounds.max.x);
                targetY = UnityEngine.Random.Range(bounds.min.y, bounds.max.y);
            }

            targetPosition = new Vector2(targetX, targetY);
        }

        Vector2 direction = (targetPosition - (Vector2)transform.position).normalized;
        rb.linearVelocity = direction * currentSpeed;

        ApplySuperVisual(isSuper);

        // Уведомляем анимации, какой удар сыгран
        if (headingToBot) OnPlayerHit?.Invoke(hitType);
        else OnBotHit?.Invoke(hitType);

        // Заряд суперудара: игрок копит обычными ударами, супер тратит всё
        if (!isServe)
        {
            if (headingToBot)
            {
                // Игрок: копит обычными ударами, супер тратит весь заряд
                if (isSuper) SetSuperCharge(0);
                else SetSuperCharge(superCharge + 1);
            }
            else
            {
                // Бот: та же механика — 5 ударов, затем супер
                if (isSuper) botCharge = 0;
                else botCharge = Mathf.Min(botCharge + 1, superChargeNeeded);
            }
        }

        // Game feel: камера, трейл и UI узнают об ударе
        hitsInRally++;
        float power = isSuper ? 1f : Mathf.InverseLerp(serveSpeed, maxSpeed, currentSpeed);
        OnRallyHit?.Invoke(hitsInRally, power);
    }

    private void ApplySuperVisual(bool super)
    {
        if (spriteRenderer != null)
            spriteRenderer.color = super ? superColor : Color.white;
    }

    /// <summary>Сбросить заряд (новый матч).</summary>
    public void ResetSuperCharge()
    {
        SetSuperCharge(0);
        botCharge = 0;
    }

    private void SetSuperCharge(int value)
    {
        int clamped = Mathf.Clamp(value, 0, superChargeNeeded);
        if (clamped == superCharge) return;

        superCharge = clamped;
        OnSuperChargeChanged?.Invoke(superCharge, superChargeNeeded);
    }

    /// <summary>Прячет мяч и останавливает розыгрыш — когда уходим в меню.</summary>
    public void StopAndHide()
    {
        if (botServeCoroutine != null)
        {
            StopCoroutine(botServeCoroutine);
            botServeCoroutine = null;
        }

        isRoundEnding = true;
        isServed = false;
        hasHitTargetArea = false;
        isSuperShot = false;
        currentSpeed = serveSpeed;
        spin = 0f;
        hitsInRally = 0;

        if (rb != null) rb.linearVelocity = Vector2.zero;
        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = false;
            spriteRenderer.color = Color.white;
        }

        OnRallyReset?.Invoke();
    }

    public void ResetForServe(bool playerServes)
    {
        if (botServeCoroutine != null) StopCoroutine(botServeCoroutine);

        isRoundEnding = false;
        hasHitTargetArea = false;
        isSuperShot = false;
        lastHitTime = Time.time;

        if (bot != null) bot.ResetPosition();

        isServed = false;
        isPlayerServing = playerServes;
        isHeadingToBot = playerServes;
        currentSpeed = serveSpeed;
        rb.linearVelocity = Vector2.zero;
        spin = 0f;
        hitsInRally = 0;
        OnRallyReset?.Invoke();

        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = true;
            spriteRenderer.color = Color.white;
        }

        if (!isPlayerServing)
        {
            botServeCoroutine = StartCoroutine(BotServeRoutine());
        }
    }
}
