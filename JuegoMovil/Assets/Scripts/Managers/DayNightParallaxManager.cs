using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Manages an organic mobile-optimized Day/Sunset/Night/Dawn parallax cycle.
/// Keeps ONLY 1 city silhouette active per run (random or fixed) while smoothly
/// interpolating clean vertical sky gradient colors and depth-based building tints
/// via Color.Lerp, respecting Time.timeScale.
/// </summary>
public class DayNightParallaxManager : MonoBehaviour
{
    [Serializable]
    public class CityOption
    {
        [Tooltip("Descriptive name for this city silhouette.")]
        public string cityName = "City";

        [Tooltip("Parent GameObject containing this city's building ParallaxLayers (no dithered sky layer).")]
        public GameObject cityRoot;

        [Tooltip("Uncheck to exclude this city from random selection.")]
        public bool includeInRandom = true;
    }

    [Serializable]
    public class TimeOfDayPhase
    {
        [Tooltip("Display name for this time-of-day color phase.")]
        public string phaseName = "Día";

        [Tooltip("Top color of the clean vertical sky gradient.")]
        public Color skyTopColor = new Color(0.31f, 0.62f, 0.86f, 1f);

        [Tooltip("Bottom (horizon) color of the clean vertical sky gradient.")]
        public Color skyBottomColor = new Color(0.80f, 0.92f, 0.98f, 1f);

        [Tooltip("Tint applied to the farthest background building layers.")]
        public Color farBuildingsTint = new Color(0.95f, 0.97f, 1.00f, 1f);

        [Tooltip("Tint applied to the closest foreground building layers.")]
        public Color nearBuildingsTint = new Color(0.90f, 0.94f, 0.98f, 1f);
    }

    [Header("References")]
    [Tooltip("Clean vertical gradient sky rendered behind all city building layers.")]
    [SerializeField] private SkyGradientBackground skyGradient;

    [Header("City Selection (1 Active City Per Run)")]
    [Tooltip("If enabled, picks 1 random city at scene start and disables the other 7. If disabled, uses selectedCityIndex.")]
    [SerializeField] private bool randomCityOnStart = true;

    [Tooltip("Fixed city index used when randomCityOnStart is disabled.")]
    [SerializeField, Min(0)] private int selectedCityIndex = 0;

    [Tooltip("Available city silhouettes. Only 1 stays active during gameplay to minimize mobile overdraw.")]
    [SerializeField] private List<CityOption> cities = new List<CityOption>();

    [Header("Organic Day/Night Color Cycle")]
    [Tooltip("Ordered list of time-of-day color palettes (e.g. Día -> Atardecer -> Noche -> Amanecer).")]
    [SerializeField] private List<TimeOfDayPhase> timeOfDayPhases = new List<TimeOfDayPhase>();

    [Tooltip("Starting phase index in timeOfDayPhases (0 = Día by default).")]
    [SerializeField, Min(0)] private int startTimePhaseIndex = 0;

    [Tooltip("Seconds spent holding each phase before smoothly blending into the next (ignored if continuousTransition is enabled).")]
    [SerializeField, Min(0f)] private float phaseDuration = 28f;

    [Tooltip("Seconds for the smooth Color.Lerp transition between consecutive phases.")]
    [SerializeField, Min(0.5f)] private float transitionDuration = 9f;

    [Tooltip("If enabled, continuously blends from phase to phase without stopping between transitions.")]
    [SerializeField] private bool continuousTransition = false;

    [Header("Parallax & Sorting")]
    [Tooltip("Global speed multiplier applied to the active city's parallax layers.")]
    [SerializeField, Min(0f)] private float globalSpeedMultiplier = 1f;

    [Tooltip("Sorting order for the sky gradient background (must stay below all city layers).")]
    [SerializeField] private int skySortingOrder = -30;

    [Tooltip("Starting sorting order for the active city's farthest building layer (must remain negative).")]
    [SerializeField] private int buildingsBaseSortingOrder = -25;

    private ParallaxLayer[] activeCityLayers;
    private float[] activeLayerDepths;
    private int activeCityIndex = -1;

    private int currentTimePhaseIndex;
    private int nextTimePhaseIndex;
    private bool isTransitioning;
    private float phaseTimer;
    private float transitionTimer;

    public int ActiveCityIndex => activeCityIndex;
    public int CurrentTimePhaseIndex => currentTimePhaseIndex;
    public bool IsTransitioning => isTransitioning;

    private void Awake()
    {
        EnsureDefaultPhasesIfEmpty();
        if (skyGradient == null)
        {
            skyGradient = GetComponentInChildren<SkyGradientBackground>(true);
        }
    }

