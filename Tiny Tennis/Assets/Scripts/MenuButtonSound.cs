using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Вешает звуки наведения и нажатия на элемент интерфейса.
/// Работает с любым Selectable: Button, Toggle и т. п.
/// </summary>
[RequireComponent(typeof(Selectable))]
public class MenuButtonSound : MonoBehaviour, IPointerEnterHandler, IPointerDownHandler
{
    private Selectable selectable;

    private void Awake()
    {
        selectable = GetComponent<Selectable>();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (selectable != null && selectable.IsInteractable())
            UISoundManager.PlayHover();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;
        if (selectable != null && selectable.IsInteractable())
            UISoundManager.PlayClick();
    }
}
