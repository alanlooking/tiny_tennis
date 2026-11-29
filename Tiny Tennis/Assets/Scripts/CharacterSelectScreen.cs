using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Экран выбора персонажа: сетка портретов из CharacterSkin.
///
/// Кнопки не хранятся в сцене — они создаются из шаблона (buttonTemplate),
/// поэтому добавили персонажа в массив availableSkins — он сразу появился в сетке.
/// </summary>
public class CharacterSelectScreen : MonoBehaviour
{
    [Header("Персонажи")]
    [SerializeField] private CharacterSkin[] availableSkins;

    [Header("UI")]
    [Tooltip("Неактивный шаблон кнопки: Image (портрет) + Button + дочерний Text (имя)")]
    [SerializeField] private GameObject buttonTemplate;
    [SerializeField] private RectTransform grid;
    [SerializeField] private Text hintText;

    [Header("Меню")]
    [SerializeField] private MainMenuManager menu;

    private readonly List<GameObject> spawned = new List<GameObject>();

    public CharacterSkin[] AvailableSkins => availableSkins;
    public GameMode Mode { get; private set; }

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

        if (buttonTemplate == null || grid == null)
        {
            Debug.LogError("[CharacterSelect] Не назначен шаблон кнопки или контейнер сетки");
            return;
        }

        if (availableSkins == null) return;

        for (int i = 0; i < availableSkins.Length; i++)
        {
            CharacterSkin skin = availableSkins[i];
            if (skin == null) continue;

            GameObject buttonObject = Instantiate(buttonTemplate, grid);
            buttonObject.SetActive(true);
            buttonObject.name = $"Skin_{skin.name}";

            Image portrait = FindPortraitImage(buttonObject);
            if (portrait != null && skin.portrait != null)
            {
                portrait.sprite = skin.portrait;
                portrait.preserveAspect = true;
            }

            Text label = buttonObject.GetComponentInChildren<Text>(true);
            if (label != null) label.text = skin.displayName;

            Button button = buttonObject.GetComponent<Button>();
            if (button == null) continue;

            int index = i;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => Choose(index));

            spawned.Add(buttonObject);
        }
    }

    private static Image FindPortraitImage(GameObject button)
    {
        Transform portrait = button.transform.Find("Portrait");
        if (portrait != null)
        {
            var image = portrait.GetComponent<Image>();
            if (image != null) return image;
        }

        return button.GetComponent<Image>();
    }

    private void Choose(int index)
    {
        if (availableSkins == null || index < 0 || index >= availableSkins.Length) return;

        CharacterSkin skin = availableSkins[index];
        Debug.Log($"[CharacterSelect] Выбран '{skin.displayName}' (режим {Mode})");

        if (menu != null) menu.OnCharacterChosen(Mode, skin);
        else Debug.LogError("[CharacterSelect] MainMenuManager не назначен");
    }
}
