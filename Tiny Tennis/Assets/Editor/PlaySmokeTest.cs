using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Проверка «а игра-то запускается?» — без человека и без картинки.
///
/// Запускается так:
///   Unity.exe -batchmode -nographics -projectPath ... -executeMethod PlaySmokeTest.Run
/// (без -quit: тест сам выйдет, когда закончит)
///
/// Скрипт входит в Play Mode, жмёт кнопки меню программно и проверяет:
///   1. главное меню показано, HUD скрыт;
///   2. стартовое меню: История и Противостояние вместо Singleplayer/Multiplayer;
///   3. настройки: кнопки разрешения и языка, слайдеры и тумблер из спрайтов buttons, белый текст;
///   4. выбор персонажа стартует матч, меню скрывается, скины применены;
///   5. игрок получил north-клипы, бот — south;
///   6. окно обучения управлению и звуки интерфейса созданы;
///   7. возврат в меню останавливает матч.
/// </summary>
[InitializeOnLoad]
public static class PlaySmokeTest
{
    private const string PrefsKey = "TT_SmokeTestStage";
    private const string StoryPrefsKey = "Story_MaxUnlockedLevel";
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    private static readonly StringBuilder report = new StringBuilder();
    private static int frames;
    private static int stage;
    private static int failures;
    private static bool playSeen;
    private static float playStartedAt;
    private static int waitUntilFrame;
    private static float waitUntilTime;
    private static int captureIndex;
    private static string captureDir;
    private static int savedStoryMaxUnlocked;
    private static readonly Dictionary<string, int> savedAchievementPrefs = new Dictionary<string, int>();
    private static readonly Dictionary<string, int> savedIntSettings = new Dictionary<string, int>();
    private static readonly Dictionary<string, float> savedFloatSettings = new Dictionary<string, float>();
    private static readonly HashSet<string> absentSettingPrefs = new HashSet<string>();

    private static readonly string[] IntSettingPrefs = BuildIntSettingPrefs();

    private static readonly string[] FloatSettingPrefs =
    {
        "Settings_MusicVolume", "Settings_SoundsVolume"
    };
    private static int storyPhase;
    private static bool storySawPrologue;

    private static string[] BuildIntSettingPrefs()
    {
        var result = new List<string>
        {
            "Settings_Language", "Settings_Fullscreen", "Settings_Resolution"
        };
        result.AddRange(InputBindings.GetAllPrefsKeys());
        return result.ToArray();
    }

    static PlaySmokeTest()
    {
        EditorApplication.update += Tick;
    }

    [MenuItem("Tools/Tiny Tennis/Run Play Smoke Test")]
    public static void RunFromMenu()
    {
        Run();
    }

    public static void Run()
    {
        report.Clear();
        frames = 0;
        stage = 0;
        failures = 0;
        playSeen = false;
        storyPhase = 0;
        storySawPrologue = false;

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        EditorPrefs.SetInt(PrefsKey, 1);
        Log("Entering play mode...");
        EditorApplication.isPlaying = true;
    }

    private static void Tick()
    {
        if (EditorPrefs.GetInt(PrefsKey, 0) == 0) return;

        // Ждём, пока EditorApplication.isPlaying реально станет true
        if (!EditorApplication.isPlaying) return;

        // Автотест не должен застревать на вступительной реплике соперника.
        if (MatchIntroManager.Instance != null && MatchIntroManager.Instance.IsShowing)
            MatchIntroManager.Instance.ContinueIntro();

        if (!playSeen)
        {
            playSeen = true;
            playStartedAt = (float)EditorApplication.timeSinceStartup;
            savedStoryMaxUnlocked = PlayerPrefs.GetInt(StoryPrefsKey, 0);
            CaptureAchievementPrefs();
            CaptureSettingsPrefs();
        }
        else if ((float)EditorApplication.timeSinceStartup - playStartedAt > 120f)
        {
            Log("!! timeout: тест не дошёл до конца за 120 секунд");
            failures++;
            Finish(1);
            return;
        }

        frames++;

        if (frames < waitUntilFrame) return;
        if ((float)EditorApplication.timeSinceStartup < waitUntilTime) return;

        // Даём сцене пару кадров на Awake/Start
        if (stage == 0 && frames < 10) return;

        try
        {
            switch (stage)
            {
                case 0: StageInitial(); break;
                case 1: StageSettings(); break;
                case 2: StageLanguage(); break;
                case 3: StageNavigate(); break;
                case 4: StageChooseCharacter(); break;
                case 5: StageScoreSet(); break;
                case 6: StageMatchOver(); break;
                case 7: StageSecondMatch(); break;
                case 8: StageStory(); break;
                default: return;
            }
        }
        catch (Exception e)
        {
            Log("!! EXCEPTION: " + e);
            failures++;
            Finish(1);
            return;
        }
    }

    private static void StageInitial()
    {
        stage = 1;
        Log("--- stage: initial ---");

        Check(MainMenuManager.Instance != null, "MainMenuManager.Instance есть");
        Check(GameManager.Instance != null, "GameManager.Instance есть");

        SteamManager steam = SteamManager.Instance;
        Check(steam != null, "SteamManager создан");
        Check(steam != null && steam.InitAttempted, "Инициализация Steam была запущена");
        Check(steam != null && steam.InitResultCode >= 0,
            "steam_api64.dll загружен (код инициализации: " +
            (steam != null ? steam.InitResultCode : -1) + ")");

        GameObject menu = FindAny("MainMenu");
        GameObject hud = FindAny("GameplayHUD");
        GameObject root = FindAny("MainMenuRoot");

        Check(menu != null && menu.activeSelf, "Canvas меню активен");
        Check(hud != null && !hud.activeSelf, "HUD скрыт в меню");
        Check(root != null && root.activeSelf, "MainMenuRoot показан");

        // Стартовый экран
        var startScreen = UnityEngine.Object.FindFirstObjectByType<StartScreen>();
        Check(startScreen != null, "Стартовый экран найден");
        if (startScreen != null)
        {
            Check(startScreen.gameObject.activeSelf, "Стартовый экран показан на запуске");

            GameObject titleObject = null;
            foreach (Text text in startScreen.GetComponentsInChildren<Text>(true))
                if (text.text == "TINY TENNIS") { titleObject = text.gameObject; break; }

            Check(titleObject != null && titleObject.GetComponent<Text>().fontSize >= 180,
                "Заголовок стартового экрана крупный");

            int startNotUpper = 0;
            bool anyButtonPrompt = false;
            foreach (Text text in startScreen.GetComponentsInChildren<Text>(true))
            {
                if (!string.IsNullOrEmpty(text.text) && text.text != text.text.ToUpperInvariant()) startNotUpper++;
                if (text.text.Contains("КНОПКУ") || text.text.Contains("BUTTON")) anyButtonPrompt = true;
            }
            Check(startNotUpper == 0, "Стартовый экран: весь текст в верхнем регистре");
            Check(anyButtonPrompt, "Стартовый экран: «Нажмите любую кнопку»");

            startScreen.Begin();
            waitUntilTime = (float)EditorApplication.timeSinceStartup + 2.5f;
        }

        CheckButtonStructure("Button \"Start Game\"");
        CheckButtonStructure("Button \"Exit\"");
        CheckButtonStructure("Button \"Confirm Selection\"");

        GameObject startGamePanel = FindAny("StartGamePanel");
        bool hasStoryButton = false, hasVersusButton = false;
        bool hasSingleplayerButton = false, hasMultiplayerButton = false;
        if (startGamePanel != null)
        {
            foreach (Button button in startGamePanel.GetComponentsInChildren<Button>(true))
            {
                switch (button.gameObject.name)
                {
                    case "Button \"Story\"": hasStoryButton = true; break;
                    case "Button \"Versus\"": hasVersusButton = true; break;
                    case "Button \"Singleplayer\"": hasSingleplayerButton = true; break;
                    case "Button \"Multiplayer\"": hasMultiplayerButton = true; break;
                }
            }
        }
        Check(startGamePanel != null && hasStoryButton, "После Start Game есть История");
        Check(startGamePanel != null && hasVersusButton, "После Start Game есть Противостояние");
        Check(!hasSingleplayerButton && !hasMultiplayerButton,
            "Кнопок Singleplayer/Multiplayer после Start Game нет");

        GameObject multiplayerPanel = FindAny("MultiplayerPanel");
        bool multiplayerHasTournament = false;
        if (multiplayerPanel != null)
        {
            foreach (Button button in multiplayerPanel.GetComponentsInChildren<Button>(true))
                if (button.gameObject.name == "Button \"Tournament\"")
                    multiplayerHasTournament = true;
        }
        Check(!multiplayerHasTournament, "В мультиплеере нет кнопки «Турнир»");

        Check(UISoundManager.Instance != null, "UISoundManager создан");
        Check(Resources.Load<AudioClip>("Audio/UI/ui_hover") != null &&
              Resources.Load<AudioClip>("Audio/UI/ui_click") != null,
            "Звуки наведения и нажатия загружены");
        GameObject startButtonObject = FindAny("Button \"Start Game\"");
        Check(startButtonObject != null && startButtonObject.GetComponent<MenuButtonSound>() != null,
            "Звук интерфейса навешен на кнопки");

        Check(FindAny("ControlsPanel") != null && FindAny("ControlsTitle") != null &&
              FindAny("ControlsBody") != null,
            "Окно обучения управлению создано");
        Text controlsBody = FindAny("ControlsBody") != null
            ? FindAny("ControlsBody").GetComponent<Text>()
            : null;
        Check(controlsBody != null &&
              controlsBody.text == LanguageManager.Upper(InputBindings.GetControlsText()),
            "Текст окна обучения берёт текущие клавиши и в верхнем регистре");
        Check(MatchIntroManager.ShouldShowControls(GameMode.Story, 0),
            "Обучение: показывается на первом уровне истории");
        Check(!MatchIntroManager.ShouldShowControls(GameMode.Story, 1),
            "Обучение: не показывается на следующих уровнях истории");
        Check(MatchIntroManager.ShouldShowControls(GameMode.SingleplayerVersus, 5),
            "Обучение: показывается каждый раз в Противостоянии");
        Check(!MatchIntroManager.ShouldShowControls(GameMode.SingleplayerTournament, 0),
            "Обучение: не показывается в турнире");

        Capture("menu_main");
    }

