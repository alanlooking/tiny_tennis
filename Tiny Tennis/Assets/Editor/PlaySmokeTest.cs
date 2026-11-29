using System;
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
///   2. навигация Start Game → Singleplayer → Tournament → выбор персонажа работает;
///   3. выбор персонажа стартует матч, меню скрывается, скины применены;
///   4. игрок получил north-клипы, бот — south;
///   5. возврат в меню останавливает матч.
/// </summary>
[InitializeOnLoad]
public static class PlaySmokeTest
{
    private const string PrefsKey = "TT_SmokeTestStage";
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    private static readonly StringBuilder report = new StringBuilder();
    private static int frames;
    private static int stage;
    private static int failures;
    private static bool playSeen;
    private static float playStartedAt;
    private static int waitUntilFrame;
    private static int captureIndex;
    private static string captureDir;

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

        if (!playSeen)
        {
            playSeen = true;
            playStartedAt = (float)EditorApplication.timeSinceStartup;
        }
        else if ((float)EditorApplication.timeSinceStartup - playStartedAt > 120f)
        {
            Log("!! timeout: тест не дошёл до конца за 120 секунд");
            failures++;
            Finish(1);
            return;
        }

        frames++;

        // Ждём пару кадров, чтобы скриншот успел записаться
        if (frames < waitUntilFrame) return;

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
                case 5: StageAfterMatch(); break;
                case 6: StageSecondMatch(); break;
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

        GameObject menu = FindAny("MainMenu");
        GameObject hud = FindAny("GameplayHUD");
        GameObject root = FindAny("MainMenuRoot");

        Check(menu != null && menu.activeSelf, "Canvas меню активен");
        Check(hud != null && !hud.activeSelf, "HUD скрыт в меню");
        Check(root != null && root.activeSelf, "MainMenuRoot показан");

