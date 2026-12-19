using UnityEngine;

/// <summary>
/// Оформление корта: 8 фонов и 4 столешницы (синяя, зелёная, красная, неоновая).
/// Компонент создаётся сам при запуске сцены — в сцену его вешать не нужно.
/// Темы чередуются по матчам: 1 → деревянный спортзал, 2 → парк, 3 → тёмный спортзал,
/// 4 → пляж, 5 → неоновая крыша, 6 → японский сад, 7 → снежная поляна, 8 → осенний лес.
/// </summary>
public class CourtThemeManager : MonoBehaviour
{
    public static CourtThemeManager Instance { get; private set; }

    private const string GymWoodBackgroundPath = "Textures/Courts/gym_wood_bg";
    private const string ParkBackgroundPath = "Textures/Courts/park_bg";
    private const string GymDarkBackgroundPath = "Textures/Courts/gym_dark_bg";
    private const string BeachBackgroundPath = "Textures/Courts/beach_bg";
    private const string NeonBackgroundPath = "Textures/Courts/neon_bg";
    private const string JapaneseBackgroundPath = "Textures/Courts/japanese_bg";
    private const string SnowBackgroundPath = "Textures/Courts/snow_bg";
    private const string AutumnBackgroundPath = "Textures/Courts/autumn_bg";
    private const string BlueTablePath = "Textures/Courts/table_blue";
    private const string GreenTablePath = "Textures/Courts/table_green";
    private const string RedTablePath = "Textures/Courts/table_red";
    private const string NeonTablePath = "Textures/Courts/table_neon";

    private const int BackgroundSortingOrder = -100;
    private const int TableSortingOrder = -10;
    private const float BackgroundOverscan = 1.03f;

    // Размеры игровой поверхности внутри таблицы-текстуры (80×121 px).
    private const float TableSurfaceWidthPx = 64f;
    private const float TableSurfaceHeightPx = 107f;
    private const float TableSizePxX = 80f;
    private const float TableSizePxY = 121f;
    private const float TableWorldWidth = 3f;
    private const float TableWorldHeight = 5f;
    private const float TableShakeDuration = 0.22f;
    private const float TableShakeAmplitude = 0.016f;
    private const int NetStartRow = 57;
    private const int NetEndRow = 63;
    private const int TableTextureRows = 121;

    private sealed class Theme
    {
        public readonly string Name;
        public readonly Sprite Background;
        public readonly Sprite Table;

        public Theme(string name, Sprite background, Sprite table)
        {
            Name = name;
            Background = background;
            Table = table;
        }
    }

    private readonly Theme[] themes = new Theme[8];

    private Camera cam;
    private Vector3 cameraRestPosition;
    private SpriteRenderer backgroundRenderer;
    private Transform tableRoot;
    private SpriteRenderer tableBottomRenderer;
    private SpriteRenderer tableNetRenderer;
    private SpriteRenderer tableTopRenderer;
    private Sprite tableBottomSprite;
    private Sprite tableNetSprite;
    private Sprite tableTopSprite;
    private Ball ball;
    private float bottomShakeElapsed = -1f;
    private float topShakeElapsed = -1f;
    private Vector3 bottomHalfRestPosition;
    private Vector3 topHalfRestPosition;
    private SpriteRenderer originalTableRenderer;
    private SpriteRenderer originalNetRenderer;
    private int appliedSerial = -1;
    private int currentTheme = -1;
    private int pendingTheme = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (UnityEngine.Object.FindFirstObjectByType<CourtThemeManager>() != null) return;
        new GameObject("CourtThemeManager").AddComponent<CourtThemeManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        themes[0] = new Theme("Спортзал (деревянный, синий стол)",
            Resources.Load<Sprite>(GymWoodBackgroundPath),
            Resources.Load<Sprite>(BlueTablePath));
        themes[1] = new Theme("Парк (зелёный стол)",
            Resources.Load<Sprite>(ParkBackgroundPath),
            Resources.Load<Sprite>(GreenTablePath));
        themes[2] = new Theme("Спортзал (тёмный, синий стол)",
            Resources.Load<Sprite>(GymDarkBackgroundPath),
            Resources.Load<Sprite>(BlueTablePath));
        themes[3] = new Theme("Пляж (синий стол)",
            Resources.Load<Sprite>(BeachBackgroundPath),
            Resources.Load<Sprite>(BlueTablePath));
        themes[4] = new Theme("Неоновая крыша (неоновый стол)",
            Resources.Load<Sprite>(NeonBackgroundPath),
            Resources.Load<Sprite>(NeonTablePath));
        themes[5] = new Theme("Японский сад (красный стол)",
            Resources.Load<Sprite>(JapaneseBackgroundPath),
            Resources.Load<Sprite>(RedTablePath));
        themes[6] = new Theme("Снежная поляна (синий стол)",
            Resources.Load<Sprite>(SnowBackgroundPath),
            Resources.Load<Sprite>(BlueTablePath));
        themes[7] = new Theme("Осенний лес (зелёный стол)",
            Resources.Load<Sprite>(AutumnBackgroundPath),
            Resources.Load<Sprite>(GreenTablePath));