    /// <summary>У кнопки должен быть ровно один графический компонент и ни одного ребёнка.</summary>
    private static void CheckButtonStructure(string name)
    {
        GameObject button = FindAny(name);
        if (button == null)
        {
            Log("  FAIL кнопка не найдена: " + name);
            return;
        }

        var graphics = button.GetComponents<Graphic>();
        var raw = button.GetComponent<RawImage>();

        Check(graphics.Length == 1, $"{name}: графических компонентов={graphics.Length} (ожидается 1)");
        Check(button.transform.childCount == 0, $"{name}: дочерних объектов={button.transform.childCount} (ожидается 0)");
        Check(raw != null && raw.uvRect == new Rect(0f, 0f, 1f, 1f), $"{name}: RawImage на всю текстуру");
    }

    /// <summary>Экранный прямоугольник элемента HUD.</summary>
    private static Rect ScreenRectOf(Transform root, string name)
    {
        Transform target = root.Find(name);
        if (target == null) return new Rect(0f, 0f, 0f, 0f);

        var rectTransform = (RectTransform)target;
        var corners = new Vector3[4];
        rectTransform.GetWorldCorners(corners);
        return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
    }

    private static void StageSettings()
    {
        stage = 2;
        Log("--- stage: settings ---");

        GameObject startScreenObject = FindAny("StartScreen");
        Check(startScreenObject != null && !startScreenObject.activeSelf, "Стартовый экран скрылся после перехода");

        MainMenuManager.Instance.OpenSettings();
        Check(FindAny("SettingsPanel").activeSelf, "SettingsPanel открыт");

        var settings = UnityEngine.Object.FindFirstObjectByType<SettingsManager>();
        Check(settings != null, "SettingsManager найден");

        GameObject settingsPanel = FindAny("SettingsPanel");
        Check(FindAny("Dropdown \"Resolution\"") == null, "Дропдаун разрешения удалён");
        Check(FindAny("Dropdown \"Language\"") == null, "Дропдаун языка удалён");

        // --- Настройки используют спрайты из buttons
        Button[] resolutionButtons = settingsPanel != null
            ? settingsPanel.GetComponentsInChildren<Button>(true)
                .Where(b => b.gameObject.name.StartsWith("TT_Resolution_", StringComparison.Ordinal))
                .ToArray()
            : new Button[0];
        Check(resolutionButtons.Length == SettingsManager.Resolutions.Length,
            "Кнопок разрешения: " + resolutionButtons.Length);

        Button[] languageButtons = settingsPanel != null
            ? settingsPanel.GetComponentsInChildren<Button>(true)
                .Where(b => b.gameObject.name.StartsWith("TT_Language_", StringComparison.Ordinal))
                .ToArray()
            : new Button[0];
        Check(languageButtons.Length == 2, "Кнопок языка: " + languageButtons.Length);

        if (settingsPanel != null)
        {
            bool russian = LanguageManager.Instance == null ||
                           LanguageManager.Instance.Current == LanguageManager.Language.Russian;
            string suffix = russian ? "_ru" : "_en";
            string[] resolutionKeys =
            {
                "1920x1080", "1280x720", "1024x768", "1280x1024", "800x600"
            };
            bool hasAllResolutionSprites = true;
            foreach (string key in resolutionKeys)
            {
                bool found = false;
                foreach (Button button in resolutionButtons)
                {
                    RawImage raw = button.GetComponent<RawImage>();
                    if (raw != null && raw.texture != null &&
                        raw.texture.name.EndsWith("btn_res_" + key + suffix, StringComparison.Ordinal))
                    {
                        found = true;
                        break;
                    }
                }
                if (!found) hasAllResolutionSprites = false;
            }
            Check(hasAllResolutionSprites, "Все кнопки разрешения берут спрайты из buttons");

            string[] languageKeys = { "language_ru", "language_en" };
            for (int i = 0; i < languageKeys.Length; i++)
            {
                Button languageButton = languageButtons.FirstOrDefault(b =>
                    b.gameObject.name == "TT_Language_" + i);
                RawImage raw = languageButton != null
                    ? languageButton.GetComponent<RawImage>()
                    : null;
                Check(raw != null && raw.texture != null &&
                      raw.texture.name.EndsWith("btn_" + languageKeys[i] + suffix, StringComparison.Ordinal),
                    "Кнопка языка " + i + " использует спрайт из buttons");
            }

            int currentLanguage = LanguageManager.Instance != null
                ? (int)LanguageManager.Instance.Current
                : PlayerPrefs.GetInt("Settings_Language", 0);
            bool languageMarkersOk = languageButtons.Length == 2;
            foreach (Button languageButton in languageButtons)
            {
                Transform marker = languageButton.transform.Find("SelectedLine");
                int index = languageButton.gameObject.name == "TT_Language_0" ? 0 : 1;
                if (marker == null || marker.gameObject.activeSelf != (index == currentLanguage))
                    languageMarkersOk = false;
            }
            Check(languageMarkersOk, "Подсвечен текущий язык");

            Slider[] sliders = settingsPanel.GetComponentsInChildren<Slider>(true);
            Check(sliders.Length == 2, "Слайдеров настроек: " + sliders.Length);
            foreach (Slider slider in sliders)
            {
                Image backgroundImage = slider.transform.Find("Background")?.GetComponent<Image>();
                Image fillImage = slider.fillRect != null ? slider.fillRect.GetComponent<Image>() : null;
                Image handleImage = slider.handleRect != null ? slider.handleRect.GetComponent<Image>() : null;
                Check(backgroundImage != null && backgroundImage.sprite != null &&
                      backgroundImage.sprite.name == "slider_track",
                    "Дорожка слайдера из buttons");
                Check(fillImage != null && fillImage.sprite != null &&
                      fillImage.sprite.name == "slider_track",
                    "Заполнение слайдера из buttons");
                Check(handleImage != null && handleImage.sprite != null &&
                      handleImage.sprite.name == "slider_handle",
                    "Ползунок слайдера из buttons");
            }

            Transform fullscreenTransform = settingsPanel.transform.Find("Toggle \"Fullscreen\"");
            Toggle fullscreen = fullscreenTransform != null
                ? fullscreenTransform.GetComponent<Toggle>()
                : null;
            Image toggleBackground = fullscreen != null ? fullscreen.targetGraphic as Image : null;
            Image toggleCheckmark = fullscreen != null ? fullscreen.graphic as Image : null;
            Check(toggleBackground != null && toggleBackground.sprite != null &&
                  toggleBackground.sprite.name == "toggle_off",
                "Тумблер fullscreen использует пустой чекбокс из buttons");
            Check(toggleCheckmark != null && toggleCheckmark.sprite != null &&
                  toggleCheckmark.sprite.name == "toggle_on",
                "Тумблер fullscreen использует чекбокс с крестиком из buttons");

            Text[] settingsTexts = settingsPanel.GetComponentsInChildren<Text>(true);
            int notWhite = 0, notUpper = 0;
            foreach (Text text in settingsTexts)
            {
                if (text.color.r < 0.95f || text.color.g < 0.95f || text.color.b < 0.95f) notWhite++;
                if (!string.IsNullOrEmpty(text.text) && text.text != text.text.ToUpperInvariant()) notUpper++;
            }
            Check(settingsTexts.Length > 0 && notWhite == 0,
                "Весь текст настроек белый, исключений: " + notWhite);
            Check(notUpper == 0, "Весь текст настроек в верхнем регистре, исключений: " + notUpper);

            Image settingsBackground = settingsPanel.GetComponent<Image>();
            Check(settingsBackground != null && settingsBackground.color.r < 0.2f &&
                  settingsBackground.color.g < 0.2f && settingsBackground.color.b < 0.2f &&
                  settingsBackground.color.a > 0.5f,
                "Фон настроек затемнён для белого текста");
        }

        // --- Клик по кнопке действительно меняет разрешение и подсветку
        if (settings != null && resolutionButtons.Length > 0)
        {
            int original = settings.ResolutionIndex;
            int target = (original + 1) % SettingsManager.Resolutions.Length;
            Button targetButton = resolutionButtons.FirstOrDefault(b =>
                b.gameObject.name.StartsWith($"TT_Resolution_{target}_", StringComparison.Ordinal));
            Button originalButton = resolutionButtons.FirstOrDefault(b =>
                b.gameObject.name.StartsWith($"TT_Resolution_{original}_", StringComparison.Ordinal));
            Check(targetButton != null && originalButton != null,
                "Кнопки разрешения привязаны к индексам");

            if (targetButton != null)
            {
                targetButton.onClick.Invoke();
                Check(settings.ResolutionIndex == target, "Кнопка разрешения применяет индекс " + target);
                Transform marker = targetButton.transform.Find("SelectedLine");
                Check(marker != null && marker.gameObject.activeSelf,
                    "Выбранное разрешение подсвечено");
            }

            if (originalButton != null)
            {
                originalButton.onClick.Invoke();
                Check(settings.ResolutionIndex == original, "Разрешение возвращено");
            }
        }

        // --- Кнопки языка действительно переключают язык и подсветку
        if (settings != null && languageButtons.Length == 2 &&
            LanguageManager.Instance != null)
        {
            LanguageManager manager = LanguageManager.Instance;
            int originalLanguage = (int)manager.Current;
            int targetLanguage = 1 - originalLanguage;
            Button targetButton = languageButtons.FirstOrDefault(b =>
                b.gameObject.name == "TT_Language_" + targetLanguage);
            Button originalButton = languageButtons.FirstOrDefault(b =>
                b.gameObject.name == "TT_Language_" + originalLanguage);
            Check(targetButton != null && originalButton != null,
                "Кнопки языка привязаны к индексам");

            if (targetButton != null)
            {
                targetButton.onClick.Invoke();
                Check((int)manager.Current == targetLanguage,
                    "Кнопка языка переключает язык");
                Transform marker = targetButton.transform.Find("SelectedLine");
                Check(marker != null && marker.gameObject.activeSelf,
                    "Выбранный язык подсвечен");
                Check(LocalizedText.Compose("start_game", "") ==
                      (targetLanguage == 1 ? "Start Game" : "Начать игру"),
                    "Текст интерфейса сменил язык");
            }

            if (originalButton != null)
            {
                originalButton.onClick.Invoke();
                Check((int)manager.Current == originalLanguage, "Язык возвращён");
            }
        }

        // --- Переназначение клавиш
        if (settingsPanel != null)
        {
            Button controlsButton = settingsPanel.GetComponentsInChildren<Button>(true)
                .FirstOrDefault(b => b.gameObject.name == "Button \"Controls\"");
            Check(controlsButton != null, "В настройках есть кнопка «Управление»");

            bool russian = LanguageManager.Instance == null ||
                           LanguageManager.Instance.Current == LanguageManager.Language.Russian;
            string controlsSuffix = russian ? "_ru" : "_en";
            RawImage controlsImage = controlsButton != null
                ? controlsButton.GetComponent<RawImage>()
                : null;
            Check(controlsImage != null && controlsImage.texture != null &&
                  controlsImage.texture.name.EndsWith("btn_controls" + controlsSuffix, StringComparison.Ordinal),
                "Кнопка «Управление» использует спрайт из buttons");

            if (controlsButton != null)
            {
                controlsButton.onClick.Invoke();
                GameObject controlsPanel = FindAny("ControlsSettingsPanel");
                Check(controlsPanel != null && controlsPanel.activeSelf,
                    "Панель переназначения клавиш открыта");

                if (controlsPanel != null)
                {
                    ControlsBindingUI ui = controlsPanel.GetComponent<ControlsBindingUI>();
                    Check(ui != null, "Контроллер переназначения клавиш найден");

                    Button[] bindButtons = controlsPanel.GetComponentsInChildren<Button>(true)
                        .Where(b => b.gameObject.name.StartsWith("BindButton_", StringComparison.Ordinal))
                        .ToArray();
                    Text[] bindLabels = controlsPanel.GetComponentsInChildren<Text>(true)
                        .Where(t => t.gameObject.name.StartsWith("BindLabel_", StringComparison.Ordinal))
                        .ToArray();

                    Check(bindButtons.Length == InputBindings.ActionCount * InputBindings.SlotCount,
                        "Кнопок переназначения: " + bindButtons.Length);
                    Check(bindLabels.Length == bindButtons.Length,
                        "Подписей переназначения: " + bindLabels.Length);
                    Check(FindAny("BindingsStatus") != null, "Строка состояния переназначения на месте");

                    int controlsNotUpper = 0;
                    foreach (Text text in controlsPanel.GetComponentsInChildren<Text>(true))
                        if (!string.IsNullOrEmpty(text.text) &&
                            text.text != text.text.ToUpperInvariant())
                            controlsNotUpper++;
                    Check(controlsNotUpper == 0,
                        "Текст экрана управления в верхнем регистре, исключений: " + controlsNotUpper);

                    Check(bindLabels.All(t => !string.IsNullOrWhiteSpace(t.text) && t.text != "..."),
                        "Подписи всех клавиш заполнены");

                    InputBindings.ResetToDefaults();
                    Check(InputBindings.GetPrimary(InputBindings.GameAction.Serve) == KeyCode.Space &&
                          InputBindings.GetSecondary(InputBindings.GameAction.Serve) == KeyCode.None,
                        "По умолчанию подача — пробел");
                    Check(InputBindings.GetPrimary(InputBindings.GameAction.MoveLeft) == KeyCode.LeftArrow &&
                          InputBindings.GetSecondary(InputBindings.GameAction.MoveLeft) == KeyCode.A,
                        "По умолчанию влево — стрелка и A");

                    Button serveButton = bindButtons.FirstOrDefault(b =>
                        b.gameObject.name == "BindButton_4_0");
                    Text serveLabel = bindLabels.FirstOrDefault(t =>
                        t.gameObject.name == "BindLabel_4_0");
                    if (ui != null && serveButton != null)
                    {
                        serveButton.onClick.Invoke();
                        Check(ui.IsCapturing, "Клик по привязке начинает ожидание клавиши");
                        bool assigned = ui.TryApplyCapturedKey(KeyCode.Q);
                        Check(assigned &&
                              InputBindings.GetPrimary(InputBindings.GameAction.Serve) == KeyCode.Q,
                            "Новая клавиша подачи сохранена");
                        Check(serveLabel != null && serveLabel.text == "Q",
                            "Подпись кнопки подачи обновилась");
                        Check(PlayerPrefs.GetInt(
                                  InputBindings.GetPrefsKey(InputBindings.GameAction.Serve, 0), -1) ==
                              (int)KeyCode.Q,
                            "Привязка записана в PlayerPrefs");
                        Check(!ui.IsCapturing, "После назначения ожидание завершено");
                        Check(LanguageManager.Upper(InputBindings.GetControlsText()).Contains("Q"),
                            "Сводка управления учитывает новую клавишу");
                    }

                    Button moveLeftButton = bindButtons.FirstOrDefault(b =>
                        b.gameObject.name == "BindButton_0_0");
                    if (ui != null && moveLeftButton != null)
                    {
                        moveLeftButton.onClick.Invoke();
                        Check(ui.IsCapturing, "Повторный клик снова ждёт клавишу");
                        bool conflictApplied = ui.TryApplyCapturedKey(KeyCode.Q);
                        Check(!conflictApplied, "Занятая клавиша не назначается");
                        Check(InputBindings.GetPrimary(InputBindings.GameAction.MoveLeft) == KeyCode.LeftArrow,
                            "При конфликте старая клавиша не меняется");
                        Check(ui.IsCapturing, "После конфликта ожидание продолжается");
                        ui.CancelCapture();
                        Check(!ui.IsCapturing, "Отмена завершает ожидание клавиши");
                    }

                    Check(InputBindings.TryAssign(InputBindings.GameAction.MoveLeft, 1,
                              KeyCode.None, out _, out _),
                        "Дополнительную клавишу можно очистить");
                    Check(InputBindings.GetSecondary(InputBindings.GameAction.MoveLeft) == KeyCode.None,
                        "Дополнительная клавиша очищена");
                    Check(!InputBindings.TryAssign(InputBindings.GameAction.Serve, 0,
                              KeyCode.None, out _, out _),
                        "Основную клавишу очистить нельзя");

                    Button resetButton = controlsPanel.GetComponentsInChildren<Button>(true)
                        .FirstOrDefault(b => b.gameObject.name == "Button \"Reset Bindings\"");
                    Check(resetButton != null, "Кнопка сброса привязок на месте");
                    if (resetButton != null)
                    {
                        resetButton.onClick.Invoke();
                        Check(InputBindings.GetPrimary(InputBindings.GameAction.Serve) == KeyCode.Space &&
                              InputBindings.GetSecondary(InputBindings.GameAction.HitPrimary) == KeyCode.Keypad1,
                            "Сброс возвращает привязки по умолчанию");
                        Check(LanguageManager.Upper(InputBindings.GetControlsText()).Contains("ПРОБЕЛ") ||
                              LanguageManager.Upper(InputBindings.GetControlsText()).Contains("SPACE"),
                            "Сводка управления снова показывает пробел");
                    }

                    MainMenuManager.Instance.GoBack();
                    Check(FindAny("SettingsPanel").activeSelf,
                        "Назад из управления возвращает в настройки");
                }
            }
        }

        Capture("settings");
    }

