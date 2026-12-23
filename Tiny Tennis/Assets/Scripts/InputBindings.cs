using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Пользовательские привязки клавиш.
/// У каждого игрового действия два слота: основная и дополнительная клавиша.
/// Два слота сохраняют привычные варианты (стрелки + WASD, 1/2/3 + NumPad)
/// и позволяют переназначить любой из них через меню настроек.
/// </summary>
public static class InputBindings
{
    public enum GameAction
    {
        MoveLeft = 0,
        MoveRight = 1,
        MoveUp = 2,
        MoveDown = 3,
        Serve = 4,
        HitPrimary = 5,
        HitAlternate = 6,
        Super = 7
    }

    public const int ActionCount = 8;
    public const int SlotCount = 2;

    private const string PrefsPrefix = "InputBinding_";

    private static readonly KeyCode[,] Defaults =
    {
        { KeyCode.LeftArrow, KeyCode.A },
        { KeyCode.RightArrow, KeyCode.D },
        { KeyCode.UpArrow, KeyCode.W },
        { KeyCode.DownArrow, KeyCode.S },
        { KeyCode.Space, KeyCode.None },
        { KeyCode.Alpha1, KeyCode.Keypad1 },
        { KeyCode.Alpha2, KeyCode.Keypad2 },
        { KeyCode.Alpha3, KeyCode.Keypad3 }
    };

    private static readonly KeyCode[,] keys = new KeyCode[ActionCount, SlotCount];
    private static KeyCode[] bindableKeys;
    private static bool loaded;

    public static event Action Changed;

    // ============================================================== загрузка / сохранение

    public static void EnsureLoaded()
    {
        if (loaded) return;
        LoadFromPlayerPrefs();
    }

    public static void ReloadFromPlayerPrefs()
    {
        loaded = false;
        EnsureLoaded();
        Changed?.Invoke();
    }

    private static void LoadFromPlayerPrefs()
    {
        loaded = true;
        for (int action = 0; action < ActionCount; action++)
        {
            for (int slot = 0; slot < SlotCount; slot++)
            {
                KeyCode fallback = Defaults[action, slot];
                KeyCode key = (KeyCode)PlayerPrefs.GetInt(
                    GetPrefsKey((GameAction)action, slot), (int)fallback);

                if (!IsValidLoadedKey(key, slot)) key = fallback;
                keys[action, slot] = key;
            }
        }
    }

    private static bool IsValidLoadedKey(KeyCode key, int slot)
    {
        if (key == KeyCode.None) return slot != 0;
        return IsBindableKey(key);
    }

    private static void SaveAll()
    {
        for (int action = 0; action < ActionCount; action++)
        {
            for (int slot = 0; slot < SlotCount; slot++)
            {
                PlayerPrefs.SetInt(
                    GetPrefsKey((GameAction)action, slot), (int)keys[action, slot]);
            }
        }

        PlayerPrefs.Save();
    }

    public static string GetPrefsKey(GameAction action, int slot)
    {
        return PrefsPrefix + action + "_" + slot;
    }

    public static string[] GetAllPrefsKeys()
    {
        var result = new string[ActionCount * SlotCount];
        int index = 0;
        for (int action = 0; action < ActionCount; action++)
        {
            for (int slot = 0; slot < SlotCount; slot++)
                result[index++] = GetPrefsKey((GameAction)action, slot);
        }

        return result;
    }

    // ============================================================== доступ к привязкам

    public static KeyCode GetKey(GameAction action, int slot)
    {
        EnsureLoaded();
        int actionIndex = (int)action;
        if (actionIndex < 0 || actionIndex >= ActionCount) return KeyCode.None;
        slot = Mathf.Clamp(slot, 0, SlotCount - 1);
        return keys[actionIndex, slot];
    }

    public static KeyCode GetPrimary(GameAction action)
    {
        return GetKey(action, 0);
    }

    public static KeyCode GetSecondary(GameAction action)
    {
        return GetKey(action, 1);
    }

    public static KeyCode GetDefaultKey(GameAction action, int slot)
    {
        int actionIndex = (int)action;
        if (actionIndex < 0 || actionIndex >= ActionCount) return KeyCode.None;
        slot = Mathf.Clamp(slot, 0, SlotCount - 1);
        return Defaults[actionIndex, slot];
    }

