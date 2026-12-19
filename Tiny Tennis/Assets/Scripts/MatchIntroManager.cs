using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Окно перед матчем. Создаётся само при запуске сцены.
/// Когда начинается новый матч, игра ставится на паузу и сначала показывает портрет,
/// имя и случайную реплику соперника. Окно обучения управлению показывается
/// только перед первым уровнем истории и в каждом матче режима «Противостояние».
/// Продолжение — только Пробел / Enter.
/// </summary>
public class MatchIntroManager : MonoBehaviour
{
    public static MatchIntroManager Instance { get; private set; }

    private const string EntriesResourcePath = "MatchEntriesData";
    private const int CanvasSortingOrder = 200;
    private const float IntroDimAlpha = 0.62f;
    private const float InputGuardSeconds = 0.2f;

    private static readonly Color Amber = new Color(0.96f, 0.76f, 0.30f, 1f);
    private static readonly Color Cream = new Color(0.96f, 0.92f, 0.82f, 1f);
    private static readonly Color PanelColor = new Color(0.075f, 0.082f, 0.12f, 0.98f);
    private static readonly Color Muted = new Color(0.70f, 0.73f, 0.78f, 1f);

    private MatchEntriesData entries;
    private GameManager game;
    private GameObject canvasRoot;
    private Image portraitImage;
    private Text labelText;
    private Text nameText;
    private Text lineText;
    private Text hintText;
    private GameObject introPanel;
    private GameObject controlsPanel;
    private Text controlsTitleText;
    private Text controlsBodyText;
    private Text controlsHintText;

    private bool isShowing;
    private bool showingControls;
    private bool controlsAvailableForMatch;
    private bool skipNextIntro;
    private bool resumeInLateUpdate;
    private bool initialized;
    private int appliedSerial = -1;
    private int lastEntry = -1;
    private int currentEntry = -1;
    private float showTimeUnscaled;

    public bool IsShowing => isShowing;
    public bool IsShowingControls => isShowing && showingControls;
    public bool ControlsAvailableForMatch => controlsAvailableForMatch;
    public int CurrentEntryIndex => currentEntry;
    public string CurrentLine => lineText != null ? lineText.text : string.Empty;

    public static bool ShouldShowControls(GameMode mode, int storyLevel)
    {
        if (mode == GameMode.SingleplayerVersus || mode == GameMode.MultiplayerVersus)
            return true;
        return mode == GameMode.Story && storyLevel == 0;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (UnityEngine.Object.FindFirstObjectByType<MatchIntroManager>() != null) return;
        new GameObject("MatchIntroManager").AddComponent<MatchIntroManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        entries = Resources.Load<MatchEntriesData>(EntriesResourcePath);
        if (entries == null || entries.Count == 0)
        {
            Debug.LogWarning("[MatchIntro] Не найден MatchEntriesData — вступительные реплики отключены");
            return;
        }

        BuildUi();
    }

