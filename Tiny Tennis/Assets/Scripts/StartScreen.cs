using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Стартовый экран: огромный TINY TENNIS гуляет из стороны в сторону,
/// снизу мигает «нажмите SPACE». По нажатию — плавное затемнение и главное меню.
/// </summary>
public class StartScreen : MonoBehaviour
{
    [SerializeField] private RectTransform title;
    [SerializeField] private Text prompt;
    [SerializeField] private Image fade;

    [Header("Анимация")]
    [SerializeField] private float titleAmplitude = 16f;
    [SerializeField] private float titleSpeed = 1.4f;
    [SerializeField] private float titlePulse = 0.02f;
    [SerializeField] private float blinkSpeed = 2.2f;

    [Header("Переход")]
    [SerializeField] private float fadeDuration = 0.7f;

    private bool started;
    private Vector2 titleBase;

    private void Awake()
    {
        if (title != null) titleBase = title.anchoredPosition;
        if (fade != null) fade.color = new Color(0f, 0f, 0f, 0f);
    }

    private void Update()
    {
        float time = Time.unscaledTime;

        if (title != null)
        {
            float offset = Mathf.Sin(time * titleSpeed) * titleAmplitude;
            title.anchoredPosition = titleBase + new Vector2(offset, 0f);

            float scale = 1f + Mathf.Sin(time * titleSpeed * 1.7f) * titlePulse;
            title.localScale = new Vector3(scale, scale, 1f);
        }

        if (prompt != null)
        {
            Color color = prompt.color;
            color.a = Mathf.Lerp(0.2f, 1f, (Mathf.Sin(time * blinkSpeed) + 1f) * 0.5f);
            prompt.color = color;
        }

        if (!started && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)))
            Begin();
    }

    /// <summary>Запустить переход в главное меню.</summary>
    public void Begin()
    {
        if (started) return;

        started = true;
        StartCoroutine(Transition());
    }

    private IEnumerator Transition()
    {
        yield return FadeTo(1f, fadeDuration);

        // Экран чёрный — прячем стартовую графику, под ней уже главное меню
        if (title != null) title.gameObject.SetActive(false);
        if (prompt != null) prompt.gameObject.SetActive(false);

        yield return new WaitForSecondsRealtime(0.15f);
        yield return FadeTo(0f, fadeDuration * 0.8f);

        gameObject.SetActive(false);
    }

    private IEnumerator FadeTo(float target, float duration)
    {
        if (fade == null) yield break;

        float start = fade.color.a;
        float time = 0f;
        fade.raycastTarget = true;

        while (time < duration)
        {
            time += Time.unscaledDeltaTime;
            float alpha = Mathf.Lerp(start, target, Mathf.Clamp01(time / duration));
            fade.color = new Color(0f, 0f, 0f, alpha);
            yield return null;
        }

        fade.color = new Color(0f, 0f, 0f, target);
        fade.raycastTarget = target > 0.5f;
    }
}
