using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Полоска заряда суперудара внизу экрана.
/// Слушает события мяча и обновляет заливку.
/// </summary>
public class SuperBarUI : MonoBehaviour
{
    [SerializeField] private Image fill;
    [Tooltip("Цвет заливки, когда супер готов")]
    [SerializeField] private Color readyColor = Color.white;
    [Tooltip("Цвет заливки во время накопления")]
    [SerializeField] private Color chargingColor = new Color(1f, 1f, 1f, 0.85f);

    private Ball ball;

    private void Start()
    {
        ball = FindFirstObjectByType<Ball>();
        if (ball == null)
        {
            Debug.LogWarning("[SuperBarUI] Мяч не найден");
            return;
        }

        ball.OnSuperChargeChanged += HandleCharge;
        HandleCharge(ball.SuperCharge, ball.SuperChargeNeeded);
    }

    private void OnDestroy()
    {
        if (ball != null) ball.OnSuperChargeChanged -= HandleCharge;
    }

    private void HandleCharge(int current, int needed)
    {
        if (fill == null) return;

        fill.fillAmount = needed > 0 ? Mathf.Clamp01((float)current / needed) : 0f;
        fill.color = current >= needed ? readyColor : chargingColor;
    }
}
