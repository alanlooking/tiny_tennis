using UnityEngine;

/// <summary>
/// Бледно-розовая окантовка половины стола на полсекунды в момент попадания мяча.
/// Подсвечивается сторона, куда прилетел мяч: сторона противника (верх) или наша (низ).
/// Создаётся сама при запуске сцены, в сцену вешать не нужно.
/// </summary>
public class BallLandingHighlight : MonoBehaviour
{
    public static BallLandingHighlight Instance { get; private set; }

    private static readonly Color PalePink = new Color(1f, 0.72f, 0.82f, 1f);

    private const float HighlightDuration = 0.5f;
    private const float FadeTail = 0.15f;
    private const float LineThickness = 0.075f;
    private const float TableHalfWidth = 3f;
    private const float TableHalfHeight = 2.5f;
    private const int SortingOrder = -5;

    private sealed class Side
    {
        public GameObject Root;
        public SpriteRenderer[] Lines;
        public float Elapsed;
        public bool Playing;
    }

    private Ball ball;
    private GameManager game;
    private Side opponentSide;
    private Side playerSide;
    private Sprite whiteSprite;
    private Texture2D whiteTexture;
    private int appliedSerial = -1;

    public bool IsOpponentSideLit => opponentSide != null && opponentSide.Playing;
    public bool IsPlayerSideLit => playerSide != null && playerSide.Playing;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (UnityEngine.Object.FindFirstObjectByType<BallLandingHighlight>() != null) return;
        new GameObject("BallLandingHighlight").AddComponent<BallLandingHighlight>();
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
        opponentSide = CreateSide("OpponentHalfHighlight", true);
        playerSide = CreateSide("PlayerHalfHighlight", false);
    }

    private void Start()
    {
        ball = UnityEngine.Object.FindFirstObjectByType<Ball>();
        if (ball != null) ball.OnBallLanded += HandleBallLanded;
        else Debug.LogWarning("[BallLandingHighlight] Мяч не найден — подсветка не будет работать");

        game = GameManager.Instance;
        if (game != null) appliedSerial = game.MatchSerial;
    }

    private void OnDestroy()
    {
        if (ball != null) ball.OnBallLanded -= HandleBallLanded;
        if (Instance == this) Instance = null;
        if (whiteSprite != null) Destroy(whiteSprite);
        if (whiteTexture != null) Destroy(whiteTexture);
    }

    private void HandleBallLanded(bool opponentSideHit)
    {
        Begin(opponentSideHit ? opponentSide : playerSide);
    }

    private void Begin(Side side)
    {
        if (side == null) return;
        side.Playing = true;
        side.Elapsed = 0f;
        side.Root.SetActive(true);
        ApplyAlpha(side, 1f);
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

        UpdateSide(opponentSide);
        UpdateSide(playerSide);
    }

    private void UpdateSide(Side side)
    {
        if (side == null || !side.Playing) return;

        side.Elapsed += Time.deltaTime;
        if (side.Elapsed >= HighlightDuration)
        {
            side.Playing = false;
            side.Root.SetActive(false);
            return;
        }

        float alpha = side.Elapsed <= HighlightDuration - FadeTail
            ? 1f
            : Mathf.Clamp01((HighlightDuration - side.Elapsed) / FadeTail);
        ApplyAlpha(side, alpha);
    }

    private void ApplyAlpha(Side side, float alpha)
    {
        if (side == null || side.Lines == null) return;
        Color color = PalePink;
        color.a = alpha;
        foreach (SpriteRenderer line in side.Lines) line.color = color;
    }

    private void HideAll()
    {
        HideSide(opponentSide);
        HideSide(playerSide);
    }

    private static void HideSide(Side side)
    {
        if (side == null) return;
        side.Playing = false;
        side.Elapsed = 0f;
        if (side.Root != null) side.Root.SetActive(false);
    }

    private void CreateSprite()
    {
        whiteTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        whiteTexture.name = "BallLandingHighlightPixel";
        whiteTexture.SetPixel(0, 0, Color.white);
        whiteTexture.Apply();

        whiteSprite = Sprite.Create(whiteTexture, new Rect(0f, 0f, 1f, 1f),
            new Vector2(0.5f, 0.5f), 1f);
        whiteSprite.name = "BallLandingHighlightPixel";
    }

    private Side CreateSide(string name, bool opponentSideHit)
    {
        var root = new GameObject(name);
        root.transform.SetParent(transform, false);

        float centerY = opponentSideHit ? TableHalfHeight / 2f : -TableHalfHeight / 2f;
        float bottomY = opponentSideHit ? 0f : -TableHalfHeight;
        float topY = opponentSideHit ? TableHalfHeight : 0f;
        float leftX = -TableHalfWidth / 2f;
        float rightX = TableHalfWidth / 2f;

        SpriteRenderer top = CreateLine(root.transform, "Top", new Vector3(0f, topY, 0f),
            new Vector2(TableHalfWidth + LineThickness, LineThickness));
        SpriteRenderer bottom = CreateLine(root.transform, "Bottom", new Vector3(0f, bottomY, 0f),
            new Vector2(TableHalfWidth + LineThickness, LineThickness));
        SpriteRenderer left = CreateLine(root.transform, "Left", new Vector3(leftX, centerY, 0f),
            new Vector2(LineThickness, TableHalfHeight));
        SpriteRenderer right = CreateLine(root.transform, "Right", new Vector3(rightX, centerY, 0f),
            new Vector2(LineThickness, TableHalfHeight));

        root.SetActive(false);
        return new Side { Root = root, Lines = new[] { top, bottom, left, right } };
    }

    private SpriteRenderer CreateLine(Transform parent, string name, Vector3 localPosition, Vector2 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);

        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = whiteSprite;
        renderer.color = PalePink;
        renderer.sortingOrder = SortingOrder;
        return renderer;
    }
}