    private static void StageLanguage()
    {
        stage = 3;
        Log("--- stage: language ---");

        MainMenuManager.Instance.GoBack();
        Check(FindAny("MainMenuRoot").activeSelf, "Назад вернул в главное меню");

        var settings = UnityEngine.Object.FindFirstObjectByType<SettingsManager>();
        if (settings != null)
        {
            settings.SetLanguage(1); // English
            var localized = UnityEngine.Object.FindFirstObjectByType<LocalizedText>();
            Check(localized != null && LocalizedText.Compose("start_game", "") == "Start Game",
                "Язык переключился на английский");

            Check(ButtonAtlasIs("_en"), "Кнопки берут спрайты из buttons_en");

            Capture("menu_english");

            settings.SetLanguage(0); // назад на русский
            Check(LocalizedText.Compose("start_game", "") == "Начать игру",
                "Язык вернулся на русский");
            Check(ButtonAtlasIs("_ru"), "Кнопки вернулись на buttons_ru");
        }
    }

    /// <summary>Проверяем, из какого набора сейчас рисуется кнопка «Начать игру».</summary>
    private static bool ButtonAtlasIs(string suffix)
    {
        GameObject button = FindAny("Button \"Start Game\"");
        if (button == null) return false;

        var image = button.GetComponent<Image>();
        if (image != null && image.sprite != null)
            return image.sprite.name.EndsWith(suffix, StringComparison.Ordinal);

        var raw = button.GetComponent<RawImage>();
        return raw != null && raw.texture != null && raw.texture.name.EndsWith(suffix, StringComparison.Ordinal);
    }

