using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Editor utility to configure Pixel Art city building sprites, generate a clean
/// dither-free vertical sky gradient, build/update the reusable ParallaxBackground prefab
/// (automatically updating Gameplay & MainMenu), and safely disable legacy backgrounds.
/// </summary>
public static class ParallaxSetupTool
{
    private const string SpritesRootAssetPath = "Assets/Sprites/free-city-backgrounds-pixel-art";
    private const string SkyPreviewAssetPath = "Assets/Sprites/ParallaxSkyGradient_Preview.png";
    private const string PrefabsFolderAssetPath = "Assets/Prefabs";
    private const string PrefabAssetPath = "Assets/Prefabs/ParallaxBackground.prefab";
    private const string PrefabRootName = "ParallaxBackground";

    private const float PixelArtPixelsPerUnit = 32f;
    private const int SkyPreviewHeight = 64;
    private const int SkySortingOrder = -30;
    private const int BuildingsBaseSortingOrder = -25;
    private const float DefaultPhaseDuration = 28f;
    private const float DefaultTransitionDuration = 9f;

    private static readonly string[] TargetScenePaths =
    {
        "Assets/Scenes/Gameplay.unity",
        "Assets/Scenes/MainMenu.unity"
    };

    private static readonly string[] LegacyBackgroundNames =
    {
        "Overlay_Bg",
        "BackGround",
        "Background"
    };

    private struct CityPreset
    {
        public string FolderName;
        public string DisplayName;
        public string ObjectName;
    }

    // All 8 city silhouettes; City 3 is index 0 as a clean, bright default silhouette for Edit Mode & tinting.
    private static readonly CityPreset[] OrderedCityPresets =
    {
        new CityPreset { FolderName = "city 3", DisplayName = "City 3 (Clean Skyline)",   ObjectName = "City_3_CleanSkyline" },
        new CityPreset { FolderName = "city 5", DisplayName = "City 5 (Cyberpunk)",       ObjectName = "City_5_Cyberpunk" },
        new CityPreset { FolderName = "city 8", DisplayName = "City 8 (Teal Metropolis)", ObjectName = "City_8_TealMetropolis" },
        new CityPreset { FolderName = "city 4", DisplayName = "City 4 (Dense Towers)",    ObjectName = "City_4_DenseTowers" },
        new CityPreset { FolderName = "city 2", DisplayName = "City 2 (Viaduct City)",    ObjectName = "City_2_ViaductCity" },
        new CityPreset { FolderName = "city 6", DisplayName = "City 6 (Neon District)",   ObjectName = "City_6_NeonDistrict" },
        new CityPreset { FolderName = "city 7", DisplayName = "City 7 (Highrise Grid)",   ObjectName = "City_7_HighriseGrid" },
        new CityPreset { FolderName = "city 1", DisplayName = "City 1 (Lit Apartments)",  ObjectName = "City_1_LitApartments" }
    };

