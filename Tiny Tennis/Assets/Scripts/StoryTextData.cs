using UnityEngine;

/// <summary>
/// Вступительный текст истории (русский и английский варианты).
/// Источник: Story.txt в корне проекта. Сборка: Tools -> Tiny Tennis -> Rebuild Story Text.
/// </summary>
public class StoryTextData : ScriptableObject
{
    public string russian;
    public string english;

    public string GetStory(bool russianLanguage)
    {
        string text = russianLanguage ? russian : english;
        if (string.IsNullOrWhiteSpace(text)) text = russianLanguage ? english : russian;
        return (text ?? string.Empty).Trim();
    }
}
