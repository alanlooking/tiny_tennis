using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Экран выбора персонажа: сетка карточек из CharacterSkin.
///
/// Карточки не хранятся в сцене — они создаются из шаблона (buttonTemplate),
/// поэтому добавил персонажа в массив availableSkins — он сразу появился в сетке.
/// Имя карточки берётся из CharacterSkin с учётом текущего языка (names.txt).
/// </summary>
public class CharacterSelectScreen : MonoBehaviour
{
    [Header("Персонажи")]
    [SerializeField] private CharacterSkin[] availableSkins;

    [Header("UI")]
    [Tooltip("Неактивный шаблон карточки: подложка + портрет + рамка + подпись")]
    [SerializeField] private GameObject buttonTemplate;
    [SerializeField] private RectTransform grid;
    [SerializeField] private Text hintText;
    [SerializeField] private Button confirmButton;
    [SerializeField] private Sprite playerFrameSprite;
    [SerializeField] private Sprite computerFrameSprite;

    [Header("Меню")]
    [SerializeField] private MainMenuManager menu;

    private enum VersusStep
    {
        Player,
        Computer
    }

    private readonly System.Collections.Generic.List<GameObject> spawned = new System.Collections.Generic.List<GameObject>();
    private readonly System.Collections.Generic.List<Text> nameLabels = new System.Collections.Generic.List<Text>();
    private readonly System.Collections.Generic.List<CharacterSkin> shownSkins = new System.Collections.Generic.List<CharacterSkin>();
    private readonly System.Collections.Generic.List<Image> frameImages = new System.Collections.Generic.List<Image>();
    private readonly System.Collections.Generic.List<Button> cardButtons = new System.Collections.Generic.List<Button>();

    private Sprite defaultFrameSprite;
    private VersusStep versusStep;
    private CharacterSkin playerChoice;
    private CharacterSkin pendingChoice;

    public CharacterSkin[] AvailableSkins => availableSkins;
    public GameMode Mode { get; private set; }
    public CharacterSkin PlayerChoice => playerChoice;
    public CharacterSkin PendingChoice => pendingChoice;
    public string TitleText => hintText != null ? hintText.text : string.Empty;
    public bool ChoosingComputer =>
        Mode == GameMode.SingleplayerVersus && versusStep == VersusStep.Computer;

    private void OnEnable()
    {
        if (LanguageManager.Instance != null) LanguageManager.Instance.Changed += RefreshNames;
    }

    private void OnDisable()
    {
        if (LanguageManager.Instance != null) LanguageManager.Instance.Changed -= RefreshNames;
    }

    public void Open(GameMode mode)
    {
        Mode = mode;
        gameObject.SetActive(true);

        versusStep = VersusStep.Player;
        playerChoice = null;
        pendingChoice = null;

        if (confirmButton != null)
            confirmButton.gameObject.SetActive(Mode == GameMode.SingleplayerVersus);

        RefreshTitle();
        Rebuild();
        RefreshSelectionVisuals();
        RefreshConfirmButton();
    }

    public void Close()
    {
        gameObject.SetActive(false);
    }

