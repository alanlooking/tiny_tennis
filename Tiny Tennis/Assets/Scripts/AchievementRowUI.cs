using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Одна строка в окне достижений: [X] — получено, [ ] — ещё нет.
/// </summary>
public class AchievementRowUI : MonoBehaviour
{
    public string achievementId;
    public Text labelText;

    private static readonly Color UnlockedColor = new Color(1f, 0.86f, 0.42f, 1f);
    private static readonly Color LockedColor = new Color(0.55f, 0.58f, 0.64f, 1f);

    private void OnEnable()
    {
        if (AchievementManager.Instance != null)
            AchievementManager.Instance.AchievementUnlocked += HandleAchievementUnlocked;
        if (LanguageManager.Instance != null)
            LanguageManager.Instance.Changed += Refresh;

        Refresh();
    }

    private void OnDisable()
    {
        if (AchievementManager.Instance != null)
            AchievementManager.Instance.AchievementUnlocked -= HandleAchievementUnlocked;
        if (LanguageManager.Instance != null)
            LanguageManager.Instance.Changed -= Refresh;
    }

    private void HandleAchievementUnlocked(string id)
    {
        if (id == achievementId) Refresh();
    }

    public void Refresh()
    {
        bool unlocked = AchievementManager.Instance != null &&
                        AchievementManager.Instance.IsUnlocked(achievementId);

        string key = AchievementManager.GetLocalizationKey(achievementId);
        string title = LanguageManager.Upper(LanguageManager.Get(key));

        if (labelText != null)
        {
            labelText.text = (unlocked ? "[X] " : "[ ] ") + title;
            labelText.color = unlocked ? UnlockedColor : LockedColor;
        }
    }
}