    private static void StageNavigate()
    {
        stage = 4;
        Log("--- stage: navigation ---");

        MainMenuManager menu = MainMenuManager.Instance;

        menu.OpenStartGame();
        Check(FindAny("StartGamePanel").activeSelf, "StartGamePanel открыт");

        menu.OpenSingleplayer();
        Check(FindAny("SingleplayerPanel").activeSelf, "SingleplayerPanel открыт");

        menu.OpenTournamentSP();
        Check(FindAny("TournamentPanelSP").activeSelf, "TournamentPanelSP открыт");

        menu.OpenCharacterSelectSPTournament();
        Check(FindAny("CharacterSelectPanel").activeSelf, "CharacterSelectPanel открыт сразу после режима");
        Check(!FindAny("TournamentPanelSP").activeSelf, "Промежуточный экран режима пропущен");

        var select = UnityEngine.Object.FindFirstObjectByType<CharacterSelectScreen>();
        Check(select != null, "CharacterSelectScreen найден");
        Check(select != null && select.AvailableSkins != null && select.AvailableSkins.Length >= 32,
            "Скинов в списке: " + (select != null && select.AvailableSkins != null ? select.AvailableSkins.Length : 0));

        GameObject grid = FindAny("Grid");
        Check(grid != null, "Сетка портретов есть");

        if (grid != null && grid.transform.childCount > 0)
        {
            GameObject card = grid.transform.GetChild(0).gameObject;

            Image portrait = null;
            foreach (Image image in card.GetComponentsInChildren<Image>(true))
                if (image.gameObject.name == "Portrait") { portrait = image; break; }

            Check(portrait != null && portrait.sprite != null,
                "Портрет в карточке: " + (portrait != null && portrait.sprite != null ? portrait.sprite.name : "НЕТ"));

            Check(card.transform.Find("FrameArea/Frame") != null, "Рамка карточки на месте");

            Text label = card.GetComponentInChildren<Text>(true);
            Check(label != null && label.fontSize >= 16, "Подпись карточки, размер=" + (label != null ? label.fontSize : 0));

            // Имя на карточке должно совпадать с русским именем скина (names.txt)
            var selectScreen = UnityEngine.Object.FindFirstObjectByType<CharacterSelectScreen>();
            bool nameMatches = false;
            if (selectScreen != null && label != null)
            {
                foreach (CharacterSkin skin in selectScreen.AvailableSkins)
                {
                    if (skin == null) continue;
                    if (LanguageManager.Upper(skin.GetDisplayName(true)) == label.text) { nameMatches = true; break; }
                }
            }
            Check(nameMatches, "Имя карточки на русском: " + (label != null ? label.text : "?"));

            GameObject confirmObject = FindAny("Button \"Confirm Selection\"");
            Check(confirmObject != null && !confirmObject.activeSelf,
                "Кнопка подтверждения скрыта в турнире");

            // Оба языка имён заполнены из names.txt
            bool hasRu = false, hasEn = false;
            if (selectScreen != null)
            {
                foreach (CharacterSkin skin in selectScreen.AvailableSkins)
                {
                    if (skin == null) continue;
                    if (skin.GetDisplayName(true) == "\u041b\u0438\u0430\u043c") hasRu = true;
                    if (skin.GetDisplayName(false) == "Liam") hasEn = true;
                }
            }
            Check(hasRu && hasEn, "Имена из names.txt: RU " + hasRu + ", EN " + hasEn);
        }

        // Пиксельный шрифт должен стоять на всех текстах меню
        GameObject menuCanvas = FindAny("MainMenu");
        if (menuCanvas != null)
        {
            Text[] allTexts = menuCanvas.GetComponentsInChildren<Text>(true);
            int wrongFont = 0;
            foreach (Text text in allTexts)
                if (text.font == null || text.font.name != "boldpixels") wrongFont++;

            Check(allTexts.Length > 0 && wrongFont == 0,
                "Пиксельный шрифт: текстов=" + allTexts.Length + ", не на нём=" + wrongFont);
            int notUpper = 0;
            string offenders = "";
            foreach (Text text in allTexts)
            {
                if (string.IsNullOrEmpty(text.text) || text.text == text.text.ToUpperInvariant()) continue;
                notUpper++;
                if (offenders.Length < 80) offenders += "[" + text.gameObject.name + ": " + text.text + "] ";
            }

            Check(notUpper == 0, "Весь текст в верхнем регистре, исключений: " + notUpper + " " + offenders);

            GameObject titleObject = null;
            foreach (Text text in allTexts)
                if (text.text == "TINY TENNIS") { titleObject = text.gameObject; break; }

            Check(titleObject != null && titleObject.GetComponent<LetterSpacing>() != null,
                "У заголовка увеличен интервал между буквами");

            if (titleObject != null)
            {
                var effects = titleObject.GetComponents<BaseMeshEffect>();
                int spacingIndex = -1, outlineIndex = -1;
                for (int i = 0; i < effects.Length; i++)
                {
                    if (effects[i] is LetterSpacing) spacingIndex = i;
                    if (effects[i] is Outline) outlineIndex = i;
                }

                Check(spacingIndex >= 0 && outlineIndex >= 0 && spacingIndex < outlineIndex,
                    "Интервал применяется до обводки (порядок: " + spacingIndex + " < " + outlineIndex + ")");
            }
        }
        if (grid != null)
        {
            var buttons = grid.GetComponentsInChildren<Button>(true);
            Check(buttons.Length >= 32, "Кнопок персонажей создано: " + buttons.Length);
        }

        Capture("menu_character_select");
    }

