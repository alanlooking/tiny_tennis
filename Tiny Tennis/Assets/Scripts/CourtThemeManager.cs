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
    private SpriteRenderer tableRenderer;
    private SpriteRenderer originalTableRenderer;
    private SpriteRenderer originalNetRenderer;
    private int appliedSerial = -1;
    private int currentTheme = -1;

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
        tableRenderer = tableVisualObject.AddComponent<SpriteRenderer>();
        tableRenderer.sortingOrder = TableSortingOrder;
        tableRenderer.color = Color.white;

        cam = Camera.main;
        if (cam == null) cam = UnityEngine.Object.FindFirstObjectByType<Camera>();
        if (cam != null)
            cameraRestPosition = new Vector3(cam.transform.position.x, cam.transform.position.y, 0f);

        ApplyTheme(0);

        if (GameManager.Instance != null) appliedSerial = GameManager.Instance.MatchSerial;
    }

    private void Update()
    {
        GameManager game = GameManager.Instance;
        if (game == null) return;
        if (game.MatchSerial == appliedSerial) return;

        appliedSerial = game.MatchSerial;
        int index = Mathf.Max(0, game.MatchSerial - 1) % themes.Length;
        ApplyTheme(index);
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

        if (tableRenderer != null && theme.Table != null)
        {
            tableRenderer.sprite = theme.Table;

            // Подгоняем спрайт так, чтобы игровая поверхность 64×107 px
            // заняла ровно 3×5 мировых единиц — как старый коллайдер стола.
            Vector2 native = theme.Table.bounds.size;
            float playingWidth = native.x * (TableSurfaceWidthPx / TableSizePxX);
            float playingHeight = native.y * (TableSurfaceHeightPx / TableSizePxY);
            if (playingWidth > 0.0001f && playingHeight > 0.0001f)
            {
                tableRenderer.transform.localScale = new Vector3(
                    TableWorldWidth / playingWidth,
                    TableWorldHeight / playingHeight,
                    1f);
            }

            // В текстуре столешницы уже нарисована сетка.
            if (originalTableRenderer != null) originalTableRenderer.enabled = false;
            if (originalNetRenderer != null) originalNetRenderer.enabled = false;
        }
        else if (tableRenderer != null)
        {
            Debug.LogWarning($"[Court] Не найдена столешница темы: {theme.Name}");
        }

        Debug.Log($"[Court] Оформление: {theme.Name}");
    }
}
