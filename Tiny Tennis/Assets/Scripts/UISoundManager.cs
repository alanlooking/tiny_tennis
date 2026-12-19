using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Короткие звуки интерфейса: лёгкое наведение и мягкое нажатие.
/// Громкость берётся из общей настройки звуков (SettingsManager / AudioManager).
/// </summary>
public class UISoundManager : MonoBehaviour
{
    public static UISoundManager Instance { get; private set; }

    private const string HoverClipPath = "Audio/UI/ui_hover";
    private const string ClickClipPath = "Audio/UI/ui_click";

    private const float HoverGain = 0.80f;
    private const float ClickGain = 0.65f;

    private AudioSource hoverSource;
    private AudioSource clickSource;
    private AudioClip hoverClip;
    private AudioClip clickClip;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (UnityEngine.Object.FindFirstObjectByType<UISoundManager>() != null) return;
        new GameObject("UISoundManager").AddComponent<UISoundManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        hoverSource = CreateSource();
        clickSource = CreateSource();
        hoverClip = Resources.Load<AudioClip>(HoverClipPath);
        clickClip = Resources.Load<AudioClip>(ClickClipPath);

        // Подстраховка для кнопок, созданных в сцене не через MenuSetup
        // (включая пункты выпадающих списков).
        foreach (Button button in UnityEngine.Object.FindObjectsByType<Button>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (button != null && button.GetComponent<MenuButtonSound>() == null)
                button.gameObject.AddComponent<MenuButtonSound>();
        }
    }

    private static AudioSource CreateSource()
    {
        var source = new GameObject("UISoundSource").AddComponent<AudioSource>();
        source.transform.SetParent(Instance != null ? Instance.transform : null, false);
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;
        return source;
    }

    public static void PlayHover()
    {
        if (Instance != null) Instance.PlayHoverInternal();
    }

    public static void PlayClick()
    {
        if (Instance != null) Instance.PlayClickInternal();
    }

    private void PlayHoverInternal()
    {
        if (hoverClip == null || hoverSource == null) return;
        float volume = Mathf.Clamp01(AudioManager.SoundVolume) * HoverGain;
        if (volume > 0f) hoverSource.PlayOneShot(hoverClip, volume);
    }

    private void PlayClickInternal()
    {
        if (clickClip == null || clickSource == null) return;
        float volume = Mathf.Clamp01(AudioManager.SoundVolume) * ClickGain;
        if (volume > 0f) clickSource.PlayOneShot(clickClip, volume);
    }
}