    private static void StageChooseCharacter()
    {
        stage = 5;
        Log("--- stage: choose character ---");

        GameObject grid = FindAny("Grid");
        var buttons = grid.GetComponentsInChildren<Button>(true);
        if (buttons.Length == 0)
        {
            Log("!! нет кнопок персонажей");
            failures++;
            Finish(1);
            return;
        }

        buttons[0].onClick.Invoke();

        // После персонажа должна открыться сложность
        GameObject difficultyPanel = FindAny("DifficultyPanel");
        Check(difficultyPanel != null && difficultyPanel.activeSelf, "После персонажа открылась панель сложности");
        if (difficultyPanel != null)
        {
            int difficultyButtons = 0;
            foreach (Button b in difficultyPanel.GetComponentsInChildren<Button>(false)) difficultyButtons++;
            Check(difficultyButtons >= 6, "Кнопок на панели сложности: " + difficultyButtons + " (5 уровней + назад)");
        }

        MainMenuManager.Instance.ChooseDifficultyMedium();

        GameManager game = GameManager.Instance;
        Check(game != null && game.MatchStarted, "Матч стартовал");
        Check(game != null && game.PlayerSkin != null, "Скин игрока задан: " + (game != null && game.PlayerSkin != null ? game.PlayerSkin.displayName : "null"));
        Check(game != null && game.BotSkin != null, "Скин бота задан: " + (game != null && game.BotSkin != null ? game.BotSkin.displayName : "null"));
        Check(game != null && game.PlayerSkin != game.BotSkin, "Соперник отличается от игрока");

        GameObject menu = FindAny("MainMenu");
        GameObject hud = FindAny("GameplayHUD");
        Check(!menu.activeSelf, "Меню скрыто во время матча");
        Check(hud.activeSelf, "HUD показан во время матча");

        // HUD: счёт справа, белый с обводкой, полоска суперудара
        GameObject hudObject = FindAny("GameplayHUD");
        if (hudObject != null)
        {
            GameObject scoreObject = null;
            foreach (Transform child in hudObject.transform)
                if (child.name == "ScoreText") scoreObject = child.gameObject;

            Check(scoreObject != null && ((RectTransform)scoreObject.transform).anchorMin.x >= 0.99f,
                "Счёт прижат к правому краю");
            Check(scoreObject != null && scoreObject.GetComponent<Outline>() != null,
                "У счёта есть обводка");

            Text scoreLabel = scoreObject != null ? scoreObject.GetComponent<Text>() : null;
            Check(scoreLabel != null && scoreLabel.alignment == TextAnchor.MiddleCenter &&
                  ((RectTransform)scoreObject.transform).rect.width <= 340f,
                "Счёт выровнен по центру окна");

            GameObject scoreWindow = FindAny("ScoreWindow");
            Check(scoreWindow != null, "У счёта есть окно");
            if (scoreWindow != null)
            {
                Transform scorePanel = scoreWindow.transform.Find("Panel");
                Image scoreFill = scorePanel != null ? scorePanel.GetComponent<Image>() : null;
                Check(scoreFill != null && scoreFill.color.a > 0.4f && scoreFill.color.a < 0.95f,
                    "Фон окна счёта слегка прозрачный: " +
                    (scoreFill != null ? scoreFill.color.a.ToString("F2") : "?"));
                if (scoreObject != null)
                    Check(scoreWindow.transform.GetSiblingIndex() < scoreObject.transform.GetSiblingIndex(),
                        "Окно счёта нарисовано под текстом");
            }

            // Тексты справа не должны налезать друг на друга
            Rect scoreRect = ScreenRectOf(hudObject.transform, "ScoreText");
            Rect rallyRect = ScreenRectOf(hudObject.transform, "RallyText");
            Rect serveRect = ScreenRectOf(hudObject.transform, "TT_ServeText");

            Check(!scoreRect.Overlaps(rallyRect), "Счёт и счётчик ударов не пересекаются");
            Check(!rallyRect.Overlaps(serveRect), "Счётчик ударов и подача не пересекаются");

            Transform rallyLabelTransform = hudObject.transform.Find("RallyText");
            Text rallyLabel = rallyLabelTransform != null ? rallyLabelTransform.GetComponent<Text>() : null;
            Transform serveTransform = hudObject.transform.Find("TT_ServeText");
            Text serveLabel = serveTransform != null ? serveTransform.GetComponent<Text>() : null;
            Check(rallyLabel != null && rallyLabel.alignment == TextAnchor.MiddleCenter &&
                  ((RectTransform)rallyLabel.transform).rect.width <= 340f,
                "Серия ударов выровнена по центру окна");
            Check(serveLabel != null && serveLabel.alignment == TextAnchor.MiddleCenter &&
                  ((RectTransform)serveLabel.transform).rect.width <= 340f,
                "Подача выровнена по центру окна");

            // У счётчика ударов не должно быть лишней старой тени — иначе текст «съезжает»
            Transform rallyTransform = hudObject.transform.Find("RallyText");
            int legacyShadows = 0;
            if (rallyTransform != null)
                foreach (Shadow effect in rallyTransform.GetComponents<Shadow>())
                    if (!(effect is Outline)) legacyShadows++;
            Check(legacyShadows == 0, "У счётчика ударов только обводка, без двойной тени");

            GameObject barObject = FindAny("SuperBar");
            Check(barObject != null, "Полоска суперудара есть");
            if (barObject != null)
            {
                Transform fillTransform = barObject.transform.Find("Fill");
                Image fillImage = fillTransform != null ? fillTransform.GetComponent<Image>() : null;
                Check(fillImage != null && fillImage.type == Image.Type.Filled, "Заливка суперудара типа Filled");
                Check(fillImage != null && fillImage.sprite != null, "У заливки есть голубой градиент");
            }
        }

        Ball ball = UnityEngine.Object.FindFirstObjectByType<Ball>();
        Check(ball != null && ball.SuperChargeNeeded == 5, "Суперудар заряжается за 5 ударов");
        Check(ball != null && ball.SuperCharge == 0, "Заряд на старте матча пуст");
        Check(ball != null && ball.BotCharge == 0 && !ball.IsBotSuperReady, "Заряд суперудара бота с нуля");

        SpriteRenderer ballRenderer = ball != null ? ball.GetComponent<SpriteRenderer>() : null;
        Sprite ballSprite = ballRenderer != null ? ballRenderer.sprite : null;
        Check(ballSprite != null && ballSprite.name == "BallPixel",
            "Мяч использует пиксельный спрайт BallPixel");
        Check(ballSprite != null && ballSprite.texture.filterMode == FilterMode.Point,
            "Спрайт мяча без сглаживания (Point)");
        Check(ballSprite != null && Mathf.Approximately(ballSprite.pixelsPerUnit, 16f),
            "Масштаб пиксельного мяча: " +
            (ballSprite != null ? ballSprite.pixelsPerUnit.ToString("F1") : "?"));

        // Полоска стала компактной (как healthbar)
        GameObject bar = FindAny("SuperBar");
        if (bar != null)
        {
            var barRect = (RectTransform)bar.transform;
            Check(barRect.rect.width <= 420f && barRect.rect.height <= 32f,
                "Полоска суперудара: " + barRect.rect.width + "x" + barRect.rect.height);
            Check(barRect.anchorMin.x >= 0.99f && barRect.anchorMin.y <= 0.01f,
                "Полоска в правом нижнем углу");
        }

        // Пауза: время останавливается и возобновляется
        var pauseMenu = UnityEngine.Object.FindFirstObjectByType<PauseMenu>(FindObjectsInactive.Include);
        Check(pauseMenu != null, "Меню паузы найдено");
        if (pauseMenu != null)
        {
            pauseMenu.Open();
            Check(Mathf.Approximately(Time.timeScale, 0f), "Пауза останавливает время");
            GameObject pauseCanvas = FindAny("PauseMenu");
            Check(pauseCanvas != null && pauseCanvas.activeSelf, "Панель паузы показана");
            Check(pauseCanvas != null && pauseCanvas.transform.Find("Content") != null, "У паузы есть содержимое");
            if (pauseCanvas != null)
            {
                Transform dimTransform = pauseCanvas.transform.Find("Dim");
                Image dimImage = dimTransform != null ? dimTransform.GetComponent<Image>() : null;
                Check(dimImage != null && Mathf.Abs(dimImage.color.a - 0.65f) < 0.02f,
                    "Затемнение паузы: " + (dimImage != null ? dimImage.color.a.ToString("F2") : "?"));

                GameObject pauseControlsWindow = FindAny("PauseControlsWindow");
                Check(pauseControlsWindow != null, "Схема управления в паузе помещена в окно");
                if (pauseControlsWindow != null)
                {
                    Transform controlsPanel = pauseControlsWindow.transform.Find("Panel");
                    Image controlsFill = controlsPanel != null ? controlsPanel.GetComponent<Image>() : null;
                    Check(controlsFill != null && controlsFill.color.a > 0.5f,
                        "У окна управления в паузе есть фон");
                }
                Check(FindAny("PauseControlsTitle") != null && FindAny("PauseControlsText") != null,
                    "Заголовок и текст управления в паузе на месте");
                Text pauseControlsTitle = FindAny("PauseControlsTitle") != null
                    ? FindAny("PauseControlsTitle").GetComponent<Text>()
                    : null;
                Text pauseControlsText = FindAny("PauseControlsText") != null
                    ? FindAny("PauseControlsText").GetComponent<Text>()
                    : null;
                Check(pauseControlsTitle != null &&
                      pauseControlsTitle.alignment == TextAnchor.MiddleCenter,
                    "Заголовок управления в паузе выровнен по центру");
                Check(pauseControlsText != null &&
                      pauseControlsText.alignment == TextAnchor.MiddleCenter,
                    "Схема управления в паузе выровнена по центру");
                Check(pauseControlsText != null &&
                      pauseControlsText.text == LanguageManager.Upper(InputBindings.GetControlsText()),
                    "Схема управления в паузе берёт текущие клавиши");
                Check(FindAny("PauseControlsText") != null &&
                      FindAny("PauseControlsText").GetComponent<ControlsHintText>() != null,
                    "Текст управления в паузе обновляется автоматически");

                int pauseNotUpper = 0;
                foreach (Text text in pauseCanvas.GetComponentsInChildren<Text>(true))
                    if (!string.IsNullOrEmpty(text.text) && text.text != text.text.ToUpperInvariant()) pauseNotUpper++;
                Check(pauseNotUpper == 0, "Тексты паузы в верхнем регистре, исключений: " + pauseNotUpper);

                GameObject hintObject = FindAny("TT_HintText");
                Check(hintObject == null, "Подсказки в матче больше нет");
            }

            // Пауза → настройки → управление → назад → настройки → назад → пауза
            MainMenuManager menuManager = MainMenuManager.Instance;
            if (menuManager != null)
            {
                menuManager.OpenPauseSettings();
                Check(FindAny("SettingsPanel").activeSelf, "Настройки из паузы открыты");
                menuManager.OpenControlsSettings();
                Check(FindAny("ControlsSettingsPanel").activeSelf, "Управление из паузы открыто");
                menuManager.GoBack();
                Check(FindAny("SettingsPanel").activeSelf,
                    "Назад из управления возвращает в настройки (из паузы)");
                menuManager.GoBack();
                Check(pauseCanvas != null && pauseCanvas.activeSelf,
                    "Назад из настроек возвращает в паузу");
            }

            pauseMenu.Close();
            Check(Mathf.Approximately(Time.timeScale, 1f), "Время возобновляется после паузы");
        }

        var player = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
        var bot = UnityEngine.Object.FindFirstObjectByType<BotController>();

        Animator playerAnimator = player != null ? player.GetComponent<Animator>() : null;
        Animator botAnimator = bot != null ? bot.GetComponent<Animator>() : null;

        Check(playerAnimator != null && playerAnimator.runtimeAnimatorController is AnimatorOverrideController,
            "Игроку применён AnimatorOverrideController");
        Check(botAnimator != null && botAnimator.runtimeAnimatorController is AnimatorOverrideController,
            "Боту применён AnimatorOverrideController");

        if (playerAnimator != null && playerAnimator.runtimeAnimatorController is AnimatorOverrideController playerOverride)
            Check(ClipsMatch(playerOverride, game.PlayerSkin, south: false), "У игрока NORTH-клипы");

        if (botAnimator != null && botAnimator.runtimeAnimatorController is AnimatorOverrideController botOverride)
            Check(ClipsMatch(botOverride, game.BotSkin, south: true), "У бота SOUTH-клипы");

        Capture("match", includeWorld: true);
    }