        Capture("menu_main");
    }

    private static void StageSettings()
    {
        stage = 2;
        Log("--- stage: settings ---");

        MainMenuManager.Instance.OpenSettings();
        Check(FindAny("SettingsPanel").activeSelf, "SettingsPanel открыт");

        var settings = UnityEngine.Object.FindFirstObjectByType<SettingsManager>();
        Check(settings != null, "SettingsManager найден");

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

            Capture("menu_english");

            settings.SetLanguage(0); // назад на русский
            Check(LocalizedText.Compose("start_game", "") == "Начать игру",
                "Язык вернулся на русский");
        }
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
        Check(FindAny("CharacterSelectPanel").activeSelf, "CharacterSelectPanel открыт");

        var select = UnityEngine.Object.FindFirstObjectByType<CharacterSelectScreen>();
        Check(select != null, "CharacterSelectScreen найден");
        Check(select != null && select.AvailableSkins != null && select.AvailableSkins.Length >= 32,
            "Скинов в списке: " + (select != null && select.AvailableSkins != null ? select.AvailableSkins.Length : 0));

        GameObject grid = FindAny("Grid");
        Check(grid != null, "Сетка портретов есть");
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

        GameManager game = GameManager.Instance;
        Check(game != null && game.MatchStarted, "Матч стартовал");
        Check(game != null && game.PlayerSkin != null, "Скин игрока задан: " + (game != null && game.PlayerSkin != null ? game.PlayerSkin.displayName : "null"));
        Check(game != null && game.BotSkin != null, "Скин бота задан: " + (game != null && game.BotSkin != null ? game.BotSkin.displayName : "null"));
        Check(game != null && game.PlayerSkin != game.BotSkin, "Соперник отличается от игрока");

        GameObject menu = FindAny("MainMenu");
        GameObject hud = FindAny("GameplayHUD");
        Check(!menu.activeSelf, "Меню скрыто во время матча");
        Check(hud.activeSelf, "HUD показан во время матча");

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

        Capture("match");
    }

    private static void StageAfterMatch()
    {
        stage = 6;
        Log("--- stage: return to menu ---");

        MainMenuManager.Instance.ReturnToMenu();

        Check(!GameManager.Instance.MatchStarted, "Матч остановлен");
        Check(FindAny("MainMenu").activeSelf, "Меню снова показано");
        Check(FindAny("MainMenuRoot").activeSelf, "Главное меню на экране");
        Check(!FindAny("GameplayHUD").activeSelf, "HUD снова скрыт");
    }

    /// <summary>Второй матч после возврата в меню — проверка, что состояние не залипло.</summary>
    private static void StageSecondMatch()
    {
        stage = 7;
        Log("--- stage: second match ---");

        MainMenuManager menu = MainMenuManager.Instance;
        menu.OpenStartGame();
        menu.OpenSingleplayer();
        menu.OpenVersusSP();
        menu.OpenCharacterSelectSPVersus();

        GameObject grid = FindAny("Grid");
        Button[] buttons = grid.GetComponentsInChildren<Button>(false); // только активные
        Check(buttons.Length == 32, "Сетка пересобрана ровно: " + buttons.Length + " кнопок");

        buttons[1].onClick.Invoke();

        GameManager game = GameManager.Instance;
        Check(game != null && game.MatchStarted, "Второй матч стартовал");

        var ball = UnityEngine.Object.FindFirstObjectByType<Ball>();
        var renderer = ball != null ? ball.GetComponent<SpriteRenderer>() : null;
        Check(renderer != null && renderer.enabled, "Мяч снова виден");
        Check(ball != null && !ball.IsServed, "Мяч ждёт подачи");

        menu.ReturnToMenu();
        Check(!game.MatchStarted, "Матч #2 остановлен");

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

    private static void Capture(string name)
    {
        try
        {
            captureDir ??= Path.Combine(Directory.GetCurrentDirectory(), "Logs", "screens");
            Directory.CreateDirectory(captureDir);

            string path = Path.Combine(captureDir, $"{captureIndex++:00}_{name}.png");

            // ScreenCapture в batchmode ничего не пишет (нет Game View),
            // поэтому рисуем Canvas камерой в RenderTexture вручную.
            GameObject canvasObject = FindAny("MainMenu");
            if (canvasObject == null || !canvasObject.activeInHierarchy)
                canvasObject = FindAny("GameplayHUD");

            Canvas canvas = canvasObject != null ? canvasObject.GetComponent<Canvas>() : null;
            if (canvas == null)
            {
                Log("  screenshot skipped: нет Canvas");
                return;
            }

            const int width = 1920, height = 1080;

            var cameraObject = new GameObject("__CaptureCamera");
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.06f, 0.07f, 0.11f, 1f);
            camera.orthographic = true;
            camera.orthographicSize = 5.4f;
            camera.transform.position = new Vector3(0f, 0f, -10f);
            camera.cullingMask = ~0; // UI-слой должен попасть в кадр
            camera.depth = 100;

            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = texture;

            RenderMode previousMode = canvas.renderMode;
            Camera previousCamera = canvas.worldCamera;
            float previousPlane = canvas.planeDistance;

            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 5f;
            Canvas.ForceUpdateCanvases();

            camera.Render();

            RenderTexture.active = texture;
            var shot = new Texture2D(width, height, TextureFormat.RGBA32, false);
            shot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            shot.Apply();
            RenderTexture.active = null;

            File.WriteAllBytes(path, shot.EncodeToPNG());
            Log("  screenshot -> " + path);

            canvas.renderMode = previousMode;
            canvas.worldCamera = previousCamera;
            canvas.planeDistance = previousPlane;

            camera.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(cameraObject);
            UnityEngine.Object.DestroyImmediate(texture);
            UnityEngine.Object.DestroyImmediate(shot);
        }
        catch (Exception e)
        {
            Log("  screenshot failed: " + e.Message);
        }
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
}
