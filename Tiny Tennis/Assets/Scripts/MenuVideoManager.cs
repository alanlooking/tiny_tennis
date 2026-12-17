using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Замыленные игровые ролики на фоне стартового экрана и главного меню.
/// Создаётся сам при запуске сцены. Пять клипов лежат в StreamingAssets/MenuVideos
/// и чередуются: при запуске игры берётся следующий после прошлого запуска,
/// а при каждом возврате в главное меню — следующий по кругу.
/// </summary>
public class MenuVideoManager : MonoBehaviour
{
    public static MenuVideoManager Instance { get; private set; }

    private const string VideoFolderName = "MenuVideos";
    private const string PrefsKey = "MenuVideo_LastClip";
    private const float MenuVeilAlpha = 0.62f;
    private const int VideoWidth = 1280;
    private const int VideoHeight = 720;

    private static readonly string[] ClipNames =
    {
        "menu_clip_01",
        "menu_clip_02",
        "menu_clip_03",
        "menu_clip_04",
        "menu_clip_05",
    };

    private VideoPlayer player;
    private RenderTexture renderTexture;
    private MainMenuManager menu;
    private RawImage[] rawImages;
    private Image[] backdrops;

    private bool hasVideo;
    private bool playWhenPrepared;
    private bool wasInMatch;
    private int currentClip = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (UnityEngine.Object.FindFirstObjectByType<MenuVideoManager>() != null) return;
        new GameObject("MenuVideoManager").AddComponent<MenuVideoManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        menu = UnityEngine.Object.FindFirstObjectByType<MainMenuManager>();

        renderTexture = new RenderTexture(VideoWidth, VideoHeight, 0, RenderTextureFormat.ARGB32);
        renderTexture.name = "MenuVideoRT";
        renderTexture.Create();

        rawImages = new RawImage[2];
        backdrops = new Image[2];
        rawImages[0] = AttachVideo("StartScreen", out backdrops[0]);
        rawImages[1] = AttachVideo("MainMenu", out backdrops[1]);

        GameObject playerObject = new GameObject("MenuVideoPlayer");
        playerObject.transform.SetParent(transform, false);
        player = playerObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.isLooping = true;
        player.source = VideoSource.Url;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.targetTexture = renderTexture;
        player.audioOutputMode = VideoAudioOutputMode.None;
        player.waitForFirstFrame = true;
        player.aspectRatio = VideoAspectRatio.Stretch;
        player.skipOnDrop = true;
        player.errorReceived += HandleError;
        player.prepareCompleted += HandlePrepared;

        hasVideo = false;
        for (int i = 0; i < ClipNames.Length; i++)
        {
            if (File.Exists(ClipPath(i)))
            {
                hasVideo = true;
                break;
            }
        }

        if (!hasVideo)
        {
            Debug.LogWarning("[MenuVideo] Клипы не найдены в " +
                             Path.Combine(Application.streamingAssetsPath, VideoFolderName));
            return;
        }

        // Делаем серую подложку меню полупрозрачной — за ней появляется ролик.
        foreach (Image backdrop in backdrops)
        {
            if (backdrop == null) continue;
            Color c = backdrop.color;
            c.a = MenuVeilAlpha;
            backdrop.color = c;
        }
    }

    private void Start()
    {
        if (!hasVideo) return;

        // При перезапуске игры начинаем со следующего ролика, а не с того же самого.
        int last = PlayerPrefs.GetInt(PrefsKey, -1);
        int next = (last + 1) % ClipNames.Length;
        if (next < 0) next += ClipNames.Length;
        PlayClip(next);

        wasInMatch = menu != null && menu.InMatch;
    }

    private void Update()
    {
        if (menu == null) menu = UnityEngine.Object.FindFirstObjectByType<MainMenuManager>();
        if (menu == null) return;

        bool inMatch = menu.InMatch;
        if (inMatch && !wasInMatch)
        {
            wasInMatch = true;
            if (player != null) player.Pause();
            return;
        }

        if (!inMatch && wasInMatch)
        {
            wasInMatch = false;
            if (hasVideo)
            {
                // Вернулись в главное меню — показываем следующий ролик.
                PlayClip((currentClip + 1) % ClipNames.Length);
            }
        }
    }

    private RawImage AttachVideo(string canvasName, out Image backdrop)
    {
        backdrop = null;

        GameObject canvas = GameObject.Find(canvasName);
        if (canvas == null)
        {
            Debug.LogWarning($"[MenuVideo] Не найден Canvas '{canvasName}'");
            return null;
        }

        Transform backdropTransform = canvas.transform.Find("Backdrop");
        if (backdropTransform != null)
            backdrop = backdropTransform.GetComponent<Image>();
        if (backdrop == null)
            Debug.LogWarning($"[MenuVideo] Не найден Backdrop у '{canvasName}'");

        GameObject videoObject = new GameObject("VideoBackground", typeof(RectTransform));
        RectTransform rect = (RectTransform)videoObject.transform;
        rect.SetParent(canvas.transform, false);
        rect.SetAsFirstSibling();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        RawImage raw = videoObject.AddComponent<RawImage>();
        raw.texture = renderTexture;
        raw.color = Color.white;
        raw.raycastTarget = false;

        return raw;
    }

    private void PlayClip(int index)
    {
        if (!hasVideo || player == null) return;

        index = ((index % ClipNames.Length) + ClipNames.Length) % ClipNames.Length;
        string path = ClipPath(index);
        if (!File.Exists(path))
        {
            Debug.LogWarning("[MenuVideo] Нет файла ролика: " + path);
            return;
        }

        currentClip = index;
        PlayerPrefs.SetInt(PrefsKey, index);
        playWhenPrepared = true;

        player.Stop();
        player.url = path.Replace('\\', '/');
        player.Prepare();
    }

    private void HandlePrepared(VideoPlayer vp)
    {
        if (!playWhenPrepared) return;
        playWhenPrepared = false;
        vp.Play();
    }

    private void HandleError(VideoPlayer vp, string message)
    {
        Debug.LogWarning("[MenuVideo] Ошибка воспроизведения: " + message);
    }

    private static string ClipPath(int index)
    {
        return Path.Combine(Application.streamingAssetsPath, VideoFolderName, ClipNames[index] + ".mp4");
    }

    private void OnDestroy()
    {
        if (player != null)
        {
            player.errorReceived -= HandleError;
            player.prepareCompleted -= HandlePrepared;
        }

        if (Instance == this) Instance = null;

        if (renderTexture != null)
        {
            renderTexture.Release();
            Destroy(renderTexture);
        }
    }
}