    /// <summary>Набиваем 11 очков — сет должен закрыться.</summary>
    private static void StageScoreSet()
    {
        stage = 6;
        Log("--- stage: set scoring ---");

        GameManager game = GameManager.Instance;
        Check(game != null && game.MatchStarted, "Матч идёт");

        for (int i = 0; i < 11; i++) game.ScorePoint(true);

        Check(game.playerScore >= 11, "Очков набрано: " + game.playerScore);

        // Ждём сообщение о победе и возврат в меню
        waitUntilTime = (float)EditorApplication.timeSinceStartup + 5.5f;
    }

    /// <summary>11 очков — матч закончился, вернулись в меню.</summary>
    private static void StageMatchOver()
    {
        stage = 7;
        Log("--- stage: match over ---");

        GameManager game = GameManager.Instance;
        Check(game != null && !game.MatchStarted, "Матч завершён при 11 очках");
        Check(game != null && game.CurrentMode == GameMode.SingleplayerTournament,
            "Режим матча — турнир");
        Check(FindAny("MainMenu").activeSelf, "Меню вернулось автоматически");
        Check(!FindAny("GameplayHUD").activeSelf, "HUD снова скрыт");
    }

    private static void StageSecondMatch()
    {
        stage = 8;
        Log("--- stage: second match ---");

        MainMenuManager menu = MainMenuManager.Instance;
        menu.OpenStartGame();
        GameObject startGamePanel = FindAny("StartGamePanel");
        Button versusButton = startGamePanel != null
            ? startGamePanel.GetComponentsInChildren<Button>(true)
                .FirstOrDefault(b => b.gameObject.name == "Button \"Versus\"")
            : null;
        Check(versusButton != null, "В Start Game есть кнопка Противостояние");
        if (versusButton != null) versusButton.onClick.Invoke();
        Check(FindAny("CharacterSelectPanel").activeSelf,
            "Кнопка Противостояние открывает выбор персонажа");

        GameObject grid = FindAny("Grid");
        Button[] buttons = grid.GetComponentsInChildren<Button>(false); // только активные
        Check(buttons.Length == 32, "Сетка пересобрана ровно: " + buttons.Length + " кнопок");

        CharacterSelectScreen select = UnityEngine.Object.FindFirstObjectByType<CharacterSelectScreen>();
        GameObject confirmObject = FindAny("Button \"Confirm Selection\"");
        Button confirm = confirmObject != null ? confirmObject.GetComponent<Button>() : null;
        Check(select != null, "CharacterSelectScreen для Противостояния найден");
        Check(select != null &&
              select.TitleText == LanguageManager.Upper(LanguageManager.Get("choose_player_character")),
            "Заголовок просит выбрать персонажа игрока");
        Check(confirm != null && confirmObject.activeSelf, "В Противостоянии показана кнопка подтверждения");
        Check(confirm != null && !confirm.interactable, "Без выбора персонажа подтверждение недоступно");
        Check(select != null && !select.HandleEscape(), "Без выбора Esc выходит из экрана");

        Image playerFrame = FindCardFrame(buttons[1]);
        Image computerFrame = FindCardFrame(buttons[2]);

        buttons[1].onClick.Invoke();
        CharacterSkin pendingPlayer = select != null ? select.PendingChoice : null;
        Check(pendingPlayer != null && select.PlayerChoice == null,
            "Выбор игрока подсвечен и ещё не подтверждён");
        Check(confirm != null && confirm.interactable, "После выбора игрока подтверждение доступно");
        Check(playerFrame != null && playerFrame.sprite != null &&
              playerFrame.sprite.name.EndsWith("_blue"),
            "Рамка выбранного игрока синяя");

        Check(select != null && select.HandleEscape(), "Esc отменяет выбор игрока");
        Check(select != null && select.PendingChoice == null && !confirm.interactable,
            "Отмена игрока сбросила выбор и подтверждение");
        Check(playerFrame != null && playerFrame.sprite != null &&
              !playerFrame.sprite.name.EndsWith("_blue"),
            "Синяя рамка игрока снята после Esc");

        buttons[1].onClick.Invoke();
        confirm.onClick.Invoke();
        CharacterSkin selectedPlayer = select != null ? select.PlayerChoice : null;
        CharacterSkin selectedComputer = null;
        Check(selectedPlayer != null && select.ChoosingComputer,
            "После подтверждения игрока начался выбор компьютера");
        Check(select.TitleText == LanguageManager.Upper(LanguageManager.Get("choose_computer_character")),
            "Заголовок переключился на выбор персонажа компьютера");
        Check(select != null && select.PendingChoice == null && !confirm.interactable,
            "Подтверждение компьютера недоступно без выбора");
        Check(!buttons[1].interactable, "Персонаж игрока заблокирован для компьютера");
        Check(playerFrame != null && playerFrame.sprite != null &&
              playerFrame.sprite.name.EndsWith("_blue"),
            "После подтверждения рамка игрока осталась синей");
        GameObject difficultyPanel = FindAny("DifficultyPanel");
        Check(difficultyPanel != null && !difficultyPanel.activeSelf,
            "Сложность не открыта до выбора компьютера");

        buttons[1].onClick.Invoke();
        Check(select != null && select.PendingChoice == null,
            "Нельзя выбрать того же персонажа за компьютера");

        buttons[2].onClick.Invoke();
        selectedComputer = select != null ? select.PendingChoice : null;
        Check(selectedComputer != null && selectedComputer != selectedPlayer,
            "Для компьютера выбран другой персонаж");
        Check(computerFrame != null && computerFrame.sprite != null &&
              computerFrame.sprite.name.EndsWith("_red"),
            "Рамка выбранного компьютера красная");
        Check(confirm != null && confirm.interactable, "После выбора компьютера подтверждение доступно");

        Check(select != null && select.HandleEscape(), "Esc отменяет выбор компьютера");
        Check(select != null && select.PendingChoice == null &&
              select.PlayerChoice == selectedPlayer,
            "Отмена компьютера сохранила выбор игрока");
        Check(computerFrame != null && computerFrame.sprite != null &&
              !computerFrame.sprite.name.EndsWith("_red"),
            "Красная рамка компьютера снята после Esc");

        buttons[2].onClick.Invoke();
        selectedComputer = select != null ? select.PendingChoice : null;
        confirm.onClick.Invoke();
        difficultyPanel = FindAny("DifficultyPanel");
        Check(difficultyPanel != null && difficultyPanel.activeSelf,
            "После выбора обоих персонажей открылась панель сложности");
        Check(select != null && select.PendingChoice == selectedComputer &&
              select.PlayerChoice == selectedPlayer,
            "Оба выбранных персонажа сохранены");

        MainMenuManager.Instance.ChooseDifficultyEasy();

        GameManager game = GameManager.Instance;
        Check(game != null && game.MatchStarted, "Второй матч стартовал");
        Check(game != null && game.CurrentMode == GameMode.SingleplayerVersus,
            "Режим матча — Противостояние");
        Check(game != null && game.PlayerSkin == selectedPlayer, "В матч взят выбранный игрок");
        Check(game != null && game.BotSkin == selectedComputer, "В матч взят выбранный компьютер");

        var ball = UnityEngine.Object.FindFirstObjectByType<Ball>();
        var renderer = ball != null ? ball.GetComponent<SpriteRenderer>() : null;
        Check(renderer != null && renderer.enabled, "Мяч снова виден");
        Check(ball != null && !ball.IsServed, "Мяч ждёт подачи");

        menu.ReturnToMenu();
        Check(!game.MatchStarted, "Матч #2 остановлен");

        stage = 8;
    }