    /// <summary>Назначить клавишу. None допустим только для дополнительного слота.</summary>
    public static bool TryAssign(GameAction action, int slot, KeyCode key,
        out GameAction conflictAction, out int conflictSlot)
    {
        EnsureLoaded();
        conflictAction = action;
        conflictSlot = -1;

        int actionIndex = (int)action;
        if (actionIndex < 0 || actionIndex >= ActionCount) return false;
        if (slot < 0 || slot >= SlotCount) return false;

        if (key == KeyCode.None)
        {
            if (slot == 0) return false;
            keys[actionIndex, slot] = KeyCode.None;
            SaveAll();
            Changed?.Invoke();
            return true;
        }

        if (!IsBindableKey(key)) return false;

        for (int otherAction = 0; otherAction < ActionCount; otherAction++)
        {
            for (int otherSlot = 0; otherSlot < SlotCount; otherSlot++)
            {
                if (otherAction == actionIndex && otherSlot == slot) continue;
                if (keys[otherAction, otherSlot] == key)
                {
                    conflictAction = (GameAction)otherAction;
                    conflictSlot = otherSlot;
                    return false;
                }
            }
        }

        keys[actionIndex, slot] = key;
        SaveAll();
        Changed?.Invoke();
        return true;
    }

    public static void ResetToDefaults()
    {
        for (int action = 0; action < ActionCount; action++)
        {
            for (int slot = 0; slot < SlotCount; slot++)
                keys[action, slot] = Defaults[action, slot];
        }

        loaded = true;
        SaveAll();
        Changed?.Invoke();
    }

    // ============================================================== чтение ввода

    public static bool IsHeld(GameAction action)
    {
        EnsureLoaded();
        int actionIndex = (int)action;
        if (actionIndex < 0 || actionIndex >= ActionCount) return false;

        KeyCode primary = keys[actionIndex, 0];
        KeyCode secondary = keys[actionIndex, 1];
        return (primary != KeyCode.None && Input.GetKey(primary)) ||
               (secondary != KeyCode.None && Input.GetKey(secondary));
    }

    public static bool WasPressedThisFrame(GameAction action)
    {
        EnsureLoaded();
        int actionIndex = (int)action;
        if (actionIndex < 0 || actionIndex >= ActionCount) return false;

        KeyCode primary = keys[actionIndex, 0];
        KeyCode secondary = keys[actionIndex, 1];
        return (primary != KeyCode.None && Input.GetKeyDown(primary)) ||
               (secondary != KeyCode.None && Input.GetKeyDown(secondary));
    }

    /// <summary>Вектор движения по текущим клавишам (с диагональным ограничением).</summary>
    public static Vector2 GetMoveVector()
    {
        float x = (IsHeld(GameAction.MoveRight) ? 1f : 0f) -
                  (IsHeld(GameAction.MoveLeft) ? 1f : 0f);
        float y = (IsHeld(GameAction.MoveUp) ? 1f : 0f) -
                  (IsHeld(GameAction.MoveDown) ? 1f : 0f);
        Vector2 result = new Vector2(x, y);
        return result.sqrMagnitude > 1f ? result.normalized : result;
    }

    // ============================================================== отображение

    public static string GetActionName(GameAction action)
    {
        switch (action)
        {
            case GameAction.MoveLeft: return LanguageManager.Get("bind_move_left");
            case GameAction.MoveRight: return LanguageManager.Get("bind_move_right");
            case GameAction.MoveUp: return LanguageManager.Get("bind_move_up");
            case GameAction.MoveDown: return LanguageManager.Get("bind_move_down");
            case GameAction.Serve: return LanguageManager.Get("bind_serve");
            case GameAction.HitPrimary: return LanguageManager.Get("bind_hit_primary");
            case GameAction.HitAlternate: return LanguageManager.Get("bind_hit_alternate");
            case GameAction.Super: return LanguageManager.Get("bind_super");
            default: return action.ToString();
        }
    }

    public static string GetSlotName(int slot)
    {
        return LanguageManager.Get(slot == 0 ? "bindings_primary" : "bindings_secondary");
    }

    public static string GetKeyName(KeyCode key)
    {
        switch (key)
        {
            case KeyCode.None: return LanguageManager.Get("bindings_none");
            case KeyCode.Space: return LanguageManager.Get("key_space");
            case KeyCode.Return: return "ENTER";
            case KeyCode.KeypadEnter: return "NUM ENTER";
            case KeyCode.Escape: return "ESC";
            case KeyCode.Tab: return "TAB";
            case KeyCode.LeftArrow: return "←";
            case KeyCode.RightArrow: return "→";
            case KeyCode.UpArrow: return "↑";
            case KeyCode.DownArrow: return "↓";
            case KeyCode.LeftShift: return "LEFT SHIFT";
            case KeyCode.RightShift: return "RIGHT SHIFT";
            case KeyCode.LeftControl: return "LEFT CTRL";
            case KeyCode.RightControl: return "RIGHT CTRL";
            case KeyCode.LeftAlt: return "LEFT ALT";
            case KeyCode.RightAlt: return "RIGHT ALT";
            case KeyCode.BackQuote: return "`";
            case KeyCode.Minus: return "-";
            case KeyCode.Equals: return "=";
            case KeyCode.LeftBracket: return "[";
            case KeyCode.RightBracket: return "]";
            case KeyCode.Backslash: return "\\";
            case KeyCode.Semicolon: return ";";
            case KeyCode.Quote: return "'";
            case KeyCode.Comma: return ",";
            case KeyCode.Period: return ".";
            case KeyCode.Slash: return "/";
            case KeyCode.Insert: return "INSERT";
            case KeyCode.Home: return "HOME";
            case KeyCode.PageUp: return "PAGE UP";
            case KeyCode.PageDown: return "PAGE DOWN";
            case KeyCode.End: return "END";
            case KeyCode.CapsLock: return "CAPS LOCK";
            case KeyCode.KeypadDivide: return "NUM /";
            case KeyCode.KeypadMultiply: return "NUM *";
            case KeyCode.KeypadMinus: return "NUM -";
            case KeyCode.KeypadPlus: return "NUM +";
            case KeyCode.KeypadPeriod: return "NUM .";
        }

        int code = (int)key;
        if (code >= (int)KeyCode.A && code <= (int)KeyCode.Z)
            return ((char)('A' + code - (int)KeyCode.A)).ToString();
        if (code >= (int)KeyCode.Alpha0 && code <= (int)KeyCode.Alpha9)
            return (code - (int)KeyCode.Alpha0).ToString();
        if (code >= (int)KeyCode.Keypad0 && code <= (int)KeyCode.Keypad9)
            return "NUM " + (code - (int)KeyCode.Keypad0);
        if (code >= (int)KeyCode.F1 && code <= (int)KeyCode.F15)
            return "F" + (code - (int)KeyCode.F1 + 1);

        return key.ToString().ToUpperInvariant();
    }