    private void Rebuild()
    {
        // Сначала гасим, потом удаляем: Destroy отложен до конца кадра,
        // иначе на один кадр в сетке окажутся две копии кнопок
        foreach (GameObject go in spawned)
        {
            if (go == null) continue;
            go.SetActive(false);
            Destroy(go);
        }

        spawned.Clear();
        nameLabels.Clear();
        shownSkins.Clear();
        frameImages.Clear();
        cardButtons.Clear();

        if (buttonTemplate == null || grid == null)
        {
            Debug.LogError("[CharacterSelect] Не назначен шаблон карточки или контейнер сетки");
            return;
        }

        if (availableSkins == null) return;

        Image templateFrame = FindFrameImage(buttonTemplate);
        if (templateFrame != null) defaultFrameSprite = templateFrame.sprite;

        bool russian = LanguageManager.Instance == null ||
                       LanguageManager.Instance.Current == LanguageManager.Language.Russian;

        for (int i = 0; i < availableSkins.Length; i++)
        {
            CharacterSkin skin = availableSkins[i];
            if (skin == null) continue;

            GameObject card = Instantiate(buttonTemplate, grid);
            card.SetActive(true);
            card.name = $"Skin_{skin.name}";

            Image portrait = FindPortraitImage(card);
            if (portrait != null && skin.portrait != null)
            {
                portrait.sprite = skin.portrait;
                portrait.preserveAspect = true;
            }
            else if (portrait == null)
            {
                Debug.LogWarning($"[CharacterSelect] У карточки {skin.name} нет объекта 'Portrait'");
            }

            Text label = card.GetComponentInChildren<Text>(true);
            if (label != null) label.text = LanguageManager.Upper(skin.GetDisplayName(russian));

            Image frame = FindFrameImage(card);

            Button button = card.GetComponent<Button>();
            if (button != null)
            {
                int index = i;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => Choose(index));
            }
            else
            {
                Debug.LogWarning($"[CharacterSelect] У карточки {skin.name} нет кнопки");
            }

            spawned.Add(card);
            nameLabels.Add(label);
            shownSkins.Add(skin);
            frameImages.Add(frame);
            cardButtons.Add(button);
        }
    }

    /// <summary>Переименовывает карточки при смене языка.</summary>
    private void RefreshNames()
    {
        bool russian = LanguageManager.Instance == null ||
                       LanguageManager.Instance.Current == LanguageManager.Language.Russian;

        for (int i = 0; i < nameLabels.Count && i < shownSkins.Count; i++)
        {
            if (nameLabels[i] != null && shownSkins[i] != null)
                nameLabels[i].text = LanguageManager.Upper(shownSkins[i].GetDisplayName(russian));
        }

        RefreshTitle();
    }

    private static Image FindPortraitImage(GameObject button)
    {
        // Портрет лежит внутри рамки: FrameArea/Portrait
        foreach (Image image in button.GetComponentsInChildren<Image>(true))
            if (image.gameObject.name == "Portrait") return image;

        Transform direct = button.transform.Find("Portrait");
        if (direct != null)
        {
            var image = direct.GetComponent<Image>();
            if (image != null) return image;
        }

        return null;
    }

    private static Image FindFrameImage(GameObject button)
    {
        foreach (Image image in button.GetComponentsInChildren<Image>(true))
            if (image.gameObject.name == "Frame") return image;

        return null;
    }

    private void Choose(int index)
    {
        if (availableSkins == null || index < 0 || index >= availableSkins.Length) return;

        CharacterSkin skin = availableSkins[index];
        Debug.Log($"[CharacterSelect] Выбран '{skin.GetDisplayName(true)}' (режим {Mode})");

        if (Mode == GameMode.SingleplayerVersus)
        {
            if (versusStep == VersusStep.Computer && playerChoice != null && skin == playerChoice)
                return;

            pendingChoice = skin;
            RefreshSelectionVisuals();
            RefreshConfirmButton();
            return;
        }

        if (menu != null) menu.OnCharacterChosen(Mode, skin);
        else Debug.LogError("[CharacterSelect] MainMenuManager не назначен");
    }

    /// <summary>Подтверждает выбор игрока, затем выбор компьютера.</summary>
    public void ConfirmSelection()
    {
        if (Mode != GameMode.SingleplayerVersus || pendingChoice == null) return;

        if (versusStep == VersusStep.Player)
        {
            playerChoice = pendingChoice;
            pendingChoice = null;
            versusStep = VersusStep.Computer;

            RefreshTitle();
            RefreshSelectionVisuals();
            RefreshConfirmButton();
            return;
        }

        if (playerChoice == null || pendingChoice == playerChoice) return;

        if (menu != null) menu.OnVersusCharactersChosen(playerChoice, pendingChoice);
        else Debug.LogError("[CharacterSelect] MainMenuManager не назначен");
    }

    /// <summary>
    /// Esc в одиночном «Противостоянии»: отменяет подсвеченный выбор,
    /// затем возвращает с выбора компьютера к выбору игрока.
    /// </summary>
    public bool HandleEscape()
    {
        if (Mode != GameMode.SingleplayerVersus) return false;

        if (pendingChoice != null)
        {
            pendingChoice = null;
            RefreshSelectionVisuals();
            RefreshConfirmButton();
            return true;
        }

        if (versusStep == VersusStep.Computer)
        {
            playerChoice = null;
            versusStep = VersusStep.Player;
            RefreshTitle();
            RefreshSelectionVisuals();
            RefreshConfirmButton();
            return true;
        }

        return false;
    }

    private void RefreshTitle()
    {
        if (hintText == null) return;

        string key = "choose_character";
        if (Mode == GameMode.SingleplayerVersus)
        {
            key = versusStep == VersusStep.Player
                ? "choose_player_character"
                : "choose_computer_character";
        }

        hintText.text = LanguageManager.Upper(LanguageManager.Get(key));
    }

    private void RefreshSelectionVisuals()
    {
        bool versus = Mode == GameMode.SingleplayerVersus;

        for (int i = 0; i < shownSkins.Count; i++)
        {
            CharacterSkin skin = shownSkins[i];
            Image frame = i < frameImages.Count ? frameImages[i] : null;
            Button button = i < cardButtons.Count ? cardButtons[i] : null;

            if (frame != null)
            {
                Sprite target = defaultFrameSprite;

                if (versus)
                {
                    if (playerChoice != null && skin == playerChoice)
                    {
                        target = playerFrameSprite;
                    }
                    else if (pendingChoice != null && skin == pendingChoice)
                    {
                        target = versusStep == VersusStep.Player
                            ? playerFrameSprite
                            : computerFrameSprite;
                    }
                }

                if (target != null) frame.sprite = target;
            }

            if (button != null)
            {
                button.interactable = !(versus &&
                                        versusStep == VersusStep.Computer &&
                                        playerChoice != null &&
                                        skin == playerChoice);
            }
        }
    }

    private void RefreshConfirmButton()
    {
        if (confirmButton == null) return;

        bool versus = Mode == GameMode.SingleplayerVersus;
        if (confirmButton.gameObject.activeSelf != versus)
            confirmButton.gameObject.SetActive(versus);

        confirmButton.interactable = versus && pendingChoice != null;
    }
}
