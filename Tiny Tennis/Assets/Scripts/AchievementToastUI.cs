using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Всплывающее уведомление о полученном достижении в правом верхнем углу.
/// Создаёт собственный Canvas и показывает очередь из AchievementManager.
/// </summary>
public class AchievementToastUI : MonoBehaviour
{
    public static AchievementToastUI Instance { get; private set; }

    private const int CanvasSortingOrder = 400;
    private const float DisplayDuration = 3.6f;
    private const float FadeInDuration = 0.25f;
    private const float FadeOutDuration = 0.35f;
    private const float SlideInDistance = 40f;

    private static readonly Color BackgroundColor = new Color(0.07f, 0.08f, 0.11f, 0.94f);
    private static readonly Color AccentColor = new Color(1f, 0.82f, 0.36f, 1f);
    private static readonly Color HeaderColor = new Color(1f, 0.82f, 0.36f, 1f);

    private GameObject panelObject;
    private RectTransform panelRect;
    private CanvasGroup panelGroup;
    private Text headerText;
    private Text nameText;
    private Vector2 basePosition;
    private bool showing;
    private float elapsed;
    private string currentAchievementId = string.Empty;

    public bool IsShowing => showing;
    public string CurrentAchievementId => currentAchievementId;
    public string CurrentHeader => headerText != null ? headerText.text : string.Empty;
    public string CurrentText => nameText != null ? nameText.text : string.Empty;
    public RectTransform PanelRect => panelRect;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<AchievementToastUI>() != null) return;
        new GameObject("AchievementToastUI").AddComponent<AchievementToastUI>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        BuildUi();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (!showing)
        {
            if (AchievementManager.Instance != null &&
                AchievementManager.Instance.TryDequeueNotification(out string id))
            {
                Begin(id);
            }

            return;
        }

        elapsed += Time.unscaledDeltaTime;

        float alpha;
        if (elapsed < FadeInDuration)
            alpha = Mathf.Clamp01(elapsed / FadeInDuration);
        else if (elapsed > DisplayDuration - FadeOutDuration)
            alpha = Mathf.Clamp01((DisplayDuration - elapsed) / FadeOutDuration);
        else
            alpha = 1f;

        panelGroup.alpha = alpha;

        float slide = elapsed < FadeInDuration
            ? Mathf.Lerp(SlideInDistance, 0f, Mathf.Clamp01(elapsed / FadeInDuration))
            : 0f;
        panelRect.anchoredPosition = basePosition + new Vector2(slide, 0f);

        if (elapsed >= DisplayDuration)
            End();
    }

    private void Begin(string id)
    {
        showing = true;
        elapsed = 0f;
        currentAchievementId = id;

        headerText.text = LanguageManager.Upper(LanguageManager.Get("achievement_unlocked"));
        nameText.text = LanguageManager.Upper(
            LanguageManager.Get(AchievementManager.GetLocalizationKey(id)));

        panelGroup.alpha = 0f;
        panelRect.anchoredPosition = basePosition + new Vector2(SlideInDistance, 0f);
        panelObject.SetActive(true);
    }

    private void End()
    {
        showing = false;
        elapsed = 0f;
        panelGroup.alpha = 0f;
        panelObject.SetActive(false);
    }

    private void BuildUi()
    {
        Font font = FindPixelFont();
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var canvasObject = new GameObject("AchievementToastCanvas", typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);

        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = CanvasSortingOrder;

        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        panelObject = new GameObject("AchievementToastPanel", typeof(RectTransform));
        panelObject.transform.SetParent(canvasObject.transform, false);
        panelRect = (RectTransform)panelObject.transform;
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(1f, 1f);
        panelRect.pivot = new Vector2(1f, 1f);
        panelRect.sizeDelta = new Vector2(720f, 104f);
        basePosition = new Vector2(-28f, -252f);
        panelRect.anchoredPosition = basePosition;

        var background = panelObject.AddComponent<Image>();
        background.color = BackgroundColor;
        background.raycastTarget = false;

        panelGroup = panelObject.AddComponent<CanvasGroup>();
        panelGroup.alpha = 0f;
        panelGroup.blocksRaycasts = false;
        panelGroup.interactable = false;

        var accentObject = new GameObject("Accent", typeof(RectTransform));
        accentObject.transform.SetParent(panelObject.transform, false);
        var accentRect = (RectTransform)accentObject.transform;
        accentRect.anchorMin = new Vector2(0f, 0f);
        accentRect.anchorMax = new Vector2(0f, 1f);
        accentRect.pivot = new Vector2(0f, 0.5f);
        accentRect.sizeDelta = new Vector2(5f, 0f);
        accentRect.anchoredPosition = Vector2.zero;

        var accent = accentObject.AddComponent<Image>();
        accent.color = AccentColor;
        accent.raycastTarget = false;

        headerText = CreateText("Header", panelObject.transform, font, 18, HeaderColor,
            new Vector2(20f, -10f), new Vector2(670f, 26f));
        nameText = CreateText("Name", panelObject.transform, font, 22, Color.white,
            new Vector2(20f, -38f), new Vector2(670f, 58f));

        panelObject.SetActive(false);
    }

    private static Text CreateText(string name, Transform parent, Font font, int fontSize,
        Color color, Vector2 anchoredPosition, Vector2 size)
    {
        var textObject = new GameObject(name, typeof(RectTransform));
        textObject.transform.SetParent(parent, false);

        var rect = (RectTransform)textObject.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;

        var text = textObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = TextAnchor.MiddleLeft;
        text.supportRichText = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        text.text = string.Empty;

        var outline = textObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
        outline.effectDistance = new Vector2(2f, -2f);

        return text;
    }

    private static Font FindPixelFont()
    {
        Text[] texts = FindObjectsByType<Text>(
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
}
