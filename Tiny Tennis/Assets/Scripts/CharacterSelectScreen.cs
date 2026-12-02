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

    [Header("Меню")]
    [SerializeField] private MainMenuManager menu;

    private readonly System.Collections.Generic.List<GameObject> spawned = new System.Collections.Generic.List<GameObject>();
    private readonly System.Collections.Generic.List<Text> nameLabels = new System.Collections.Generic.List<Text>();
    private readonly System.Collections.Generic.List<CharacterSkin> shownSkins = new System.Collections.Generic.List<CharacterSkin>();

    public CharacterSkin[] AvailableSkins => availableSkins;
    public GameMode Mode { get; private set; }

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

        if (hintText != null) hintText.text = LanguageManager.Get("choose_character");

        Rebuild();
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

        if (buttonTemplate == null || grid == null)
        {
            Debug.LogError("[CharacterSelect] Не назначен шаблон карточки или контейнер сетки");
            return;
        }

        if (availableSkins == null) return;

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

            Button button = card.GetComponent<Button>();
            if (button == null) continue;

            int index = i;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => Choose(index));

            spawned.Add(card);
            nameLabels.Add(label);
            shownSkins.Add(skin);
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

    private void Choose(int index)
    {
        if (availableSkins == null || index < 0 || index >= availableSkins.Length) return;

        CharacterSkin skin = availableSkins[index];
        Debug.Log($"[CharacterSelect] Выбран '{skin.GetDisplayName(true)}' (режим {Mode})");

        if (menu != null) menu.OnCharacterChosen(Mode, skin);
        else Debug.LogError("[CharacterSelect] MainMenuManager не назначен");
    }
}