    [MenuItem("Tools/Setup City Parallax")]
    public static void SetupCityParallax()
    {
        if (!AssetDatabase.IsValidFolder(SpritesRootAssetPath))
        {
            EditorUtility.DisplayDialog(
                "City Parallax Setup",
                $"No se encontró la carpeta de sprites:\n{SpritesRootAssetPath}",
                "OK");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.Log("[ParallaxSetupTool] Operación cancelada por el usuario.");
            return;
        }

        string originalScenePath = SceneManager.GetActiveScene().path;
        var report = new StringBuilder();

        try
        {
            EditorUtility.DisplayProgressBar("City Parallax Setup", "Configurando sprites de edificios en modo Pixel Art...", 0.15f);
            int reimportedCount = ConfigurePixelArtSprites(out int totalSprites);
            report.AppendLine($"Sprites de edificios PNG revisados: {totalSprites} (reimportados: {reimportedCount}, FilterMode.Point).");

            EditorUtility.DisplayProgressBar("City Parallax Setup", "Generando textura limpia de cielo degradado...", 0.35f);
            Sprite skyPreviewSprite = EnsureCleanSkyPreviewSprite();
            report.AppendLine($"Cielo degradado limpio (1x{SkyPreviewHeight} Bilinear): {SkyPreviewAssetPath}");

            EditorUtility.DisplayProgressBar("City Parallax Setup", "Actualizando Prefab ParallaxBackground...", 0.55f);
            GameObject prefabAsset = BuildAndSaveParallaxPrefab(
                skyPreviewSprite,
                out int citiesBuilt,
                out int layersBuilt,
                out int skippedCount);

            if (prefabAsset == null)
            {
                Debug.LogError("[ParallaxSetupTool] No se pudo guardar el prefab ParallaxBackground.");
                return;
            }

            report.AppendLine($"Prefab actualizado: {PrefabAssetPath}");
            report.AppendLine($"Ciudades construidas: {citiesBuilt} | Capas de edificios: {layersBuilt} (cielos con dithering y previews omitidos: {skippedCount}).");

            EditorUtility.DisplayProgressBar("City Parallax Setup", "Verificando escenas Gameplay y MainMenu...", 0.80f);
            InstallOrVerifyInTargetScenes(prefabAsset, report);
        }
        finally
        {
            EditorUtility.ClearProgressBar();

            if (!string.IsNullOrEmpty(originalScenePath) && File.Exists(ToFullPath(originalScenePath)))
            {
                EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
            }
        }

        string summary = report.ToString().Trim();
        Debug.Log("[ParallaxSetupTool] Setup completado:\n" + summary);
        EditorUtility.DisplayDialog("City Parallax Setup Completado", summary, "OK");
    }

