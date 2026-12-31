#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using VelocityRush.Cars;
using VelocityRush.Data;
using VelocityRush.Polish;

namespace VelocityRush.EditorTools
{
    /// <summary>
    /// Imports the repository's actual third-party art and creates model-based gameplay content.
    /// Run this on a machine with Unity and the direct-Git binary model collection.
    /// </summary>
    public static class VelocityRushRepoModelBootstrap
    {
        private const string ThirdPartyRoot = "Assets/ThirdParty";
        private const string VinishRoot = ThirdPartyRoot + "/Vinish";
        private const string CarSource = VinishRoot + "/Cars";
        private const string CitySource = VinishRoot + "/Cities";
        private const string CarOutput = "Assets/Resources/Models/Cars";
        private const string CityOutput = "Assets/Resources/Models/Cities";
        private const string OpenWorldData = "Assets/Resources/Data/OpenWorld";
        private const float CityWorldSize = 360f;

        private sealed class ModelEntry
        {
            public string Id;
            public GameObject Prefab;
            public ModelEntry(string id, GameObject prefab) { Id = id; Prefab = prefab; }
        }

        [MenuItem("Velocity Rush/Import Repo Models & Create Game", priority = 2)]
        public static void ImportRepoModelsAndCreateGame()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("Exit Play Mode before importing Velocity Rush repo models.");
                return;
            }
            if (!HasRequiredRepoModels())
            {
                Debug.LogError("Velocity Rush needs binary car GLBs and all three full-city GLBs " +
                    "(midtown-manhattan, downtown-los-angeles, brickell-miami) under Assets/ThirdParty/Vinish. " +
                    "Restore actual binary models under Assets/ThirdParty first; pointer or invalid files are not models. No prototype substitute was generated.");
                return;
            }

            // Create the existing race/menu systems first, then replace their car prefabs with repo art.
            VelocityRushProjectBootstrapper.CreatePrototypeContent();
            EnsureFolder(CarOutput);
            EnsureFolder(CityOutput);
            EnsureFolder(OpenWorldData);

