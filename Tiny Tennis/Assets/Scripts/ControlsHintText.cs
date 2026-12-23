using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Текст с текущими клавишами управления. Обновляется при смене языка
/// и при переназначении клавиш в настройках.
/// </summary>
[RequireComponent(typeof(Text))]
public class ControlsHintText : MonoBehaviour
{
    private Text label;
    private bool subscribed;

    private void Awake()
    {
        label = GetComponent<Text>();
    }

    private void OnEnable()
    {
        if (label == null) label = GetComponent<Text>();
        Subscribe();
        Refresh();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    public void Refresh()
    {
        if (label == null) label = GetComponent<Text>();
        if (label != null)
            label.text = LanguageManager.Upper(InputBindings.GetControlsText());
    }

    private void Subscribe()
    {
        if (subscribed) return;
        InputBindings.Changed += Refresh;
        if (LanguageManager.Instance != null)
            LanguageManager.Instance.Changed += Refresh;
        subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!subscribed) return;
        InputBindings.Changed -= Refresh;
        if (LanguageManager.Instance != null)
            LanguageManager.Instance.Changed -= Refresh;
        subscribed = false;
    }
}
