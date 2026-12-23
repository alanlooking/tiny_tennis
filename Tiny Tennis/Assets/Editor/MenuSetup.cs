using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Собирает меню в сцене SampleScene: панели, кнопки, экран выбора персонажа,
/// HUD и все ссылки в инспекторе (MainMenuManager / CharacterSelectScreen / GameManager).
///
/// Запуск: Tools -> Tiny Tennis -> Build Menu UI
///         Unity.exe -batchmode -quit -projectPath ... -executeMethod MenuSetup.Build
///
/// Скрипт идемпотентный: старые панели удаляются и создаются заново,
/// SettingsPanel переиспользуется (там живут Slider/Toggle/Dropdown).
/// </summary>
public static class MenuSetup
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string SkinPrefabFolder = "Assets/Prefabs";
    private const string SkinPrefabPath = "Assets/Prefabs/SkinButton.prefab";

    private static readonly Vector2 ButtonSize = new Vector2(280f, 46f);
    private static readonly Vector2 SmallButtonSize = new Vector2(200f, 42f);
    private const int ButtonFont = 20;

    /// <summary>Во сколько раз растягиваем пиксельный спрайт кнопки.</summary>
    private const int SpriteScale = 2;

    private const string BackgroundPath = "Assets/Sprites/ui/menu_bg.png";
    private const string ButtonFolder = "Assets/Sprites/ui/buttons";
    private const string SettingsControlFolder = "Assets/Sprites/ui/controls";
    private const string SettingsTrackPath = SettingsControlFolder + "/slider_track.png";
    private const string SettingsHandlePath = SettingsControlFolder + "/slider_handle.png";
    private const string ToggleOnPath = SettingsControlFolder + "/toggle_on.png";
    private const string ToggleOffPath = SettingsControlFolder + "/toggle_off.png";
    private const string BallPixelPath = "Assets/Resources/BallPixel.png";

    /// <summary>Текст меню: тёмный, потому что фон теперь серый.</summary>
    private static readonly Color MenuTextColor = new Color(0.10f, 0.11f, 0.14f, 1f);

    /// <summary>HUD в матче: светлый фон → тёмный текст и светлая тень.</summary>
    private static readonly Color HudTextColor = new Color(0.12f, 0.13f, 0.16f, 1f);
    private static readonly Color HudShadowColor = new Color(1f, 1f, 1f, 0.55f);

    // Карточка персонажа на экране выбора
    private const string FramePath = "Assets/Sprites/ui/ava_frame.png";
    private const string PlayerFramePath = "Assets/Sprites/ui/ava_frame_blue.png";
    private const string ComputerFramePath = "Assets/Sprites/ui/ava_frame_red.png";
    private const string FontPath = "Assets/webfontkit-BoldPixels/boldpixels.ttf";
    private const string PlatePath = "Assets/Sprites/ui/btn_plate.png";
    private const string SuperFillPath = "Assets/Sprites/ui/super_bar_fill.png";
    private const string LevelIconsFolder = "Assets/Sprites/ui/levels";
    private const float PlateWidth = 300f;
    private const float PlateHeight = 56f;
    private const int PlateFont = 24;

    private static Sprite PlateSprite;
    private static Sprite SuperFillSprite;

    private static Font PixelFont;
    private const int GridColumns = 8;
    private const int GridRows = 4;
    private const float SkinSpacing = 8f;
    private const float SkinCellWidth = 150f;
    private const float SkinFrameHeight = 177f;   // пропорции ava_frame 220x260
    private const float SkinNameHeight = 34f;
    private const float SkinCellHeight = SkinFrameHeight + SkinNameHeight;
    private const float SkinFrameInset = 6f;
    private const int SkinNameFont = 16;
    private static readonly Color SkinCardColor = new Color(0.16f, 0.17f, 0.22f, 1f);

    /// <summary>Фон игровой сцены: светло-серый, чтобы не мешал.</summary>
    private static readonly Color GameBackgroundColor = new Color(0.80f, 0.81f, 0.83f, 1f);

    private static StringBuilder report;

    [MenuItem("Tools/Tiny Tennis/Build Menu UI")]
    public static void BuildFromMenu()
    {
        Build();
    }

    public static void Build()
    {
        report = new StringBuilder();
        int exitCode = 0;

        try
        {
            Log("=== BUILD MENU UI ===");

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildInternal(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Log("=== DONE ===");
        }
        catch (Exception e)
        {
            exitCode = 1;
            Log("!!! FAILED: " + e);
        }
        finally
        {
            try
            {
                string logDir = Path.Combine(Directory.GetCurrentDirectory(), "Logs");
                Directory.CreateDirectory(logDir);
                File.WriteAllText(Path.Combine(logDir, "tt-menu-build.log"), report.ToString(), Encoding.UTF8);
            }
            catch { /* ignore */ }

            if (Application.isBatchMode) EditorApplication.Exit(exitCode);
        }
    }

    // ============================================================== основной сценарий

    private static void BuildInternal(Scene scene)
    {
        GameObject canvasObject = FindAny("MainMenu");
        if (canvasObject == null) throw new Exception("Не найден Canvas 'MainMenu'");

        GameObject hudObject = FindAny("GameplayHUD");
        if (hudObject == null) throw new Exception("Не найден Canvas 'GameplayHUD'");

        // UI должен тянуться под любое разрешение, а не жить в пикселях 800x600
        ConfigureCanvasScaler(canvasObject);
        ConfigureCanvasScaler(hudObject);

        MainMenuManager menu = UnityEngine.Object.FindFirstObjectByType<MainMenuManager>();
        SettingsManager settings = UnityEngine.Object.FindFirstObjectByType<SettingsManager>();
        GameManager gameManager = UnityEngine.Object.FindFirstObjectByType<GameManager>();
        if (menu == null) throw new Exception("Не найден MainMenuManager");
        if (settings == null) throw new Exception("Не найден SettingsManager");

        // ---- 1. запоминаем стиль из старых объектов, пока они живы
        Button styleButton = FindFirstButton(canvasObject);
        if (styleButton == null) throw new Exception("Не найден ни один Button для эталона стиля");

        GameObject stylePanel = FindPanel(canvasObject, "StoryPanel");
        if (stylePanel == null) throw new Exception("Не найдена панель-эталон 'StoryPanel'");

        GameObject buttonProto = CloneHidden(styleButton.gameObject, "ButtonProto");
        GameObject panelProto = CloneHidden(stylePanel, "PanelProto");
        Text textProto = FindFirstText(canvasObject);
        if (textProto == null) throw new Exception("Не найден ни один Text для эталона шрифта");

        // ---- 1.5 спрайты кнопок (нарезаны из атласов в отдельные файлы)
        ConfigureButtonSprites();
        ConfigureBackgroundImporter();
        ConfigureSpriteImporter(FramePath);
        ConfigureSpriteImporter(PlayerFramePath);
        ConfigureSpriteImporter(ComputerFramePath);
        ConfigureSpriteImporter(PlatePath);
        PlateSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PlatePath);
        ConfigureSpriteImporter(SuperFillPath);
        SuperFillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SuperFillPath);
        ConfigureSpriteImporter(SettingsTrackPath);
        ConfigureSpriteImporter(SettingsHandlePath);
        ConfigureSpriteImporter(ToggleOnPath);
        ConfigureSpriteImporter(ToggleOffPath);
        ConfigureSpriteImporter(BallPixelPath, 16f);
        if (SuperFillSprite == null) Log("[WARN] не найден градиент " + SuperFillPath);
        if (PlateSprite == null) Log("[WARN] не найдена плашка " + PlatePath);

        Sprite pixelBallSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BallPixelPath);
        Ball sceneBall = UnityEngine.Object.FindFirstObjectByType<Ball>();
        if (sceneBall != null)
        {
            SpriteRenderer ballRenderer = sceneBall.GetComponent<SpriteRenderer>();
            if (ballRenderer != null && pixelBallSprite != null)
            {
                ballRenderer.sprite = pixelBallSprite;
                EditorUtility.SetDirty(ballRenderer);
                Log("Мяч: в сцену установлен спрайт BallPixel");
            }
        }

        ConfigurePixelFont();
        Sprite backdropSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BackgroundPath);
        if (backdropSprite == null) Log("[WARN] не найден фон " + BackgroundPath);

        // ---- 2. сохраняем SettingsPanel, чистим остальное
        GameObject settingsPanel = FindPanel(canvasObject, "SettingsPanel");
        if (settingsPanel != null)
        {
            settingsPanel.transform.SetParent(null, false);
            settingsPanel.name = "SettingsPanel_keep";
        }

        var doomed = new List<GameObject>();
        foreach (Transform child in canvasObject.transform) doomed.Add(child.gameObject);
        foreach (GameObject go in doomed) UnityEngine.Object.DestroyImmediate(go);

        // старый экран выбора в HUD больше не нужен
        Transform legacySelection = hudObject.transform.Find("SelectionPanel");
        if (legacySelection != null) UnityEngine.Object.DestroyImmediate(legacySelection.gameObject);

        // ---- 3. фон: серый, с еле заметным узором, полностью непрозрачный
        Transform canvas = canvasObject.transform;
        Image backdrop = CreateImage(canvas, "Backdrop", Color.white);
        if (backdropSprite != null)
        {
            backdrop.sprite = backdropSprite;
            backdrop.type = Image.Type.Simple;
            backdrop.preserveAspect = false;
        }
        Stretch(backdrop.rectTransform);
        backdrop.raycastTarget = true;

        // ---- 4. панели
        var panels = new Dictionary<string, GameObject>();
        foreach (string name in new[]
                 {
                     "MainMenuRoot", "StartGamePanel", "SingleplayerPanel", "MultiplayerPanel", "StoryPanel",
                     "TournamentPanelSP", "VersusPanelSP", "TournamentPanelMP", "VersusPanelMP", "DifficultyPanel", "StoryLevelPanel",
                     "CharacterSelectPanel", "PlaceholderPanel", "ControlsSettingsPanel"
                 })
        {
            panels[name] = CreatePanel(panelProto, canvas, name);
        }

        if (settingsPanel != null)
        {
            settingsPanel.name = "SettingsPanel";
            settingsPanel.transform.SetParent(canvas, false);
            panels["SettingsPanel"] = settingsPanel;
        }
        else
        {
            panels["SettingsPanel"] = CreatePanel(panelProto, canvas, "SettingsPanel");
        }

        // ---- 5. главное меню
        RectTransform rootContent = CreateContent(panels["MainMenuRoot"].transform);
        Text gameTitle = CreateText(rootContent, "TINY TENNIS", 168, new Vector2(1700, 230), textProto, "title", TextAnchor.MiddleCenter);
        gameTitle.color = Color.white;

        // Важно: сначала межбуквенный сдвиг, потом обводка —
        // иначе Outline размножит вершины и текст «уедет» от обводки
        gameTitle.gameObject.AddComponent<LetterSpacing>();
        AddOutline(gameTitle.gameObject, null, 6f);
        CreateGap(rootContent, 24);
        CreateButton(rootContent, "start_game", "Button \"Start Game\"", ButtonSize, buttonProto, menu.OpenStartGame);
        CreateButton(rootContent, "settings", "Button \"Settings\"", ButtonSize, buttonProto, menu.OpenSettings);
        CreateButton(rootContent, "exit", "Button \"Exit\"", ButtonSize, buttonProto, menu.ExitGame);
        ArrangeChildren(rootContent, 14f);

        // ---- 6. Start Game
        RectTransform startContent = CreateContent(panels["StartGamePanel"].transform);
        CreateButton(startContent, "story", "Button \"Story\"", ButtonSize, buttonProto, menu.OpenStory);
        CreateButton(startContent, "versus", "Button \"Versus\"", ButtonSize, buttonProto, menu.OpenCharacterSelectSPVersus);
        CreateButton(startContent, "back", "Button \"Back\"", SmallButtonSize, buttonProto, menu.GoBack);
        ArrangeChildren(startContent, 14f);

        // ---- 7. Singleplayer
        RectTransform spContent = CreateContent(panels["SingleplayerPanel"].transform);
        CreateButton(spContent, "story", "Button \"Story\"", ButtonSize, buttonProto, menu.OpenStory);
        CreateButton(spContent, "tournament", "Button \"Tournament\"", ButtonSize, buttonProto, menu.OpenCharacterSelectSPTournament);
        CreateButton(spContent, "versus", "Button \"Versus\"", ButtonSize, buttonProto, menu.OpenCharacterSelectSPVersus);
        CreateButton(spContent, "back", "Button \"Back\"", SmallButtonSize, buttonProto, menu.GoBack);
        ArrangeChildren(spContent, 14f);

        // ---- 8. Story
        RectTransform storyContent = CreateContent(panels["StoryPanel"].transform);
        CreateButton(storyContent, "new_game", "Button \"New Game\"", ButtonSize, buttonProto, menu.OpenNewGame);
        CreateButton(storyContent, "select_level", "Button \"Select Level\"", ButtonSize, buttonProto, menu.OpenSelectLevel);
        CreateButton(storyContent, "back", "Button \"Back\"", SmallButtonSize, buttonProto, menu.GoBack);
        ArrangeChildren(storyContent, 14f);

        // ---- 9. Multiplayer
        RectTransform mpContent = CreateContent(panels["MultiplayerPanel"].transform);
        CreateButton(mpContent, "versus", "Button \"Versus\"", ButtonSize, buttonProto, menu.OpenCharacterSelectMPVersus);
        CreateButton(mpContent, "back", "Button \"Back\"", SmallButtonSize, buttonProto, menu.GoBack);
        ArrangeChildren(mpContent, 14f);

        // ---- 10. Tournament / Versus SP+MP
        BuildModePanel(panels["TournamentPanelSP"], "tournament", menu.OpenCharacterSelectSPTournament, buttonProto, textProto, menu);
        BuildModePanel(panels["VersusPanelSP"], "versus", menu.OpenCharacterSelectSPVersus, buttonProto, textProto, menu);
        BuildModePanel(panels["TournamentPanelMP"], "tournament", menu.OpenCharacterSelectMPTournament, buttonProto, textProto, menu);
        BuildModePanel(panels["VersusPanelMP"], "versus", menu.OpenCharacterSelectMPVersus, buttonProto, textProto, menu);

        // ---- 10.5 Сложность
        BuildDifficultyPanel(panels["DifficultyPanel"], buttonProto, textProto, menu);

        // ---- 10.7 Выбор уровня истории
        BuildStoryLevelPanel(panels["StoryLevelPanel"], buttonProto, textProto, menu);

        // ---- 11. Placeholder
        RectTransform placeholderContent = CreateContent(panels["PlaceholderPanel"].transform);
        Text placeholderText = CreateText(placeholderContent, "В разработке", 24, new Vector2(700, 80), textProto, null, TextAnchor.MiddleCenter);
        CreateGap(placeholderContent, 20);
        CreateButton(placeholderContent, "back", "Button \"Back\"", SmallButtonSize, buttonProto, menu.GoBack);
        ArrangeChildren(placeholderContent, 16f);

        // ---- 12. Выбор персонажа
        CharacterSelectScreen select = BuildCharacterSelectPanel(panels["CharacterSelectPanel"], buttonProto, textProto, menu);

        // ---- 13. Settings
        LayoutSettingsPanel(panels["SettingsPanel"], textProto, buttonProto, menu, settings);
        BuildControlsSettingsPanel(panels["ControlsSettingsPanel"], textProto, buttonProto, menu);

        // ---- 14. HUD
        Text serveText = LayoutHud(hudObject, textProto, gameManager);

        // ---- 14.5 фон игровой сцены
        Camera gameCamera = Camera.main;
        if (gameCamera == null)
        {
            var cameras = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (cameras.Length > 0) gameCamera = cameras[0];
        }

        if (gameCamera != null)
        {
            gameCamera.clearFlags = CameraClearFlags.SolidColor;
            gameCamera.backgroundColor = GameBackgroundColor;
            EditorUtility.SetDirty(gameCamera);
            Log($"Фон камеры '{gameCamera.name}': светло-серый {GameBackgroundColor}");
        }
        else
        {
            Log("[WARN] камера не найдена — фон игры не изменён");
        }

        // ---- 14.6 менеджер истории
        StoryManager story = menu.GetComponent<StoryManager>();
        if (story == null) story = menu.gameObject.AddComponent<StoryManager>();
        SetRef(story, "menu", menu);
        SetRef(story, "storyPlayer", FindSkin("BlondeguySkin"));

        CharacterSkin[] storyOpponents =
        {
            FindSkin("AlanSkin"),          // 0 — Алан
            FindSkin("PinkGirlSkin"),      // Анастасия
            FindSkin("AndrewSkin"),        // Андрей
            FindSkin("BrunetteGirlSkin"),  // Евгения
            FindSkin("PinkCapSkin"),       // Кристиан
            FindSkin("AliceSkin"),         // Алиса
            FindSkin("AfroguySkin"),       // Лиам
            FindSkin("EmmaSkin"),          // Эмма
            FindSkin("AlanSkin"),          // 8 — Алан
        };
        SetSkinArray(story, "opponents", storyOpponents);
        Log("История: соперники " + string.Join(", ", System.Array.ConvertAll(storyOpponents, s => s != null ? s.name : "NULL")));

        // ---- 14.65 стартовый экран
        BuildStartScreen(backdropSprite, textProto);

        // ---- 14.7 меню паузы
        PauseMenu pauseMenu = BuildPauseMenu(canvasObject, textProto, menu);
        SetRef(menu, "pauseMenu", pauseMenu);

        // ---- 15. ссылки
        WireManager(menu, settings, canvasObject, hudObject, panels, select, placeholderText, gameManager, serveText);

        // финальный проход: весь текст заглавными (пиксельный шрифт не любит строчные)
        UppercaseAllTexts(canvasObject);
        if (pauseMenu != null) UppercaseAllTexts(pauseMenu.gameObject);

        // уборка прототипов
        UnityEngine.Object.DestroyImmediate(buttonProto);
        UnityEngine.Object.DestroyImmediate(panelProto);

        Log("UI построен");
    }

    // ============================================================== панели

    private static void BuildModePanel(GameObject panel, string titleKey, UnityAction openSelect, GameObject buttonProto, Text textProto, MainMenuManager menu)
    {
        RectTransform content = CreateContent(panel.transform);
        CreateText(content, LanguageManager.Get(titleKey), 34, new Vector2(600, 70), textProto, titleKey, TextAnchor.MiddleCenter);
        CreateGap(content, 18);
        CreateButton(content, "select_character", "Button \"Select Character\"", ButtonSize, buttonProto, openSelect);
        CreateButton(content, "back", "Button \"Back\"", SmallButtonSize, buttonProto, menu.GoBack);
        ArrangeChildren(content, 16f);
    }

    private static CharacterSelectScreen BuildCharacterSelectPanel(GameObject panel, GameObject buttonProto, Text textProto, MainMenuManager menu)
    {
        var select = panel.GetComponent<CharacterSelectScreen>();
        if (select == null) select = panel.AddComponent<CharacterSelectScreen>();

        RectTransform panelRect = (RectTransform)panel.transform;

        Text title = CreateText(panelRect, "Выберите персонажа", 32, new Vector2(900, 60), textProto, null, TextAnchor.MiddleCenter);
        Place(title.rectTransform, new Vector2(0, 480));

        // Сетка карточек персонажей
        var gridObject = new GameObject("Grid", typeof(RectTransform), typeof(GridLayoutGroup));
        gridObject.transform.SetParent(panelRect, false);
        var gridRect = (RectTransform)gridObject.transform;
        gridRect.anchorMin = new Vector2(0.5f, 0.5f);
        gridRect.anchorMax = new Vector2(0.5f, 0.5f);
        gridRect.pivot = new Vector2(0.5f, 0.5f);
        gridRect.sizeDelta = new Vector2(GridColumns * SkinCellWidth + (GridColumns - 1) * SkinSpacing,
            GridRows * SkinCellHeight + (GridRows - 1) * SkinSpacing);
        gridRect.anchoredPosition = new Vector2(0f, 0f);

        var grid = gridObject.GetComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(SkinCellWidth, SkinCellHeight);
        grid.spacing = new Vector2(SkinSpacing, SkinSpacing);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = GridColumns;
        grid.childAlignment = TextAnchor.UpperCenter;

        GameObject skinTemplate = CreateSkinButtonTemplate(panelRect, textProto);

        // Нижняя строка: подтверждение выбора (только в SP Versus) и «Назад».
        var footerObject = new GameObject("Footer", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        footerObject.transform.SetParent(panelRect, false);
        var footerRect = (RectTransform)footerObject.transform;
        footerRect.anchorMin = new Vector2(0.5f, 0.5f);
        footerRect.anchorMax = new Vector2(0.5f, 0.5f);
        footerRect.pivot = new Vector2(0.5f, 0.5f);
        footerRect.sizeDelta = new Vector2(1400f, 90f);
        footerRect.anchoredPosition = new Vector2(0f, -490f);

        var footerLayout = footerObject.GetComponent<HorizontalLayoutGroup>();
        footerLayout.childAlignment = TextAnchor.MiddleCenter;
        footerLayout.spacing = 24f;
        footerLayout.childControlWidth = false;
        footerLayout.childControlHeight = false;
        footerLayout.childForceExpandWidth = false;
        footerLayout.childForceExpandHeight = false;

        Button confirm = CreateButton(footerRect, "confirm_selection", "Button \"Confirm Selection\"", ButtonSize, buttonProto, select.ConfirmSelection);
        confirm.gameObject.SetActive(false);
        CreateButton(footerRect, "back", "Button \"Back\"", SmallButtonSize, buttonProto, menu.GoBack);

        SetRef(select, "buttonTemplate", skinTemplate);
        SetRef(select, "grid", gridRect);
        SetRef(select, "menu", menu);
        SetRef(select, "hintText", title);
        SetRef(select, "confirmButton", confirm);
        SetRef(select, "playerFrameSprite", AssetDatabase.LoadAssetAtPath<Sprite>(PlayerFramePath));
        SetRef(select, "computerFrameSprite", AssetDatabase.LoadAssetAtPath<Sprite>(ComputerFramePath));
        SetSkinList(select, LoadAllSkins());

        return select;
    }

    /// <summary>
    /// Карточка персонажа: тёмная подложка, портрет внутри рамки ava_frame и подпись снизу.
    /// Собирается с нуля — клонирование кнопок оставляло лишние RawImage и белые квадраты.
    /// </summary>
    /// <summary>Выбор уровня истории: 9 кнопок-плашек с номерами.</summary>
    private static void BuildStoryLevelPanel(GameObject panel, GameObject buttonProto, Text textProto, MainMenuManager menu)
    {
        var rect = (RectTransform)panel.transform;

        Text title = CreateText(rect, "Выбор уровня", 34, new Vector2(700, 60), textProto, "select_level", TextAnchor.MiddleCenter);
        Place(title.rectTransform, new Vector2(0f, 300f));

        ConfigureLevelIcons();

        UnityAction[] actions =
        {
            menu.ChooseStoryLevel1, menu.ChooseStoryLevel2, menu.ChooseStoryLevel3,
            menu.ChooseStoryLevel4, menu.ChooseStoryLevel5, menu.ChooseStoryLevel6,
            menu.ChooseStoryLevel7, menu.ChooseStoryLevel8, menu.ChooseStoryLevel9,
        };

        const float cell = 120f;
        const float gap = 16f;
        float step = cell + gap;
        var buttons = new Button[StoryManager.LevelCount];

        for (int i = 0; i < StoryManager.LevelCount && i < actions.Length; i++)
        {
            Sprite icon = AssetDatabase.LoadAssetAtPath<Sprite>($"{LevelIconsFolder}/level_{i + 1}.png");
            Button button = CreateIconButton(rect, icon, actions[i], $"Button \"Level {i + 1}\"");

            int row = i / 3;
            int col = i % 3;
            var buttonRect = (RectTransform)button.transform;
            Place(buttonRect, new Vector2((col - 1) * step, 40f + (1 - row) * step));

            buttons[i] = button;
        }

        Button back = CreateButton(rect, "back", "Button \"Back\"", SmallButtonSize, buttonProto, menu.GoBack);
        Place(back.GetComponent<RectTransform>(), new Vector2(0f, -300f));

        var levelButtons = panel.GetComponent<StoryLevelButtons>();
        if (levelButtons == null) levelButtons = panel.AddComponent<StoryLevelButtons>();
        SetButtonArray(levelButtons, "levelButtons", buttons);
    }

    /// <summary>Кнопка с иконкой уровня.</summary>
    private static Button CreateIconButton(RectTransform parent, Sprite icon, UnityAction onClick, string name)
    {
        var buttonObject = new GameObject(name,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);

        var rect = (RectTransform)buttonObject.transform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(120f, 120f);

        var image = buttonObject.GetComponent<Image>();
        image.sprite = icon;
        image.type = Image.Type.Simple;
        image.preserveAspect = true;
        image.color = Color.white;
        image.raycastTarget = true;

        var button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        ApplyButtonColors(button,
            Color.white,
            new Color(0.85f, 0.88f, 1f),
            new Color(0.70f, 0.72f, 0.85f),
            Color.white);

        Wire(button, onClick);
        AddButtonSound(button);
        return button;
    }

    /// <summary>Импорт иконок уровней.</summary>
    private static void ConfigureLevelIcons()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { LevelIconsFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
            ConfigureSpriteImporter(path);
        }
    }



    /// <summary>Панель выбора сложности: 5 уровней + назад.</summary>
    private static void BuildDifficultyPanel(GameObject panel, GameObject buttonProto, Text textProto, MainMenuManager menu)
    {
        RectTransform content = CreateContent(panel.transform);

        CreateText(content, "Сложность", 34, new Vector2(600, 60), textProto, "difficulty", TextAnchor.MiddleCenter);
        CreateGap(content, 8);

        CreatePlateButton(content, "difficulty_beginner", "Button \"Beginner\"", menu.ChooseDifficultyBeginner);
        CreatePlateButton(content, "difficulty_easy", "Button \"Easy\"", menu.ChooseDifficultyEasy);
        CreatePlateButton(content, "difficulty_medium", "Button \"Medium\"", menu.ChooseDifficultyMedium);
        CreatePlateButton(content, "difficulty_hard", "Button \"Hard\"", menu.ChooseDifficultyHard);
        CreatePlateButton(content, "difficulty_extra", "Button \"Extra Hard\"", menu.ChooseDifficultyExtraHard);

        CreateGap(content, 8);
        CreateButton(content, "back", "Button \"Back\"", SmallButtonSize, buttonProto, menu.GoBack);

        ArrangeChildren(content, 10f);
    }

    /// <summary>Кнопка-плашка с текстом (используется для сложности).</summary>
    private static Button CreatePlateButton(RectTransform parent, string labelKey, string name, UnityAction onClick, string literalText = null)
    {
        var buttonObject = new GameObject(name,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);

        var rect = (RectTransform)buttonObject.transform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(PlateWidth, PlateHeight);

        var background = buttonObject.GetComponent<Image>();
        background.sprite = PlateSprite;
        background.type = Image.Type.Simple;
        background.preserveAspect = false;
        background.color = Color.white;
        background.raycastTarget = true;

        var labelObject = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        labelObject.transform.SetParent(buttonObject.transform, false);
        var labelRect = (RectTransform)labelObject.transform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(6f, 6f);
        labelRect.offsetMax = new Vector2(-6f, -10f);

        var label = labelObject.GetComponent<Text>();
        label.font = PixelFont != null ? PixelFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = PlateFont;
        label.alignment = TextAnchor.MiddleCenter;
        label.resizeTextForBestFit = false;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        label.raycastTarget = false;
        label.color = MenuTextColor;

        if (!string.IsNullOrEmpty(literalText))
        {
            label.text = literalText.ToUpperInvariant();
        }
        else
        {
            label.text = LanguageManager.Upper(LanguageManager.Get(labelKey));
            AddLocalized(label, labelKey);
        }

        var button = buttonObject.GetComponent<Button>();
        button.targetGraphic = background;
        ApplyButtonColors(button,
            Color.white,
            new Color(0.90f, 0.92f, 1.00f),
            new Color(0.78f, 0.80f, 0.90f),
            Color.white);

        Wire(button, onClick);
        AddButtonSound(button);
        return button;
    }

    private static GameObject CreateSkinButtonTemplate(RectTransform parent, Text textProto)
    {
        var root = new GameObject("SkinButtonTemplate",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        root.transform.SetParent(parent, false);

        var rect = (RectTransform)root.transform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(SkinCellWidth, SkinCellHeight);

        var background = root.GetComponent<Image>();
        background.sprite = null;
        background.color = SkinCardColor;
        background.raycastTarget = true;

        var button = root.GetComponent<Button>();
        button.targetGraphic = background;
        ApplyButtonColors(button,
            Color.white,
            new Color(0.85f, 0.87f, 0.95f),
            new Color(0.70f, 0.72f, 0.80f),
            SkinCardColor);

        // Область рамки: сверху, высота = пропорции ava_frame
        var frameAreaObject = new GameObject("FrameArea", typeof(RectTransform));
        frameAreaObject.transform.SetParent(root.transform, false);
        var frameArea = (RectTransform)frameAreaObject.transform;
        frameArea.anchorMin = new Vector2(0f, 1f);
        frameArea.anchorMax = new Vector2(1f, 1f);
        frameArea.pivot = new Vector2(0.5f, 1f);
        frameArea.sizeDelta = new Vector2(0f, SkinFrameHeight);
        frameArea.anchoredPosition = Vector2.zero;

        // Портрет — внутри рамки, с отступом под её толщину
        var portraitObject = new GameObject("Portrait", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        portraitObject.transform.SetParent(frameAreaObject.transform, false);
        var portraitRect = (RectTransform)portraitObject.transform;
        portraitRect.anchorMin = Vector2.zero;
        portraitRect.anchorMax = Vector2.one;
        portraitRect.offsetMin = new Vector2(SkinFrameInset, SkinFrameInset);
        portraitRect.offsetMax = new Vector2(-SkinFrameInset, -SkinFrameInset);

        var portraitImage = portraitObject.GetComponent<Image>();
        portraitImage.sprite = null;
        portraitImage.color = Color.white;
        portraitImage.preserveAspect = true;
        portraitImage.raycastTarget = false;

        // Рамка рисуется поверх портрета
        Sprite frameSprite = AssetDatabase.LoadAssetAtPath<Sprite>(FramePath);
        if (frameSprite != null)
        {
            var frameObject = new GameObject("Frame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            frameObject.transform.SetParent(frameAreaObject.transform, false);
            var frameRect = (RectTransform)frameObject.transform;
            frameRect.anchorMin = Vector2.zero;
            frameRect.anchorMax = Vector2.one;
            frameRect.offsetMin = Vector2.zero;
            frameRect.offsetMax = Vector2.zero;

            var frameImage = frameObject.GetComponent<Image>();
            frameImage.sprite = frameSprite;
            frameImage.type = Image.Type.Simple;
            frameImage.preserveAspect = false;
            frameImage.raycastTarget = false;
        }
        else
        {
            Log("[WARN] не найдена рамка " + FramePath);
        }

        // Подпись под рамкой
        var nameObject = new GameObject("Name", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        nameObject.transform.SetParent(root.transform, false);
        var nameRect = (RectTransform)nameObject.transform;
        nameRect.anchorMin = new Vector2(0f, 0f);
        nameRect.anchorMax = new Vector2(1f, 0f);
        nameRect.pivot = new Vector2(0.5f, 0f);
        nameRect.offsetMin = new Vector2(2f, 2f);
        nameRect.offsetMax = new Vector2(-2f, SkinNameHeight - 2f);

        var label = nameObject.GetComponent<Text>();
        label.font = PixelFont != null ? PixelFont
            : (textProto.font != null ? textProto.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        label.fontSize = SkinNameFont;
        label.resizeTextForBestFit = false;
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        label.raycastTarget = false;
        label.color = Color.white;
        label.text = "Имя";
        AddShadow(label.gameObject);

        root.SetActive(false);
        AddButtonSound(button);
        return root;
    }

    // ============================================================== Settings

    private static void LayoutSettingsPanel(GameObject panel, Text textProto, GameObject buttonProto,
        MainMenuManager menu, SettingsManager settings)
    {
        var rect = (RectTransform)panel.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var panelImage = panel.GetComponent<Image>();
        if (panelImage != null)
        {
            panelImage.sprite = null;
            panelImage.type = Image.Type.Simple;
            panelImage.color = new Color(0.02f, 0.025f, 0.04f, 0.72f);
            panelImage.raycastTarget = true;
        }

        // SettingsPanel переиспользуется между прогонами — убираем прошлые подписи и кнопки
        foreach (Transform child in panel.transform.Cast<Transform>().ToList())
        {
            bool isCaption = child.name.StartsWith("TT_", StringComparison.Ordinal) ||
                             child.GetComponent<Text>() != null;
            bool isOldResolutionButton = child.name.StartsWith("TT_Resolution", StringComparison.Ordinal);
            if (isCaption || isOldResolutionButton) UnityEngine.Object.DestroyImmediate(child.gameObject);
        }

        Transform oldResolution = panel.transform.Find("Dropdown \"Resolution\"");
        if (oldResolution != null) UnityEngine.Object.DestroyImmediate(oldResolution.gameObject);
        Transform oldLanguage = panel.transform.Find("Dropdown \"Language\"");
        if (oldLanguage != null) UnityEngine.Object.DestroyImmediate(oldLanguage.gameObject);

        Text title = CreateText(rect, "Настройки", 32, new Vector2(600, 70), textProto, "settings",
            TextAnchor.MiddleCenter, new Vector2(0, 463), Color.white);
        title.gameObject.name = "TT_Title";
        AddShadow(title.gameObject);

        Transform music = panel.transform.Find("Slider \"Music Volume\"");
        Transform sounds = panel.transform.Find("Slider \"Sounds Volume\"");
        Transform fullscreen = panel.transform.Find("Toggle \"Fullscreen\"");

        if (music != null) { Size(music, 460f, 76f); Place((RectTransform)music, new Vector2(0, 303)); }
        if (sounds != null) { Size(sounds, 460f, 76f); Place((RectTransform)sounds, new Vector2(0, 143)); }
        if (fullscreen != null) { Size(fullscreen, 460f, 80f); Place((RectTransform)fullscreen, new Vector2(0, 43)); }

        Sprite trackSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SettingsTrackPath);
        Sprite handleSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SettingsHandlePath);
        Sprite toggleOnSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ToggleOnPath);
        Sprite toggleOffSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ToggleOffPath);

        if (music != null) StyleSettingsSlider(music, trackSprite, handleSprite);
        if (sounds != null) StyleSettingsSlider(sounds, trackSprite, handleSprite);
        if (fullscreen != null) StyleSettingsToggle(fullscreen, toggleOffSprite, toggleOnSprite);

        Text musicCaption = CreateText(rect, "Музыка", 24, new Vector2(460, 30), textProto, "music",
            TextAnchor.MiddleLeft, new Vector2(0, 363), Color.white);
        Text soundsCaption = CreateText(rect, "Звуки", 24, new Vector2(460, 30), textProto, "sounds",
            TextAnchor.MiddleLeft, new Vector2(0, 203), Color.white);
        Text resolutionCaption = CreateText(rect, "Разрешение", 24, new Vector2(880, 30), textProto, "resolution",
            TextAnchor.MiddleCenter, new Vector2(0, -47), Color.white);
        Text languageCaption = CreateText(rect, "Язык", 24, new Vector2(636, 30), textProto, "language",
            TextAnchor.MiddleCenter, new Vector2(0, -302), Color.white);

        musicCaption.gameObject.name = "TT_Caption_Music";
        soundsCaption.gameObject.name = "TT_Caption_Sounds";
        resolutionCaption.gameObject.name = "TT_Caption_Resolution";
        languageCaption.gameObject.name = "TT_Caption_Language";
        AddShadow(musicCaption.gameObject);
        AddShadow(soundsCaption.gameObject);
        AddShadow(resolutionCaption.gameObject);
        AddShadow(languageCaption.gameObject);

        // Слушатели навешивает SettingsManager в Start(). Старые persistent-вызовы
        // хранили фиксированные аргументы и ломали значения — чистим их.
        ClearControlListeners(panel);

        // Кнопку "Назад" пересоздаём, чтобы стиль совпадал с остальным меню
        Transform oldBack = panel.transform.Find("Button \"Back\"");
        if (oldBack != null) UnityEngine.Object.DestroyImmediate(oldBack.gameObject);
        Transform oldControls = panel.transform.Find("Button \"Controls\"");
        if (oldControls != null) UnityEngine.Object.DestroyImmediate(oldControls.gameObject);

        Button back = CreateButton(rect, "back", "Button \"Back\"", SmallButtonSize, buttonProto, menu.GoBack);
        Button controls = CreateButton(rect, "controls", "Button \"Controls\"", ButtonSize, buttonProto, menu.OpenControlsSettings);
        PlaceButtonPair(back.GetComponent<RectTransform>(), "back",
            controls.GetComponent<RectTransform>(), "controls", -457f);

        // Пять кнопок разрешения вместо выпадающего списка.
        Button[] resolutionButtons = new Button[SettingsManager.Resolutions.Length];
        string[] resolutionKeys =
        {
            "res_1920x1080", "res_1280x720", "res_1024x768", "res_1280x1024", "res_800x600"
        };

        for (int i = 0; i < resolutionButtons.Length && i < resolutionKeys.Length; i++)
        {
            Vector2Int resolution = SettingsManager.Resolutions[i];
            Button resolutionButton = CreateButton(rect, resolutionKeys[i],
                $"TT_Resolution_{i}_{resolution.x}x{resolution.y}", ButtonSize, buttonProto, null);
            var buttonRect = (RectTransform)resolutionButton.transform;
            Place(buttonRect, i < 3
                ? new Vector2((i - 1) * 300f, -122f)
                : new Vector2((i - 3) * 300f - 150f, -212f));
            AddSelectionMarker(resolutionButton);
            resolutionButtons[i] = resolutionButton;
        }

        SetButtonArray(settings, "resolutionButtons", resolutionButtons);

        // Две кнопки языка вместо выпадающего списка.
        Button[] languageButtons = new Button[2];
        string[] languageKeys = { "language_ru", "language_en" };
        for (int i = 0; i < languageButtons.Length && i < languageKeys.Length; i++)
        {
            Button languageButton = CreateButton(rect, languageKeys[i],
                $"TT_Language_{i}", ButtonSize, buttonProto, null);
            Place((RectTransform)languageButton.transform,
                new Vector2(i == 0 ? -165f : 165f, -365f));
            AddSelectionMarker(languageButton);
            languageButtons[i] = languageButton;
        }

        SetButtonArray(settings, "languageButtons", languageButtons);

        // Пиксельный шрифт для всех подписей панели (тумблер, кнопки, заголовки)
        ApplyFontRecursive(panel.transform);
    }

    // ============================================================== Управление

    private static ControlsBindingUI BuildControlsSettingsPanel(GameObject panel, Text textProto,
        GameObject buttonProto, MainMenuManager menu)
    {
        var rect = (RectTransform)panel.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var panelImage = panel.GetComponent<Image>();
        if (panelImage != null)
        {
            panelImage.sprite = null;
            panelImage.type = Image.Type.Simple;
            panelImage.color = new Color(0.02f, 0.025f, 0.04f, 0.72f);
            panelImage.raycastTarget = true;
        }

        var ui = panel.GetComponent<ControlsBindingUI>();
        if (ui == null) ui = panel.AddComponent<ControlsBindingUI>();

        Text title = CreateText(rect, "Управление", 40, new Vector2(1200, 70), textProto,
            "controls_title", TextAnchor.MiddleCenter, new Vector2(0f, 462f), Color.white);
        title.gameObject.name = "ControlsSettingsTitle";
        AddShadow(title.gameObject);

        Text status = CreateText(rect, LanguageManager.Get("bindings_instruction"), 20,
            new Vector2(1500, 76), textProto, null, TextAnchor.MiddleCenter,
            new Vector2(0f, 390f), Color.white);
        status.gameObject.name = "BindingsStatus";
        AddShadow(status.gameObject);

        Text footer = CreateText(rect, "Esc — пауза / назад (не меняется)", 18,
            new Vector2(1400, 60), textProto, "bindings_footer", TextAnchor.MiddleCenter,
            new Vector2(0f, -250f), Color.white);
        footer.gameObject.name = "BindingsFooter";
        AddShadow(footer.gameObject);

        Text movementTitle = CreateText(rect, "Движение", 28, new Vector2(660, 40), textProto,
            "bind_section_move", TextAnchor.MiddleCenter, new Vector2(-410f, 320f), Color.white);
        movementTitle.gameObject.name = "BindSectionMove";
        AddShadow(movementTitle.gameObject);

        Text shotsTitle = CreateText(rect, "Удары", 28, new Vector2(660, 40), textProto,
            "bind_section_actions", TextAnchor.MiddleCenter, new Vector2(410f, 320f), Color.white);
        shotsTitle.gameObject.name = "BindSectionActions";
        AddShadow(shotsTitle.gameObject);

        string[] actionKeys =
        {
            "bind_move_left", "bind_move_right", "bind_move_up", "bind_move_down",
            "bind_serve", "bind_hit_primary", "bind_hit_alternate", "bind_super"
        };

        Button[] bindingButtons = new Button[InputBindings.ActionCount * InputBindings.SlotCount];
        Text[] bindingLabels = new Text[bindingButtons.Length];

        for (int group = 0; group < 2; group++)
        {
            float groupX = group == 0 ? -740f : 80f;

            Text primaryHeader = CreateText(rect, "Основная", 18, new Vector2(200, 28), textProto,
                "bindings_primary", TextAnchor.MiddleCenter,
                new Vector2(groupX + 340f, 262f), Color.white);
            primaryHeader.gameObject.name = "BindColumnPrimary" + group;
            AddShadow(primaryHeader.gameObject);

            Text secondaryHeader = CreateText(rect, "Дополнительная", 18, new Vector2(200, 28), textProto,
                "bindings_secondary", TextAnchor.MiddleCenter,
                new Vector2(groupX + 560f, 262f), Color.white);
            secondaryHeader.gameObject.name = "BindColumnSecondary" + group;
            AddShadow(secondaryHeader.gameObject);

            for (int row = 0; row < 4; row++)
            {
                int actionIndex = group * 4 + row;
                float y = 190f - row * 95f;

                Text actionLabel = CreateText(rect, LanguageManager.Get(actionKeys[actionIndex]),
                    24, new Vector2(230, 54), textProto, actionKeys[actionIndex],
                    TextAnchor.MiddleLeft, new Vector2(groupX + 115f, y), Color.white);
                actionLabel.gameObject.name = "BindAction_" + actionIndex;
                AddShadow(actionLabel.gameObject);

                for (int slot = 0; slot < InputBindings.SlotCount; slot++)
                {
                    int flatIndex = actionIndex * InputBindings.SlotCount + slot;
                    float buttonX = groupX + (slot == 0 ? 340f : 560f);
                    Button keyButton = CreatePlateButton(rect, "bindings_none",
                        $"BindButton_{actionIndex}_{slot}", null, "...");
                    Size(keyButton.transform, 200f, 54f);
                    Place((RectTransform)keyButton.transform, new Vector2(buttonX, y));

                    Text keyLabel = keyButton.GetComponentInChildren<Text>(true);
                    if (keyLabel != null)
                    {
                        keyLabel.fontSize = 22;
                        keyLabel.gameObject.name = $"BindLabel_{actionIndex}_{slot}";
                    }

                    bindingButtons[flatIndex] = keyButton;
                    bindingLabels[flatIndex] = keyLabel;
                }
            }
        }

        for (int action = 0; action < InputBindings.ActionCount; action++)
        {
            for (int slot = 0; slot < InputBindings.SlotCount; slot++)
            {
                int flatIndex = action * InputBindings.SlotCount + slot;
                Text keyLabel = bindingLabels[flatIndex];
                if (keyLabel == null) continue;

                KeyCode defaultKey = InputBindings.GetDefaultKey(
                    (InputBindings.GameAction)action, slot);
                keyLabel.text = LanguageManager.Upper(InputBindings.GetKeyName(defaultKey));
            }
        }

        Button back = CreateButton(rect, "back", "Button \"Back\"", SmallButtonSize,
            buttonProto, menu.GoBack);
        Button reset = CreateButton(rect, "reset", "Button \"Reset Bindings\"", ButtonSize,
            buttonProto, null);
        PlaceButtonPair(back.GetComponent<RectTransform>(), "back",
            reset.GetComponent<RectTransform>(), "reset", -430f);

        SetButtonArray(ui, "bindingButtons", bindingButtons);
        SetTextArray(ui, "bindingLabels", bindingLabels);
        SetRef(ui, "statusText", status);
        SetRef(ui, "resetButton", reset);

        ApplyFontRecursive(panel.transform);
        return ui;
    }

    private static void StyleSettingsSlider(Transform sliderTransform, Sprite trackSprite, Sprite handleSprite)
    {
        var slider = sliderTransform.GetComponent<Slider>();
        if (slider == null) return;

        Transform backgroundTransform = sliderTransform.Find("Background");
        if (backgroundTransform != null)
        {
            var backgroundImage = backgroundTransform.GetComponent<Image>();
            if (backgroundImage != null)
            {
                backgroundImage.sprite = trackSprite;
                backgroundImage.type = Image.Type.Simple;
                backgroundImage.preserveAspect = false;
                backgroundImage.color = Color.white;
            }
        }

        if (slider.fillRect != null)
        {
            var fillImage = slider.fillRect.GetComponent<Image>();
            if (fillImage != null)
            {
                fillImage.sprite = trackSprite;
                fillImage.type = Image.Type.Simple;
                fillImage.preserveAspect = false;
                fillImage.color = new Color(1f, 0.78f, 0.34f, 1f);
            }
        }

        if (slider.handleRect != null)
        {
            var handleImage = slider.handleRect.GetComponent<Image>();
            if (handleImage != null)
            {
                handleImage.sprite = handleSprite;
                handleImage.type = Image.Type.Simple;
                handleImage.preserveAspect = false;
                handleImage.color = Color.white;
            }
        }
    }

    private static void StyleSettingsToggle(Transform toggleTransform, Sprite offSprite, Sprite onSprite)
    {
        var toggle = toggleTransform.GetComponent<Toggle>();
        if (toggle == null) return;

        var background = toggle.targetGraphic as Image;
        if (background != null)
        {
            background.sprite = offSprite;
            background.type = Image.Type.Simple;
            background.preserveAspect = false;
            background.color = Color.white;

            var backgroundRect = (RectTransform)background.transform;
            backgroundRect.anchorMin = backgroundRect.anchorMax = new Vector2(0f, 1f);
            backgroundRect.pivot = new Vector2(0f, 1f);
            backgroundRect.sizeDelta = new Vector2(76f, 76f);
            backgroundRect.anchoredPosition = new Vector2(0f, -2f);
        }

        var checkmark = toggle.graphic as Image;
        if (checkmark != null)
        {
            checkmark.sprite = onSprite;
            checkmark.type = Image.Type.Simple;
            checkmark.preserveAspect = false;
            checkmark.color = Color.white;

            var checkmarkRect = (RectTransform)checkmark.transform;
            checkmarkRect.sizeDelta = new Vector2(76f, 76f);
            checkmarkRect.anchoredPosition = Vector2.zero;
        }

        Text label = toggle.GetComponentInChildren<Text>(true);
        if (label != null)
        {
            label.color = Color.white;
            label.fontSize = 24;
            label.alignment = TextAnchor.MiddleLeft;
            label.resizeTextForBestFit = false;
            label.rectTransform.anchorMin = new Vector2(0f, 0f);
            label.rectTransform.anchorMax = new Vector2(1f, 1f);
            label.rectTransform.offsetMin = new Vector2(96f, 0f);
            label.rectTransform.offsetMax = new Vector2(-8f, 0f);
            AddShadow(label.gameObject);
            AddLocalized(label, "fullscreen");
        }
    }

    private static void AddSelectionMarker(Button button)
    {
        if (button == null) return;

        var markerObject = new GameObject("SelectedLine",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        markerObject.transform.SetParent(button.transform, false);

        var markerRect = (RectTransform)markerObject.transform;
        markerRect.anchorMin = markerRect.anchorMax = new Vector2(0.5f, 0f);
        markerRect.pivot = new Vector2(0.5f, 0f);
        markerRect.anchoredPosition = new Vector2(0f, 6f);
        markerRect.sizeDelta = new Vector2(120f, 4f);

        var markerImage = markerObject.GetComponent<Image>();
        markerImage.color = new Color(0.96f, 0.76f, 0.30f, 1f);
        markerImage.raycastTarget = false;
        markerObject.SetActive(false);
    }

    /// <summary>Снимает persistent-вызовы со слайдеров/тумблера/дропдаунов панели.</summary>
    private static void ClearControlListeners(GameObject panel)
    {
        foreach (Slider slider in panel.GetComponentsInChildren<Slider>(true))
        {
            for (int i = slider.onValueChanged.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEventTools.RemovePersistentListener(slider.onValueChanged, i);
            slider.onValueChanged.RemoveAllListeners();
        }

        foreach (Toggle toggle in panel.GetComponentsInChildren<Toggle>(true))
        {
            for (int i = toggle.onValueChanged.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEventTools.RemovePersistentListener(toggle.onValueChanged, i);
            toggle.onValueChanged.RemoveAllListeners();
        }

        foreach (Dropdown dropdown in panel.GetComponentsInChildren<Dropdown>(true))
        {
            for (int i = dropdown.onValueChanged.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEventTools.RemovePersistentListener(dropdown.onValueChanged, i);
            dropdown.onValueChanged.RemoveAllListeners();
        }
    }

    // ============================================================== HUD

    private static Text LayoutHud(GameObject hudObject, Text textProto, GameManager gameManager)
    {
        Transform score = hudObject.transform.Find("ScoreText");
        Transform rally = hudObject.transform.Find("RallyText");

        // Чистим HUD от всего, что насоздавали прошлые прогоны
        foreach (Transform child in hudObject.transform.Cast<Transform>().ToList())
        {
            if (child == score || child == rally) continue;
            UnityEngine.Object.DestroyImmediate(child.gameObject);
        }

        score = hudObject.transform.Find("ScoreText");
        rally = hudObject.transform.Find("RallyText");

        // Окно для счёта, серии ударов и подачи в правом верхнем углу.
        RectTransform scoreWindow = CreateWindow(hudObject.transform, "ScoreWindow",
            new Vector2(360f, 250f),
            new Color(0.075f, 0.082f, 0.12f, 0.78f),
            new Color(0.96f, 0.92f, 0.82f, 0.9f));
        Anchor(scoreWindow, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-10f, -10f), new Vector2(360f, 250f));
        scoreWindow.SetAsFirstSibling();

        // --- счёт и прочий UI справа, белым с чёрной обводкой
        if (score != null)
        {
            Text scoreText = score.GetComponent<Text>();
            scoreText.fontSize = 96;
            scoreText.alignment = TextAnchor.MiddleCenter;
            scoreText.color = Color.white;
            scoreText.horizontalOverflow = HorizontalWrapMode.Overflow;
            scoreText.verticalOverflow = VerticalWrapMode.Overflow;
            if (PixelFont != null) scoreText.font = PixelFont;
            AddOutline(scoreText.gameObject);
            Anchor((RectTransform)score, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-22f, -14f), new Vector2(336f, 130f));
        }

        // Центрированная надпись результата матча (вместо счёта на время финиша)
        Text resultText = CreateText((RectTransform)hudObject.transform, "", 96,
            new Vector2(1600f, 130f), textProto, null, TextAnchor.MiddleCenter);
        resultText.gameObject.name = "ResultText";
        resultText.color = Color.white;
        resultText.horizontalOverflow = HorizontalWrapMode.Overflow;
        resultText.verticalOverflow = VerticalWrapMode.Overflow;
        if (PixelFont != null) resultText.font = PixelFont;
        AddOutline(resultText.gameObject);
        Anchor(resultText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -14f), new Vector2(1600f, 130f));
        resultText.gameObject.SetActive(false);

        if (rally != null)
        {
            Text rallyText = rally.GetComponent<Text>();
            rallyText.fontSize = 28;
            rallyText.alignment = TextAnchor.MiddleCenter;
            rallyText.color = Color.white;
            rallyText.horizontalOverflow = HorizontalWrapMode.Overflow;
            rallyText.verticalOverflow = VerticalWrapMode.Overflow;
            if (PixelFont != null) rallyText.font = PixelFont;
            AddOutline(rallyText.gameObject);
            Anchor((RectTransform)rally, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-22f, -158f), new Vector2(336f, 40f));
        }

        Text serve = CreateText((RectTransform)hudObject.transform, "Подача: вы", 28, new Vector2(336, 40), textProto, null, TextAnchor.MiddleCenter);
        serve.gameObject.name = "TT_ServeText";
        serve.color = Color.white;
        serve.horizontalOverflow = HorizontalWrapMode.Overflow;
        serve.verticalOverflow = VerticalWrapMode.Overflow;
        AddOutline(serve.gameObject);
        Anchor(serve.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-22f, -206f), new Vector2(336f, 40f));

        // --- полоска заряда суперудара
        CreateSuperBar(hudObject);

        if (gameManager != null) SetRef(gameManager, "serveIndicatorText", serve);
        if (gameManager != null) SetRef(gameManager, "resultText", resultText);

        return serve;
    }

    /// <summary>Полоска заряда суперудара: тёмный фон + градиентная заливка.</summary>
    private static void CreateSuperBar(GameObject hudObject)
    {
        var barObject = new GameObject("SuperBar", typeof(RectTransform));
        barObject.transform.SetParent(hudObject.transform, false);

        var barRect = (RectTransform)barObject.transform;
        barRect.anchorMin = new Vector2(1f, 0f);
        barRect.anchorMax = new Vector2(1f, 0f);
        barRect.pivot = new Vector2(1f, 0f);
        barRect.sizeDelta = new Vector2(400f, 28f);
        barRect.anchoredPosition = new Vector2(-28f, 20f);

        var bgObject = new GameObject("Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        bgObject.transform.SetParent(barObject.transform, false);
        var bgRect = (RectTransform)bgObject.transform;
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        var background = bgObject.GetComponent<Image>();
        background.color = new Color(0.08f, 0.09f, 0.12f, 0.92f);
        background.raycastTarget = false;
        AddOutline(bgObject);

        var fillObject = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        fillObject.transform.SetParent(barObject.transform, false);
        var fillRect = (RectTransform)fillObject.transform;
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(3f, 3f);
        fillRect.offsetMax = new Vector2(-3f, -3f);

        var fill = fillObject.GetComponent<Image>();
        fill.sprite = SuperFillSprite;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.fillAmount = 0f;
        fill.color = Color.white;
        fill.raycastTarget = false;
        if (fill.sprite == null) Log("[WARN] полоска суперудара без градиента");

        var bar = hudObject.GetComponent<SuperBarUI>();
        if (bar == null) bar = hudObject.AddComponent<SuperBarUI>();
        SetRef(bar, "fill", fill);
    }

    /// <summary>Чёрная обводка для текста и картинок.</summary>
    private static void AddOutline(GameObject target, Color? color = null, float distance = 2f)
    {
        // Старые Shadow от предыдущих сборок дают двойную тень — убираем
        foreach (Shadow legacy in target.GetComponents<Shadow>())
            if (!(legacy is Outline))
                UnityEngine.Object.DestroyImmediate(legacy);

        var outline = target.GetComponent<Outline>();
        if (outline == null) outline = target.AddComponent<Outline>();

        outline.effectColor = color ?? Color.black;
        outline.effectDistance = new Vector2(distance, -distance);
        outline.useGraphicAlpha = false;
    }

    /// <summary>Позиционирование с явным anchor/pivot — от края экрана, а не от центра.</summary>
    private static void Anchor(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }

    // ============================================================== ссылки

    private static void WireManager(MainMenuManager menu, SettingsManager settings, GameObject canvas, GameObject hud,
        Dictionary<string, GameObject> panels, CharacterSelectScreen select, Text placeholderText,
        GameManager gameManager, Text serveText)
    {
        SetRef(menu, "menuRoot", canvas);
        SetRef(menu, "hudRoot", hud);
        SetRef(menu, "rootPanel", panels["MainMenuRoot"]);
        SetRef(menu, "startGamePanel", panels["StartGamePanel"]);
        SetRef(menu, "singleplayerPanel", panels["SingleplayerPanel"]);
        SetRef(menu, "multiplayerPanel", panels["MultiplayerPanel"]);
        SetRef(menu, "storyPanel", panels["StoryPanel"]);
        SetRef(menu, "tournamentPanelSP", panels["TournamentPanelSP"]);
        SetRef(menu, "versusPanelSP", panels["VersusPanelSP"]);
        SetRef(menu, "tournamentPanelMP", panels["TournamentPanelMP"]);
        SetRef(menu, "versusPanelMP", panels["VersusPanelMP"]);
        SetRef(menu, "difficultyPanel", panels["DifficultyPanel"]);
        SetRef(menu, "storyLevelPanel", panels["StoryLevelPanel"]);
        SetRef(menu, "characterSelectPanel", panels["CharacterSelectPanel"]);
        SetRef(menu, "settingsPanel", panels["SettingsPanel"]);
        SetRef(menu, "controlsSettingsPanel", panels["ControlsSettingsPanel"]);
        SetRef(menu, "controlsBindingUI",
            panels["ControlsSettingsPanel"].GetComponent<ControlsBindingUI>());
        SetRef(menu, "placeholderPanel", panels["PlaceholderPanel"]);
        SetRef(menu, "characterSelect", select);
        SetRef(menu, "placeholderText", placeholderText);

        // LanguageManager живёт на всегда активном MenuManager, иначе его Awake
        // не сработает, пока выключен Canvas меню
        if (menu.GetComponent<LanguageManager>() == null) menu.gameObject.AddComponent<LanguageManager>();
        var strayLanguage = canvas.GetComponent<LanguageManager>();
        if (strayLanguage != null) UnityEngine.Object.DestroyImmediate(strayLanguage);

        // Canvas меню включён (иначе Start() менеджера не покажет главное меню),
        // HUD выключен до начала матча
        canvas.SetActive(true);
        hud.SetActive(false);

        // Все панели, кроме корневой, изначально скрыты (Start() сам выставит нужную)
        foreach (var pair in panels)
            if (pair.Key != "MainMenuRoot" && panelIsChild(pair.Value, canvas))
                pair.Value.SetActive(false);

        EditorUtility.SetDirty(menu);
        EditorUtility.SetDirty(settings);
        if (gameManager != null) EditorUtility.SetDirty(gameManager);
    }

    private static bool panelIsChild(GameObject panel, GameObject canvas)
    {
        return panel != null && panel.transform.IsChildOf(canvas.transform);
    }

    // ============================================================== создание объектов

    private static GameObject CreatePanel(GameObject proto, Transform canvas, string name)
    {
        GameObject panel = Clone(proto, canvas, name);
        foreach (Transform child in panel.transform.Cast<Transform>().ToList())
            UnityEngine.Object.DestroyImmediate(child.gameObject);

        var rect = (RectTransform)panel.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var image = panel.GetComponent<Image>();
        if (image != null)
        {
            image.color = new Color(0f, 0f, 0f, 0f);
            image.raycastTarget = false;
        }

        panel.SetActive(true);
        return panel;
    }

    private static RectTransform CreateContent(Transform panel)
    {
        // Без LayoutGroup: он переопределял размеры кнопок и ломал отрисовку спрайтов.
        // Раскладку делаем вручную через ArrangeChildren().
        var contentObject = new GameObject("Content", typeof(RectTransform));
        contentObject.transform.SetParent(panel, false);

        var rect = (RectTransform)contentObject.transform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(700f, 600f);

        return rect;
    }

    /// <summary>Стопка по центру: элементы идут сверху вниз с заданным зазором.</summary>
    private static void ArrangeChildren(RectTransform content, float spacing)
    {
        var kids = new List<RectTransform>();
        float total = 0f;

        foreach (Transform child in content)
        {
            var rect = (RectTransform)child;
            float height = rect.sizeDelta.y > 0f ? rect.sizeDelta.y : 40f;
            kids.Add(rect);
            total += height;
        }

        if (kids.Count == 0) return;
        if (kids.Count > 1) total += spacing * (kids.Count - 1);

        float y = total / 2f;
        foreach (RectTransform rect in kids)
        {
            float height = rect.sizeDelta.y > 0f ? rect.sizeDelta.y : 40f;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, y - height / 2f);
            y -= height + spacing;
        }
    }

    private static void CreateGap(RectTransform parent, float height)
    {
        var gap = new GameObject("Gap", typeof(RectTransform), typeof(LayoutElement));
        gap.transform.SetParent(parent, false);
        var element = gap.GetComponent<LayoutElement>();
        element.minHeight = height;
        element.preferredHeight = height;
        ((RectTransform)gap.transform).sizeDelta = new Vector2(0, height);
    }

    /// <summary>Стартовый экран: огромный TINY TENNIS и «нажмите любую кнопку».</summary>
    private static StartScreen BuildStartScreen(Sprite backdropSprite, Text textProto)
    {
        // Старые сборки могли оставить дубль
        foreach (Canvas old in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (old != null && old.gameObject.name == "StartScreen")
                UnityEngine.Object.DestroyImmediate(old.gameObject);

        var canvasObject = new GameObject("StartScreen",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));

        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        ConfigureCanvasScaler(canvasObject);

        Image background = CreateImage(canvasObject.transform, "Backdrop", Color.white);
        if (backdropSprite != null)
        {
            background.sprite = backdropSprite;
            background.preserveAspect = false;
        }
        Stretch(background.rectTransform);
        background.raycastTarget = true;

        Text title = CreateText((RectTransform)canvasObject.transform, "TINY TENNIS", 220,
            new Vector2(1800, 300), textProto, "title", TextAnchor.MiddleCenter);
        title.color = Color.white;
        title.gameObject.AddComponent<LetterSpacing>();
        AddOutline(title.gameObject, null, 8f);
        title.rectTransform.anchoredPosition = new Vector2(0f, 60f);

        Text prompt = CreateText((RectTransform)canvasObject.transform, "Нажмите любую кнопку, чтобы продолжить", 32,
            new Vector2(1200, 60), textProto, "press_any_key", TextAnchor.MiddleCenter);
        prompt.color = Color.white;
        AddOutline(prompt.gameObject);
        prompt.rectTransform.anchoredPosition = new Vector2(0f, -320f);

        Image fade = CreateImage(canvasObject.transform, "Fade", new Color(0f, 0f, 0f, 0f));
        Stretch(fade.rectTransform);
        fade.raycastTarget = false;

        var start = canvasObject.AddComponent<StartScreen>();
        SetRef(start, "title", title.rectTransform);
        SetRef(start, "prompt", prompt);
        SetRef(start, "fade", fade);

        Log("Стартовый экран собран");
        return start;
    }

    /// <summary>Отдельный Canvas паузы: затемнение, кнопки и памятка по управлению.</summary>
    private static PauseMenu BuildPauseMenu(GameObject menuCanvas, Text textProto, MainMenuManager menu)
    {
        // Прошлые сборки оставляли дубли Canvas паузы — убираем
        foreach (Canvas old in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (old != null && old.gameObject.name == "PauseMenu")
                UnityEngine.Object.DestroyImmediate(old.gameObject);

        var canvasObject = new GameObject("PauseMenu",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));

        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        ConfigureCanvasScaler(canvasObject);

        var pause = canvasObject.AddComponent<PauseMenu>();

        // затемнение
        var dimObject = new GameObject("Dim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        dimObject.transform.SetParent(canvasObject.transform, false);
        var dimRect = (RectTransform)dimObject.transform;
        dimRect.anchorMin = Vector2.zero;
        dimRect.anchorMax = Vector2.one;
        dimRect.offsetMin = Vector2.zero;
        dimRect.offsetMax = Vector2.zero;

        var dim = dimObject.GetComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.65f);
        dim.raycastTarget = true;

        // содержимое
        RectTransform content = CreateContent(canvasObject.transform);

        Text pauseTitle = CreateText(content, "Пауза", 52, new Vector2(600, 76), textProto, "pause", TextAnchor.MiddleCenter);
        pauseTitle.color = Color.white;
        AddOutline(pauseTitle.gameObject);
        Place(pauseTitle.rectTransform, new Vector2(0f, 210f));

        // Кнопки — по центру
        Button resume = CreateButton(content, "resume", "Button \"Resume\"", ButtonSize, null, pause.Close);
        Place(resume.GetComponent<RectTransform>(), new Vector2(0f, 90f));

        Button restart = CreateButton(content, "restart", "Button \"Restart\"", ButtonSize, null, menu.RestartCurrentMatch);
        Place(restart.GetComponent<RectTransform>(), new Vector2(0f, -10f));

        Button settings = CreateButton(content, "settings", "Button \"Settings\"", ButtonSize, null, menu.OpenPauseSettings);
        Place(settings.GetComponent<RectTransform>(), new Vector2(0f, -110f));

        Button mainMenu = CreateButton(content, "main_menu", "Button \"Main Menu\"", ButtonSize, null, menu.PauseToMainMenu);
        Place(mainMenu.GetComponent<RectTransform>(), new Vector2(0f, -210f));

        // Схема управления — в отдельном окне справа от кнопок.
        RectTransform controlsWindow = CreateWindow(content, "PauseControlsWindow",
            new Vector2(600f, 360f),
            new Color(0.075f, 0.082f, 0.12f, 0.98f),
            new Color(0.96f, 0.92f, 0.82f, 1f));
        Place(controlsWindow, new Vector2(620f, 20f));

        // Гайд — сбоку, справа от кнопок
        Text controlsTitle = CreateText(content, "Управление", 28, new Vector2(520, 38), textProto, "controls_title", TextAnchor.MiddleLeft);
        controlsTitle.color = Color.white;
        controlsTitle.alignment = TextAnchor.MiddleCenter;
        AddOutline(controlsTitle.gameObject);
        controlsTitle.gameObject.name = "PauseControlsTitle";
        Place(controlsTitle.rectTransform, new Vector2(620f, 150f));

        Text controlsText = CreateText(content, "Пробел — подача", 22, new Vector2(520, 240), textProto, null, TextAnchor.MiddleLeft);
        controlsText.color = Color.white;
        controlsText.alignment = TextAnchor.MiddleCenter;
        controlsText.lineSpacing = 1.15f;
        AddOutline(controlsText.gameObject);
        controlsText.gameObject.name = "PauseControlsText";
        Place(controlsText.rectTransform, new Vector2(620f, 0f));
        controlsText.gameObject.AddComponent<ControlsHintText>();

        canvasObject.SetActive(false);
        return pause;
    }

    private static Button CreateButton(RectTransform parent, string key, string name, Vector2 size, GameObject buttonProto, UnityAction onClick)
    {
        Sprite ruSprite = GetButtonSprite(key, russian: true);
        Sprite enSprite = GetButtonSprite(key, russian: false);

        // Кнопка собирается с нуля: ровно один графический компонент и никаких
        // остатков от клонирования старых объектов (иначе над спрайтом остаётся белая плашка).
        var buttonObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        buttonObject.transform.SetParent(parent, false);

        var rect = (RectTransform)buttonObject.transform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;

        var button = buttonObject.AddComponent<Button>();

        if (ruSprite != null && enSprite != null)
        {
            rect.sizeDelta = new Vector2(ruSprite.rect.width * SpriteScale, ruSprite.rect.height * SpriteScale);

            var raw = buttonObject.AddComponent<RawImage>();
            raw.texture = ruSprite.texture;
            raw.uvRect = new Rect(0f, 0f, 1f, 1f);
            raw.color = Color.white;
            raw.raycastTarget = true;

            var localized = buttonObject.AddComponent<LocalizedButtonSprite>();
            localized.SetSprites(ruSprite, enSprite, SpriteScale);

            button.targetGraphic = raw;

            ApplyButtonColors(button,
                Color.white,
                new Color(0.80f, 0.80f, 0.86f),
                new Color(0.66f, 0.66f, 0.72f),
                Color.white);
        }
        else
        {
            Log($"[WARN] нет спрайта для кнопки '{key}' — рисую заглушку");

            var image = buttonObject.AddComponent<Image>();
            image.color = new Color(0.20f, 0.22f, 0.30f, 1f);
            image.raycastTarget = true;
            button.targetGraphic = image;
        }

        Wire(button, onClick);
        AddButtonSound(button);
        return button;
    }

    private static Sprite GetButtonSprite(string key, bool russian)
    {
        string path = $"{ButtonFolder}/btn_{key}_{(russian ? "ru" : "en")}.png";
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static void ConfigureButtonSprites()
    {
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ButtonFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
            ConfigureSpriteImporter(path);
            count++;
        }

        Log($"Спрайты кнопок: {count} файлов в {ButtonFolder}");
    }

    /// <summary>Импорт пиксельного шрифта: hinted raster, чтобы пиксели не мылились.</summary>
    private static void ConfigurePixelFont()
    {
        var importer = AssetImporter.GetAtPath(FontPath) as TrueTypeFontImporter;
        if (importer == null)
        {
            Log("[WARN] не найден шрифт " + FontPath);
            return;
        }

        importer.fontSize = 16;
        importer.fontRenderingMode = FontRenderingMode.HintedRaster;
        importer.characterPadding = 1;
        importer.characterSpacing = 0;
        importer.includeFontData = true;
        importer.SaveAndReimport();

        PixelFont = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        Log($"Шрифт: {(PixelFont != null ? PixelFont.name : "НЕ ЗАГРУЖЕН")}");
    }

    private static CharacterSkin FindSkin(string assetName)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:CharacterSkin", new[] { "Assets/Sprites/skins" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.Equals(Path.GetFileNameWithoutExtension(path), assetName, StringComparison.OrdinalIgnoreCase))
                return AssetDatabase.LoadAssetAtPath<CharacterSkin>(path);
        }

        Log("[WARN] не найден скин " + assetName);
        return null;
    }

    private static void SetButtonArray(UnityEngine.Object target, string field, Button[] buttons)
    {
        var serialized = new SerializedObject(target);
        var property = serialized.FindProperty(field);
        if (property == null)
        {
            Log($"[WARN] нет поля '{field}'");
            return;
        }

        property.arraySize = buttons.Length;
        for (int i = 0; i < buttons.Length; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = buttons[i];

        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetSkinArray(UnityEngine.Object target, string field, CharacterSkin[] skins)
    {
        var serialized = new SerializedObject(target);
        var property = serialized.FindProperty(field);
        if (property == null)
        {
            Log($"[WARN] нет поля '{field}'");
            return;
        }

        property.arraySize = skins.Length;
        for (int i = 0; i < skins.Length; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = skins[i];

        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetTextArray(UnityEngine.Object target, string field, Text[] texts)
    {
        var serialized = new SerializedObject(target);
        var property = serialized.FindProperty(field);
        if (property == null)
        {
            Log($"[WARN] нет поля '{field}'");
            return;
        }

        property.arraySize = texts.Length;
        for (int i = 0; i < texts.Length; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = texts[i];

        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Тянем Canvas под любое разрешение: референс 1920x1080, матч 0.5.</summary>
    private static void ConfigureCanvasScaler(GameObject canvasObject)
    {
        if (canvasObject == null) return;

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = canvasObject.AddComponent<CanvasScaler>();

        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        EditorUtility.SetDirty(scaler);
    }

    /// <summary>Переводит все тексты внутри объекта в верхний регистр.</summary>
    private static void UppercaseAllTexts(GameObject root)
    {
        if (root == null) return;

        foreach (Text text in root.GetComponentsInChildren<Text>(true))
            if (!string.IsNullOrEmpty(text.text))
                text.text = text.text.ToUpperInvariant();
    }

    /// <summary>Ставит пиксельный шрифт всем Text внутри объекта.</summary>
    private static void ApplyFontRecursive(Transform root)
    {
        if (PixelFont == null || root == null) return;

        foreach (Text text in root.GetComponentsInChildren<Text>(true))
            text.font = PixelFont;
    }

    private static void ConfigureSpriteImporter(string path, float pixelsPerUnit = 32f)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return;

        bool changed = false;
        if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
        if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
        if (!Mathf.Approximately(importer.spritePixelsPerUnit, pixelsPerUnit)) { importer.spritePixelsPerUnit = pixelsPerUnit; changed = true; }
        if (importer.filterMode != FilterMode.Point) { importer.filterMode = FilterMode.Point; changed = true; }
        if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }

        if (changed) importer.SaveAndReimport();
    }

    private static void ConfigureBackgroundImporter()
    {
        var importer = AssetImporter.GetAtPath(BackgroundPath) as TextureImporter;
        if (importer == null)
        {
            Log("[WARN] фон ещё не импортирован: " + BackgroundPath);
            return;
        }

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 32f;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
    }

    private static void ApplyButtonColors(Button button, Color normal, Color highlighted, Color pressed, Color baseGraphic)
    {
        if (button == null) return;

        button.transition = Selectable.Transition.ColorTint;

        var colors = button.colors;
        colors.normalColor = normal;
        colors.highlightedColor = highlighted;
        colors.pressedColor = pressed;
        colors.selectedColor = normal;
        colors.disabledColor = new Color(0.1f, 0.1f, 0.12f, 0.5f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;

        var graphic = button.targetGraphic;
        if (graphic != null) graphic.color = baseGraphic;
    }

    private static void AddShadow(GameObject target, Color? color = null)
    {
        var existing = target.GetComponent<Shadow>();
        if (existing != null)
        {
            existing.effectColor = color ?? existing.effectColor;
            return;
        }

        var shadow = target.AddComponent<Shadow>();
        shadow.effectColor = color ?? new Color(0f, 0f, 0f, 0.75f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);
    }

    private static Text CreateText(RectTransform parent, string content, int fontSize, Vector2 size, Text proto, string key, TextAnchor anchor, Vector2? position = null, Color? color = null)
    {
        var textObject = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        textObject.transform.SetParent(parent, false);

        var rect = (RectTransform)textObject.transform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        if (position.HasValue) rect.anchoredPosition = position.Value;

        var text = textObject.GetComponent<Text>();
        text.font = PixelFont != null ? PixelFont
            : (proto.font != null ? proto.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        text.fontSize = fontSize;
        text.color = color ?? MenuTextColor;
        text.alignment = anchor;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        text.text = LanguageManager.Upper(content);

        if (!string.IsNullOrEmpty(key)) AddLocalized(text, key);

        return text;
    }

    private static Image CreateImage(Transform parent, string name, Color color)
    {
        var imageObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        imageObject.transform.SetParent(parent, false);
        var image = imageObject.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>Окно: цветная рамка и внутренняя подложка (фон можно сделать полупрозрачным).</summary>
    private static RectTransform CreateWindow(Transform parent, string name, Vector2 size,
        Color fillColor, Color borderColor, float border = 4f)
    {
        var root = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        root.transform.SetParent(parent, false);

        var rect = (RectTransform)root.transform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;

        var borderImage = root.GetComponent<Image>();
        // Корневая картинка не должна заливать окно цветом рамки: иначе
        // полупрозрачный фон "Панели" будет смешиваться с ней, а не с игрой.
        borderImage.color = new Color(0f, 0f, 0f, 0f);
        borderImage.raycastTarget = false;

        var inner = new GameObject("Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        inner.transform.SetParent(root.transform, false);
        var innerRect = (RectTransform)inner.transform;
        innerRect.anchorMin = Vector2.zero;
        innerRect.anchorMax = Vector2.one;
        innerRect.offsetMin = new Vector2(border, border);
        innerRect.offsetMax = new Vector2(-border, -border);

        var fillImage = inner.GetComponent<Image>();
        fillImage.color = fillColor;
        fillImage.raycastTarget = false;

        CreateBorderStrip(root.transform, "BorderTop", new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, border), borderColor);
        CreateBorderStrip(root.transform, "BorderBottom", new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, border), borderColor);
        CreateBorderStrip(root.transform, "BorderLeft", new Vector2(0f, 0f), new Vector2(0f, 1f),
            new Vector2(0f, 0.5f), new Vector2(border, 0f), borderColor);
        CreateBorderStrip(root.transform, "BorderRight", new Vector2(1f, 0f), new Vector2(1f, 1f),
            new Vector2(1f, 0.5f), new Vector2(border, 0f), borderColor);
        return rect;
    }

    private static void CreateBorderStrip(Transform parent, string name, Vector2 anchorMin,
        Vector2 anchorMax, Vector2 pivot, Vector2 size, Color color)
    {
        var stripObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        stripObject.transform.SetParent(parent, false);

        var stripRect = (RectTransform)stripObject.transform;
        stripRect.anchorMin = anchorMin;
        stripRect.anchorMax = anchorMax;
        stripRect.pivot = pivot;
        stripRect.anchoredPosition = Vector2.zero;
        stripRect.sizeDelta = size;

        var stripImage = stripObject.GetComponent<Image>();
        stripImage.color = color;
        stripImage.raycastTarget = false;
    }

    private static void AddLocalized(Text text, string key)
    {
        var localized = text.GetComponent<LocalizedText>();
        if (localized == null) localized = text.gameObject.AddComponent<LocalizedText>();
        localized.key = key;
        EditorUtility.SetDirty(localized);
        text.text = LanguageManager.Upper(LanguageManager.Get(key));
    }

    private static void Wire(Button button, UnityAction action)
    {
        if (button == null || action == null) return;
        UnityEventTools.AddVoidPersistentListener(button.onClick, action);
    }

    private static void AddButtonSound(Button button)
    {
        if (button != null && button.GetComponent<MenuButtonSound>() == null)
            button.gameObject.AddComponent<MenuButtonSound>();
    }

    private static void ClearListeners(Button button)
    {
        if (button == null) return;

        // Поштучно: в этой версии Unity нет RemovePersistentListeners(UnityEvent)
        for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(button.onClick, i);

        button.onClick.RemoveAllListeners();
    }

    // ============================================================== утилиты

    private static GameObject Clone(GameObject source, Transform parent, string name)
    {
        GameObject clone = UnityEngine.Object.Instantiate(source, parent);
        clone.name = name;
        clone.SetActive(true);
        return clone;
    }

    private static GameObject CloneHidden(GameObject source, string name)
    {
        GameObject clone = UnityEngine.Object.Instantiate(source);
        clone.name = name;
        clone.transform.SetParent(null, false);
        clone.SetActive(false);
        return clone;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void StretchToTop(RectTransform rect, Vector2 offset, Vector2 size)
    {
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = size;
        rect.anchoredPosition = offset;
    }

    private static void Place(RectTransform rect, Vector2 position)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
    }

    /// <summary>Ставит две кнопки в ряд по центру, учитывая ширину обоих языков.</summary>
    private static void PlaceButtonPair(RectTransform left, string leftKey, RectTransform right,
        string rightKey, float y, float gap = 64f)
    {
        float leftWidth = MaxButtonWidth(leftKey);
        float rightWidth = MaxButtonWidth(rightKey);
        float total = leftWidth + gap + rightWidth;
        float leftEdge = -total * 0.5f;

        Place(left, new Vector2(leftEdge + leftWidth * 0.5f, y));
        Place(right, new Vector2(leftEdge + leftWidth + gap + rightWidth * 0.5f, y));
    }

    private static float MaxButtonWidth(string key)
    {
        float width = 0f;
        Sprite ru = GetButtonSprite(key, true);
        if (ru != null) width = Mathf.Max(width, ru.rect.width * SpriteScale);
        Sprite en = GetButtonSprite(key, false);
        if (en != null) width = Mathf.Max(width, en.rect.width * SpriteScale);
        return width > 0f ? width : 200f;
    }

    private static void Size(Transform transform, float width, float height)
    {
        ((RectTransform)transform).sizeDelta = new Vector2(width, height);
    }

    private static void SetRef(UnityEngine.Object target, string field, UnityEngine.Object value)
    {
        var serialized = new SerializedObject(target);
        var property = serialized.FindProperty(field);
        if (property == null)
        {
            Log($"[WARN] нет поля '{field}' у {target.GetType().Name}");
            return;
        }

        property.objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetSkinList(CharacterSelectScreen select, List<CharacterSkin> skins)
    {
        var serialized = new SerializedObject(select);
        var property = serialized.FindProperty("availableSkins");
        property.arraySize = skins.Count;
        for (int i = 0; i < skins.Count; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = skins[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static List<CharacterSkin> LoadAllSkins()
    {
        var result = new List<CharacterSkin>();
        foreach (string guid in AssetDatabase.FindAssets("t:CharacterSkin", new[] { "Assets/Sprites/skins" }))
        {
            var skin = AssetDatabase.LoadAssetAtPath<CharacterSkin>(AssetDatabase.GUIDToAssetPath(guid));
            if (skin != null && skin.IsComplete) result.Add(skin);
            else if (skin != null) Log($"[WARN] скин {skin.name} неполный — пропущен");
        }

        result.Sort((a, b) => string.Compare(a.displayName, b.displayName, StringComparison.Ordinal));
        return result;
    }

    private static GameObject FindAny(string name)
    {
        // GameObject.Find не видит выключенные объекты, а Canvas меню в сцене выключен,
        // пока не запущена игра — поэтому ищем по всем, включая неактивные.
        foreach (Canvas canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (canvas.gameObject.name == name) return canvas.gameObject;

        foreach (Canvas canvas in Resources.FindObjectsOfTypeAll<Canvas>())
            if (canvas.gameObject.name == name && canvas.gameObject.scene.IsValid()) return canvas.gameObject;

        return null;
    }

    private static Button FindFirstButton(GameObject root)
    {
        return root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.GetComponentInChildren<Text>(true) != null);
    }

    private static Text FindFirstText(GameObject root)
    {
        return root.GetComponentsInChildren<Text>(true).FirstOrDefault();
    }

    private static GameObject FindPanel(GameObject canvas, string name)
    {
        Transform child = canvas.transform.Find(name);
        return child != null ? child.gameObject : null;
    }

    private static void Log(string message)
    {
        report.AppendLine(message);
        Debug.Log("[TT-MENU] " + message);
    }
}
