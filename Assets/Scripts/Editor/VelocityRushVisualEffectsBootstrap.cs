#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using VelocityRush.Cars;
using VelocityRush.OpenWorld;
using VelocityRush.Polish;

namespace VelocityRush.EditorTools
{
    /// <summary>Editor-only wiring for the reusable Velocity Rush visual systems.</summary>
    public static class VelocityRushVisualEffectsBootstrap
    {
        private const string MaterialsFolder = "Assets/Art/Materials";
        private const string EnvironmentFolder = "Assets/Prefabs/Environment";
        private static readonly HashSet<string> ConfiguredCarPrefabs = new HashSet<string>();

        [MenuItem("Velocity Rush/Apply Visual Features To Open Scene", priority = 3)]
        public static void ApplyVisualFeaturesToOpenScene()
        {
            ApplyToActiveScene();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Velocity Rush/Apply Visual Features To All Scenes", priority = 4)]
        public static void ApplyVisualFeaturesToAllScenes()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!Application.isBatchMode && !EditorUtility.DisplayDialog("Velocity Rush visual features",
                "Apply wind, atmosphere, URP post, splat surfaces and car IK to every scene under Assets/Scenes?", "Apply", "Cancel")) return;

            string originalScene = SceneManager.GetActiveScene().path;
            string[] paths = Directory.Exists("Assets/Scenes") ? Directory.GetFiles("Assets/Scenes", "*.unity", SearchOption.AllDirectories) : new string[0];
            System.Array.Sort(paths, System.StringComparer.OrdinalIgnoreCase);
            foreach (string path in paths)
            {
                string assetPath = path.Replace('\\', '/');
                EditorSceneManager.OpenScene(assetPath, OpenSceneMode.Single);
                ApplyToActiveScene(assetPath);
                EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), assetPath);
            }
            if (!string.IsNullOrEmpty(originalScene) && File.Exists(originalScene))
                EditorSceneManager.OpenScene(originalScene, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Velocity Rush/Create Poisson Scatter Region", priority = 5)]
        public static void CreatePoissonScatterRegion()
        {
            GameObject region = new GameObject("Poisson Scatter Region");
            region.transform.position = new Vector3(0f, 0f, 35f);
            region.AddComponent<PoissonScatter>();
            Undo.RegisterCreatedObjectUndo(region, "Create Poisson Scatter Region");
            Selection.activeGameObject = region;
            Debug.Log("Assign an art prefab to the PoissonScatter component, then use its Scatter Now context menu.");
        }

        /// <summary>Safe to call while the project bootstrapper is saving a generated scene.</summary>
        public static void ApplyToActiveScene(string scenePath = null)
        {
            EnsureFolders();
            Material terrainSplat = EnsureMaterial("M_Splat_Terrain.mat", "VelocityRush/SplatMapping");
            Material roadSplat = EnsureMaterial("M_Splat_Road.mat", "VelocityRush/SplatMapping");
            EnsureMaterial("M_Water.mat", "VelocityRush/Water");
            Material windFoliage = EnsureMaterial("M_Wind_Foliage.mat", "VelocityRush/Wind");
            Material atmosphere = EnsureMaterial("M_Skybox_Atmospheric.mat", "VelocityRush/AtmosphericScattering");
            EnsureWaterPrefab();
            EnsureSceneWater(scenePath);
            EnsureScenePresentation();
            EnsureSceneServices(atmosphere);
            EnsurePostProcessing();
            EnsureSplatSurfaces(terrainSplat, roadSplat);
            EnsureOpenWorldMaterials(terrainSplat, roadSplat);
            EnsurePoissonRegions();
            EnsureWindFoliage(windFoliage);
            EnsureUrpLitMaterials();
            EnsureCarIkOnPrefabs();
        }

        private static void EnsureFolders()
        {
            EnsureFolder(MaterialsFolder);
            EnsureFolder(EnvironmentFolder);
            EnsureFolder("Assets/Settings/Rendering");
        }

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private static Material EnsureMaterial(string fileName, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogWarning("Velocity Rush shader not found: " + shaderName + ". Let Unity import Assets/Art/Shaders and try again.");
                return null;
            }
            string path = MaterialsFolder + "/" + fileName;
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = material == null;
            if (created)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }
            if (created) ConfigureMaterialDefaults(material, fileName);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void ConfigureMaterialDefaults(Material material, string fileName)
        {
            if (fileName == "M_Splat_Road.mat")
            {
                material.SetColor("_Color0", new Color(.07f, .08f, .10f));
                material.SetColor("_Color1", new Color(.12f, .13f, .15f));
                material.SetColor("_Color2", new Color(.18f, .19f, .20f));
                material.SetColor("_Color3", new Color(.09f, .10f, .11f));
                material.SetVector("_SplatWeights", new Vector4(.50f, .30f, .15f, .05f));
            }
            else if (fileName == "M_Splat_Terrain.mat")
            {
                material.SetColor("_Color0", new Color(.24f, .20f, .12f));
                material.SetColor("_Color1", new Color(.10f, .12f, .14f));
                material.SetColor("_Color2", new Color(.30f, .32f, .20f));
                material.SetColor("_Color3", new Color(.42f, .38f, .28f));
            }
            if (material.HasProperty("_UseTextures")) material.SetFloat("_UseTextures", 0f);
            if (material.HasProperty("_UseSplatMap")) material.SetFloat("_UseSplatMap", 0f);
        }

        private static void EnsureScenePresentation()
        {
            Camera[] cameras = Object.FindObjectsOfType<Camera>(true);
            if (cameras.Length == 0)
            {
                GameObject cameraObject = new GameObject("Visual Effects Camera");
                cameraObject.tag = "MainCamera";
                cameraObject.transform.position = new Vector3(0f, 2f, -10f);
                cameraObject.transform.rotation = Quaternion.LookRotation(Vector3.forward);
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.Skybox;
                cameraObject.AddComponent<UniversalAdditionalCameraData>();
            }

            Light[] lights = Object.FindObjectsOfType<Light>(true);
            if (lights.Length == 0)
            {
                GameObject sunObject = new GameObject("Visual Effects Sun");
                Light sun = sunObject.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.intensity = 1.05f;
                sun.shadows = LightShadows.Soft;
                sunObject.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
                RenderSettings.sun = sun;
            }
            if (RenderSettings.sun == null && lights.Length > 0) RenderSettings.sun = lights[0];
        }

        private static void EnsureSceneServices(Material atmosphere)
        {
            WindController wind = Object.FindObjectOfType<WindController>();
            if (wind == null)
            {
                GameObject root = new GameObject("Visual Effects");
                wind = root.AddComponent<WindController>();
            }
            wind.Apply();

            if (atmosphere != null)
            {
                Material current = RenderSettings.skybox;
                bool generatedSky = current == null || current.name.StartsWith("M_Skybox") ||
                    (current.shader != null && current.shader.name == "Skybox/Procedural");
                if (generatedSky) RenderSettings.skybox = atmosphere;
                TimeOfDayWeatherController weather = Object.FindObjectOfType<TimeOfDayWeatherController>();
                if (weather == null && generatedSky)
                {
                    GameObject weatherObject = new GameObject("Time Of Day & Weather");
                    weather = weatherObject.AddComponent<TimeOfDayWeatherController>();
                }
                if (weather != null && generatedSky)
                {
                    SerializedObject serializedWeather = new SerializedObject(weather);
                    SetObject(serializedWeather, "skyboxMaterial", atmosphere);
                    SetObject(serializedWeather, "sun", RenderSettings.sun);
                    serializedWeather.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        private static void EnsurePostProcessing()
        {
            VolumeProfile profile = VelocityRushProjectBootstrapper.CreateMobilePolishProfile();
            Volume volume = null;
            Volume[] volumes = Object.FindObjectsOfType<Volume>(true);
            for (int i = 0; i < volumes.Length; i++)
                if (volumes[i].isGlobal) { volume = volumes[i]; break; }
            if (volume == null)
            {
                GameObject volumeObject = new GameObject("Visual Effects Volume");
                volume = volumeObject.AddComponent<Volume>();
                volume.isGlobal = true;
            }
            if (volume.sharedProfile == null)
            {
                volume.sharedProfile = profile;
            }
            else
            {
                if (!volume.sharedProfile.TryGet(out MotionBlur motionBlur)) motionBlur = volume.sharedProfile.Add<MotionBlur>(true);
                motionBlur.active = true;
                motionBlur.intensity.Override(.08f);
                motionBlur.clamp.Override(.03f);
                EditorUtility.SetDirty(volume.sharedProfile);
            }

            Camera[] cameras = Object.FindObjectsOfType<Camera>(true);
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera camera = cameras[i];
                if (camera.orthographic || camera.name.IndexOf("Minimap", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
            }
        }

        private static void EnsureSplatSurfaces(Material terrainSplat, Material roadSplat)
        {
            Renderer[] renderers = Object.FindObjectsOfType<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (!IsGeneratedSurface(renderer) || renderer.sharedMaterial == null) continue;
                Material oldMaterial = renderer.sharedMaterial;
                Color color = oldMaterial.HasProperty("_BaseColor") ? oldMaterial.GetColor("_BaseColor") :
                    oldMaterial.HasProperty("_Color") ? oldMaterial.GetColor("_Color") : Color.white;
                Texture baseMap = oldMaterial.HasProperty("_BaseMap") ? oldMaterial.GetTexture("_BaseMap") :
                    oldMaterial.HasProperty("_MainTex") ? oldMaterial.GetTexture("_MainTex") : null;
                bool road = renderer.gameObject.name.ToLowerInvariant().Contains("road") ||
                    renderer.gameObject.name.ToLowerInvariant().Contains("ramp") || renderer.gameObject.name.ToLowerInvariant().Contains("landing");
                Material splat = road ? roadSplat : terrainSplat;
                if (splat == null) continue;
                renderer.sharedMaterial = splat;
                SplatMappingController controller = renderer.GetComponent<SplatMappingController>();
                if (controller == null) controller = renderer.gameObject.AddComponent<SplatMappingController>();
                SerializedObject serialized = new SerializedObject(controller);
                SetObject(serialized, "targetRenderer", renderer);
                SetColor(serialized, "color0", color);
                SetColor(serialized, "color1", color * .65f);
                SetColor(serialized, "color2", color * 1.15f);
                SetColor(serialized, "color3", color * .85f);
                SerializedProperty layers = serialized.FindProperty("layerTextures");
                if (layers != null)
                {
                    layers.arraySize = 4;
                    for (int layer = 0; layer < 4; layer++)
                        layers.GetArrayElementAtIndex(layer).objectReferenceValue = layer == 0 ? baseMap : null;
                }
                SetBool(serialized, "useTextures", baseMap != null);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                controller.Apply();
            }
        }

        private static void EnsureOpenWorldMaterials(Material terrainSplat, Material roadSplat)
        {
            OpenWorldManager manager = Object.FindObjectOfType<OpenWorldManager>();
            if (manager == null) return;
            SerializedObject serialized = new SerializedObject(manager);
            SetObject(serialized, "groundMaterial", terrainSplat);
            SetObject(serialized, "roadMaterial", roadSplat);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static bool IsGeneratedSurface(Renderer renderer)
        {
            if (renderer == null || IsUnderRepoCity(renderer.transform)) return false;
            string objectName = renderer.gameObject.name.ToLowerInvariant();
            bool surfaceName = objectName.Contains("ground") || objectName.Contains("terrain") || objectName.Contains("floor") ||
                objectName.Contains("road") || objectName.Contains("ramp") || objectName.Contains("landing");
            if (!surfaceName) return false;
            Material material = renderer.sharedMaterial;
            return material != null && material.renderQueue < (int)RenderQueue.AlphaTest &&
                (material.shader == null || material.shader.name == "Universal Render Pipeline/Lit" || material.shader.name == "Standard");
        }

        private static bool IsUnderRepoCity(Transform candidate)
        {
            for (Transform current = candidate; current != null; current = current.parent)
                if (current.name.Contains("RepoCity") || current.name.StartsWith("City_")) return true;
            return false;
        }

        private static void EnsureWindFoliage(Material windMaterial)
        {
            if (windMaterial == null) return;
            Renderer[] renderers = Object.FindObjectsOfType<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || renderer.sharedMaterials.Length != 1 || !IsFoliage(renderer.transform)) continue;
                if (renderer.GetComponentInParent<CarController>() != null) continue;
                Material oldMaterial = renderer.sharedMaterial;
                if (oldMaterial == null || oldMaterial.shader == windMaterial.shader) continue;
                if (oldMaterial.shader == null || (oldMaterial.shader.name != "Universal Render Pipeline/Lit" && oldMaterial.shader.name != "Standard")) continue;
                Texture baseMap = oldMaterial.HasProperty("_BaseMap") ? oldMaterial.GetTexture("_BaseMap") :
                    oldMaterial.HasProperty("_MainTex") ? oldMaterial.GetTexture("_MainTex") : null;
                if (baseMap == null) continue;
                Color baseColor = oldMaterial.HasProperty("_BaseColor") ? oldMaterial.GetColor("_BaseColor") :
                    oldMaterial.HasProperty("_Color") ? oldMaterial.GetColor("_Color") : Color.white;
                float cutoff = oldMaterial.HasProperty("_Cutoff") ? oldMaterial.GetFloat("_Cutoff") : .35f;
                renderer.sharedMaterial = windMaterial;
                WindFoliageController controller = renderer.GetComponent<WindFoliageController>();
                if (controller == null) controller = renderer.gameObject.AddComponent<WindFoliageController>();
                SerializedObject serialized = new SerializedObject(controller);
                SetObject(serialized, "targetRenderer", renderer);
                SetObject(serialized, "baseMap", baseMap);
                SetColor(serialized, "baseColor", baseColor);
                SetFloat(serialized, "cutoff", cutoff);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                controller.Apply();
            }
        }

        private static bool IsFoliage(Transform candidate)
        {
            for (Transform current = candidate; current != null; current = current.parent)
            {
                string name = current.name.ToLowerInvariant();
                if (name.Contains("tree") || name.Contains("plant") || name.Contains("vegetation") ||
                    name.Contains("grass") || name.Contains("bush") || name.Contains("foliage") || name.Contains("leaf")) return true;
            }
            return false;
        }

        private static void EnsurePoissonRegions()
        {
            GameObject prefab = FindScatterPrefab();
            PoissonScatter[] existing = Object.FindObjectsOfType<PoissonScatter>(true);
            if (existing.Length > 0)
            {
                for (int i = 0; i < existing.Length; i++)
                {
                    if (existing[i].Prefab != null) continue;
                    SerializedObject serialized = new SerializedObject(existing[i]);
                    SetObject(serialized, "prefab", prefab);
                    SetBool(serialized, "generateOnStart", prefab != null);
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                return;
            }
            if (prefab == null || !HasScatterSurface()) return;

            GameObject region = new GameObject("Poisson Scatter Region");
            region.transform.position = new Vector3(0f, 0f, 35f);
            PoissonScatter scatter = region.AddComponent<PoissonScatter>();
            SerializedObject serializedRegion = new SerializedObject(scatter);
            SetObject(serializedRegion, "prefab", prefab);
            SetInt(serializedRegion, "maxPoints", 48);
            SetVector(serializedRegion, "size", new Vector2(60f, 60f));
            SetFloat(serializedRegion, "minDistance", 4f);
            serializedRegion.ApplyModifiedPropertiesWithoutUndo();
            Undo.RegisterCreatedObjectUndo(region, "Add Poisson Scatter Region");
        }

        private static GameObject FindScatterPrefab()
        {
            List<string> folders = new List<string>();
            string[] candidates = { "Assets/Prefabs/Environment", "Assets/Resources/Props", "Assets/Resources/Environment" };
            for (int i = 0; i < candidates.Length; i++)
                if (AssetDatabase.IsValidFolder(candidates[i])) folders.Add(candidates[i]);
            if (folders.Count == 0) return null;

            string[] guids = AssetDatabase.FindAssets("t:Prefab", folders.ToArray());
            GameObject fallback = null;
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]).Replace('\\', '/');
                string name = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (name.Contains("water") || name.Contains("scattergenerated")) continue;
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null || prefab.GetComponentInChildren<CarController>(true) != null) continue;
                if (prefab.GetComponentsInChildren<Renderer>(true).Length == 0) continue;
                if (fallback == null) fallback = prefab;
                if (name.Contains("tree") || name.Contains("plant") || name.Contains("vegetation") ||
                    name.Contains("grass") || name.Contains("bush") || name.Contains("rock") ||
                    name.Contains("prop") || name.Contains("container") || name.Contains("barrier")) return prefab;
            }
            return fallback;
        }

        private static bool HasScatterSurface()
        {
            Renderer[] renderers = Object.FindObjectsOfType<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                string name = renderers[i].gameObject.name.ToLowerInvariant();
                if (name.Contains("ground") || name.Contains("terrain") || name.Contains("floor") || name.Contains("road")) return true;
            }
            return false;
        }

        private static void EnsureUrpLitMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;
            Renderer[] renderers = Object.FindObjectsOfType<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Material[] materials = renderers[i].sharedMaterials;
                for (int j = 0; j < materials.Length; j++)
                {
                    Material material = materials[j];
                    if (material == null || material.shader == null) continue;
                    if (material.shader.name != "Standard" && material.shader.name != "Legacy Shaders/Bumped Diffuse") continue;
                    if (material.renderQueue >= (int)RenderQueue.Transparency) continue;
                    Color color = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") :
                        material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
                    Texture baseMap = material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap") :
                        material.HasProperty("_MainTex") ? material.GetTexture("_MainTex") : null;
                    float smoothness = material.HasProperty("_Smoothness") ? material.GetFloat("_Smoothness") :
                        material.HasProperty("_Glossiness") ? material.GetFloat("_Glossiness") : .5f;
                    float metallic = material.HasProperty("_Metallic") ? material.GetFloat("_Metallic") : 0f;
                    bool alphaClip = material.renderQueue >= (int)RenderQueue.AlphaTest;
                    float cutoff = material.HasProperty("_Cutoff") ? material.GetFloat("_Cutoff") : .5f;
                    material.shader = urpLit;
                    if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
                    if (material.HasProperty("_BaseMap") && baseMap != null) material.SetTexture("_BaseMap", baseMap);
                    if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
                    if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
                    if (alphaClip && material.HasProperty("_AlphaClip")) material.SetFloat("_AlphaClip", 1f);
                    if (alphaClip && material.HasProperty("_Cutoff")) material.SetFloat("_Cutoff", cutoff);
                    if (material.HasProperty("_SpecularHighlights")) material.SetFloat("_SpecularHighlights", 1f);
                    if (material.HasProperty("_EnvironmentReflections")) material.SetFloat("_EnvironmentReflections", 1f);
                    EditorUtility.SetDirty(material);
                }
            }
        }

        private static void EnsureCarIkOnPrefabs()
        {
            List<string> folders = new List<string>();
            if (AssetDatabase.IsValidFolder("Assets/Prefabs/Cars")) folders.Add("Assets/Prefabs/Cars");
            if (AssetDatabase.IsValidFolder("Assets/Resources/Models/Cars")) folders.Add("Assets/Resources/Models/Cars");
            if (folders.Count == 0) return;
            string[] guids = AssetDatabase.FindAssets("t:Prefab", folders.ToArray());
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!ConfiguredCarPrefabs.Add(path)) continue;
                GameObject contents = PrefabUtility.LoadPrefabContents(path);
                if (contents == null) continue;
                bool changed = false;
                if (contents.GetComponent<CarController>() != null && contents.GetComponent<CarWheelIkController>() == null)
                {
                    contents.AddComponent<CarWheelIkController>();
                    changed = true;
                }
                if (changed) PrefabUtility.SaveAsPrefabAsset(contents, path);
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void EnsureWaterPrefab()
        {
            string path = EnvironmentFolder + "/PF_WaterSurface.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;
            Material water = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/M_Water.mat");
            if (water == null) return;
            GameObject root = GameObject.CreatePrimitive(PrimitiveType.Plane);
            root.name = "WaterSurface";
            Object.DestroyImmediate(root.GetComponent<Collider>());
            root.transform.localScale = new Vector3(9f, 1f, 2.4f);
            root.GetComponent<Renderer>().sharedMaterial = water;
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }

        private static void EnsureSceneWater(string scenePath)
        {
            string path = string.IsNullOrEmpty(scenePath) ? SceneManager.GetActiveScene().path : scenePath;
            string sceneName = Path.GetFileNameWithoutExtension(path);
            if (sceneName != "HarborRun" && sceneName != "CoastCircuit") return;
            if (GameObject.Find("WaterSurface") != null) return;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnvironmentFolder + "/PF_WaterSurface.prefab");
            if (prefab == null) return;
            GameObject water = Object.Instantiate(prefab, new Vector3(0f, -.25f, 100f), Quaternion.identity);
            water.name = "WaterSurface";
        }

        private static void SetInt(SerializedObject serialized, string propertyName, int value)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property != null) property.intValue = value;
        }

        private static void SetFloat(SerializedObject serialized, string propertyName, float value)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property != null) property.floatValue = value;
        }

        private static void SetVector(SerializedObject serialized, string propertyName, Vector2 value)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property != null) property.vector2Value = value;
        }

        private static void SetObject(SerializedObject serialized, string propertyName, Object value)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property != null) property.objectReferenceValue = value;
        }

        private static void SetBool(SerializedObject serialized, string propertyName, bool value)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property != null) property.boolValue = value;
        }

        private static void SetColor(SerializedObject serialized, string propertyName, Color value)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property != null) property.colorValue = value;
        }
    }
}
#endif