    private static string GetKeyPair(GameAction action)
    {
        KeyCode primary = GetPrimary(action);
        KeyCode secondary = GetSecondary(action);
        string first = GetKeyName(primary);
        if (secondary == KeyCode.None || secondary == primary) return first;
        return first + " / " + GetKeyName(secondary);
    }

    /// <summary>Компактная сводка клавиш для окна обучения и паузы.</summary>
    public static string GetControlsText()
    {
        EnsureLoaded();
        var lines = new List<string>
        {
            GetActionName(GameAction.Serve) + ": " + GetKeyPair(GameAction.Serve),
            GetActionName(GameAction.HitPrimary) + ": " + GetKeyPair(GameAction.HitPrimary),
            GetActionName(GameAction.HitAlternate) + ": " + GetKeyPair(GameAction.HitAlternate),
            GetActionName(GameAction.Super) + ": " + GetKeyPair(GameAction.Super),
            "ESC — " + LanguageManager.Get("bind_pause_back")
        };
        return string.Join("\n", lines);
    }

    // ============================================================== допустимые клавиши

    public static bool IsBindableKey(KeyCode key)
    {
        if (bindableKeys == null) BuildBindableKeys();
        return Array.IndexOf(bindableKeys, key) >= 0;
    }

    public static bool TryGetPressedBindableKey(out KeyCode key)
    {
        if (bindableKeys == null) BuildBindableKeys();
        for (int i = 0; i < bindableKeys.Length; i++)
        {
            if (Input.GetKeyDown(bindableKeys[i]))
            {
                key = bindableKeys[i];
                return true;
            }
        }

        key = KeyCode.None;
        return false;
    }

    private static void BuildBindableKeys()
    {
        var list = new List<KeyCode>();

        // Буквы и цифры идут первыми: при нажатии Shift+Q важнее захватить Q.
        for (int code = (int)KeyCode.A; code <= (int)KeyCode.Z; code++)
            list.Add((KeyCode)code);
        for (int code = (int)KeyCode.Alpha0; code <= (int)KeyCode.Alpha9; code++)
            list.Add((KeyCode)code);
        for (int code = (int)KeyCode.Keypad0; code <= (int)KeyCode.Keypad9; code++)
            list.Add((KeyCode)code);
        for (int code = (int)KeyCode.F1; code <= (int)KeyCode.F15; code++)
            list.Add((KeyCode)code);

        list.AddRange(new[]
        {
            KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.UpArrow, KeyCode.DownArrow,
            KeyCode.Space, KeyCode.Return, KeyCode.KeypadEnter,
            KeyCode.KeypadDivide, KeyCode.KeypadMultiply, KeyCode.KeypadMinus,
            KeyCode.KeypadPlus, KeyCode.KeypadPeriod,
            KeyCode.BackQuote, KeyCode.Minus, KeyCode.Equals,
            KeyCode.LeftBracket, KeyCode.RightBracket, KeyCode.Backslash,
            KeyCode.Semicolon, KeyCode.Quote, KeyCode.Comma, KeyCode.Period, KeyCode.Slash,
            KeyCode.Insert, KeyCode.Home, KeyCode.PageUp, KeyCode.PageDown, KeyCode.End,
            KeyCode.CapsLock,
            KeyCode.LeftShift, KeyCode.RightShift,
            KeyCode.LeftControl, KeyCode.RightControl,
            KeyCode.LeftAlt, KeyCode.RightAlt
        });

        bindableKeys = list.ToArray();
    }
}
