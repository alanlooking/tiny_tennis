using UnityEngine;

/// <summary>
/// Пиксельные частички в точке контакта ракетки с мячом — и у игрока, и у бота.
/// Создаётся сама при запуске сцены, в сцену вешать не нужно.
/// </summary>
public class HitParticleBurst : MonoBehaviour
{
    public static HitParticleBurst Instance { get; private set; }

    private const int PoolSize = 96;
    private const int SortingOrder = 5;
    private const float Gravity = 4.2f;
    private const float Drag = 2.4f;

    private static readonly Color[][] Palettes =
    {
        new[]
        {
            new Color(1f, 1f, 1f), new Color(1f, 0.94f, 0.62f),
            new Color(1f, 0.80f, 0.36f), new Color(1f, 0.62f, 0.28f)
        },
        new[]
        {
            new Color(1f, 1f, 1f), new Color(0.72f, 0.96f, 1f),
            new Color(0.45f, 0.82f, 1f), new Color(0.32f, 0.64f, 1f)
        }
    };

    private sealed class PixelParticle
    {
        public Transform Tr;
        public SpriteRenderer Renderer;
        public Vector2 Velocity;
        public float Lifetime;
        public float Age;
        public bool Active;
    }

    private readonly PixelParticle[] particles = new PixelParticle[PoolSize];
    private Sprite whiteSprite;
    private Texture2D whiteTexture;
    private Ball ball;
    private GameManager game;
    private int appliedSerial = -1;

    public int ActiveCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < particles.Length; i++)
            {
                if (particles[i] != null && particles[i].Active) count++;
            }
            return count;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (UnityEngine.Object.FindFirstObjectByType<HitParticleBurst>() != null) return;
        new GameObject("HitParticleBurst").AddComponent<HitParticleBurst>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        CreateSprite();
        CreatePool();
    }

    private void Start()
    {
        ball = UnityEngine.Object.FindFirstObjectByType<Ball>();
        if (ball != null)
        {
            ball.OnPlayerHit += HandlePlayerHit;
            ball.OnBotHit += HandleBotHit;
        }

        game = GameManager.Instance;
        if (game != null) appliedSerial = game.MatchSerial;
    }

    private void OnDestroy()
    {
        if (ball != null)
        {
            ball.OnPlayerHit -= HandlePlayerHit;
            ball.OnBotHit -= HandleBotHit;
        }
        if (Instance == this) Instance = null;
        if (whiteSprite != null) Destroy(whiteSprite);
        if (whiteTexture != null) Destroy(whiteTexture);
    }

    private void HandlePlayerHit(HitType hitType) => Emit(hitType, true);
    private void HandleBotHit(HitType hitType) => Emit(hitType, false);

    private void Emit(HitType hitType, bool playerHit)
    {
        if (ball == null) return;

        bool primary = hitType == HitType.Primary;
        Color[] palette = Palettes[primary ? 0 : 1];
        int count = primary ? 11 : 13;
        float verticalBias = playerHit ? 0.7f : -0.7f;
        Vector2 origin = ball.transform.position;

        for (int i = 0; i < count; i++)
        {
            PixelParticle particle = GetFreeParticle();
            if (particle == null) break;

            float angle = Random.Range(0f, Mathf.PI * 2f);
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float speed = Random.Range(1.1f, 3.2f);
            particle.Velocity = direction * speed + new Vector2(0f, verticalBias);
            particle.Lifetime = Random.Range(0.28f, 0.45f);
            particle.Age = 0f;
            particle.Active = true;
            particle.Tr.position = origin + Random.insideUnitCircle * 0.08f;

            float size = primary ? Random.Range(0.055f, 0.115f) : Random.Range(0.05f, 0.105f);
            particle.Tr.localScale = new Vector3(size, size, 1f);

            Color color = palette[Random.Range(0, palette.Length)];
            color.a = 1f;
            particle.Renderer.color = color;
            particle.Renderer.sprite = whiteSprite;
            particle.Tr.gameObject.SetActive(true);
        }
    }

    private PixelParticle GetFreeParticle()
    {
        for (int i = 0; i < particles.Length; i++)
        {
            if (particles[i] != null && !particles[i].Active) return particles[i];
        }
        return null;
    }

    private void Update()
    {
        if (game == null) game = GameManager.Instance;
        if (game != null)
        {
            if (game.MatchSerial != appliedSerial)
            {
                appliedSerial = game.MatchSerial;
                HideAll();
            }
            else if (!game.MatchStarted)
            {
                HideAll();
            }
        }

        UpdateParticles(Time.deltaTime);
    }

    private void UpdateParticles(float deltaTime)
    {
        if (deltaTime <= 0f) return;

        for (int i = 0; i < particles.Length; i++)
        {
            PixelParticle particle = particles[i];
            if (particle == null || !particle.Active) continue;

            particle.Age += deltaTime;
            if (particle.Age >= particle.Lifetime)
            {
                particle.Active = false;
                particle.Tr.gameObject.SetActive(false);
                continue;
            }

            particle.Velocity.y -= Gravity * deltaTime;
            particle.Velocity *= 1f / (1f + Drag * deltaTime);
            particle.Tr.position += (Vector3)(particle.Velocity * deltaTime);

            Color color = particle.Renderer.color;
            float remaining = particle.Lifetime - particle.Age;
            color.a = Mathf.Clamp01(remaining / (particle.Lifetime * 0.4f));
            particle.Renderer.color = color;
        }
    }

    private void HideAll()
    {
        for (int i = 0; i < particles.Length; i++)
        {
            PixelParticle particle = particles[i];
            if (particle == null || !particle.Active) continue;
            particle.Active = false;
            particle.Tr.gameObject.SetActive(false);
        }
    }

    private void CreateSprite()
    {
        whiteTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        whiteTexture.name = "HitParticlePixel";
        whiteTexture.SetPixel(0, 0, Color.white);
        whiteTexture.Apply();

        whiteSprite = Sprite.Create(whiteTexture, new Rect(0f, 0f, 1f, 1f),
            new Vector2(0.5f, 0.5f), 1f);
        whiteSprite.name = "HitParticlePixel";
    }

    private void CreatePool()
    {
        for (int i = 0; i < particles.Length; i++)
        {
            var go = new GameObject("Pixel", typeof(SpriteRenderer));
            go.transform.SetParent(transform, false);
            var renderer = go.GetComponent<SpriteRenderer>();
            renderer.sprite = whiteSprite;
            renderer.color = Color.white;
            renderer.sortingOrder = SortingOrder;
            go.SetActive(false);
            particles[i] = new PixelParticle
            {
                Tr = go.transform,
                Renderer = renderer,
                Active = false
            };
        }
    }
}