    private void Start()
    {
        SelectAndActivateSingleCity();
        InitializeTimeOfDayState();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        StepActiveCityScroll(dt * globalSpeedMultiplier);
        UpdateTimeOfDayCycle(dt);
    }

    /// <summary>
    /// Immediately applies a specific time-of-day palette index (useful for debugging or level presets).
    /// </summary>
    public void SetTimePhaseImmediate(int index)
    {
        if (timeOfDayPhases == null || timeOfDayPhases.Count == 0) return;

        currentTimePhaseIndex = ((index % timeOfDayPhases.Count) + timeOfDayPhases.Count) % timeOfDayPhases.Count;
        nextTimePhaseIndex = (currentTimePhaseIndex + 1) % timeOfDayPhases.Count;
        isTransitioning = continuousTransition && timeOfDayPhases.Count > 1;
        phaseTimer = 0f;
        transitionTimer = 0f;

        TimeOfDayPhase phase = timeOfDayPhases[currentTimePhaseIndex];
        ApplyLightingColors(
            phase.skyTopColor,
            phase.skyBottomColor,
            phase.farBuildingsTint,
            phase.nearBuildingsTint);
    }

    private void SelectAndActivateSingleCity()
    {
        activeCityLayers = Array.Empty<ParallaxLayer>();
        activeLayerDepths = Array.Empty<float>();
        activeCityIndex = -1;

        if (cities == null || cities.Count == 0) return;

        int chosenIndex = ResolveCityIndex();

        for (int i = 0; i < cities.Count; i++)
        {
            CityOption option = cities[i];
            if (option == null || option.cityRoot == null) continue;

            bool shouldBeActive = i == chosenIndex;
            if (option.cityRoot.activeSelf != shouldBeActive)
            {
                option.cityRoot.SetActive(shouldBeActive);
            }
        }

        if (chosenIndex < 0 || chosenIndex >= cities.Count || cities[chosenIndex].cityRoot == null)
        {
            return;
        }

        activeCityIndex = chosenIndex;
        ParallaxLayer[] layers = cities[chosenIndex].cityRoot.GetComponentsInChildren<ParallaxLayer>(true);
        activeCityLayers = layers;
        activeLayerDepths = new float[layers.Length];

        for (int i = 0; i < layers.Length; i++)
        {
            layers[i].SetExternallyManaged(true);
            layers[i].SetSortingOrder(buildingsBaseSortingOrder + i);
            activeLayerDepths[i] = layers.Length > 1 ? (float)i / (layers.Length - 1) : 1f;
        }
    }

    private int ResolveCityIndex()
    {
        if (randomCityOnStart)
        {
            var candidates = new List<int>(cities.Count);
            for (int i = 0; i < cities.Count; i++)
            {
                if (cities[i] != null && cities[i].cityRoot != null && cities[i].includeInRandom)
                {
                    candidates.Add(i);
                }
            }

            if (candidates.Count > 0)
            {
                return candidates[UnityEngine.Random.Range(0, candidates.Count)];
            }
        }

        int clamped = Mathf.Clamp(selectedCityIndex, 0, cities.Count - 1);
        if (cities[clamped] != null && cities[clamped].cityRoot != null)
        {
            return clamped;
        }

        for (int i = 0; i < cities.Count; i++)
        {
            if (cities[i] != null && cities[i].cityRoot != null) return i;
        }

        return -1;
    }

    private void InitializeTimeOfDayState()
    {
        if (skyGradient != null)
        {
            skyGradient.SetSortingOrder(skySortingOrder);
        }

        if (timeOfDayPhases == null || timeOfDayPhases.Count == 0) return;

        SetTimePhaseImmediate(startTimePhaseIndex);
    }

    private void StepActiveCityScroll(float scrollDelta)
    {
        if (activeCityLayers == null) return;

        for (int i = 0; i < activeCityLayers.Length; i++)
        {
            if (activeCityLayers[i] != null)
            {
                activeCityLayers[i].StepScroll(scrollDelta);
            }
        }
    }

