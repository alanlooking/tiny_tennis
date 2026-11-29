using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Audio;

/// <summary>
/// Логика панели Settings.
/// Сохраняет значения в PlayerPrefs и (опционально) применяет через AudioMixer.
///
/// Размещение:
///   - Повесь этот скрипт на тот же GameObject, что и MainMenuManager
///     (или на отдельный менеджер, который всегда активен).
///   - НЕ вешай на саму панель Settings — иначе Start() сработает только
///     при первом открытии панели.
///   - В Инспекторе назначь ссылки на Slider/Toggle/Dropdown из панели Settings.
/// </summary>
public class SettingsManager : MonoBehaviour
{
    [Header("Audio Mixer (опционально)")]
    [Tooltip("Создай AudioMixer, обведи группы Music и Sounds,Expose Parameters 'MusicVolume' и 'SoundsVolume'. Если пусто — значения только сохраняются в PlayerPrefs.")]
    [SerializeField] private AudioMixer audioMixer;

    [Header("UI элементы")]
    [SerializeField] private Slider musicVolumeSlider;
    [SerializeField] private Slider soundsVolumeSlider;
    [SerializeField] private Toggle fullscreenToggle;
    [SerializeField] private Dropdown languageDropdown;

    [Header("Значения по умолчанию")]
    [SerializeField] private float defaultVolume = 0.8f;
    [SerializeField] private bool defaultFullscreen = true;
    [SerializeField] private int defaultLanguageIndex = 0;

    private const string KEY_MUSIC      = "Settings_MusicVolume";
    private const string KEY_SOUNDS     = "Settings_SoundsVolume";
    private const string KEY_FULLSCREEN = "Settings_Fullscreen";
    private const string KEY_LANGUAGE   = "Settings_Language";

    private void Start()
    {
        LoadSettings();

        if (musicVolumeSlider != null)
            musicVolumeSlider.onValueChanged.AddListener(SetMusicVolume);
        if (soundsVolumeSlider != null)
            soundsVolumeSlider.onValueChanged.AddListener(SetSoundsVolume);
        if (fullscreenToggle != null)
            fullscreenToggle.onValueChanged.AddListener(SetFullscreen);
        if (languageDropdown != null)
            languageDropdown.onValueChanged.AddListener(SetLanguage);
    }

    // ===== Публичные методы (можно вешать на UI напрямую) =====

    public void SetMusicVolume(float value)
    {
        PlayerPrefs.SetFloat(KEY_MUSIC, value);
        if (audioMixer != null)
            audioMixer.SetFloat("MusicVolume", LinearToDb(value));
    }

    public void SetSoundsVolume(float value)
    {
        PlayerPrefs.SetFloat(KEY_SOUNDS, value);
        if (audioMixer != null)
            audioMixer.SetFloat("SoundsVolume", LinearToDb(value));
    }

    public void SetFullscreen(bool isFullscreen)
    {
        Screen.fullScreen = isFullscreen;
        PlayerPrefs.SetInt(KEY_FULLSCREEN, isFullscreen ? 1 : 0);
    }

    public void SetLanguage(int index)
    {
        PlayerPrefs.SetInt(KEY_LANGUAGE, index);

        // Реально переключаем язык интерфейса
        if (LanguageManager.Instance != null) LanguageManager.Instance.SetLanguage(index);

        Debug.Log($"[Settings] Выбран язык: индекс {index}");
    }

    // ===== Загрузка =====

    private void LoadSettings()
    {
        float music = PlayerPrefs.GetFloat(KEY_MUSIC, defaultVolume);
        float sounds = PlayerPrefs.GetFloat(KEY_SOUNDS, defaultVolume);
        bool fullscreen = PlayerPrefs.GetInt(KEY_FULLSCREEN, defaultFullscreen ? 1 : 0) == 1;
        int language = PlayerPrefs.GetInt(KEY_LANGUAGE, defaultLanguageIndex);

        if (musicVolumeSlider != null) musicVolumeSlider.value = music;
        if (soundsVolumeSlider != null) soundsVolumeSlider.value = sounds;
        if (fullscreenToggle != null) fullscreenToggle.isOn = fullscreen;

        if (languageDropdown != null)
        {
            languageDropdown.value = language;
            // Панель настроек на старте выключена, и Dropdown не перерисовывает
            // подпись сам — обновляем вручную
            languageDropdown.RefreshShownValue();
        }

        Screen.fullScreen = fullscreen;

        if (audioMixer != null)
        {
            audioMixer.SetFloat("MusicVolume", LinearToDb(music));
            audioMixer.SetFloat("SoundsVolume", LinearToDb(sounds));
        }
    }

    private void OnDestroy()
    {
        PlayerPrefs.Save();
    }

    // ===== Утилита: 0..1 -> dB =====
    private static float LinearToDb(float linear)
    {
        // value=0 → почти тишина (-80 dB), value=1 → 0 dB (без аттенюации)
        return Mathf.Log10(Mathf.Clamp(linear, 0.0001f, 1f)) * 20f;
    }
}