    private static int ConfigurePixelArtSprites(out int totalPngCount)
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { SpritesRootAssetPath });
        totalPngCount = 0;
        var pathsToReimport = new List<string>();

        foreach (string guid in guids)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            if (!assetPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;

            totalPngCount++;
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) continue;

            bool dirty = false;

            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                dirty = true;
            }

            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                dirty = true;
            }

            if (importer.filterMode != FilterMode.Point)
            {
                importer.filterMode = FilterMode.Point;
                dirty = true;
            }

            if (importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                dirty = true;
            }

            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                dirty = true;
            }

            if (importer.wrapMode != TextureWrapMode.Clamp)
            {
                importer.wrapMode = TextureWrapMode.Clamp;
                dirty = true;
            }

            if (!Mathf.Approximately(importer.spritePixelsPerUnit, PixelArtPixelsPerUnit))
            {
                importer.spritePixelsPerUnit = PixelArtPixelsPerUnit;
                dirty = true;
            }

            var textureSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(textureSettings);
            if (textureSettings.spriteMeshType != SpriteMeshType.FullRect
                || textureSettings.spriteAlignment != (int)SpriteAlignment.Center
                || textureSettings.spritePivot != new Vector2(0.5f, 0.5f))
            {
                textureSettings.spriteMeshType = SpriteMeshType.FullRect;
                textureSettings.spriteAlignment = (int)SpriteAlignment.Center;
                textureSettings.spritePivot = new Vector2(0.5f, 0.5f);
                importer.SetTextureSettings(textureSettings);
                dirty = true;
            }

            foreach (string platform in new[] { "Android", "Standalone", "iPhone" })
            {
                TextureImporterPlatformSettings ps = importer.GetPlatformTextureSettings(platform);
                if (ps.overridden && ps.textureCompression != TextureImporterCompression.Uncompressed)
                {
                    ps.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.SetPlatformTextureSettings(ps);
                    dirty = true;
                }
            }

            if (dirty)
            {
                EditorUtility.SetDirty(importer);
                AssetDatabase.WriteImportSettingsIfDirty(assetPath);
                pathsToReimport.Add(assetPath);
            }
        }

        if (pathsToReimport.Count > 0)
        {
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string path in pathsToReimport)
                {
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.Refresh();
        }

        return pathsToReimport.Count;
    }

    /// <summary>
    /// Creates a tiny 1x64 smooth Bilinear daytime gradient PNG so the sky previews cleanly
    /// in Edit Mode (Scene View & Prefab Mode). At runtime SkyGradientBackground updates colors live.
    /// </summary>
    private static Sprite EnsureCleanSkyPreviewSprite()
    {
        List<DayNightParallaxManager.TimeOfDayPhase> defaults = DayNightParallaxManager.CreateDefaultPhases();
        Color topColor = defaults[0].skyTopColor;
        Color bottomColor = defaults[0].skyBottomColor;

        Texture2D tex = new Texture2D(1, SkyPreviewHeight, TextureFormat.RGBA32, false);
        try
        {
            Color32[] pixels = new Color32[SkyPreviewHeight];
            float invMax = 1f / (SkyPreviewHeight - 1);
            for (int y = 0; y < SkyPreviewHeight; y++)
            {
                Color c = Color.Lerp(bottomColor, topColor, y * invMax);
                c.a = 1f;
                pixels[y] = c;
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            byte[] pngBytes = ImageConversion.EncodeToPNG(tex);
            string fullPath = ToFullPath(SkyPreviewAssetPath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
            File.WriteAllBytes(fullPath, pngBytes);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(tex);
        }

        AssetDatabase.ImportAsset(SkyPreviewAssetPath, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = AssetImporter.GetAtPath(SkyPreviewAssetPath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.spritePixelsPerUnit = SkyPreviewHeight;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = new Vector2(0.5f, 0.5f);
            importer.SetTextureSettings(settings);

            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(SkyPreviewAssetPath);
    }

    private static GameObject BuildAndSaveParallaxPrefab(
        Sprite skyPreviewSprite,
        out int citiesBuilt,
        out int layersBuilt,
        out int skippedCount)
    {
        citiesBuilt = 0;
        layersBuilt = 0;
        skippedCount = 0;

        EnsureFolderExists(PrefabsFolderAssetPath);

        GameObject root = new GameObject(PrefabRootName);
        try
        {
            DayNightParallaxManager manager = root.AddComponent<DayNightParallaxManager>();

            // 1. Clean vertical gradient sky behind all city building layers.
            GameObject skyObj = new GameObject("SkyGradient");
            skyObj.transform.SetParent(root.transform, false);
            // Scale covers wide screens cleanly in Edit Mode (1/64 x 1 unit sprite -> 26 x 11 units).
            skyObj.transform.localScale = new Vector3(26f * SkyPreviewHeight, 11f, 1f);

            SpriteRenderer skySr = skyObj.AddComponent<SpriteRenderer>();
            skySr.sprite = skyPreviewSprite;
            skySr.sortingLayerName = "Default";
            skySr.sortingOrder = SkySortingOrder;

            SkyGradientBackground skyGradient = skyObj.AddComponent<SkyGradientBackground>();
            skyGradient.SetSortingOrder(SkySortingOrder);

            // 2. Build the 8 city silhouettes WITHOUT the dithered sky layer (1.png) or composite previews.
            var createdCities = new List<(string displayName, GameObject cityRoot)>();

            foreach (CityPreset preset in OrderedCityPresets)
            {
                string folderAssetPath = $"{SpritesRootAssetPath}/{preset.FolderName}";
                if (!AssetDatabase.IsValidFolder(folderAssetPath))
                {
                    Debug.LogWarning($"[ParallaxSetupTool] Subcarpeta no encontrada: {folderAssetPath}");
                    continue;
                }

                List<string> buildingLayerPaths = GetCleanBuildingLayerPaths(folderAssetPath, out int skippedInFolder);
                skippedCount += skippedInFolder;

                if (buildingLayerPaths.Count == 0)
                {
                    Debug.LogWarning($"[ParallaxSetupTool] No se encontraron capas de edificios en {folderAssetPath}");
                    continue;
                }

                GameObject cityObj = new GameObject(preset.ObjectName);
                cityObj.transform.SetParent(root.transform, false);

                for (int i = 0; i < buildingLayerPaths.Count; i++)
                {
                    Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(buildingLayerPaths[i]);
                    if (sprite == null)
                    {
                        Debug.LogWarning($"[ParallaxSetupTool] No se pudo cargar Sprite en {buildingLayerPaths[i]}");
                        continue;
                    }

                    string fileNum = Path.GetFileNameWithoutExtension(buildingLayerPaths[i]);
                    GameObject layerObj = new GameObject($"Buildings_{i + 1:00} ({fileNum})");
                    layerObj.transform.SetParent(cityObj.transform, false);

                    SpriteRenderer sr = layerObj.AddComponent<SpriteRenderer>();
                    sr.sprite = sprite;
                    sr.sortingLayerName = "Default";
                    sr.sortingOrder = BuildingsBaseSortingOrder + i;

                    ParallaxLayer parallaxLayer = layerObj.AddComponent<ParallaxLayer>();
                    parallaxLayer.ScrollSpeed = CalculateBuildingLayerSpeed(i, buildingLayerPaths.Count);

                    layersBuilt++;
                }

                // Leave only the default city active in Edit Mode to minimize overdraw.
                cityObj.SetActive(citiesBuilt == 0);
                createdCities.Add((preset.DisplayName, cityObj));
                citiesBuilt++;
            }

            ConfigureManagerSerializedFields(manager, skyGradient, createdCities);

            // Preserves existing Prefab GUID so Gameplay & MainMenu instances inherit all changes automatically.
            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabAssetPath);
            AssetDatabase.SaveAssets();
            return savedPrefab;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    /// <summary>
    /// Returns ONLY clean transparent pixel-art building/cloud silhouette PNGs for a city folder,
    /// excluding 1.png (opaque dithered sky) and CraftPix's opaque 1x/4x composite preview PNGs.
    /// </summary>
    private static List<string> GetCleanBuildingLayerPaths(string cityFolderAssetPath, out int skippedCount)
    {
        skippedCount = 0;
        string fullFolderPath = ToFullPath(cityFolderAssetPath);

        var numericFiles = Directory.GetFiles(fullFolderPath, "*.png", SearchOption.TopDirectoryOnly)
            .Select(fullPath =>
            {
                string name = Path.GetFileNameWithoutExtension(fullPath);
                bool parsed = int.TryParse(name, out int num);
                return new { FullPath = fullPath, Number = parsed ? num : int.MaxValue, Parsed = parsed };
            })
            .Where(x => x.Parsed)
            .OrderBy(x => x.Number)
            .ToList();

        var result = new List<string>();
        int baseWidth = -1;
        int baseHeight = -1;

        for (int i = 0; i < numericFiles.Count; i++)
        {
            string fullPath = numericFiles[i].FullPath;
            string assetPath = $"{cityFolderAssetPath}/{Path.GetFileName(fullPath)}";

            InspectPngDimensionsAndAlpha(fullPath, out int width, out int height, out bool hasTransparency);

            if (i == 0)
            {
                // Record native resolution from 1.png, then skip it (opaque dithered sky layer).
                baseWidth = width;
                baseHeight = height;
                skippedCount++;
                continue;
            }

            bool isDifferentResolution = width != baseWidth || height != baseHeight;
            bool isOpaquePreview = !hasTransparency;

            if (isDifferentResolution || isOpaquePreview)
            {
                skippedCount++;
                continue;
            }

            result.Add(assetPath);
        }

        return result;
    }

    private static void InspectPngDimensionsAndAlpha(string fullPath, out int width, out int height, out bool hasTransparency)
    {
        width = 0;
        height = 0;
        hasTransparency = false;

        byte[] bytes = File.ReadAllBytes(fullPath);
        Texture2D tempTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!ImageConversion.LoadImage(tempTex, bytes, false)) return;

            width = tempTex.width;
            height = tempTex.height;

            Color32[] pixels = tempTex.GetPixels32();
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i].a < 250)
                {
                    hasTransparency = true;
                    break;
                }
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(tempTex);
        }
    }

    private static float CalculateBuildingLayerSpeed(int layerIndex, int totalLayers)
    {
        if (totalLayers <= 1) return 1.0f;

        float t = (float)layerIndex / (totalLayers - 1);
        return Mathf.Round(Mathf.Lerp(0.25f, 2.25f, Mathf.Pow(t, 1.4f)) * 100f) / 100f;
    }

    private static void ConfigureManagerSerializedFields(
        DayNightParallaxManager manager,
        SkyGradientBackground skyGradient,
        List<(string displayName, GameObject cityRoot)> cities)
    {
        SerializedObject so = new SerializedObject(manager);

        so.FindProperty("skyGradient").objectReferenceValue = skyGradient;
        so.FindProperty("randomCityOnStart").boolValue = true;
        so.FindProperty("selectedCityIndex").intValue = 0;

        SerializedProperty citiesProp = so.FindProperty("cities");
        citiesProp.ClearArray();
        for (int i = 0; i < cities.Count; i++)
        {
            citiesProp.InsertArrayElementAtIndex(i);
            SerializedProperty elem = citiesProp.GetArrayElementAtIndex(i);
            elem.FindPropertyRelative("cityName").stringValue = cities[i].displayName;
            elem.FindPropertyRelative("cityRoot").objectReferenceValue = cities[i].cityRoot;
            elem.FindPropertyRelative("includeInRandom").boolValue = true;
        }

        List<DayNightParallaxManager.TimeOfDayPhase> defaultPhases = DayNightParallaxManager.CreateDefaultPhases();
        SerializedProperty phasesProp = so.FindProperty("timeOfDayPhases");
        phasesProp.ClearArray();
        for (int i = 0; i < defaultPhases.Count; i++)
        {
            phasesProp.InsertArrayElementAtIndex(i);
            SerializedProperty elem = phasesProp.GetArrayElementAtIndex(i);
            elem.FindPropertyRelative("phaseName").stringValue = defaultPhases[i].phaseName;
            elem.FindPropertyRelative("skyTopColor").colorValue = defaultPhases[i].skyTopColor;
            elem.FindPropertyRelative("skyBottomColor").colorValue = defaultPhases[i].skyBottomColor;
            elem.FindPropertyRelative("farBuildingsTint").colorValue = defaultPhases[i].farBuildingsTint;
            elem.FindPropertyRelative("nearBuildingsTint").colorValue = defaultPhases[i].nearBuildingsTint;
        }

        so.FindProperty("startTimePhaseIndex").intValue = 0;
        so.FindProperty("phaseDuration").floatValue = DefaultPhaseDuration;
        so.FindProperty("transitionDuration").floatValue = DefaultTransitionDuration;
        so.FindProperty("continuousTransition").boolValue = false;
        so.FindProperty("globalSpeedMultiplier").floatValue = 1f;
        so.FindProperty("skySortingOrder").intValue = SkySortingOrder;
        so.FindProperty("buildingsBaseSortingOrder").intValue = BuildingsBaseSortingOrder;

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void InstallOrVerifyInTargetScenes(GameObject prefabAsset, StringBuilder report)
    {
        foreach (string scenePath in TargetScenePaths)
        {
            if (!File.Exists(ToFullPath(scenePath)))
            {
                report.AppendLine($"[AVISO] Escena no encontrada: {scenePath}");
                continue;
            }

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            bool sceneModified = false;
            GameObject existingValidInstance = null;

            foreach (GameObject rootObj in scene.GetRootGameObjects())
            {
                bool isParallaxObj = rootObj.name == PrefabRootName || rootObj.GetComponent<DayNightParallaxManager>() != null;
                if (!isParallaxObj) continue;

                GameObject prefabSource = PrefabUtility.GetCorrespondingObjectFromSource(rootObj);
                if (existingValidInstance == null && prefabSource == prefabAsset)
                {
                    existingValidInstance = rootObj;
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(rootObj);
                    sceneModified = true;
                }
            }

            string actionTaken;
            if (existingValidInstance != null)
            {
                actionTaken = "Instancia del Prefab heredó los cambios automáticamente";
            }
            else
            {
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset, scene);
                if (instance != null)
                {
                    instance.name = PrefabRootName;
                    Camera mainCam = Camera.main;
                    Vector3 targetPos = mainCam != null
                        ? new Vector3(mainCam.transform.position.x, mainCam.transform.position.y, 0f)
                        : Vector3.zero;

                    instance.transform.position = targetPos;
                    instance.transform.SetAsFirstSibling();
                    sceneModified = true;
                }
                actionTaken = "Prefab instalado en la escena";
            }

            string camInfo = VerifySceneCamera(scene);
            List<string> disabledLegacy = DisableLegacyBackgrounds(scene, ref sceneModified);

            if (sceneModified)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }

            report.AppendLine();
            report.AppendLine($"Escena '{scene.name}':");
            report.AppendLine($"  - {actionTaken} ({camInfo}).");
            if (disabledLegacy.Count > 0)
            {
                report.AppendLine("  - Fondos antiguos desactivados (sin borrar): " + string.Join(", ", disabledLegacy));
            }
            else
            {
                report.AppendLine("  - Fondos antiguos ya desactivados.");
            }
        }
    }

    private static string VerifySceneCamera(Scene scene)
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                cam = root.GetComponentInChildren<Camera>(true);
                if (cam != null) break;
            }
        }

        if (cam == null) return "ADVERTENCIA: sin Camera en escena";

        bool seesOriginZ = cam.transform.position.z < 0f
            && (0f - cam.transform.position.z) >= cam.nearClipPlane
            && (0f - cam.transform.position.z) <= cam.farClipPlane;

        return $"Camera '{cam.name}' Ortho={cam.orthographic} Size={cam.orthographicSize} Z={cam.transform.position.z} Visible={seesOriginZ}";
    }

    private static List<string> DisableLegacyBackgrounds(Scene scene, ref bool sceneModified)
    {
        var disabledPaths = new List<string>();

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == PrefabRootName) continue;

            Transform[] allTransforms = root.GetComponentsInChildren<Transform>(true);
            foreach (Transform t in allTransforms)
            {
                if (!t.gameObject.activeSelf) continue;

                bool matchesKnownName = LegacyBackgroundNames.Any(n =>
                    string.Equals(t.name, n, StringComparison.OrdinalIgnoreCase));

                Image uiImage = t.GetComponent<Image>();
                bool usesOldFondojuego = uiImage != null
                    && uiImage.sprite != null
                    && uiImage.sprite.name.IndexOf("Fondojuego", StringComparison.OrdinalIgnoreCase) >= 0;

                if (matchesKnownName || usesOldFondojuego)
                {
                    t.gameObject.SetActive(false);
                    disabledPaths.Add(GetHierarchyPath(t));
                    sceneModified = true;
                }
            }
        }

        return disabledPaths;
    }

    private static string GetHierarchyPath(Transform t)
    {
        var parts = new Stack<string>();
        while (t != null)
        {
            parts.Push(t.name);
            t = t.parent;
        }
        return string.Join("/", parts);
    }

    private static void EnsureFolderExists(string assetFolderPath)
    {
        if (AssetDatabase.IsValidFolder(assetFolderPath)) return;

        string parent = Path.GetDirectoryName(assetFolderPath)?.Replace('\\', '/');
        string folderName = Path.GetFileName(assetFolderPath);
        if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
        {
            EnsureFolderExists(parent);
        }

        AssetDatabase.CreateFolder(parent, folderName);
    }

    private static string ToFullPath(string assetPath)
    {
        string projectRoot = Path.GetDirectoryName(Application.dataPath);
        return Path.Combine(projectRoot, assetPath);
    }
}