    /// <summary>История: 9 уровней, 0 и 8 — Алан, 1..7 без повторов, сложность задаётся уровнем.</summary>
    private static void StageStory()
    {
        StoryManager story = StoryManager.Instance;
        StoryTransitionManager transition = StoryTransitionManager.Instance;

        if (storyPhase == 0)
        {
            Log("--- stage: story ---");
            Check(story != null, "StoryManager найден");
            Check(transition != null, "StoryTransitionManager найден");
            Check(Resources.Load<StoryTextData>("StoryTextData") != null, "StoryTextData загружен");

            if (story == null)
            {
                Finish(1);
                return;
            }

            story.PrepareStory(null, 0);

            Check(StoryManager.GetDifficultyForLevel(0) == Difficulty.Hard, "Уровень 1 — тяжёлая сложность");
            bool middleEasy = true;
            for (int i = 1; i <= 7; i++)
            {
                if (StoryManager.GetDifficultyForLevel(i) != Difficulty.Easy) middleEasy = false;
            }
            Check(middleEasy, "Уровни 2..8 — лёгкая сложность");
            Check(StoryManager.GetDifficultyForLevel(8) == Difficulty.Medium, "Уровень 9 — средняя сложность");

            CharacterSkin level0 = story.GetOpponent(0);
            CharacterSkin level8 = story.GetOpponent(8);
            Check(level0 != null && level8 != null && level0 == level8,
                "Уровни 0 и 8 — один соперник: " + (level0 != null ? level0.name : "?"));
            Check(level0 != null && level0.name == "AlanSkin",
                "Уровень 0 — Алан (skin " + (level0 != null ? level0.name : "?") + ")");

            var seen = new System.Collections.Generic.HashSet<CharacterSkin>();
            bool unique = true;
            for (int i = 1; i <= 7; i++)
            {
                CharacterSkin opponent = story.GetOpponent(i);
                if (opponent == null || !seen.Add(opponent)) unique = false;
            }
            Check(unique, "Уровни 1..7 — семь разных соперников без повторов");

            // Полный запуск истории через меню; вступление истории идёт асинхронно.
            MainMenuManager menu = MainMenuManager.Instance;
            menu.ReturnToMenu();
            menu.OpenStory();
            menu.OpenNewGame();

            Check(!FindAny("CharacterSelectPanel").activeSelf, "История: выбор персонажа пропущен");
            Check(!FindAny("DifficultyPanel").activeSelf, "История: выбор сложности убран");
            Check(transition != null && transition.IsBusy, "История: после Новой игры запущено вступление");
            storyPhase = 1;
            return;
        }

        if (storyPhase == 1)
        {
            if (transition != null && transition.IsBusy)
            {
                if (transition.IsShowingStory)
                {
                    storySawPrologue = true;
                    transition.Advance();
                }
                return;
            }

            Check(storySawPrologue, "История: показан вступительный текст новой игры");
        }

        Check(story.StoryPlayer != null && story.StoryPlayer.name == "BlondeguySkin",
            "История: персонаж — blondeguy (" + (story.StoryPlayer != null ? story.StoryPlayer.name : "?") + ")");
        Check(GameManager.Instance.PlayerSkin == story.StoryPlayer,
            "История: на корте выбранный персонаж истории");

        Check(GameManager.Instance != null && GameManager.Instance.MatchStarted, "История: матч уровня 0 начался");
        Check(GameManager.Instance.CurrentMode == GameMode.Story, "Режим матча — История");
        Check(story.Active && story.CurrentLevel == 0, "История: играем уровень 0");
        Check(story.Difficulty == Difficulty.Hard, "История: 1-й уровень идёт на тяжёлой сложности");
        Check(GameManager.Instance.BotSkin == story.GetOpponent(0), "История: соперник уровня 0 на корте");

        // Панель выбора уровня
        MainMenuManager menu2 = MainMenuManager.Instance;
        menu2.ReturnToMenu();
        menu2.OpenSelectLevel();
        GameObject levels = FindAny("StoryLevelPanel");
        Check(levels != null && levels.activeSelf, "Панель выбора уровня открыта");
        if (levels != null)
        {
            int levelButtons = 0;
            foreach (Button b in levels.GetComponentsInChildren<Button>(false)) levelButtons++;
            Check(levelButtons == 10, "Кнопок уровней: " + levelButtons + " (9 иконок + назад)");

            Check(levels.GetComponent<StoryLevelButtons>() != null, "Компонент доступности уровней есть");
            Check(story.IsLevelUnlocked(0), "Уровень 1 открыт");
            if (story.MaxUnlockedLevel + 1 < StoryManager.LevelCount)
                Check(!story.IsLevelUnlocked(story.MaxUnlockedLevel + 1),
                    "Уровень " + (story.MaxUnlockedLevel + 2) + " заблокирован (открыт до " + (story.MaxUnlockedLevel + 1) + ")");
        }

        Finish(failures == 0 ? 0 : 1);
    }