        CreateVisuals();
    }

    private void CreateVisuals()
    {
        // Старая серая столешница и оранжевая сетка — заглушки из сцены.
        GameObject tableObject = GameObject.Find("Table");
        if (tableObject != null) originalTableRenderer = tableObject.GetComponent<SpriteRenderer>();
        else Debug.LogWarning("[Court] Объект Table не найден");

        GameObject netObject = GameObject.Find("Net");
        if (netObject != null) originalNetRenderer = netObject.GetComponent<SpriteRenderer>();

        GameObject backgroundObject = new GameObject("CourtBackground");
        backgroundObject.transform.SetParent(transform, false);
        backgroundRenderer = backgroundObject.AddComponent<SpriteRenderer>();
        backgroundRenderer.sortingOrder = BackgroundSortingOrder;
        backgroundRenderer.color = Color.white;

        GameObject tableVisualObject = new GameObject("CourtTableVisual");
        tableVisualObject.transform.SetParent(transform, false);
        tableVisualObject.transform.localPosition = Vector3.zero;
        tableRoot = tableVisualObject.transform;
        tableBottomRenderer = CreateTablePart("TableBottom", tableRoot);
        tableNetRenderer = CreateTablePart("TableNet", tableRoot);
        tableTopRenderer = CreateTablePart("TableTop", tableRoot);

        cam = Camera.main;
        if (cam == null) cam = UnityEngine.Object.FindFirstObjectByType<Camera>();
        if (cam != null)
            cameraRestPosition = new Vector3(cam.transform.position.x, cam.transform.position.y, 0f);

        ApplyTheme(0);

        if (GameManager.Instance != null) appliedSerial = GameManager.Instance.MatchSerial;
    }

    private void Start()
    {
        if (ball == null) ball = UnityEngine.Object.FindFirstObjectByType<Ball>();
        if (ball != null) ball.OnBallLanded += HandleBallLanded;
        else Debug.LogWarning("[Court] Мяч не найден — подрагивание стола не будет работать");
    }

    private void OnDestroy()
    {
        if (ball != null) ball.OnBallLanded -= HandleBallLanded;
        if (Instance == this) Instance = null;
        DestroyTableSprites();
    }

    private void Update()
    {
        GameManager game = GameManager.Instance;
        if (game != null && game.MatchSerial != appliedSerial)
        {
            appliedSerial = game.MatchSerial;
            int index;
            if (pendingTheme >= 0)
            {
                index = pendingTheme;
                pendingTheme = -1;
            }
            else
            {
                index = Mathf.Max(0, game.MatchSerial - 1) % themes.Length;
            }
            ApplyTheme(index);
        }

        UpdateTableShake(Time.deltaTime);
    }

    private void HandleBallLanded(bool opponentSideHit)
    {
        if (opponentSideHit) topShakeElapsed = 0f;
        else bottomShakeElapsed = 0f;
    }

    private void UpdateTableShake(float deltaTime)
    {
        UpdateHalfShake(tableTopRenderer, ref topShakeElapsed, topHalfRestPosition, deltaTime);
        UpdateHalfShake(tableBottomRenderer, ref bottomShakeElapsed, bottomHalfRestPosition, deltaTime);
    }

    private static void UpdateHalfShake(SpriteRenderer renderer, ref float elapsed, Vector3 rest, float deltaTime)
    {
        if (renderer == null || elapsed < 0f) return;

        elapsed += deltaTime;
        if (elapsed >= TableShakeDuration)
        {
            elapsed = -1f;
            renderer.transform.localPosition = rest;
            return;
        }

        float damping = 1f - elapsed / TableShakeDuration;
        Vector2 offset = UnityEngine.Random.insideUnitCircle * (TableShakeAmplitude * damping);
        renderer.transform.localPosition = rest + new Vector3(offset.x, offset.y, 0f);
    }

    private void LateUpdate()
    {
        if (backgroundRenderer == null || backgroundRenderer.sprite == null) return;
        if (cam == null)
        {
            cam = Camera.main;
            if (cam != null)
                cameraRestPosition = new Vector3(cam.transform.position.x, cam.transform.position.y, 0f);
        }
        if (cam == null || !cam.orthographic) return;

        float viewHeight = cam.orthographicSize * 2f;
        float viewWidth = viewHeight * cam.aspect;
        Vector2 native = backgroundRenderer.sprite.bounds.size;
        if (native.x <= 0.0001f || native.y <= 0.0001f) return;

        // Вписываем фон с запасом так, чтобы он закрывал экран при любом соотношении сторон.
        float scale = Mathf.Max(viewWidth / native.x, viewHeight / native.y) * BackgroundOverscan;
        backgroundRenderer.transform.localScale = new Vector3(scale, scale, 1f);

        // Фон стоит в мире вместе со столом и персонажами. Поэтому лёгкая тряска
        // камеры сдвигает всю сцену целиком, а не один стол относительно фона.
        backgroundRenderer.transform.position = cameraRestPosition;
    }

    /// <summary>Применить тему по индексу: 0 — спортзал, 1 — парк, 2 — тёмный спортзал.</summary>
    public void SetTheme(int index)
    {
        ApplyTheme(index);
    }

    /// <summary>Применить указанную тему к следующему матчу (после увеличения MatchSerial).</summary>
    public void SetNextTheme(int index)
    {
        if (themes == null || themes.Length == 0)
        {
            pendingTheme = -1;
            return;
        }

        pendingTheme = ((index % themes.Length) + themes.Length) % themes.Length;
    }

    public int ThemeCount => themes != null ? themes.Length : 0;
    public int CurrentThemeIndex => currentTheme;

    private void ApplyTheme(int index)
    {
        index = ((index % themes.Length) + themes.Length) % themes.Length;
        currentTheme = index;
        Theme theme = themes[index];

        if (backgroundRenderer != null)
        {
            backgroundRenderer.sprite = theme.Background;
            if (theme.Background == null)
                Debug.LogWarning($"[Court] Не найден фон темы: {theme.Name}");
        }

        if (tableTopRenderer != null && tableBottomRenderer != null && tableNetRenderer != null &&
            theme.Table != null)
        {
            SetupTableParts(theme.Table);

            // Подгоняем спрайт так, чтобы игровая поверхность 64×107 px
            // заняла ровно 3×5 мировых единиц — как старый коллайдер стола.
            Vector2 native = theme.Table.bounds.size;
            float playingWidth = native.x * (TableSurfaceWidthPx / TableSizePxX);
            float playingHeight = native.y * (TableSurfaceHeightPx / TableSizePxY);
            if (playingWidth > 0.0001f && playingHeight > 0.0001f && tableRoot != null)
            {
                tableRoot.localScale = new Vector3(
                    TableWorldWidth / playingWidth,
                    TableWorldHeight / playingHeight,
                    1f);
            }

            // В текстуре столешницы уже нарисована сетка.
            if (originalTableRenderer != null) originalTableRenderer.enabled = false;
            if (originalNetRenderer != null) originalNetRenderer.enabled = false;
        }
        else if (tableTopRenderer != null)
        {
            Debug.LogWarning($"[Court] Не найдена столешница темы: {theme.Name}");
        }

        Debug.Log($"[Court] Оформление: {theme.Name}");
    }

    private static SpriteRenderer CreateTablePart(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(SpriteRenderer));
        go.transform.SetParent(parent, false);
        var renderer = go.GetComponent<SpriteRenderer>();
        renderer.sortingOrder = TableSortingOrder;
        renderer.color = Color.white;
        return renderer;
    }

    /// <summary>
    /// Делит столешницу на нижнюю половину, сетку и верхнюю половину, чтобы стороны
    /// могли подрагивать независимо, а сетка оставалась на месте.
    /// </summary>
    private void SetupTableParts(Sprite source)
    {
        if (source == null || source.texture == null)
        {
            DestroyTableSprites();
            return;
        }

        DestroyTableSprites();

        Rect rect = source.textureRect;
        float ppu = source.pixelsPerUnit;
        int netStart = Mathf.RoundToInt(rect.height * (NetStartRow / (float)TableTextureRows));
        int netEnd = Mathf.RoundToInt(rect.height * (NetEndRow / (float)TableTextureRows));
        netStart = Mathf.Clamp(netStart, 1, Mathf.Max(1, (int)rect.height - 2));
        netEnd = Mathf.Clamp(netEnd, netStart + 1, (int)rect.height - 1);

        Rect bottomRect = new Rect(rect.x, rect.y, rect.width, netStart);
        Rect netRect = new Rect(rect.x, rect.y + netStart, rect.width, netEnd - netStart);
        Rect topRect = new Rect(rect.x, rect.y + netEnd, rect.width, rect.height - netEnd);

        tableBottomSprite = Sprite.Create(source.texture, bottomRect, new Vector2(0.5f, 0.5f), ppu);
        tableNetSprite = Sprite.Create(source.texture, netRect, new Vector2(0.5f, 0.5f), ppu);
        tableTopSprite = Sprite.Create(source.texture, topRect, new Vector2(0.5f, 0.5f), ppu);
        tableBottomSprite.name = source.name + "_bottom";
        tableNetSprite.name = source.name + "_net";
        tableTopSprite.name = source.name + "_top";

        tableBottomRenderer.sprite = tableBottomSprite;
        tableNetRenderer.sprite = tableNetSprite;
        tableTopRenderer.sprite = tableTopSprite;

        Vector2 center = rect.center;
        SetPartPosition(tableBottomRenderer, bottomRect.center, center, ppu);
        SetPartPosition(tableNetRenderer, netRect.center, center, ppu);
        SetPartPosition(tableTopRenderer, topRect.center, center, ppu);

        bottomHalfRestPosition = tableBottomRenderer.transform.localPosition;
        topHalfRestPosition = tableTopRenderer.transform.localPosition;
        bottomShakeElapsed = -1f;
        topShakeElapsed = -1f;
    }

    private static void SetPartPosition(SpriteRenderer renderer, Vector2 partCenterPx,
        Vector2 fullCenterPx, float pixelsPerUnit)
    {
        Vector2 local = (partCenterPx - fullCenterPx) / pixelsPerUnit;
        renderer.transform.localPosition = new Vector3(local.x, local.y, 0f);
    }

    private void DestroyTableSprites()
    {
        if (tableBottomRenderer != null) tableBottomRenderer.sprite = null;
        if (tableNetRenderer != null) tableNetRenderer.sprite = null;
        if (tableTopRenderer != null) tableTopRenderer.sprite = null;

        if (tableBottomSprite != null) Destroy(tableBottomSprite);
        if (tableNetSprite != null) Destroy(tableNetSprite);
        if (tableTopSprite != null) Destroy(tableTopSprite);

        tableBottomSprite = null;
        tableNetSprite = null;
        tableTopSprite = null;
        bottomShakeElapsed = -1f;
        topShakeElapsed = -1f;
    }
}
