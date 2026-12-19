using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Затемнение экрана для переходов истории и вступительный текст новой игры.
/// Текст появляется слово за словом; продолжение — только Пробел / Enter.
/// </summary>
public class StoryTransitionManager : MonoBehaviour
{
    public static StoryTransitionManager Instance { get; private set; }

    private const string StoryResourcePath = "StoryTextData";
    private const int CanvasSortingOrder = 300;
    private const float FadeInDuration = 0.35f;
    private const float FadeOutDuration = 0.35f;
    private const float WordInterval = 0.14f;
    private const float InputGuardSeconds = 0.15f;
    private const int StoryFontSize = 48;
    private const float StoryWidth = 1500f;
    private const float StoryHeight = 820f;
    private const float HintBottom = 40f;

    private static readonly Color StoryColor = new Color(0.96f, 0.92f, 0.82f, 1f);
    private static readonly Color HintColor = new Color(0.70f, 0.73f, 0.78f, 1f);

    private enum State
    {
        Idle,
        FadeIn,
        Typing,
        Waiting,
        FadeOut
    }

    private State state = State.Idle;
    private StoryTextData storyData;
    private GameObject canvasRoot;
    private Image blackout;
    private Text storyText;
    private Text hintText;
    private EventSystem eventSystem;
    private bool eventSystemWasActive;
    private Action actionAtBlack;
    private Action actionAfterStory;
    private StoryTextKind currentTextKind = StoryTextKind.Prologue;
    private bool storyEnabled;
    private float fadeAlpha;
    private float wordTimer;
    private float showTime;
    private List<string> tokens;
    private int revealedTokens;
    private string fullStoryText = string.Empty;

