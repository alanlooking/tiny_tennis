using UnityEngine;

/// <summary>
/// Меню паузы во время матча: останавливает время, затемняет экран,
/// показывает кнопки и памятку по управлению.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    public bool IsOpen { get; private set; }

    /// <summary>Открыть паузу и остановить время.</summary>
    public void Open()
    {
        gameObject.SetActive(true);
        IsOpen = true;
        Time.timeScale = 0f;
    }

    /// <summary>Закрыть паузу и вернуть время.</summary>
    public void Close()
    {
        IsOpen = false;
        Time.timeScale = 1f;
        gameObject.SetActive(false);
    }

    /// <summary>Спрятать панель, не трогая время (например, ушли в настройки).</summary>
    public void Hide()
    {
        gameObject.SetActive(false);
    }

    /// <summary>Показать панель, не трогая время (вернулись из настроек).</summary>
    public void Show()
    {
        gameObject.SetActive(true);
    }
}
