using UnityEngine;

/// <summary>
/// Отладочное сочетание Left Ctrl + Left Shift + { + } (физические клавиши скобок
/// при зажатом Shift): мгновенно завершает текущий сюжетный матч победой игрока.
/// </summary>
public class DebugStorySkip : MonoBehaviour
{
    private const float ChordWindow = 0.5f;

    private float leftBracketTime = -1f;
    private float rightBracketTime = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<DebugStorySkip>() != null) return;
        new GameObject("DebugStorySkip").AddComponent<DebugStorySkip>();
    }

    private void Update()
    {
        bool modifiers = Input.GetKey(KeyCode.LeftControl) && Input.GetKey(KeyCode.LeftShift);
        if (!modifiers)
        {
            leftBracketTime = -1f;
            rightBracketTime = -1f;
            return;
        }

        float now = Time.unscaledTime;

        // Страховка для раскладок, где Input готов отдать уже готовые символы { и }.
        string typed = Input.inputString;
        bool typedLeft = typed.IndexOf('{') >= 0;
        bool typedRight = typed.IndexOf('}') >= 0;

        bool leftPressed = Input.GetKeyDown(KeyCode.LeftBracket) || typedLeft;
        bool rightPressed = Input.GetKeyDown(KeyCode.RightBracket) || typedRight;
        if (!RegisterChord(leftPressed, rightPressed, now)) return;

        if (GameManager.Instance != null && GameManager.Instance.DebugCompleteStoryLevel())
            Debug.Log("[Debug] Сюжетный уровень мгновенно пройден (Left Ctrl + Left Shift + { + })");
    }

    private bool RegisterChord(bool leftPressed, bool rightPressed, float now)
    {
        if (leftBracketTime >= 0f && now - leftBracketTime > ChordWindow) leftBracketTime = -1f;
        if (rightBracketTime >= 0f && now - rightBracketTime > ChordWindow) rightBracketTime = -1f;

        if (leftPressed) leftBracketTime = now;
        if (rightPressed) rightBracketTime = now;

        if (leftBracketTime < 0f || rightBracketTime < 0f) return false;

        leftBracketTime = -1f;
        rightBracketTime = -1f;
        return true;
    }
}