            ImportAllSupportedModels();
            List<ModelEntry> cars = ImportCarModels();
            List<ModelEntry> cities = ImportCityModels();
            UpdateCarDefinitions(cars);
            OpenWorldDefinition[] definitions = CreateCityDefinitions(cities);
            VelocityRushProjectBootstrapper.CreateOpenWorldScene(definitions);
            AddOpenWorldToBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string message = "Repo models imported: " + cars.Count + " car prefabs, " + cities.Count + " city prefabs. " +
                "Open Assets/Scenes/MainMenu.unity and use OPEN WORLD. Verify model orientation, collisions and a Play Mode drive before building.";
            Debug.Log(message);
            if (!Application.isBatchMode) EditorUtility.DisplayDialog("Velocity Rush repo models", message, "OK");
        }

        /// <summary>True when the binary core car and three full-city models are available.</summary>
        public static bool HasRequiredRepoModels()
        {
            return HasBinaryModel(CarSource) &&
                HasBinaryModel(CitySource, "midtown-manhattan.glb") &&
                HasBinaryModel(CitySource, "downtown-los-angeles.glb") &&
                HasBinaryModel(CitySource, "brickell-miami.glb");
        }

        private static bool HasBinaryModel(string folder)
        {
            if (!Directory.Exists(folder)) return false;
            foreach (string file in Directory.GetFiles(folder, "*.glb", SearchOption.AllDirectories))
                if (IsBinaryGlb(file)) return true;
            return false;
        }

        private static bool HasBinaryModel(string folder, string fileName)
        {
            if (!Directory.Exists(folder)) return false;
            foreach (string file in Directory.GetFiles(folder, "*.glb", SearchOption.AllDirectories))
                if (string.Equals(Path.GetFileName(file), fileName, StringComparison.OrdinalIgnoreCase) && IsBinaryGlb(file)) return true;
            return false;
        }

        private static void ImportAllSupportedModels()
        {
            if (!Directory.Exists(ThirdPartyRoot)) return;
            string[] files = Directory.GetFiles(ThirdPartyRoot, "*.*", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            foreach (string file in files)
            {
                string extension = Path.GetExtension(file).ToLowerInvariant();
                bool supported = (extension == ".glb" && IsBinaryGlb(file)) || (extension == ".fbx" && IsBinaryFbx(file));
                if (!supported)
                {
                    if (extension == ".glb" || extension == ".fbx")
                        Debug.LogWarning("Skipped non-binary or invalid model: " + file);
                    continue;
                }
                string assetPath = ToAssetPath(file);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            }
        }

        private static List<ModelEntry> ImportCarModels() => ImportModels(CarSource, CarOutput, true);
        private static List<ModelEntry> ImportCityModels() => ImportModels(CitySource, CityOutput, false);

        private static List<ModelEntry> ImportModels(string sourceFolder, string outputFolder, bool car)
        {
            List<ModelEntry> result = new List<ModelEntry>();
            if (!Directory.Exists(sourceFolder)) return result;
            string[] files = Directory.GetFiles(sourceFolder, "*.glb", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            foreach (string file in files)
            {
                if (!IsBinaryGlb(file))
                {
                    Debug.LogWarning("Skipped non-binary or invalid model: " + file);
                    continue;
                }
                string assetPath = ToAssetPath(file);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (source == null)
                {
                    Debug.LogWarning("Unity did not import a GameObject from " + assetPath);
                    continue;
                }
                string id = Path.GetFileNameWithoutExtension(file);
                string prefabPath = outputFolder + "/" + SafeName(id) + ".prefab";
                GameObject prefab = car ? CreateCarPrefab(source, id, prefabPath) : CreateCityPrefab(source, id, prefabPath);
                if (prefab != null) result.Add(new ModelEntry(id, prefab));
            }
            return result;
        }

        private static GameObject CreateCarPrefab(GameObject source, string id, string prefabPath)
        {
            GameObject root = new GameObject("Car_" + id);
            root.transform.localScale = Vector3.one;
            Rigidbody body = root.AddComponent<Rigidbody>();
            body.mass = 1200f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            BoxCollider bodyCollider = root.AddComponent<BoxCollider>();
            CarController controller = root.AddComponent<CarController>();
            root.AddComponent<CarWheelIkController>();

            GameObject visual = UnityEngine.Object.Instantiate(source);
            visual.name = "BodyVisual";
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;
            RemoveColliders(visual);
            Bounds bounds = CalculateBounds(visual.transform);
            float largestHorizontal = Mathf.Max(bounds.size.x, bounds.size.z);
            if (largestHorizontal < .01f)
            {
                Debug.LogWarning("Car model has no measurable renderer bounds: " + id);
                UnityEngine.Object.DestroyImmediate(root);
                return null;
            }
            visual.transform.localScale = Vector3.one * (4.2f / largestHorizontal);
            bounds = CalculateBounds(visual.transform);
            visual.transform.localPosition = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
            bounds = CalculateBounds(visual.transform);
            bodyCollider.center = new Vector3(0f, Mathf.Max(.35f, bounds.size.y * .5f), 0f);
            bodyCollider.size = new Vector3(Mathf.Max(1.4f, bounds.size.x), Mathf.Max(.5f, bounds.size.y), Mathf.Max(2.5f, bounds.size.z));

            float wheelX = Mathf.Max(.65f, bounds.size.x * .34f);
            float wheelZ = Mathf.Max(1.1f, bounds.size.z * .30f);
            CreateWheel(root.transform, "Wheel_FL", new Vector3(-wheelX, .36f, wheelZ));
            CreateWheel(root.transform, "Wheel_FR", new Vector3(wheelX, .36f, wheelZ));
            CreateWheel(root.transform, "Wheel_RL", new Vector3(-wheelX, .36f, -wheelZ));
            CreateWheel(root.transform, "Wheel_RR", new Vector3(wheelX, .36f, -wheelZ));

            SerializedObject serializedController = new SerializedObject(controller);
            SerializedProperty preserveMaterials = serializedController.FindProperty("preserveMaterialColors");
            if (preserveMaterials != null)
            {
                preserveMaterials.boolValue = true;
                serializedController.ApplyModifiedPropertiesWithoutUndo();
            }
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject CreateCityPrefab(GameObject source, string id, string prefabPath)
        {
            bool fullCity = id == "midtown-manhattan" || id == "downtown-los-angeles" || id == "brickell-miami";
            GameObject root = new GameObject("City_" + id);
            GameObject visual = UnityEngine.Object.Instantiate(source);
            visual.name = "RepoCityVisual";
            visual.transform.SetParent(root.transform, false);
            if (fullCity)
            {
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;
            }

            Bounds bounds = CalculateBounds(visual.transform);
            float largestHorizontal = Mathf.Max(bounds.size.x, bounds.size.z);
            if (largestHorizontal < .01f)
            {
                Debug.LogWarning("City model has no measurable renderer bounds: " + id);
                UnityEngine.Object.DestroyImmediate(root);
                return null;
            }
            // Full scenes get a common playable size. Separate pieces retain their authored
            // transform and scale so their relative placement can be authored later.
            if (fullCity)
            {
                visual.transform.localScale = Vector3.one * (CityWorldSize / largestHorizontal);
                bounds = CalculateBounds(visual.transform);
                visual.transform.localPosition = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
            }
            AddApproximateCityColliders(visual);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        private static void CreateWheel(Transform parent, string name, Vector3 position)
        {
            GameObject wheelRoot = new GameObject(name);
            wheelRoot.transform.SetParent(parent, false);
            wheelRoot.transform.localPosition = position;
            WheelCollider wheel = wheelRoot.AddComponent<WheelCollider>();
            wheel.radius = .34f;
            wheel.mass = 20f;
            wheel.suspensionDistance = .18f;
            JointSpring spring = wheel.suspensionSpring;
            spring.spring = 36000f;
            spring.damper = 4500f;
            wheel.suspensionSpring = spring;

            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            visual.name = "Visual";
            visual.transform.SetParent(wheelRoot.transform, false);
            visual.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            visual.transform.localScale = new Vector3(.68f, .18f, .68f);
            UnityEngine.Object.DestroyImmediate(visual.GetComponent<Collider>());
        }

        private static Bounds CalculateBounds(Transform root)
        {
            Bounds bounds = new Bounds(root.position, Vector3.zero);
            bool initialized = false;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!initialized) { bounds = renderer.bounds; initialized = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            return initialized ? bounds : new Bounds(root.position, Vector3.zero);
        }

        private static void RemoveColliders(GameObject root)
        {
            foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(collider);
        }

        private static void AddApproximateCityColliders(GameObject root)
        {
            // A box around a ground/street mesh is a solid volume, not a road surface.
            // Their colliders are replaced by the gameplay ground/road colliders at runtime.
            // Remove any imported ground/road colliders too, including colliders on a parent.
            foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
                if (IsGroundOrRoad(collider.transform, root.transform))
                    UnityEngine.Object.DestroyImmediate(collider);

            HashSet<GameObject> processed = new HashSet<GameObject>();
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || processed.Contains(filter.gameObject) ||
                    IsGroundOrRoad(filter.transform, root.transform)) continue;
                processed.Add(filter.gameObject);
                if (filter.gameObject.GetComponent<Collider>() != null) continue;
                BoxCollider collider = filter.gameObject.AddComponent<BoxCollider>();
                collider.center = filter.sharedMesh.bounds.center;
                collider.size = filter.sharedMesh.bounds.size;
            }
        }

        private static bool IsGroundOrRoad(Transform candidate, Transform root)
        {
            for (Transform current = candidate; current != null; current = current.parent)
            {
                string name = current.name;
                if (name.StartsWith("Ground", System.StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("Street", System.StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("Road", System.StringComparison.OrdinalIgnoreCase))
                    return true;
                if (current == root) break;
            }
            return false;
        }

        private static void UpdateCarDefinitions(List<ModelEntry> models)
        {
            if (models.Count == 0)
            {
                Debug.LogWarning("No binary car models were imported; existing car definitions were not replaced.");
                return;
            }
            string folder = "Assets/Resources/Data/Cars";
            string[] paths = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.asset") : new string[0];
            Array.Sort(paths, StringComparer.OrdinalIgnoreCase);
            List<CarDefinition> definitions = new List<CarDefinition>();
            foreach (string path in paths)
            {
                CarDefinition definition = AssetDatabase.LoadAssetAtPath<CarDefinition>(ToAssetPath(path));
                if (definition != null) definitions.Add(definition);
            }

            // Preserve the original six save keys and assign the corresponding imported prefab.
            int count = Mathf.Min(definitions.Count, models.Count);
            for (int i = 0; i < count; i++)
            {
                definitions[i].prefab = models[i].Prefab;
                definitions[i].bodyColor = Color.white;
                definitions[i].description = "Repo model: " + models[i].Id + ". Verify orientation and wheel placement in Play Mode.";
                EditorUtility.SetDirty(definitions[i]);
            }
            if (definitions.Count > models.Count)
                Debug.LogWarning("Only " + models.Count + " car models were available for " + definitions.Count +
                    " existing definitions. Remaining definitions retain their existing prefab; acquire the missing models before calling the garage model-complete.");

            // Keep every imported car available in the garage without reusing a save key.
            for (int i = 0; i < models.Count; i++)
            {
                string id = "vinish_" + models[i].Id;
                CarDefinition existing = definitions.Find(car => car != null && car.id == id);
                if (existing == null)
                {
                    existing = ScriptableObject.CreateInstance<CarDefinition>();
                    existing.id = id;
                    existing.displayName = FriendlyName(models[i].Id);
                    existing.prefab = models[i].Prefab;
                    existing.bodyColor = Color.white;
                    existing.unlockedByDefault = false;
                    existing.unlockCost = 1000;
                    existing.description = "Repo model: " + models[i].Id + ". Verify orientation and wheel placement in Play Mode.";
                    string path = folder + "/Car_" + SafeName(id) + ".asset";
                    AssetDatabase.CreateAsset(existing, path);
                    definitions.Add(existing);
                }
                else existing.prefab = models[i].Prefab;
                EditorUtility.SetDirty(existing);
            }
        }

        private static OpenWorldDefinition[] CreateCityDefinitions(List<ModelEntry> models)
        {
            string[] ids = { "manhattan", "los-angeles", "miami" };
            string[] names = { "Manhattan", "Los Angeles", "Miami" };
            string[] preferredModels = { "midtown-manhattan", "downtown-los-angeles", "brickell-miami" };
            OpenWorldDefinition[] result = new OpenWorldDefinition[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                ModelEntry selected = FindModel(models, preferredModels[i]);
                if (selected == null) Debug.LogWarning("No imported full-city model '" + preferredModels[i] + "' for " + names[i] +
                    ". No other city or primitive was substituted; its definition will show a missing-model warning.");

                string path = OpenWorldData + "/OpenWorld_" + ids[i] + ".asset";
                OpenWorldDefinition definition = AssetDatabase.LoadAssetAtPath<OpenWorldDefinition>(path);
                if (definition == null)
                {
                    definition = ScriptableObject.CreateInstance<OpenWorldDefinition>();
                    AssetDatabase.CreateAsset(definition, path);
                }
                definition.id = ids[i];
                definition.displayName = names[i];
                definition.cityModel = selected == null ? null : selected.Prefab;
                definition.worldSize = CityWorldSize;
                definition.roadWidth = 14f;
                definition.spawnPosition = new Vector3(0f, 1f, -CityWorldSize * .3f);
                definition.spawnEuler = new Vector3(0f, 90f, 0f);
                definition.addCityColliders = true;
                definition.raceWaypoints = CreateRacePositions(CityWorldSize);
                definition.missionPositions = CreateMissionPositions(CityWorldSize);
                definition.raceLaps = 1;
                definition.missionCheckpointCount = 5;
                EditorUtility.SetDirty(definition);
                result[i] = definition;
            }
            return result;
        }

        private static ModelEntry FindModel(List<ModelEntry> models, string id)
        {
            foreach (ModelEntry model in models)
                if (string.Equals(model.Id, id, StringComparison.OrdinalIgnoreCase)) return model;
            return null;
        }

        private static Vector3[] CreateRacePositions(float size)
        {
            float radius = size * .3f;
            return new[]
            {
                new Vector3(0f, .3f, -radius), new Vector3(radius, .3f, -radius),
                new Vector3(radius, .3f, 0f), new Vector3(radius, .3f, radius),
                new Vector3(0f, .3f, radius), new Vector3(-radius, .3f, radius),
                new Vector3(-radius, .3f, 0f), new Vector3(-radius, .3f, -radius)
            };
        }

        private static Vector3[] CreateMissionPositions(float size)
        {
            Vector3[] route = CreateRacePositions(size);
            return new[] { route[1], route[2], route[3], route[4], route[5] };
        }

        private static void AddOpenWorldToBuildSettings()
        {
            const string path = "Assets/Scenes/OpenWorld.unity";
            if (!File.Exists(path))
            {
                Debug.LogWarning("OpenWorld scene was not created; build settings were not changed for it.");
                return;
            }
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool found = false;
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path != path) continue;
                EditorBuildSettingsScene scene = scenes[i];
                scene.enabled = true;
                scenes[i] = scene;
                found = true;
            }
            if (!found) scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static bool IsBinaryGlb(string path)
        {
            try
            {
                using (FileStream stream = File.OpenRead(path))
                {
                    byte[] header = new byte[12];
                    int read = stream.Read(header, 0, header.Length);
                    return read == header.Length && header[0] == (byte)'g' && header[1] == (byte)'l' &&
                        header[2] == (byte)'T' && header[3] == (byte)'F' && BitConverter.ToInt32(header, 4) == 2;
                }
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private static bool IsBinaryFbx(string path)
        {
            try
            {
                using (FileStream stream = File.OpenRead(path))
                {
                    byte[] header = new byte[23];
                    int read = stream.Read(header, 0, header.Length);
                    byte[] magic = System.Text.Encoding.ASCII.GetBytes("Kaydara FBX Binary");
                    for (int i = 0; i < magic.Length; i++) if (header[i] != magic[i]) return false;
                    return read == header.Length;
                }
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private static string ToAssetPath(string path) => path.Replace('\\', '/');
        private static string SafeName(string value)
        {
            foreach (char invalid in Path.GetInvalidFileNameChars()) value = value.Replace(invalid, '_');
            return value.Replace(' ', '_');
        }
        private static string FriendlyName(string value) => value.Replace('-', ' ').Replace('_', ' ');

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
    }
}
#endif
