using UnityEngine;

// Красит след мяча: чем длиннее розыгрыш, тем "горячее" цвет.
// Во время суперудара след становится ярко-голубым.
[RequireComponent(typeof(TrailRenderer))]
public class BallTrailHeat : MonoBehaviour
{
    [Header("Нагрев")]
    [Tooltip("Сколько ударов в розыгрыше нужно для максимального нагрева")]
    [SerializeField] private int maxHitsForFullHeat = 10;
    [SerializeField] private Color coldColor = new Color(0.8f, 0.9f, 1f, 0.55f);
    [SerializeField] private Color hotColor = new Color(1f, 0.3f, 0.1f, 0.85f);

    [Header("Суперудар")]
    [SerializeField] private Color superColor = new Color(0.25f, 0.85f, 1f, 1f);
    [SerializeField] private Color superCoreColor = new Color(0.85f, 0.98f, 1f, 1f);

    [Header("Форма следа")]
    [SerializeField] private float trailTime = 0.4f;   // длина хвоста, сек
    [SerializeField] private float startWidth = 0.2f;
    [SerializeField] private float endWidth = 0f;
    [Tooltip("Длина и толщина следа во время суперудара")]
    [SerializeField] private float superTrailTime = 0.55f;
    [SerializeField] private float superStartWidth = 0.34f;

    [Header("Материал (опционально)")]
    [Tooltip("Можно оставить пустым — скрипт создаст простой. Надёжнее создать материал с шейдером Sprites/Default и перетащить сюда")]
    [SerializeField] private Material trailMaterial;

    private TrailRenderer trail;
    private Ball ball;
    private Gradient gradient;
    private int currentHits;
    private bool superActive;
    private float baseTrailTime;
    private float baseStartWidth;

    private void Awake()
    {
        trail = GetComponent<TrailRenderer>();
        gradient = new Gradient();

        trail.time = trailTime;
        trail.startWidth = startWidth;
        trail.endWidth = endWidth;
        trail.minVertexDistance = 0.05f;

        baseTrailTime = trailTime;
        baseStartWidth = startWidth;

        if (trailMaterial != null)
        {
            trail.material = trailMaterial;
        }
        else
        {
            trail.material = new Material(Shader.Find("Sprites/Default"));
        }
    }

    private void Start()
    {
        ball = FindFirstObjectByType<Ball>();
        if (ball != null)
        {
            ball.OnRallyHit += HandleRallyHit;
            ball.OnRallyReset += HandleRallyReset;
        }
        SetTrailColor(0);
    }

    private void OnDestroy()
    {
        if (ball != null)
        {
            ball.OnRallyHit -= HandleRallyHit;
            ball.OnRallyReset -= HandleRallyReset;
        }
    }

    private void Update()
    {
        if (ball == null) return;

        // Пока мяч не подан, он таскается за подающим — след не рисуем
        trail.emitting = ball.IsServed;

        // Переключение обычный/супер след
        if (ball.IsSuperShot != superActive)
        {
            superActive = ball.IsSuperShot;
            if (superActive)
            {
                trail.time = superTrailTime;
                trail.startWidth = superStartWidth;
                ApplySuperGradient();
            }
            else
            {
                trail.time = baseTrailTime;
                trail.startWidth = baseStartWidth;
                SetTrailColor(currentHits);
            }
        }
    }

    private void HandleRallyHit(int hitNumber, float power01)
    {
        currentHits = hitNumber;
        if (!superActive) SetTrailColor(hitNumber);
    }

    private void HandleRallyReset()
    {
        trail.Clear();
        currentHits = 0;
        if (!superActive) SetTrailColor(0);
    }

    private void ApplySuperGradient()
    {
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(superCoreColor, 0f),
                new GradientColorKey(superColor, 0.45f),
                new GradientColorKey(superColor, 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.15f),
                new GradientAlphaKey(0.65f, 0.6f),
                new GradientAlphaKey(0f, 1f)
            });

        trail.colorGradient = gradient;
    }

    private void SetTrailColor(int hits)
    {
        float t = Mathf.Clamp01((float)hits / maxHitsForFullHeat);
        Color color = Color.Lerp(coldColor, hotColor, t);

        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(color, 0f),
                new GradientColorKey(color, 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),        // хвост прозрачный
                new GradientAlphaKey(color.a, 0.3f), // тело следа
                new GradientAlphaKey(0f, 1f)
            });

        trail.colorGradient = gradient;
    }
}
