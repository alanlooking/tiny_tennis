using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Звук игры:
///   • музыка: в меню — один ускоренный трек, в матче — случайный из шести обработанных треков (тихо);
///   • удар ракеткой по мячу (2 записанных варианта);
///   • удар мяча о стол (записанный звук);
///   • голос при суперударе: Man1–Man3 для мужских персонажей и Woman1–Woman3 для женских;
///   • аплодисменты после победы на 9-м уровне истории.
///
/// Компонент не нужно вешать в сцену: он создаётся сам при запуске сцены.
/// Клипы лежат в Resources/Audio/... — имена заданы константами ниже.
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    // Ключи те же, что у SettingsManager, — ползунки громкости управляют звуком.
    private const string MusicPrefsKey = "Settings_MusicVolume";
    private const string SoundsPrefsKey = "Settings_SoundsVolume";
    private const float DefaultVolume = 0.8f;

    private const string MenuMusicPath = "Audio/Music/new_music_menu";
    private const string MatchMusicFolder = "Audio/Music/Match";
    private const string RacketHitPath1 = "Audio/SFX/racket_hit_1";
    private const string RacketHitPath2 = "Audio/SFX/racket_hit_2";
    private const string TableHitPath = "Audio/Table/table_hit";
    private const string VoiceFolder = "Audio/Voice";
    private const string ApplausePath = "Audio/Applause/applause";
    private const int VoiceVariants = 3;

    // Итоговая громкость = ползунок * множитель. Музыка тише эффектов.
    private const float MenuMusicGain = 0.55f;
    // В матче музыка намеренно сильно приглушена: примерно на 12 дБ тише меню.
    private const float MatchMusicGain = 0.14f;
    private const float HitGain = 0.85f;
    private const float TableHitGain = 0.7f;
    private const float VoiceGain = 0.62f;
    private const float ApplauseGain = 0.9f;
    private const float MusicFadeTime = 0.9f;

    private static bool volumesLoaded;
    private static float musicVolume;
    private static float soundVolume;

    /// <summary>Громкость музыки 0..1 (читается из PlayerPrefs и меняется из настроек).</summary>
    public static float MusicVolume
    {
        get { EnsureVolumesLoaded(); return musicVolume; }
    }

    /// <summary>Громкость эффектов 0..1.</summary>
    public static float SoundVolume
    {
        get { EnsureVolumesLoaded(); return soundVolume; }
    }

    private AudioSource menuMusicSource;
    private AudioSource matchMusicSource;
    private AudioSource hitSource;
    private AudioSource tableSource;
    private AudioSource voiceSource;
    private AudioSource applauseSource;

    private AudioClip menuMusic;
    private AudioClip[] matchClips;
    private AudioClip[] hitClips;
    private AudioClip tableHitClip;
    private AudioClip applauseClip;
    private AudioClip[] femaleVoices;
    private AudioClip[] maleVoices;

    private Ball ball;
    private MainMenuManager menu;
    private GameManager gameManager;
    private float menuMusicFade;
    private float matchMusicFade;
    private int appliedMatchSerial = -1;
    private int lastMatchClipIndex = -1;
    private int lastApplauseMatchSerial = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        // Если менеджер звука уже есть в сцене — второй не создаём.
        if (UnityEngine.Object.FindFirstObjectByType<AudioManager>() != null) return;

        GameObject host = new GameObject("AudioManager");
        host.AddComponent<AudioManager>();

        // В новых сценах может не оказаться слушателя — добавляем только если его нет.
        if (UnityEngine.Object.FindFirstObjectByType<AudioListener>() == null)
            host.AddComponent<AudioListener>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        EnsureVolumesLoaded();

        menuMusicSource = CreateMusicSource();
        matchMusicSource = CreateMusicSource();

        hitSource = gameObject.AddComponent<AudioSource>();
        hitSource.playOnAwake = false;
        hitSource.spatialBlend = 0f;

        tableSource = gameObject.AddComponent<AudioSource>();
        tableSource.playOnAwake = false;
        tableSource.spatialBlend = 0f;

        voiceSource = gameObject.AddComponent<AudioSource>();
        voiceSource.playOnAwake = false;
        voiceSource.spatialBlend = 0f;

        applauseSource = gameObject.AddComponent<AudioSource>();
        applauseSource.playOnAwake = false;
        applauseSource.spatialBlend = 0f;

        LoadClips();
    }

    private AudioSource CreateMusicSource()
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f;
        source.volume = 0f;
        return source;
    }

    private void LoadClips()
    {
        menuMusic = Resources.Load<AudioClip>(MenuMusicPath);
        if (menuMusic == null) Debug.LogWarning($"[Audio] Не найден клип {MenuMusicPath}");
        else menuMusic.LoadAudioData();

        // В матче доступны шесть треков: обработанный new_music_menu и пять треков из Match.
        var matchTracks = new List<AudioClip>();
        if (menuMusic != null) matchTracks.Add(menuMusic);
        foreach (AudioClip clip in Resources.LoadAll<AudioClip>(MatchMusicFolder))
        {
            if (clip != null && clip != menuMusic) matchTracks.Add(clip);
        }
        matchTracks.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        matchClips = matchTracks.ToArray();
        if (matchClips.Length == 0)
            Debug.LogWarning("[Audio] Нет треков для матча — музыка в матче играть не будет");
        else
        {
            Preload(matchClips);
            Debug.Log($"[Audio] Треков для матча: {matchClips.Length}");
        }

        hitClips = LoadClipSet(RacketHitPath1, RacketHitPath2);
        if (hitClips.Length == 0) Debug.LogWarning("[Audio] Не загружены клипы удара ракетки");

        tableHitClip = Resources.Load<AudioClip>(TableHitPath);
        if (tableHitClip == null) Debug.LogWarning($"[Audio] Не найден клип {TableHitPath}");
        else tableHitClip.LoadAudioData();

        applauseClip = Resources.Load<AudioClip>(ApplausePath);
        if (applauseClip == null) Debug.LogWarning($"[Audio] Не найден клип {ApplausePath}");
        else applauseClip.LoadAudioData();

        femaleVoices = LoadVoiceSet("female");
        maleVoices = LoadVoiceSet("male");

        // Подгружаем данные заранее, чтобы первый удар не подвисал на декодировании.
        Preload(hitClips);
        Preload(femaleVoices);
        Preload(maleVoices);
    }

    private static AudioClip[] LoadClipSet(params string[] paths)
    {
        var clips = new List<AudioClip>(paths.Length);
        foreach (string path in paths)
        {
            AudioClip clip = Resources.Load<AudioClip>(path);
            if (clip == null)
            {
                Debug.LogWarning($"[Audio] Не найден клип {path}");
                continue;
            }
            clips.Add(clip);
        }
        return clips.ToArray();
    }

    private static AudioClip[] LoadVoiceSet(string prefix)
    {
        var clips = new List<AudioClip>(VoiceVariants);
        for (int i = 1; i <= VoiceVariants; i++)
        {
            string path = $"{VoiceFolder}/{prefix}_{i}";
            AudioClip clip = Resources.Load<AudioClip>(path);
            if (clip == null)
            {
                Debug.LogWarning($"[Audio] Не найден голосовой клип {path}");
                continue;
            }
            clips.Add(clip);
        }
        return clips.ToArray();
    }

    private static void Preload(AudioClip[] clips)
    {
        if (clips == null) return;
        foreach (AudioClip clip in clips)
        {
            if (clip != null) clip.LoadAudioData();
        }
    }

    private void Start()
    {
        ball = UnityEngine.Object.FindFirstObjectByType<Ball>();
        if (ball != null)
        {
            ball.OnPlayerHit += HandlePlayerHit;
            ball.OnBotHit += HandleBotHit;
            ball.OnBallLanded += HandleBallLanded;
        }
        else
        {
            Debug.LogWarning("[Audio] Мяч не найден — звуки ударов и голоса работать не будут");
        }

        menu = UnityEngine.Object.FindFirstObjectByType<MainMenuManager>();
        gameManager = GameManager.Instance;
        if (gameManager == null)
            gameManager = UnityEngine.Object.FindFirstObjectByType<GameManager>();
        if (gameManager != null)
            gameManager.MatchFinished += HandleMatchFinished;

        ApplySfxVolumes();
    }

    private void OnDestroy()
    {
        if (ball != null)
        {
            ball.OnPlayerHit -= HandlePlayerHit;
            ball.OnBotHit -= HandleBotHit;
            ball.OnBallLanded -= HandleBallLanded;
        }

        if (gameManager != null)
            gameManager.MatchFinished -= HandleMatchFinished;

        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (menu == null) menu = UnityEngine.Object.FindFirstObjectByType<MainMenuManager>();

        // В меню звучит new_music_menu, в матче — случайный трек из шести.
        bool inMatch = menu != null && menu.InMatch;
        bool wantMenuMusic = !inMatch && menuMusic != null;
        bool wantMatchMusic = inMatch && matchClips != null && matchClips.Length > 0;

        // Если игрок вышел в меню посреди финальных аплодисментов — не оставляем их в меню.
        if (!inMatch && applauseSource != null && applauseSource.isPlaying)
            applauseSource.Stop();

        if (inMatch)
        {
            GameManager game = GameManager.Instance;
            int matchSerial = game != null ? game.MatchSerial : appliedMatchSerial;
            if (matchSerial != appliedMatchSerial)
            {
                appliedMatchSerial = matchSerial;
                AudioClip nextClip = PickMatchClip();
                if (nextClip != null)
                {
                    if (matchMusicSource.isPlaying) matchMusicSource.Stop();
                    matchMusicSource.clip = nextClip;
                    matchMusicSource.volume = 0f;
                    matchMusicSource.time = 0f;
                    matchMusicSource.Play();
                    matchMusicFade = 0f;
                }
            }
        }

        // Если источник в матче оказался остановлен — запускаем уже выбранный трек.
        if (wantMatchMusic && !matchMusicSource.isPlaying && matchMusicSource.clip != null)
        {
            matchMusicSource.volume = 0f;
            matchMusicSource.Play();
            matchMusicFade = 0f;
        }

        float fadeStep = Time.unscaledDeltaTime / MusicFadeTime;
        menuMusicFade = Mathf.MoveTowards(menuMusicFade, wantMenuMusic ? 1f : 0f, fadeStep);
        matchMusicFade = Mathf.MoveTowards(matchMusicFade, wantMatchMusic ? 1f : 0f, fadeStep);

        if (wantMenuMusic && !menuMusicSource.isPlaying)
        {
            menuMusicSource.clip = menuMusic;
            menuMusicSource.volume = 0f;
            menuMusicSource.Play();
        }
        else if (!wantMenuMusic && menuMusicFade <= 0.0001f && menuMusicSource.isPlaying)
        {
            menuMusicSource.Stop();
        }

        if (!wantMatchMusic && matchMusicFade <= 0.0001f && matchMusicSource.isPlaying)
        {
            matchMusicSource.Stop();
        }

        float masterVolume = Mathf.Clamp01(MusicVolume);
        menuMusicSource.volume = menuMusicFade * masterVolume * MenuMusicGain;
        matchMusicSource.volume = matchMusicFade * masterVolume * MatchMusicGain;

        ApplySfxVolumes();
    }

    private AudioClip PickMatchClip()
    {
        if (matchClips == null || matchClips.Length == 0) return null;

        int index = 0;
        if (matchClips.Length > 1)
        {
            do
            {
                index = UnityEngine.Random.Range(0, matchClips.Length);
            }
            while (index == lastMatchClipIndex);
        }

        lastMatchClipIndex = index;
        return matchClips[index];
    }

    private void ApplySfxVolumes()
    {
        float v = Mathf.Clamp01(SoundVolume);
        if (hitSource != null) hitSource.volume = v;
        if (tableSource != null) tableSource.volume = v;
        if (voiceSource != null) voiceSource.volume = v;
        if (applauseSource != null) applauseSource.volume = v;
    }

    private void HandleBallLanded(bool opponentSideHit)
    {
        if (tableHitClip == null || tableSource == null) return;

        tableSource.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
        tableSource.PlayOneShot(tableHitClip, TableHitGain);
    }

    private void HandlePlayerHit(HitType hitType)
    {
        GameManager game = GameManager.Instance;
        PlayHit(game != null ? game.PlayerSkin : null, ball != null && ball.IsSuperShot);
    }

    private void HandleBotHit(HitType hitType)
    {
        GameManager game = GameManager.Instance;
        PlayHit(game != null ? game.BotSkin : null, ball != null && ball.IsSuperShot);
    }

    /// <summary>Звук ракетки; при суперударе — ещё и случайный голос персонажа.</summary>
    private void PlayHit(CharacterSkin skin, bool isSuper)
    {
        if (hitClips != null && hitClips.Length > 0)
        {
            AudioClip hit = hitClips[UnityEngine.Random.Range(0, hitClips.Length)];
            hitSource.pitch = UnityEngine.Random.Range(0.94f, 1.06f);
            hitSource.PlayOneShot(hit, HitGain);
        }

        if (!isSuper) return;

        VoiceGender gender = skin != null ? skin.voiceGender : VoiceGender.Male;
        AudioClip[] voices = gender == VoiceGender.Female ? femaleVoices : maleVoices;
        if (voices == null || voices.Length == 0) return;

        AudioClip voice = voices[UnityEngine.Random.Range(0, voices.Length)];
        if (voice == null) return;

        // Небольшая вариация высоты, чтобы записанные голоса не звучали штампом.
        voiceSource.pitch = UnityEngine.Random.Range(0.97f, 1.04f) * (gender == VoiceGender.Male ? 0.97f : 1f);
        voiceSource.PlayOneShot(voice, VoiceGain);
    }

    private void HandleMatchFinished(bool playerWon)
    {
        if (!playerWon) return;

        StoryManager story = StoryManager.Instance;
        if (story == null || !story.Active || story.CurrentLevel != StoryManager.LevelCount - 1) return;

        // Аплодисменты — только для текущего сюжетного матча, не для обычных матчей при активном сюжете.
        GameManager game = GameManager.Instance;
        if (game == null || game.MatchFlowHandler == null) return;

        PlayFinalStoryApplause();
    }

    /// <summary>
    /// Запустить аплодисменты после победы в финальном сюжетном матче.
    /// Повторный вызов для того же матча ничего не делает.
    /// </summary>
    public void PlayFinalStoryApplause()
    {
        GameManager game = GameManager.Instance;
        if (game == null || applauseClip == null || applauseSource == null) return;
        if (lastApplauseMatchSerial == game.MatchSerial) return;

        lastApplauseMatchSerial = game.MatchSerial;
        applauseSource.Stop();
        applauseSource.pitch = 1f;
        applauseSource.PlayOneShot(applauseClip, ApplauseGain);
    }

    // ===== громкость (вызывается из SettingsManager) =====

    private static void EnsureVolumesLoaded()
    {
        if (volumesLoaded) return;
        volumesLoaded = true;

        musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicPrefsKey, DefaultVolume));
        soundVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SoundsPrefsKey, DefaultVolume));
    }

    public static void SetMusicVolume(float value)
    {
        EnsureVolumesLoaded();
        musicVolume = Mathf.Clamp01(value);
    }

    public static void SetSoundVolume(float value)
    {
        EnsureVolumesLoaded();
        soundVolume = Mathf.Clamp01(value);
    }
}
