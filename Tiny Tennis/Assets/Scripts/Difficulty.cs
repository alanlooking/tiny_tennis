using UnityEngine;

/// <summary>Уровень сложности бота. Порядок совпадает с порядком кнопок в меню.</summary>
public enum Difficulty
{
    Beginner,
    Easy,
    Medium,
    Hard,
    ExtraHard
}

/// <summary>Настройки бота для уровня сложности.</summary>
public struct DifficultyPreset
{
    public float Speed;          // скорость перемещения
    public float ReactionDelay;  // задержка реакции, сек
    public float AimError;       // погрешность прицела, юниты
    public float SpinReading;    // насколько читает кручение (0..1)
    public float SpinChance;     // шанс ответить кручёным ударом (0..1)
}

public static class DifficultySettings
{
    public static readonly DifficultyPreset[] Presets =
    {
        // Начинающий
        new DifficultyPreset { Speed = 4.5f, ReactionDelay = 0.55f, AimError = 0.90f, SpinReading = 0.00f, SpinChance = 0.10f },
        // Лёгкий
        new DifficultyPreset { Speed = 5.5f, ReactionDelay = 0.42f, AimError = 0.70f, SpinReading = 0.15f, SpinChance = 0.20f },
        // Средний
        new DifficultyPreset { Speed = 6.5f, ReactionDelay = 0.30f, AimError = 0.50f, SpinReading = 0.40f, SpinChance = 0.30f },
        // Сложный
        new DifficultyPreset { Speed = 7.5f, ReactionDelay = 0.18f, AimError = 0.30f, SpinReading = 0.70f, SpinChance = 0.45f },
        // Очень сложный
        new DifficultyPreset { Speed = 9.0f, ReactionDelay = 0.08f, AimError = 0.12f, SpinReading = 1.00f, SpinChance = 0.60f },
    };

    public static DifficultyPreset Get(Difficulty difficulty)
    {
        int index = Mathf.Clamp((int)difficulty, 0, Presets.Length - 1);
        return Presets[index];
    }

    /// <summary>Ключ локализации для названия уровня.</summary>
    public static string GetNameKey(Difficulty difficulty)
    {
        switch (difficulty)
        {
            case Difficulty.Beginner: return "difficulty_beginner";
            case Difficulty.Easy: return "difficulty_easy";
            case Difficulty.Medium: return "difficulty_medium";
            case Difficulty.Hard: return "difficulty_hard";
            default: return "difficulty_extra";
        }
    }
}
