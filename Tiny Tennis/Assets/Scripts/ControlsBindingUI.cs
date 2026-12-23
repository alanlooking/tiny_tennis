using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Экран переназначения клавиш: ждёт следующую нажатую клавишу,
/// обновляет подписи и сообщает о конфликтах.
/// </summary>
public class ControlsBindingUI : MonoBehaviour
{
    [SerializeField] private Button[] bindingButtons;
    [SerializeField] private Text[] bindingLabels;
    [SerializeField] private Text statusText;
    [SerializeField] private Button resetButton;

    private int captureIndex = -1;
    private bool listenersAdded;
    private bool subscribed;
    private LanguageManager subscribedLanguage;

    public bool IsCapturing => captureIndex >= 0;
    public int CaptureIndex => captureIndex;
    public Text StatusText => statusText;

    private void Awake()
    {
        WireButtons();
    }

    private void OnEnable()
    {
        WireButtons();
        Subscribe();
        captureIndex = -1;
        ClearSelection();
        RefreshLabels();
        ShowDefaultStatus();
    }

    private void OnDisable()
    {
        Unsubscribe();
        captureIndex = -1;
    }

    private void Update()
    {
        if (captureIndex < 0) return;

        // Esc отменяет захват в MainMenuManager, чтобы не выйти из панели.
        if (Input.GetKeyDown(KeyCode.Delete) || Input.GetKeyDown(KeyCode.Backspace))
        {
            ClearCapturedSlot();
            return;
        }

        if (InputBindings.TryGetPressedBindableKey(out KeyCode key))
            TryApplyCapturedKey(key);
    }

    // ============================================================== кнопки

    private void WireButtons()
    {
        if (listenersAdded) return;
        listenersAdded = true;

        if (bindingButtons != null)
        {
            for (int i = 0; i < bindingButtons.Length; i++)
            {
                Button button = bindingButtons[i];
                if (button == null) continue;

                int index = i;
                button.onClick.AddListener(() => BeginCapture(index));
                DisableNavigation(button);
            }
        }

        if (resetButton != null)
            resetButton.onClick.AddListener(ResetBindings);
    }

    private static void DisableNavigation(Button button)
    {
        Navigation navigation = button.navigation;
        navigation.mode = Navigation.Mode.None;
        button.navigation = navigation;
    }

    // ============================================================== захват клавиши

    public void BeginCapture(int index)
    {
        if (bindingButtons == null || index < 0 || index >= bindingButtons.Length) return;
        if (bindingButtons[index] == null) return;

        captureIndex = index;
        ClearSelection();
        ShowListeningStatus();
    }

    public bool TryApplyCapturedKey(KeyCode key)
    {
        if (captureIndex < 0) return false;

        int actionIndex = captureIndex / InputBindings.SlotCount;
        int slot = captureIndex % InputBindings.SlotCount;
        var action = (InputBindings.GameAction)actionIndex;

        if (!InputBindings.TryAssign(action, slot, key, out var conflictAction, out int conflictSlot))
        {
            if (key == KeyCode.None && slot == 0)
            {
                if (statusText != null)
                    SetStatus(LanguageManager.Get("bindings_primary_empty"));
            }
            else if (conflictSlot >= 0)
            {
                if (statusText != null)
                {
                    string message = LanguageManager.Get("bindings_conflict") + ": " +
                                     InputBindings.GetActionName(conflictAction);
                    if (conflictSlot != slot || conflictAction != action)
                        message += " (" + InputBindings.GetSlotName(conflictSlot) + ")";
                    SetStatus(message);
                }
            }

            return false;
        }

        captureIndex = -1;
        ShowDefaultStatus();
        return true;
    }

    private void ClearCapturedSlot()
    {
        if (captureIndex < 0) return;

        int actionIndex = captureIndex / InputBindings.SlotCount;
        int slot = captureIndex % InputBindings.SlotCount;
        var action = (InputBindings.GameAction)actionIndex;

        if (slot != 1)
        {
            if (statusText != null)
                SetStatus(LanguageManager.Get("bindings_primary_empty"));
            return;
        }

        InputBindings.TryAssign(action, slot, KeyCode.None, out _, out _);
        captureIndex = -1;
        ShowDefaultStatus();
    }

    public void CancelCapture()
    {
        captureIndex = -1;
        ShowDefaultStatus();
    }

    public void ResetBindings()
    {
        captureIndex = -1;
        InputBindings.ResetToDefaults();
        ShowDefaultStatus();
    }

    // ============================================================== подписи

    public void RefreshLabels()
    {
        if (bindingButtons == null || bindingLabels == null) return;

        int count = Mathf.Min(bindingButtons.Length, bindingLabels.Length);
        for (int i = 0; i < count; i++)
        {
            Text label = bindingLabels[i];
            if (label == null) continue;

            int actionIndex = i / InputBindings.SlotCount;
            int slot = i % InputBindings.SlotCount;
            if (actionIndex < 0 || actionIndex >= InputBindings.ActionCount) continue;

            KeyCode key = InputBindings.GetKey((InputBindings.GameAction)actionIndex, slot);
            label.text = LanguageManager.Upper(InputBindings.GetKeyName(key));
        }
    }

    private void ShowDefaultStatus()
    {
        if (statusText == null) return;
        SetStatus(LanguageManager.Get("bindings_instruction"));
    }

    private void ShowListeningStatus()
    {
        if (statusText == null || captureIndex < 0) return;

        int actionIndex = captureIndex / InputBindings.SlotCount;
        int slot = captureIndex % InputBindings.SlotCount;
        string message = LanguageManager.Get("bindings_listening") + ": " +
                         InputBindings.GetActionName((InputBindings.GameAction)actionIndex) +
                         " (" + InputBindings.GetSlotName(slot) + ")";
        SetStatus(message);
    }

    private void SetStatus(string message)
    {
        if (statusText != null)
            statusText.text = LanguageManager.Upper(message);
    }

    private void HandleLanguageChanged()
    {
        RefreshLabels();
        if (captureIndex >= 0) ShowListeningStatus();
        else ShowDefaultStatus();
    }

    private void Subscribe()
    {
        if (subscribed) return;
        InputBindings.Changed += RefreshLabels;
        subscribedLanguage = LanguageManager.Instance;
        if (subscribedLanguage != null)
            subscribedLanguage.Changed += HandleLanguageChanged;
        subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!subscribed) return;
        InputBindings.Changed -= RefreshLabels;
        if (subscribedLanguage != null)
            subscribedLanguage.Changed -= HandleLanguageChanged;
        subscribedLanguage = null;
        subscribed = false;
    }

    private static void ClearSelection()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }
}