    public bool IsBusy => state != State.Idle;
    public bool IsShowingStory => state == State.Typing || state == State.Waiting;
    public string CurrentStoryText => storyText != null ? storyText.text : string.Empty;
    public int RevealedWordCount => revealedTokens;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (UnityEngine.Object.FindFirstObjectByType<StoryTransitionManager>() != null) return;
        new GameObject("StoryTransitionManager").AddComponent<StoryTransitionManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        storyData = Resources.Load<StoryTextData>(StoryResourcePath);
        if (storyData == null)
            Debug.LogWarning("[StoryTransition] Не найден StoryTextData — текстовая вставка отключена");
        BuildUi();
    }

    private void OnDestroy()
    {
        RestoreEventSystem();
        if (Instance == this) Instance = null;
    }

    /// <summary>Затемнить экран, показать выбранный сюжетный текст и после него выполнить действие.</summary>
    public bool PlayStoryText(StoryTextKind kind, Action callbackAfterStory)
    {
        if (state != State.Idle || storyData == null || kind == StoryTextKind.None) return false;

        bool russian = LanguageManager.Instance == null ||
                       LanguageManager.Instance.Current == LanguageManager.Language.Russian;
        if (string.IsNullOrWhiteSpace(storyData.GetText(kind, russian))) return false;

        currentTextKind = kind;
        return Begin(true, callbackAfterStory);
    }

    /// <summary>Плавно затемнить экран, выполнить запуск уровня на чёрном и вернуть изображение.</summary>
    public bool PlayLevelTransition(Action callbackAtBlack)
    {
        if (state != State.Idle) return false;
        return Begin(false, callbackAtBlack);
    }

    /// <summary>Пропустить печать (если она идёт) или закрыть вступление после неё.</summary>
    public void Advance()
    {
        if (state == State.Typing)
        {
            revealedTokens = tokens != null ? tokens.Count : 0;
            RefreshStoryText();
            state = State.Waiting;
            return;
        }

        if (state == State.Waiting)
        {
            if (storyText != null) storyText.gameObject.SetActive(false);
            if (hintText != null) hintText.gameObject.SetActive(false);
            state = State.FadeOut;

            Action callback = actionAfterStory;
            actionAfterStory = null;
            if (callback != null) callback();
        }
    }

    private bool Begin(bool showStory, Action callbackAtBlack)
    {
        if (state != State.Idle) return false;

        storyEnabled = showStory;
        actionAtBlack = showStory ? null : callbackAtBlack;
        actionAfterStory = showStory ? callbackAtBlack : null;
        fadeAlpha = 0f;
        wordTimer = 0f;
        revealedTokens = 0;
        tokens = null;
        fullStoryText = string.Empty;
        state = State.FadeIn;

        if (storyText != null) storyText.gameObject.SetActive(false);
        if (hintText != null) hintText.gameObject.SetActive(false);
        if (blackout != null) blackout.color = new Color(0f, 0f, 0f, 0f);
        if (canvasRoot != null) canvasRoot.SetActive(true);
        BlockEventSystem();
        return true;
    }

    private void Update()
    {
        if (state == State.Idle) return;

        float dt = Time.unscaledDeltaTime;
        switch (state)
        {
            case State.FadeIn:
                fadeAlpha = Mathf.MoveTowards(fadeAlpha, 1f, dt / FadeInDuration);
                ApplyBlackout();
                if (fadeAlpha >= 1f)
                {
                    Action callback = actionAtBlack;
                    actionAtBlack = null;

                    if (storyEnabled)
                    {
                        BeginStory();
                    }
                    else
                    {
                        state = State.FadeOut;
                        if (callback != null) callback();
                    }
                }
                break;

            case State.Typing:
                UpdateTyping(dt);
                HandleKeyInput();
                break;

            case State.Waiting:
                HandleKeyInput();
                break;

            case State.FadeOut:
                fadeAlpha = Mathf.MoveTowards(fadeAlpha, 0f, dt / FadeOutDuration);
                ApplyBlackout();
                if (fadeAlpha <= 0f) Finish();
                break;
        }

        if (state == State.Typing || state == State.Waiting) UpdateHint();
    }

    private void HandleKeyInput()
    {
        if (Time.unscaledTime - showTime < InputGuardSeconds) return;

        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) ||
            Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            Advance();
        }
    }

    private void UpdateTyping(float deltaTime)
    {
        if (tokens == null || revealedTokens >= tokens.Count)
        {
            state = State.Waiting;
            return;
        }

        wordTimer += deltaTime;
        bool changed = false;
        while (wordTimer >= WordInterval && revealedTokens < tokens.Count)
        {
            wordTimer -= WordInterval;
            revealedTokens++;
            changed = true;
        }

        if (changed) RefreshStoryText();
        if (revealedTokens >= tokens.Count) state = State.Waiting;
    }

    private void BeginStory()
    {
        bool russian = LanguageManager.Instance == null ||
                       LanguageManager.Instance.Current == LanguageManager.Language.Russian;
        fullStoryText = storyData != null
            ? LanguageManager.Upper(storyData.GetText(currentTextKind, russian))
            : string.Empty;
        tokens = Tokenize(fullStoryText);
        revealedTokens = tokens.Count > 0 ? 1 : 0;
        wordTimer = 0f;
        showTime = Time.unscaledTime;
        RefreshStoryText();

        if (hintText != null)
        {
            hintText.text = LanguageManager.Upper(LanguageManager.Get("intro_hint"));
            hintText.gameObject.SetActive(true);
        }

        if (storyText != null) storyText.gameObject.SetActive(true);
        state = revealedTokens >= tokens.Count ? State.Waiting : State.Typing;
    }

    private void RefreshStoryText()
    {
        if (storyText == null || tokens == null) return;

        int visibleCount = Mathf.Clamp(revealedTokens, 0, tokens.Count);
        var builder = new StringBuilder();
        for (int i = 0; i < visibleCount; i++) builder.Append(tokens[i]);

        if (visibleCount < tokens.Count)
        {
            builder.Append("<color=#000000>");
            for (int i = visibleCount; i < tokens.Count; i++) builder.Append(tokens[i]);
            builder.Append("</color>");
        }

        storyText.text = builder.ToString();
    }

    private void UpdateHint()
    {
        if (hintText == null) return;
        Color color = HintColor;
        color.a = Mathf.Lerp(0.35f, 1f, (Mathf.Sin(Time.unscaledTime * 5f) + 1f) * 0.5f);
        hintText.color = color;
    }

    private static List<string> Tokenize(string text)
    {
        var result = new List<string>();
        if (string.IsNullOrEmpty(text)) return result;

        int index = 0;
        while (index < text.Length)
        {
            while (index < text.Length && char.IsWhiteSpace(text[index])) index++;
            if (index >= text.Length) break;

            int start = index;
            while (index < text.Length && !char.IsWhiteSpace(text[index])) index++;
            while (index < text.Length && char.IsWhiteSpace(text[index])) index++;
            result.Add(text.Substring(start, index - start));
        }

        return result;
    }

    private void ApplyBlackout()
    {
        if (blackout != null) blackout.color = new Color(0f, 0f, 0f, fadeAlpha);
    }

    private void Finish()
    {
        state = State.Idle;
        actionAtBlack = null;
        actionAfterStory = null;
        storyEnabled = false;
        tokens = null;
        fullStoryText = string.Empty;
        if (storyText != null) storyText.gameObject.SetActive(false);
        if (hintText != null) hintText.gameObject.SetActive(false);
        if (canvasRoot != null) canvasRoot.SetActive(false);
        RestoreEventSystem();
    }

    private void BlockEventSystem()
    {
        if (eventSystem == null) eventSystem = EventSystem.current;
        if (eventSystem == null) return;

        eventSystemWasActive = eventSystem.gameObject.activeSelf;
        eventSystem.SetSelectedGameObject(null);
        eventSystem.gameObject.SetActive(false);
    }

    private void RestoreEventSystem()
    {
        if (eventSystem == null) return;
        eventSystem.gameObject.SetActive(eventSystemWasActive);
        eventSystem = null;
    }

    private void BuildUi()
    {
        Font font = FindPixelFont();
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var canvasObject = new GameObject("StoryTransitionCanvas", typeof(RectTransform));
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

        RectTransform blackoutRect = CreateRect("Blackout", canvasRect);
        Stretch(blackoutRect);
        blackout = blackoutRect.gameObject.AddComponent<Image>();
        blackout.color = new Color(0f, 0f, 0f, 0f);
        blackout.raycastTarget = true;

        RectTransform textRect = CreateRect("StoryText", canvasRect);
        textRect.anchorMin = textRect.anchorMax = new Vector2(0.5f, 0.5f);
        textRect.pivot = new Vector2(0.5f, 0.5f);
        textRect.anchoredPosition = Vector2.zero;
        textRect.sizeDelta = new Vector2(StoryWidth, StoryHeight);
        storyText = textRect.gameObject.AddComponent<Text>();
        storyText.font = font;
        storyText.fontSize = StoryFontSize;
        storyText.color = StoryColor;
        storyText.alignment = TextAnchor.MiddleCenter;
        storyText.supportRichText = true;
        storyText.horizontalOverflow = HorizontalWrapMode.Wrap;
        storyText.verticalOverflow = VerticalWrapMode.Overflow;
        storyText.lineSpacing = 1.1f;
        storyText.raycastTarget = false;

        RectTransform hintRect = CreateRect("StoryHint", canvasRect);
        hintRect.anchorMin = hintRect.anchorMax = new Vector2(0.5f, 0f);
        hintRect.pivot = new Vector2(0.5f, 0f);
        hintRect.anchoredPosition = new Vector2(0f, HintBottom);
        hintRect.sizeDelta = new Vector2(1400f, 32f);
        hintText = hintRect.gameObject.AddComponent<Text>();
        hintText.font = font;
        hintText.fontSize = 24;
        hintText.color = HintColor;
        hintText.alignment = TextAnchor.MiddleCenter;
        hintText.horizontalOverflow = HorizontalWrapMode.Overflow;
        hintText.verticalOverflow = VerticalWrapMode.Overflow;
        hintText.supportRichText = false;
        hintText.raycastTarget = false;

        storyText.gameObject.SetActive(false);
        hintText.gameObject.SetActive(false);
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

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
