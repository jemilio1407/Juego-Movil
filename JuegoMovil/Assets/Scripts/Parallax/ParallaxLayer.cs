using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Seamless horizontal infinite parallax layer optimized for mobile 2D games.
/// Automatically scales to cover any landscape aspect ratio (phones & tablets)
/// without stretching pixel art and respects Time.timeScale via Time.deltaTime.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public class ParallaxLayer : MonoBehaviour
{
    private const float TileOverlapEpsilon = 0.002f;

    [Header("Parallax Settings")]
    [Tooltip("Horizontal scroll speed in world units per second (moves right-to-left).")]
    [SerializeField] private float scrollSpeed = 0.5f;

    [Tooltip("Slight vertical overscan multiplier to prevent sub-pixel gaps at screen edges.")]
    [SerializeField] private float verticalOverscan = 1.005f;

    [Tooltip("Optional target camera. Automatically uses Camera.main when left empty.")]
    [SerializeField] private Camera targetCamera;

    private SpriteRenderer sourceRenderer;
    private readonly List<Transform> tileTransforms = new List<Transform>(3);
    private readonly List<SpriteRenderer> tileRenderers = new List<SpriteRenderer>(3);

    private bool isInitialized;
    private bool managedExternally;
    private float scrollOffset;
    private float tileWidth;
    private float tileSpacing;
    private Color currentColor = Color.white;
    private int currentSortingOrder;

    private int lastScreenWidth = -1;
    private int lastScreenHeight = -1;
    private float lastOrthoSize = -1f;
    private Vector2 lastCameraPos;

    public float ScrollSpeed
    {
        get => scrollSpeed;
        set => scrollSpeed = value;
    }

    public int BaseSortingOrder
    {
        get
        {
            if (sourceRenderer == null) sourceRenderer = GetComponent<SpriteRenderer>();
            return sourceRenderer != null ? sourceRenderer.sortingOrder : 0;
        }
    }

    private void Awake()
    {
        InitializeIfNeeded();
    }

    private void OnEnable()
    {
        InitializeIfNeeded();
        RefreshCameraFitIfNeeded(force: true);
        ApplyTilePositions();
    }

    private void Update()
    {
        if (managedExternally) return;

        StepScroll(Time.deltaTime);
    }

    /// <summary>
    /// Marks this layer as driven by DayNightParallaxManager so scroll timing stays synchronized.
    /// </summary>
    public void SetExternallyManaged(bool external)
    {
        managedExternally = external;
    }

    /// <summary>
    /// Initializes cached tile renderers on demand (safe to call right after SetActive(true)).
    /// </summary>
    public void InitializeIfNeeded()
    {
        if (isInitialized) return;

        sourceRenderer = GetComponent<SpriteRenderer>();
        if (sourceRenderer == null || sourceRenderer.sprite == null)
        {
            return;
        }

        currentSortingOrder = sourceRenderer.sortingOrder;
        currentColor = sourceRenderer.color;

        // Hide the Edit-Mode preview renderer at runtime; child tiles render the seamless strip.
        sourceRenderer.enabled = false;
        isInitialized = true;

        RefreshCameraFitIfNeeded(force: true);
        ApplyTilePositions();
    }

    /// <summary>
    /// Synchronizes the layer's scroll phase from a shared elapsed scroll time.
    /// </summary>
    public void SyncScrollPhase(float sharedScrollTime)
    {
        InitializeIfNeeded();
        if (tileSpacing <= 0.0001f) return;

        scrollOffset = Mathf.Repeat(sharedScrollTime * scrollSpeed, tileSpacing);
        RefreshCameraFitIfNeeded(force: false);
        ApplyTilePositions();
    }

    /// <summary>
    /// Advances parallax scrolling by deltaTime (respects Time.timeScale).
    /// </summary>
    public void StepScroll(float deltaTime)
    {
        InitializeIfNeeded();
        if (!isInitialized) return;

        RefreshCameraFitIfNeeded(force: false);

        if (tileSpacing > 0.0001f && deltaTime > 0f)
        {
            scrollOffset = Mathf.Repeat(scrollOffset + scrollSpeed * deltaTime, tileSpacing);
        }

        ApplyTilePositions();
    }

    /// <summary>
    /// Updates the RGB tint color on all cached tile SpriteRenderers without allocations.
    /// </summary>
    public void SetTintColor(Color tint)
    {
        InitializeIfNeeded();
        currentColor = tint;

        for (int i = 0; i < tileRenderers.Count; i++)
        {
            SpriteRenderer sr = tileRenderers[i];
            if (sr != null)
            {
                sr.color = currentColor;
            }
        }
    }

    /// <summary>
    /// Updates the alpha channel on all cached tile SpriteRenderers without allocations.
    /// </summary>
    public void SetAlpha(float alpha)
    {
        InitializeIfNeeded();
        currentColor.a = Mathf.Clamp01(alpha);

        for (int i = 0; i < tileRenderers.Count; i++)
        {
            SpriteRenderer sr = tileRenderers[i];
            if (sr == null) continue;

            Color c = sr.color;
            c.a = currentColor.a;
            sr.color = c;
        }
    }

    /// <summary>
    /// Updates sortingOrder on all cached tile SpriteRenderers.
    /// </summary>
    public void SetSortingOrder(int sortingOrder)
    {
        InitializeIfNeeded();
        currentSortingOrder = sortingOrder;

        for (int i = 0; i < tileRenderers.Count; i++)
        {
            if (tileRenderers[i] != null)
            {
                tileRenderers[i].sortingOrder = currentSortingOrder;
            }
        }
    }

    private Camera ResolveCamera()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }
        return targetCamera;
    }

    private void RefreshCameraFitIfNeeded(bool force)
    {
        Camera cam = ResolveCamera();
        if (cam == null || !cam.orthographic || sourceRenderer == null || sourceRenderer.sprite == null)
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

        Vector2 spriteSize = sourceRenderer.sprite.bounds.size;
        if (spriteSize.x <= 0.0001f || spriteSize.y <= 0.0001f) return;

        float camHeight = cam.orthographicSize * 2f;
        float camWidth = camHeight * cam.aspect;

        // Uniform scale keeps pixel art crisp and undistorted while filling full screen height.
        float uniformScale = (camHeight / spriteSize.y) * verticalOverscan;
        tileWidth = spriteSize.x * uniformScale;
        tileSpacing = Mathf.Max(0.01f, tileWidth - TileOverlapEpsilon);

        // Compute how many tiles are needed to cover ultra-wide phones (21:9) and tablets (4:3) seamlessly.
        int requiredTiles = Mathf.Max(2, Mathf.CeilToInt(camWidth / tileSpacing) + 1);
        EnsureTileCount(requiredTiles);

        Vector3 tileScale = new Vector3(uniformScale, uniformScale, 1f);
        for (int i = 0; i < tileTransforms.Count; i++)
        {
            tileTransforms[i].localScale = tileScale;
        }

        if (tileSpacing > 0.0001f)
        {
            scrollOffset = Mathf.Repeat(scrollOffset, tileSpacing);
        }
    }

    private void EnsureTileCount(int requiredCount)
    {
        while (tileTransforms.Count < requiredCount)
        {
            int index = tileTransforms.Count;
            GameObject tileObj = new GameObject($"Tile_{index}");
            tileObj.transform.SetParent(transform, false);
            tileObj.layer = gameObject.layer;

            SpriteRenderer tileSr = tileObj.AddComponent<SpriteRenderer>();
            tileSr.sprite = sourceRenderer.sprite;
            tileSr.sharedMaterial = sourceRenderer.sharedMaterial;
            tileSr.sortingLayerID = sourceRenderer.sortingLayerID;
            tileSr.sortingOrder = currentSortingOrder;
            tileSr.flipX = sourceRenderer.flipX;
            tileSr.flipY = sourceRenderer.flipY;

            tileSr.color = currentColor;

            tileTransforms.Add(tileObj.transform);
            tileRenderers.Add(tileSr);
        }

        for (int i = 0; i < tileTransforms.Count; i++)
        {
            bool shouldBeActive = i < requiredCount;
            if (tileTransforms[i].gameObject.activeSelf != shouldBeActive)
            {
                tileTransforms[i].gameObject.SetActive(shouldBeActive);
            }
        }
    }

    private void ApplyTilePositions()
    {
        Camera cam = ResolveCamera();
        if (cam == null || !cam.orthographic || tileTransforms.Count == 0) return;

        float camHeight = cam.orthographicSize * 2f;
        float camWidth = camHeight * cam.aspect;
        float camLeft = cam.transform.position.x - (camWidth * 0.5f);
        float camCenterY = cam.transform.position.y;
        float layerZ = transform.position.z;

        // First tile's left edge starts at camLeft - scrollOffset, guaranteeing full coverage left-to-right.
        float firstTileCenterX = camLeft - scrollOffset + (tileWidth * 0.5f);

        for (int i = 0; i < tileTransforms.Count; i++)
        {
            Transform t = tileTransforms[i];
            if (!t.gameObject.activeSelf) continue;

            float x = firstTileCenterX + (i * tileSpacing);
            t.position = new Vector3(x, camCenterY, layerZ);
        }
    }
}
