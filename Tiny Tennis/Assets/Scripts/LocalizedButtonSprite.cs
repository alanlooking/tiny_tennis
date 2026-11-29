using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Кнопка-картинка с двумя вариантами спрайта: русский и английский атлас.
/// Текст «впечён» в спрайт, поэтому при смене языка подменяется картинка,
/// а вместе с ней и размер кнопки (у EN и RU разная ширина надписи).
///
/// Рисуем через RawImage с явным uvRect — так спрайт из атласа
/// отображается ровно тем куском текстуры, который нужен.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class LocalizedButtonSprite : MonoBehaviour
{
    [SerializeField] private Sprite russianSprite;
    [SerializeField] private Sprite englishSprite;
    [Tooltip("Во сколько раз растягиваем пиксельный спрайт")]
    [SerializeField] private float spriteScale = 2f;

    public void SetSprites(Sprite russian, Sprite english, float scale)
    {
        russianSprite = russian;
        englishSprite = english;
        spriteScale = scale;
        Refresh();
    }

    public void SetSprites(Sprite russian, Sprite english)
    {
        SetSprites(russian, english, spriteScale <= 0f ? 2f : spriteScale);
    }

    private void OnEnable()
    {
        if (LanguageManager.Instance != null) LanguageManager.Instance.Changed += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        if (LanguageManager.Instance != null) LanguageManager.Instance.Changed -= Refresh;
    }

    public void Refresh()
    {
        bool russian = LanguageManager.Instance == null ||
                       LanguageManager.Instance.Current == LanguageManager.Language.Russian;

        Sprite target = russian ? russianSprite : englishSprite;
        if (target == null) return;

        var rectTransform = (RectTransform)transform;
        rectTransform.sizeDelta = new Vector2(target.rect.width * spriteScale, target.rect.height * spriteScale);

        var raw = GetComponent<RawImage>();
        if (raw != null)
        {
            raw.texture = target.texture;
            raw.uvRect = Uv(target);
            return;
        }

        var image = GetComponent<Image>();
        if (image != null) image.sprite = target;
    }

    /// <summary>Нормализованный uv-прямоугольник спрайта внутри его текстуры.</summary>
    public static Rect Uv(Sprite sprite)
    {
        Rect pixelRect = sprite.textureRect;
        float width = sprite.texture.width;
        float height = sprite.texture.height;
        if (width <= 0f || height <= 0f) return new Rect(0f, 0f, 1f, 1f);

        return new Rect(pixelRect.x / width, pixelRect.y / height,
            pixelRect.width / width, pixelRect.height / height);
    }
}
