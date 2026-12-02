using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Подпись, которая берёт текст из LanguageManager по ключу.
/// Вешается на все Text в меню; язык можно менять на лету.
/// </summary>
[RequireComponent(typeof(Text))]
public class LocalizedText : MonoBehaviour
{
    [Tooltip("Ключ строки в LanguageManager")]
    public string key = "back";

    private Text label;

    private void Awake()
    {
        label = GetComponent<Text>();
    }

    private void OnEnable()
    {
        if (LanguageManager.Instance != null)
            LanguageManager.Instance.Changed += Refresh;

        Refresh();
    }

    private void OnDisable()
    {
        if (LanguageManager.Instance != null)
            LanguageManager.Instance.Changed -= Refresh;
    }

    public void Refresh()
    {
        if (label == null) label = GetComponent<Text>();
        if (label == null) return;

        label.text = LanguageManager.Upper(LanguageManager.Get(key));
    }

    /// <summary>Для строк с подстановкой (например, счёт).</summary>
    public static string Compose(string key, string suffix)
    {
        return LanguageManager.Get(key) + suffix;
    }
}