    private static bool ClipsMatch(AnimatorOverrideController controller, CharacterSkin skin, bool south)
    {
        if (skin == null) return false;

        AnimationClip idle = south ? skin.southIdleClip : skin.idleClip;
        AnimationClip walk = south ? skin.southWalkClip : skin.walkClip;
        AnimationClip hitP = south ? skin.southHitPrimaryClip : skin.hitPrimaryClip;
        AnimationClip hitA = south ? skin.southHitAlternateClip : skin.hitAlternateClip;

        return controller["idle_north"] == idle &&
               controller["walking_north"] == walk &&
               controller["first_punch"] == hitP &&
               controller["second_punch_north"] == hitA;
    }

    private static Image FindCardFrame(Button card)
    {
        if (card == null) return null;
        Transform frame = card.transform.Find("FrameArea/Frame");
        return frame != null ? frame.GetComponent<Image>() : null;
    }

    /// <summary>Скриншоты отключены: проверяем структуру UI, а не картинки.</summary>
    private static void Capture(string name, bool includeWorld = false)
    {
        // no-op
    }

    private static void Check(bool condition, string message)
    {
        if (condition)
        {
            Log("  ok   " + message);
        }
        else
        {
            failures++;
            Log("  FAIL " + message);
        }
    }

    private static GameObject FindAny(string name)
    {
        foreach (GameObject go in Resources.FindObjectsOfTypeAll<GameObject>())
        {
            if (go == null || go.name != name) continue;
            if (!go.scene.IsValid()) continue; // prefab-ассеты не берём
            return go;
        }

        return null;
    }

    private static void Finish(int code)
    {
        EditorPrefs.DeleteKey(PrefsKey);
        PlayerPrefs.SetInt(StoryPrefsKey, savedStoryMaxUnlocked);
        RestoreAchievementPrefs();
        RestoreSettingsPrefs();
        PlayerPrefs.Save();
        Log("=== SMOKE TEST " + (code == 0 ? "PASSED" : "FAILED") + " (failures=" + failures + ") ===");

        try
        {
            string logDir = Path.Combine(Directory.GetCurrentDirectory(), "Logs");
            Directory.CreateDirectory(logDir);
            File.WriteAllText(Path.Combine(logDir, "tt-smoke-test.log"), report.ToString(), Encoding.UTF8);
        }
        catch { /* ignore */ }

        EditorApplication.isPlaying = false;
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

    private static void Log(string message)
    {
        report.AppendLine(message);
        Debug.Log("[TT-SMOKE] " + message);
    }

    private static void CaptureAchievementPrefs()
    {
        savedAchievementPrefs.Clear();
        savedAchievementPrefs[AchievementManager.PlayerHitCountPrefsKey] =
            PlayerPrefs.GetInt(AchievementManager.PlayerHitCountPrefsKey, 0);
        foreach (string id in AchievementManager.AllIds)
        {
            string key = AchievementManager.GetUnlockPrefsKey(id);
            savedAchievementPrefs[key] = PlayerPrefs.GetInt(key, 0);
        }
    }

    private static void RestoreAchievementPrefs()
    {
        foreach (KeyValuePair<string, int> pair in savedAchievementPrefs)
            PlayerPrefs.SetInt(pair.Key, pair.Value);
    }

    private static void CaptureSettingsPrefs()
    {
        savedIntSettings.Clear();
        savedFloatSettings.Clear();
        absentSettingPrefs.Clear();

        foreach (string key in IntSettingPrefs)
        {
            if (PlayerPrefs.HasKey(key)) savedIntSettings[key] = PlayerPrefs.GetInt(key);
            else absentSettingPrefs.Add(key);
        }

        foreach (string key in FloatSettingPrefs)
        {
            if (PlayerPrefs.HasKey(key)) savedFloatSettings[key] = PlayerPrefs.GetFloat(key);
            else absentSettingPrefs.Add(key);
        }
    }

    private static void RestoreSettingsPrefs()
    {
        foreach (KeyValuePair<string, int> pair in savedIntSettings)
            PlayerPrefs.SetInt(pair.Key, pair.Value);
        foreach (KeyValuePair<string, float> pair in savedFloatSettings)
            PlayerPrefs.SetFloat(pair.Key, pair.Value);
        foreach (string key in absentSettingPrefs)
            PlayerPrefs.DeleteKey(key);
    }
}
