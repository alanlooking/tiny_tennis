using UnityEngine;

/// <summary>
/// Вступительные реплики соперника перед матчем (русский и английский варианты).
/// Источник: Assets/entries.txt. Сборка: Tools -> Tiny Tennis -> Rebuild Match Entries.
/// </summary>
public class MatchEntriesData : ScriptableObject
{
    public string[] russian;
    public string[] english;

    public int Count =>
        russian != null && english != null ? Mathf.Min(russian.Length, english.Length) : 0;

    /// <summary>Реплика по индексу для текущего языка. Если перевода нет — берём другой язык.</summary>
    public string GetLine(int index, bool russianLanguage)
    {
        if (Count == 0) return string.Empty;

        index = Mathf.Clamp(index, 0, Count - 1);
        string line = russianLanguage ? russian[index] : english[index];
        if (string.IsNullOrWhiteSpace(line))
            line = russianLanguage ? english[index] : russian[index];
        return line ?? string.Empty;
    }
}
