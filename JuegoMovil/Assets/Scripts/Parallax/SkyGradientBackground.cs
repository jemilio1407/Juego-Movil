using UnityEngine;

/// <summary>
/// Renders a smooth, dither-free 2-color vertical gradient sky behind all parallax layers.
/// Uses a tiny 1x64 Bilinear Texture2D at runtime (zero shader-stripping risk on mobile URP 2D)
/// and automatically fits any landscape phone or tablet aspect ratio.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public class SkyGradientBackground : MonoBehaviour
{
    private const int GradientHeight = 64;
    private const float ColorChangeEpsilon = 0.0005f;

    [Header("Sky Gradient Colors")]
    [SerializeField] private Color topColor = new Color(0.31f, 0.62f, 0.86f, 1f);
    [SerializeField] private Color bottomColor = new Color(0.80f, 0.92f, 0.98f, 1f);

    [Header("Display Settings")]
    [Tooltip("Sorting order behind all city building layers (e.g. -30).")]
    [SerializeField] private int sortingOrder = -30;

    [Tooltip("Slight overscan multiplier to prevent sub-pixel borders on non-standard resolutions.")]
    [SerializeField] private float overscan = 1.02f;

    [Tooltip("Optional camera reference. Automatically falls back to Camera.main.")]
    [SerializeField] private Camera targetCamera;

    private SpriteRenderer spriteRenderer;
    private Texture2D runtimeTexture;
    private Sprite runtimeSprite;
    private Color32[] pixelBuffer;

    private Color lastAppliedTop;
    private Color lastAppliedBottom;
    private bool isInitialized;
    private bool hasAppliedColors;

    private int lastScreenWidth = -1;
    private int lastScreenHeight = -1;
    private float lastOrthoSize = -1f;
    private Vector2 lastCameraPos;

    private void Awake()
    {
        InitializeIfNeeded();
    }

    private void OnEnable()
    {
        InitializeIfNeeded();
        FitToCameraIfNeeded(force: true);
    }

    private void LateUpdate()
    {
        FitToCameraIfNeeded(force: false);
    }

    private void OnDestroy()
    {
        if (runtimeSprite != null)
        {
            Destroy(runtimeSprite);
            runtimeSprite = null;
        }

        if (runtimeTexture != null)
        {
            Destroy(runtimeTexture);
            runtimeTexture = null;
        }
    }

    /// <summary>
    /// Updates the sky vertical gradient colors. Skips texture upload when colors have not changed.
    /// </summary>
    public void SetColors(Color newTopColor, Color newBottomColor)
    {
        topColor = newTopColor;
        bottomColor = newBottomColor;

        InitializeIfNeeded();
        if (!isInitialized) return;

        if (hasAppliedColors
            && ColorsApproximatelyEqual(lastAppliedTop, topColor)
            && ColorsApproximatelyEqual(lastAppliedBottom, bottomColor))
        {
            return;
        }

        ApplyGradientPixels(topColor, bottomColor);
    }

    public void SetSortingOrder(int order)
    {
        sortingOrder = order;
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            spriteRenderer.sortingOrder = sortingOrder;
        }
    }

    private void InitializeIfNeeded()
    {
        if (isInitialized || !Application.isPlaying) return;

        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null) return;

        runtimeTexture = new Texture2D(1, GradientHeight, TextureFormat.RGBA32, false)
        {
            name = "RuntimeSkyGradientTex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            anisoLevel = 0
        };

        pixelBuffer = new Color32[GradientHeight];

        runtimeSprite = Sprite.Create(
            runtimeTexture,
            new Rect(0f, 0f, 1f, GradientHeight),
            new Vector2(0.5f, 0.5f),
            GradientHeight,
            0,
            SpriteMeshType.FullRect);
        runtimeSprite.name = "RuntimeSkyGradientSprite";

        spriteRenderer.sprite = runtimeSprite;
        spriteRenderer.color = Color.white;
        spriteRenderer.sortingOrder = sortingOrder;

        isInitialized = true;
        ApplyGradientPixels(topColor, bottomColor);
        FitToCameraIfNeeded(force: true);
    }

    private void ApplyGradientPixels(Color top, Color bottom)
    {
        float invMax = 1f / (GradientHeight - 1);
        for (int y = 0; y < GradientHeight; y++)
        {
            float t = y * invMax;
            Color c = Color.LerpUnclamped(bottom, top, t);
            c.a = 1f;
            pixelBuffer[y] = c;
        }

        runtimeTexture.SetPixels32(pixelBuffer);
        runtimeTexture.Apply(false, false);

        lastAppliedTop = top;
        lastAppliedBottom = bottom;
        hasAppliedColors = true;
    }

    private void FitToCameraIfNeeded(bool force)
    {
        if (!Application.isPlaying) return;

        Camera cam = ResolveCamera();
        if (cam == null || !cam.orthographic || spriteRenderer == null || spriteRenderer.sprite == null)
        {
            return;
        }

        Vector3 camPos = cam.transform.position;
        bool changed = force
            || Screen.width != lastScreenWidth
            || Screen.height != lastScreenHeight
            || !Mathf.Approximately(cam.orthographicSize, lastOrthoSize)
            || !Mathf.Approximately(camPos.x, lastCameraPos.x)
            || !Mathf.Approximately(camPos.y, lastCameraPos.y);

        if (!changed) return;

        lastScreenWidth = Screen.width;
        lastScreenHeight = Screen.height;
        lastOrthoSize = cam.orthographicSize;
        lastCameraPos = new Vector2(camPos.x, camPos.y);

        Vector2 spriteSize = spriteRenderer.sprite.bounds.size;
        if (spriteSize.x <= 0.0001f || spriteSize.y <= 0.0001f) return;

        float camHeight = cam.orthographicSize * 2f;
        float camWidth = camHeight * cam.aspect;

        transform.position = new Vector3(camPos.x, camPos.y, transform.position.z);
        transform.localScale = new Vector3(
            (camWidth * overscan) / spriteSize.x,
            (camHeight * overscan) / spriteSize.y,
            1f);
    }

    private Camera ResolveCamera()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }
        return targetCamera;
    }

    private static bool ColorsApproximatelyEqual(Color a, Color b)
    {
        return Mathf.Abs(a.r - b.r) <= ColorChangeEpsilon
            && Mathf.Abs(a.g - b.g) <= ColorChangeEpsilon
            && Mathf.Abs(a.b - b.b) <= ColorChangeEpsilon
            && Mathf.Abs(a.a - b.a) <= ColorChangeEpsilon;
    }
}
