using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Крупная трясущаяся надпись вверху экрана с указанием, кому присуждено очко.
/// Создаётся сама при запуске сцены.
/// </summary>
public class PointBannerUI : MonoBehaviour
{
    public static PointBannerUI Instance { get; private set; }

    private const int CanvasSortingOrder = 90;
    private const int FontSize = 80;
    private const float DisplayDuration = 1.25f;
    private const float FadeDuration = 0.3f;
    private const float ShakeAmplitude = 10f;
    private const float ShakeAngle = 1.6f;

    private GameManager game;
    private bool subscribed;
    private bool isShowing;
    private int appliedSerial = -1;
    private float elapsed;
    private GameObject textObject;
    private RectTransform textRect;
    private Text bannerText;
    private CanvasGroup bannerGroup;
    private Vector2 baseAnchoredPosition;

    public bool IsShowing => isShowing;
    public string CurrentText => bannerText != null ? bannerText.text : string.Empty;
    public Vector2 CurrentShakeOffset =>
        textRect != null ? textRect.anchoredPosition - baseAnchoredPosition : Vector2.zero;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (UnityEngine.Object.FindFirstObjectByType<PointBannerUI>() != null) return;
        new GameObject("PointBannerUI").AddComponent<PointBannerUI>();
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

    private void Start()
    {
        BindGame();
    }

    private void BindGame()
    {
        if (subscribed) return;
        if (game == null) game = GameManager.Instance;
        if (game == null) return;

        game.PointAwarded += HandlePointAwarded;
        appliedSerial = game.MatchSerial;
        subscribed = true;
    }

    private void OnDestroy()
    {
        if (subscribed && game != null) game.PointAwarded -= HandlePointAwarded;
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (!subscribed) BindGame();
        if (game == null) return;

        if (game.MatchSerial != appliedSerial)
        {
            appliedSerial = game.MatchSerial;
            if (isShowing) Hide();
        }

        if (!isShowing) return;

        if (!game.MatchStarted)
        {
            Hide();
            return;
        }

        UpdateBanner();
    }

    private void HandlePointAwarded(bool playerWonPoint)
    {
        if (bannerText == null) return;
        if (game == null) game = GameManager.Instance;
        if (game != null) appliedSerial = game.MatchSerial;

        string key = playerWonPoint ? "point_player" : "point_bot";
        bannerText.text = LanguageManager.Upper(LanguageManager.Get(key));

        elapsed = 0f;
        isShowing = true;
        textObject.SetActive(true);
        textRect.anchoredPosition = baseAnchoredPosition;
        textRect.localEulerAngles = Vector3.zero;
        bannerGroup.alpha = 1f;
        Shake();
    }

    private void UpdateBanner()
    {
        elapsed += Time.deltaTime;
        if (elapsed >= DisplayDuration)
        {
            Hide();
            return;
        }

        float remaining = DisplayDuration - elapsed;
        bannerGroup.alpha = Mathf.Clamp01(remaining / FadeDuration);
        Shake();
    }

    private void Shake()
    {
        float progress = Mathf.Clamp01(elapsed / DisplayDuration);
        float amplitude = ShakeAmplitude * Mathf.Lerp(1f, 0.65f, progress);
        Vector2 offset = Random.insideUnitCircle * amplitude;
        textRect.anchoredPosition = baseAnchoredPosition + offset;
        textRect.localEulerAngles = new Vector3(0f, 0f, Random.Range(-ShakeAngle, ShakeAngle));
    }

    private void Hide()
    {
        isShowing = false;
        if (textObject != null) textObject.SetActive(false);
        if (textRect != null)
        {
            textRect.anchoredPosition = baseAnchoredPosition;
            textRect.localEulerAngles = Vector3.zero;
        }
    }

    private void BuildUi()
    {
        Font font = FindPixelFont();
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var canvasObject = new GameObject("PointBannerCanvas", typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = CanvasSortingOrder;

        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        var textGo = new GameObject("BannerText", typeof(RectTransform));
        textGo.transform.SetParent(canvasObject.transform, false);
        textRect = (RectTransform)textGo.transform;
        textRect.anchorMin = textRect.anchorMax = new Vector2(0.5f, 1f);
        textRect.pivot = new Vector2(0.5f, 1f);
        textRect.anchoredPosition = new Vector2(0f, -34f);
        textRect.sizeDelta = new Vector2(1700f, 110f);
        baseAnchoredPosition = textRect.anchoredPosition;

        bannerText = textGo.AddComponent<Text>();
        bannerText.font = font;
        bannerText.fontSize = FontSize;
        bannerText.color = Color.white;
        bannerText.alignment = TextAnchor.MiddleCenter;
        bannerText.supportRichText = false;
        bannerText.horizontalOverflow = HorizontalWrapMode.Overflow;
        bannerText.verticalOverflow = VerticalWrapMode.Overflow;
        bannerText.raycastTarget = false;

        var outline = textGo.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
        outline.effectDistance = new Vector2(3f, -3f);

        bannerGroup = textGo.AddComponent<CanvasGroup>();
        bannerGroup.alpha = 1f;
        bannerGroup.blocksRaycasts = false;

        textGo.SetActive(false);
        textObject = textGo;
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
}
