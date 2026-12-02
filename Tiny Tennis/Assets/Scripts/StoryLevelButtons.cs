using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Обновляет кнопки уровней истории: недоступные уровни затемнены и не нажимаются.
/// </summary>
public class StoryLevelButtons : MonoBehaviour
{
    [SerializeField] private Button[] levelButtons;

    private void OnEnable()
    {
        Refresh();
    }

    public void Refresh()
    {
        if (levelButtons == null) return;

        StoryManager story = StoryManager.Instance;

        for (int i = 0; i < levelButtons.Length; i++)
        {
            Button button = levelButtons[i];
            if (button == null) continue;

            bool unlocked = story == null || story.IsLevelUnlocked(i);
            button.interactable = unlocked;

            var image = button.targetGraphic as Image;
            if (image != null) image.color = unlocked ? Color.white : new Color(1f, 1f, 1f, 0.35f);
        }
    }
}