    private void UpdateTimeOfDayCycle(float dt)
    {
        if (timeOfDayPhases == null || timeOfDayPhases.Count <= 1) return;

        if (!isTransitioning)
        {
            phaseTimer += dt;
            if (phaseTimer >= phaseDuration)
            {
                isTransitioning = true;
                transitionTimer = 0f;
                nextTimePhaseIndex = (currentTimePhaseIndex + 1) % timeOfDayPhases.Count;
            }
            return;
        }

        transitionTimer += dt;
        float duration = Mathf.Max(0.1f, transitionDuration);
        float rawT = Mathf.Clamp01(transitionTimer / duration);
        float smoothT = Mathf.SmoothStep(0f, 1f, rawT);

        TimeOfDayPhase fromPhase = timeOfDayPhases[currentTimePhaseIndex];
        TimeOfDayPhase toPhase = timeOfDayPhases[nextTimePhaseIndex];

        Color skyTop = Color.Lerp(fromPhase.skyTopColor, toPhase.skyTopColor, smoothT);
        Color skyBottom = Color.Lerp(fromPhase.skyBottomColor, toPhase.skyBottomColor, smoothT);
        Color farTint = Color.Lerp(fromPhase.farBuildingsTint, toPhase.farBuildingsTint, smoothT);
        Color nearTint = Color.Lerp(fromPhase.nearBuildingsTint, toPhase.nearBuildingsTint, smoothT);

        ApplyLightingColors(skyTop, skyBottom, farTint, nearTint);

        if (rawT >= 1f)
        {
            currentTimePhaseIndex = nextTimePhaseIndex;
            nextTimePhaseIndex = (currentTimePhaseIndex + 1) % timeOfDayPhases.Count;
            phaseTimer = 0f;
            transitionTimer = 0f;
            isTransitioning = continuousTransition;
        }
    }

    private void ApplyLightingColors(Color skyTop, Color skyBottom, Color farTint, Color nearTint)
    {
        if (skyGradient != null)
        {
            skyGradient.SetColors(skyTop, skyBottom);
        }

        if (activeCityLayers == null) return;

        for (int i = 0; i < activeCityLayers.Length; i++)
        {
            ParallaxLayer layer = activeCityLayers[i];
            if (layer == null) continue;

            Color layerTint = Color.Lerp(farTint, nearTint, activeLayerDepths[i]);
            layerTint.a = 1f;
            layer.SetTintColor(layerTint);
        }
    }

    private void EnsureDefaultPhasesIfEmpty()
    {
        if (timeOfDayPhases != null && timeOfDayPhases.Count > 0) return;

        timeOfDayPhases = CreateDefaultPhases();
    }

    /// <summary>
    /// Creates default Day -> Sunset -> Night -> Dawn palettes tuned for strong contrast
    /// with a blue player and pink enemies.
    /// </summary>
    public static List<TimeOfDayPhase> CreateDefaultPhases()
    {
        return new List<TimeOfDayPhase>
        {
            new TimeOfDayPhase
            {
                phaseName = "Día",
                skyTopColor = new Color(0.31f, 0.62f, 0.86f, 1f),       // #4F9EDB clean sky blue
                skyBottomColor = new Color(0.80f, 0.92f, 0.98f, 1f),    // #CCEBFB pale airy horizon
                farBuildingsTint = new Color(0.95f, 0.97f, 1.00f, 1f),  // #F2F8FF crisp white-blue
                nearBuildingsTint = new Color(0.90f, 0.94f, 0.98f, 1f)  // #E6F0FA subtle cool white
            },
            new TimeOfDayPhase
            {
                phaseName = "Atardecer",
                skyTopColor = new Color(0.37f, 0.23f, 0.47f, 1f),       // #5E3A78 twilight purple
                skyBottomColor = new Color(0.95f, 0.58f, 0.32f, 1f),    // #F29552 warm sunset orange
                farBuildingsTint = new Color(1.00f, 0.79f, 0.65f, 1f),  // #FFC9A6 warm apricot glow
                nearBuildingsTint = new Color(0.87f, 0.58f, 0.49f, 1f)  // #DE947D soft sunset terracotta
            },
            new TimeOfDayPhase
            {
                phaseName = "Noche",
                skyTopColor = new Color(0.05f, 0.10f, 0.21f, 1f),       // #0D1936 midnight navy
                skyBottomColor = new Color(0.12f, 0.22f, 0.40f, 1f),    // #1F3866 deep indigo horizon
                farBuildingsTint = new Color(0.42f, 0.49f, 0.71f, 1f),  // #6B7DB5 readable night silhouettes
                nearBuildingsTint = new Color(0.29f, 0.35f, 0.55f, 1f)  // #4B5A8C deep slate-indigo (not black)
            },
            new TimeOfDayPhase
            {
                phaseName = "Amanecer",
                skyTopColor = new Color(0.36f, 0.56f, 0.82f, 1f),       // #5B8FD1 soft morning blue
                skyBottomColor = new Color(0.97f, 0.76f, 0.69f, 1f),    // #F7C2B0 pastel peach-rose
                farBuildingsTint = new Color(1.00f, 0.89f, 0.91f, 1f),  // #FFE4E8 soft rose-white
                nearBuildingsTint = new Color(0.93f, 0.81f, 0.85f, 1f)  // #EDCFD9 gentle dawn blush
            }
        };
    }
}
