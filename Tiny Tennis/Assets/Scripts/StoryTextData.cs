using UnityEngine;

/// <summary>Части сюжетного текста, которые показываются в режиме истории.</summary>
public enum StoryTextKind
{
    None,
    Prologue,
    BeforeLevel2,
    BeforeLevel9,
    Ending
}

/// <summary>
/// Вступительный и сюжетный текст истории (русский и английский варианты).
/// Источники: Story.txt и Assets/adding_to_the_story.txt.
/// Сборка: Tools -> Tiny Tennis -> Rebuild Story Text.
/// </summary>
public class StoryTextData : ScriptableObject
{
    public string russian;
    public string english;
    public string beforeLevel2Russian;
    public string beforeLevel2English;
    public string beforeLevel9Russian;
    public string beforeLevel9English;
    public string endingRussian;
    public string endingEnglish;

    public string GetStory(bool russianLanguage)
    {
        return GetText(StoryTextKind.Prologue, russianLanguage);
    }

    public string GetText(StoryTextKind kind, bool russianLanguage)
    {
        string ru;
        string en;

        switch (kind)
        {
            case StoryTextKind.Prologue:
                ru = russian;
                en = english;
                break;
            case StoryTextKind.BeforeLevel2:
                ru = beforeLevel2Russian;
                en = beforeLevel2English;
                break;
            case StoryTextKind.BeforeLevel9:
                ru = beforeLevel9Russian;
                en = beforeLevel9English;
                break;
            case StoryTextKind.Ending:
                ru = endingRussian;
                en = endingEnglish;
                break;
            default:
                return string.Empty;
        }

        string text = russianLanguage ? ru : en;
        if (string.IsNullOrWhiteSpace(text)) text = russianLanguage ? en : ru;
        return (text ?? string.Empty).Trim();
    }
}