    private void Update()
    {
        if (game == null) game = GameManager.Instance;
        if (game != null)
        {
            if (!initialized)
            {
                initialized = true;
                appliedSerial = game.MatchSerial;
            }
            else if (game.MatchSerial != appliedSerial)
            {
                appliedSerial = game.MatchSerial;
                if (skipNextIntro)
                    skipNextIntro = false;
                else
                    ShowIntro(game.BotSkin);
            }
        }

        if (!isShowing) return;
        BlinkHint();

        // Во время затемнения/перехода истории не пропускаем реплику раньше времени.
        if (StoryTransitionManager.Instance != null && StoryTransitionManager.Instance.IsBusy) return;

        // Не даём тому же нажатию, которым запустили матч, сразу закрыть окно.
        if (Time.unscaledTime - showTimeUnscaled < InputGuardSeconds) return;

        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) ||
            Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            ContinueIntro();
        }
    }

    private void LateUpdate()
    {
        if (!resumeInLateUpdate) return;
        resumeInLateUpdate = false;
        if (isShowing) return;
        Time.timeScale = 1f;
    }

    private void OnDestroy()
    {
        if (isShowing) Time.timeScale = 1f;
        if (Instance == this) Instance = null;
    }

    /// <summary>Закрыть вступление и дать матчу продолжиться.</summary>
    public void ContinueIntro()
    {
        if (!isShowing) return;

        if (!showingControls)
        {
            if (controlsAvailableForMatch)
            {
                showingControls = true;
                if (introPanel != null) introPanel.SetActive(false);
                if (controlsPanel != null) controlsPanel.SetActive(true);
                showTimeUnscaled = Time.unscaledTime;
                BlinkHint();
                return;
            }
        }

        isShowing = false;
        showingControls = false;
        if (canvasRoot != null) canvasRoot.SetActive(false);
        resumeInLateUpdate = true;
    }

    /// <summary>Не показывать вступление для следующего запущенного матча (например, рестарта из паузы).</summary>
    public void SkipNextIntro()
    {
        skipNextIntro = true;
    }

    private void ShowIntro(CharacterSkin opponent)
    {
        if (entries == null || entries.Count == 0 || canvasRoot == null) return;

        int count = entries.Count;
        int index = 0;
        if (count > 1)
        {
            do { index = Random.Range(0, count); } while (index == lastEntry);
        }
        lastEntry = index;
        currentEntry = index;

        bool russian = LanguageManager.Instance == null ||
                       LanguageManager.Instance.Current == LanguageManager.Language.Russian;

        labelText.text = LanguageManager.Upper(LanguageManager.Get("intro_opponent"));
        nameText.text = opponent != null ? LanguageManager.Upper(opponent.GetDisplayName(russian)) : string.Empty;
        lineText.text = LanguageManager.Upper(entries.GetLine(index, russian));
        hintText.text = LanguageManager.Upper(LanguageManager.Get("intro_hint"));
        if (controlsTitleText != null)
            controlsTitleText.text = LanguageManager.Upper(LanguageManager.Get("controls_title"));
        if (controlsBodyText != null)
            controlsBodyText.text = LanguageManager.Upper(LanguageManager.Get("controls_text"));
        if (controlsHintText != null)
            controlsHintText.text = LanguageManager.Upper(LanguageManager.Get("intro_hint"));

        bool hasPortrait = opponent != null && opponent.portrait != null;
        portraitImage.sprite = hasPortrait ? opponent.portrait : null;
        portraitImage.enabled = hasPortrait;

        int storyLevel = StoryManager.Instance != null ? StoryManager.Instance.CurrentLevel : -1;
        controlsAvailableForMatch = game != null &&
                                    ShouldShowControls(game.CurrentMode, storyLevel);

        canvasRoot.SetActive(true);
        isShowing = true;
        showingControls = false;
        if (introPanel != null) introPanel.SetActive(true);
        if (controlsPanel != null) controlsPanel.SetActive(false);
        resumeInLateUpdate = false;
        showTimeUnscaled = Time.unscaledTime;
        Time.timeScale = 0f;
        BlinkHint();
    }

    private void BlinkHint()
    {
        Color c = Muted;
        c.a = Mathf.Lerp(0.45f, 1f, (Mathf.Sin(Time.unscaledTime * 5f) + 1f) * 0.5f);
        if (hintText != null) hintText.color = c;
        if (controlsHintText != null) controlsHintText.color = c;
    }

    // ---------------------------------------------------------------- UI

    private void BuildUi()
    {
        Font font = FindPixelFont();
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var canvasObject = new GameObject("MatchIntroCanvas", typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = CanvasSortingOrder;

        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasObject.AddComponent<GraphicRaycaster>();
        canvasRoot = canvasObject;

        RectTransform canvasRect = (RectTransform)canvasObject.transform;

        RectTransform dimRect = CreateRect("Dim", canvasRect);
        Stretch(dimRect);
        var dim = dimRect.gameObject.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, IntroDimAlpha);
        dim.raycastTarget = true;

        RectTransform borderRect = CreateRect("Border", canvasRect);
        borderRect.anchorMin = borderRect.anchorMax = new Vector2(0.5f, 0f);
        borderRect.pivot = new Vector2(0.5f, 0f);
        borderRect.anchoredPosition = new Vector2(0f, 30f);
        borderRect.sizeDelta = new Vector2(1280f, 310f);
        var border = borderRect.gameObject.AddComponent<Image>();
        border.color = Cream;
        border.raycastTarget = true;

        RectTransform panelRect = CreateRect("Panel", borderRect);
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = new Vector2(4f, 4f);
        panelRect.offsetMax = new Vector2(-4f, -4f);
        var panel = panelRect.gameObject.AddComponent<Image>();
        panel.color = PanelColor;
        panel.raycastTarget = true;
        introPanel = panelRect.gameObject;

        // Portrait
        RectTransform frameRect = CreateRect("PortraitFrame", panelRect);
        frameRect.anchorMin = frameRect.anchorMax = new Vector2(0f, 0.5f);
        frameRect.pivot = new Vector2(0f, 0.5f);
        frameRect.anchoredPosition = new Vector2(30f, 0f);
        frameRect.sizeDelta = new Vector2(200f, 200f);
        var frame = frameRect.gameObject.AddComponent<Image>();
        frame.color = Cream;
        frame.raycastTarget = false;

        RectTransform portraitBackRect = CreateRect("PortraitBack", frameRect);
        Stretch(portraitBackRect, 6f);
        var portraitBack = portraitBackRect.gameObject.AddComponent<Image>();
        portraitBack.color = new Color(0.13f, 0.14f, 0.19f, 1f);
        portraitBack.raycastTarget = false;

        RectTransform portraitRect = CreateRect("Portrait", portraitBackRect);
        Stretch(portraitRect);
        portraitImage = portraitRect.gameObject.AddComponent<Image>();
        portraitImage.color = Color.white;
        portraitImage.preserveAspect = true;
        portraitImage.raycastTarget = false;
        portraitImage.enabled = false;

        // Text
        labelText = CreateText("Label", panelRect, font, 20, Amber, TextAnchor.MiddleLeft,
            new Vector2(254f, -22f), new Vector2(986f, 26f));
        nameText = CreateText("Name", panelRect, font, 36, Cream, TextAnchor.MiddleLeft,
            new Vector2(254f, -48f), new Vector2(986f, 50f));
        nameText.gameObject.AddComponent<Outline>();
        var nameOutline = nameText.GetComponent<Outline>();
        nameOutline.effectColor = new Color(0f, 0f, 0f, 0.8f);
        nameOutline.effectDistance = new Vector2(2f, -2f);

        lineText = CreateText("Line", panelRect, font, 28, Color.white, TextAnchor.UpperLeft,
            new Vector2(254f, -112f), new Vector2(986f, 132f));
        lineText.horizontalOverflow = HorizontalWrapMode.Wrap;
        lineText.verticalOverflow = VerticalWrapMode.Overflow;
        lineText.lineSpacing = 1.0f;

        hintText = CreateText("Hint", panelRect, font, 18, Muted, TextAnchor.MiddleLeft,
            new Vector2(254f, -252f), new Vector2(986f, 26f));

        RectTransform dividerRect = CreateRect("Divider", panelRect);
        dividerRect.anchorMin = dividerRect.anchorMax = new Vector2(0f, 1f);
        dividerRect.pivot = new Vector2(0f, 1f);
        dividerRect.anchoredPosition = new Vector2(254f, -102f);
        dividerRect.sizeDelta = new Vector2(986f, 2f);
        var divider = dividerRect.gameObject.AddComponent<Image>();
        divider.color = new Color(0.50f, 0.53f, 0.62f, 0.8f);
        divider.raycastTarget = false;

        // Вторая страница окна — обучение управлению (не для каждого матча).
        RectTransform controlsPanelRect = CreateRect("ControlsPanel", borderRect);
        controlsPanelRect.anchorMin = Vector2.zero;
        controlsPanelRect.anchorMax = Vector2.one;
        controlsPanelRect.offsetMin = new Vector2(4f, 4f);
        controlsPanelRect.offsetMax = new Vector2(-4f, -4f);
        var controlsBack = controlsPanelRect.gameObject.AddComponent<Image>();
        controlsBack.color = PanelColor;
        controlsBack.raycastTarget = true;
        controlsPanel = controlsPanelRect.gameObject;

        controlsTitleText = CreateText("ControlsTitle", controlsPanelRect, font, 34, Amber,
            TextAnchor.MiddleLeft, new Vector2(90f, -24f), new Vector2(1100f, 50f));
        controlsBodyText = CreateText("ControlsBody", controlsPanelRect, font, 26, Color.white,
            TextAnchor.UpperLeft, new Vector2(90f, -92f), new Vector2(1100f, 160f));
        controlsBodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
        controlsBodyText.verticalOverflow = VerticalWrapMode.Overflow;
        controlsBodyText.lineSpacing = 1.0f;
        controlsHintText = CreateText("ControlsHint", controlsPanelRect, font, 18, Muted,
            TextAnchor.MiddleLeft, new Vector2(90f, -258f), new Vector2(1100f, 26f));
        controlsTitleText.text = LanguageManager.Upper(LanguageManager.Get("controls_title"));
        controlsBodyText.text = LanguageManager.Upper(LanguageManager.Get("controls_text"));
        controlsHintText.text = LanguageManager.Upper(LanguageManager.Get("intro_hint"));
        controlsPanel.SetActive(false);

        canvasObject.SetActive(false);
    }

    private static Font FindPixelFont()
    {
        Text[] texts = UnityEngine.Object.FindObjectsByType<Text>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (Text text in texts)
        {
            if (text.font != null &&
                text.font.name.ToLowerInvariant().Contains("boldpixel"))
                return text.font;
        }

        foreach (Text text in texts)
        {
            if (text.font != null) return text.font;
        }

        return null;
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect, float inset = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    private static Text CreateText(string name, Transform parent, Font font, int size, Color color,
        TextAnchor alignment, Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        RectTransform rect = CreateRect(name, parent);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;

        var text = rect.gameObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.supportRichText = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        return text;
    }
}
