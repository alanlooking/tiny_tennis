using UnityEngine;
using UnityEngine.UI;

// Режим игры — определяет, что запустить после выбора персонажа
public enum GameMode
{
    SingleplayerTournament,
    SingleplayerVersus,
    MultiplayerTournament,
    MultiplayerVersus
}

/// <summary>
/// Экран выбора персонажа.
///
/// ВАЖНО: скрипт вешается ПРЯМО на панель (TournamentPanelSP и т.д.).
///
/// Что делает:
///   - Кнопки инстанциируются автоматически по количеству availableSkins
///     (нужен ОДИН prefab кнопки + контейнер с Layout Group).
///   - Видимостью панели управляет MainMenuManager.ShowOnly().
///   - OnEnable сбрасывает chosen, чтобы можно было перевыбрать скин.
///   - Поле mode определяет, что запустится после выбора.
/// </summary>
public class SkinSelectionScreen : MonoBehaviour
{
    [Header("Скины")]
    [SerializeField] private CharacterSkin[] availableSkins;

    [Header("UI — динамические кнопки")]
    [Tooltip("Префаб одной кнопки скина. На корне префаба должен быть Button + Image (Image получит portrait из скина).")]
    [SerializeField] private GameObject skinButtonPrefab;

    [Tooltip("Контейнер под кнопки. На нём должен быть Vertical/Horizontal/Grid Layout Group.")]
    [SerializeField] private RectTransform skinButtonsContainer;

    [Header("Подпись кнопки (опционально)")]
    [Tooltip("Имя дочернего объекта кнопки с компонентом Text. Если пусто — подпись не пишется.")]
    [SerializeField] private string labelChildName = "Text";

    [Header("Кому применяем скин")]
    [SerializeField] private Animator playerAnimator;

    [Header("Режим игры")]
    [Tooltip("Определяет, что запустится после выбора скина")]
    [SerializeField] private GameMode mode;

    private bool chosen = false;

    // OnEnable вызывается каждый раз, когда панель становится активной.
    // Сбрасываем chosen, чтобы можно было выбрать скин заново.
    private void OnEnable()
    {
        chosen = false;
    }

    private void Start()
    {
        SetupButtons();
    }

    private void SetupButtons()
    {
        if (skinButtonPrefab == null || skinButtonsContainer == null)
        {
            Debug.LogError("[SkinSelection] Не назначен prefab кнопки или контейнер — кнопки не будут созданы");
            return;
        }

        // Очищаем контейнер от старых кнопок (на случай повторного Show)
        foreach (Transform child in skinButtonsContainer)
        {
            Destroy(child.gameObject);
        }

        for (int i = 0; i < availableSkins.Length; i++)
        {
            CharacterSkin skin = availableSkins[i];
            GameObject buttonObj = Instantiate(skinButtonPrefab, skinButtonsContainer);
            buttonObj.name = $"SkinBtn_{i}_{skin.displayName}";

            Button button = buttonObj.GetComponent<Button>();
            if (button == null)
            {
                Debug.LogError($"[SkinSelection] На префабе кнопки нет компонента Button — скин {skin.displayName} будет неработоспособен");
                continue;
            }

            // Портрет на Image кнопки
            if (skin.portrait != null)
            {
                Image img = buttonObj.GetComponent<Image>();
                if (img != null) img.sprite = skin.portrait;
            }

            // Подпись (если есть дочерний Text с именем labelChildName)
            if (!string.IsNullOrEmpty(labelChildName))
            {
                Transform labelTransform = buttonObj.transform.Find(labelChildName);
                if (labelTransform != null)
                {
                    Text legacyText = labelTransform.GetComponent<Text>();
                    if (legacyText != null) legacyText.text = skin.displayName;
                }
            }

            int index = i; // локальная копия для замыкания
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => ChooseSkin(index));
        }
    }

    private void ChooseSkin(int skinIndex)
    {
        if (chosen) return;
        Debug.Log($"[Выбор] Клик по кнопке: скин {skinIndex} — {availableSkins[skinIndex].displayName} (режим: {mode})");

        CharacterSkin skin = availableSkins[skinIndex];
        if (!ApplySkin(playerAnimator, skin)) return;

        chosen = true;

        // Скрываем панель выбора — начинаем матч
        gameObject.SetActive(false);

        // Запускаем нужный режим
        switch (mode)
        {
            case GameMode.SingleplayerTournament:
            case GameMode.SingleplayerVersus:
                GameManager.Instance.StartNewMatch();
                break;

            case GameMode.MultiplayerTournament:
            case GameMode.MultiplayerVersus:
                // TODO: мультиплеер — пока не реализован
                Debug.Log("[SkinSelection] Мультиплеер пока не реализован — StartNewMatch пропущен");
                break;
        }
    }

    // Подменяет клипы в контроллере игрока на клипы выбранного персонажа.
    // Стейты, переходы и параметры остаются от базового контроллера.
    private bool ApplySkin(Animator animator, CharacterSkin skin)
    {
        if (animator == null || skin == null)
        {
            Debug.LogError("[SkinSelection] Animator или скин не назначены");
            return false;
        }

        if (skin.idleClip == null || skin.walkClip == null ||
            skin.hitPrimaryClip == null || skin.hitAlternateClip == null)
        {
            Debug.LogError($"[SkinSelection] У скина '{skin.displayName}' заполнены не все клипы");
            return false;
        }

        AnimatorOverrideController overrideController =
            new AnimatorOverrideController(animator.runtimeAnimatorController);

        // В кавычках — имена клипов в базовом AnimatorController.
        // Справа — клипы из ассета скина (могут называться как угодно).
        overrideController["idle_north"] = skin.idleClip;
        overrideController["walking_north"] = skin.walkClip;
        overrideController["first_punch"] = skin.hitPrimaryClip;
        overrideController["second_punch_north"] = skin.hitAlternateClip;
        Debug.Log($"[Выбор] Применяю скин '{skin.displayName}': Idle={skin.idleClip.name}, Walk={skin.walkClip.name}");
        animator.runtimeAnimatorController = overrideController;
        return true;
    }
}