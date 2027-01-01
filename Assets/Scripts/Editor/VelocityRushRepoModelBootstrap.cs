#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using VelocityRush.Cars;
using VelocityRush.Data;
using VelocityRush.OpenWorld;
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
        private const string CityCollisionOutput = CityOutput + "/Colliders";
        private const string OpenWorldData = "Assets/Resources/Data/OpenWorld";
        private const float CityWorldSize = 360f;
        private const float WheelSuspensionDistance = .18f;
        private const float MinimumChassisClearance = .12f;
        private static readonly string[] RequiredCityModelIds =
            { "midtown-manhattan", "downtown-los-angeles", "brickell-miami" };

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

            ImportRequiredSourceModels();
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

        private static void ImportRequiredSourceModels()
        {
            if (!Directory.Exists(ThirdPartyRoot)) return;
            string carRoot = ToAssetPath(CarSource) + "/";
            string cityRoot = ToAssetPath(CitySource) + "/";
            string[] files = Directory.GetFiles(ThirdPartyRoot, "*.*", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            foreach (string file in files)
            {
                string assetPath = ToAssetPath(file);
                bool isCarSource = assetPath.StartsWith(carRoot, StringComparison.OrdinalIgnoreCase);
                bool isRequiredCitySource = assetPath.StartsWith(cityRoot, StringComparison.OrdinalIgnoreCase) &&
                    IsRequiredCityModel(file);
                // The repository also contains mining, parts and deferred character assets that
                // this game does not consume. Importing those unrelated payloads can fail the
                // editor import and consume substantial memory before the required cities load.
                if (!isCarSource && !isRequiredCitySource) continue;

                string extension = Path.GetExtension(file).ToLowerInvariant();
                bool supported = (extension == ".glb" && IsBinaryGlb(file)) || (extension == ".fbx" && IsBinaryFbx(file));
                if (!supported)
                {
                    if (extension == ".glb" || extension == ".fbx")
                        Debug.LogWarning("Skipped non-binary or invalid model: " + file);
                    continue;
                }
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            }
        }

        private static bool IsRequiredCityModel(string path)
        {
            string id = Path.GetFileNameWithoutExtension(path);
            return Array.Exists(RequiredCityModelIds,
                candidate => string.Equals(candidate, id, StringComparison.OrdinalIgnoreCase));
        }

        private static List<ModelEntry> ImportCarModels() => ImportModels(CarSource, CarOutput, true);
        private static List<ModelEntry> ImportCityModels() =>
            ImportModels(CitySource, CityOutput, false, RequiredCityModelIds);

        private static List<ModelEntry> ImportModels(string sourceFolder, string outputFolder, bool car,
            string[] onlyIds = null)
        {
            List<ModelEntry> result = new List<ModelEntry>();
            if (!Directory.Exists(sourceFolder)) return result;
            string[] files = Directory.GetFiles(sourceFolder, "*.glb", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            foreach (string file in files)
            {
                string id = Path.GetFileNameWithoutExtension(file);
                if (onlyIds != null && !Array.Exists(onlyIds,
                    candidate => string.Equals(candidate, id, StringComparison.OrdinalIgnoreCase))) continue;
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

            // Vinish cars already contain four hubs and tyre meshes. Keep those meshes and use
            // their transformed positions/radii instead of adding a second set of wheels.
            bool authoredWheels = ConfigureAuthoredWheels(visual, root.transform);
            bounds = CalculateBounds(visual.transform);
            ConfigureBodyCollider(bodyCollider, bounds);
            if (!authoredWheels) CreateFallbackWheels(root.transform, bounds);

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

        private static bool ConfigureAuthoredWheels(GameObject visual, Transform carRoot)
        {
            string[] suffixes = { "FL", "FR", "RL", "RR" };
            Transform[] tyreVisuals = new Transform[4];
            Vector3[] hubPositions = new Vector3[4];
            float[] radii = new float[4];

            // Some Vinish cars use Hub_* parents; others expose Wheel_* directly as scene roots.
            // Cache every pose before reparenting any of them.
            for (int i = 0; i < suffixes.Length; i++)
            {
                Transform hub = FindNamedTransform(visual.transform, "Hub_" + suffixes[i]);
                Transform wheel = FindNamedTransform(visual.transform, "Wheel_" + suffixes[i]);
                Transform hubForPosition = hub != null ? hub : wheel;
                Transform tyre = wheel;
                if (tyre == null && hub != null) tyre = FindWheelVisual(hub, suffixes[i]);
                if (hubForPosition == null || tyre == null) return false;
                hubPositions[i] = carRoot.InverseTransformPoint(hubForPosition.position);
                Bounds tyreBounds = CalculateBounds(tyre);
                radii[i] = Mathf.Max(tyreBounds.size.y, tyreBounds.size.z) * .5f;
                if (radii[i] < .05f) radii[i] = .34f;
                tyreVisuals[i] = tyre;
            }

            for (int i = 0; i < suffixes.Length; i++)
            {
                GameObject wheelRoot = new GameObject("Wheel_" + suffixes[i]);
                wheelRoot.transform.SetParent(carRoot, false);
                // Put the collider transform half a travel above the authored hub. Its halfway
                // suspension circle then matches the hub/tyre at the default target of .5.
                wheelRoot.transform.localPosition = hubPositions[i] + Vector3.up * (WheelSuspensionDistance * .5f);
                wheelRoot.transform.localRotation = Quaternion.identity;
                WheelCollider wheel = wheelRoot.AddComponent<WheelCollider>();
                wheel.radius = radii[i];
                wheel.mass = 20f;
                wheel.suspensionDistance = WheelSuspensionDistance;
                JointSpring spring = wheel.suspensionSpring;
                spring.spring = 36000f;
                spring.damper = 4500f;
                spring.targetPosition = .5f;
                wheel.suspensionSpring = spring;

                // Preserve the imported tyre/rim mesh and its world transform. CarController
                // subsequently follows GetWorldPose while retaining the authored rotation offset.
                tyreVisuals[i].SetParent(wheelRoot.transform, true);
                tyreVisuals[i].name = "Visual";
            }
            return true;
        }

        private static Transform FindNamedTransform(Transform root, string name)
        {
            Transform[] candidates = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < candidates.Length; i++)
                if (string.Equals(candidates[i].name, name, StringComparison.OrdinalIgnoreCase)) return candidates[i];
            return null;
        }

        private static Transform FindWheelVisual(Transform hub, string suffix)
        {
            string expectedName = "Wheel_" + suffix;
            foreach (Transform child in hub)
                if (string.Equals(child.name, expectedName, StringComparison.OrdinalIgnoreCase)) return child;
            foreach (Transform child in hub)
                if (child.GetComponentInChildren<Renderer>(true) != null) return child;
            return null;
        }

        private static void CreateFallbackWheels(Transform carRoot, Bounds bounds)
        {
            float wheelX = Mathf.Max(.65f, bounds.size.x * .34f);
            float wheelZ = Mathf.Max(1.1f, bounds.size.z * .30f);
            const float radius = .34f;
            float colliderY = radius + .02f + WheelSuspensionDistance * .5f;
            CreateWheel(carRoot, "Wheel_FL", new Vector3(-wheelX, colliderY, wheelZ), radius);
            CreateWheel(carRoot, "Wheel_FR", new Vector3(wheelX, colliderY, wheelZ), radius);
            CreateWheel(carRoot, "Wheel_RL", new Vector3(-wheelX, colliderY, -wheelZ), radius);
            CreateWheel(carRoot, "Wheel_RR", new Vector3(wheelX, colliderY, -wheelZ), radius);
        }

        private static void ConfigureBodyCollider(BoxCollider bodyCollider, Bounds bounds)
        {
            // The tyre-bottom plane belongs to the wheels, not the chassis. A full-model box
            // collider here can carry the car and leave the suspension/wheels visually floating.
            float bottom = Mathf.Max(bounds.min.y, MinimumChassisClearance);
            float top = Mathf.Max(bounds.max.y, bottom + .5f);
            bodyCollider.center = new Vector3(bounds.center.x, (bottom + top) * .5f, bounds.center.z);
            bodyCollider.size = new Vector3(Mathf.Max(1.4f, bounds.size.x), top - bottom,
                Mathf.Max(2.5f, bounds.size.z));
            bodyCollider.isTrigger = false;
        }

        private static GameObject CreateCityPrefab(GameObject source, string id, string prefabPath)
        {
            // A failed refresh must not leave an older prefab for the runtime Resources fallback
            // to load as if the new import had succeeded.
            RemoveGeneratedCityPrefab(prefabPath);
            GameObject root = new GameObject("City_" + id);
            GameObject visual = UnityEngine.Object.Instantiate(source);
            visual.name = "RepoCityVisual";
            visual.transform.SetParent(root.transform, false);

            // Preserve the imported root and child transforms exactly. The gameplay spawn and
            // route layout is authored separately and resolved against the resulting colliders;
            // recentering or scaling the art here would detach it from the authored city layout.
            Bounds bounds = CalculateBounds(visual.transform);
            float largestHorizontal = Mathf.Max(bounds.size.x, bounds.size.z);
            if (largestHorizontal < .01f)
            {
                Debug.LogWarning("City model has no measurable renderer bounds: " + id);
                UnityEngine.Object.DestroyImmediate(root);
                return null;
            }

            Vector3 expectedVisualPosition = visual.transform.localPosition;
            Quaternion expectedVisualRotation = visual.transform.localRotation;
            Vector3 expectedVisualScale = visual.transform.localScale;
            List<Mesh> collisionMeshes = new List<Mesh>();
            GameObject prefab;
            try
            {
                AddApproximateCityColliders(visual, collisionMeshes);
                // Collision meshes are native assets referenced by the prefab. Do not rely on
                // procedural prefab subassets, which can lose their references after reimport.
                SaveCollisionMeshes(id, collisionMeshes);
                prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                if (prefab == null) throw new InvalidOperationException("Unity did not save the city prefab: " + prefabPath);
                PrefabUtility.SavePrefabAsset(prefab);
                EditorUtility.SetDirty(prefab);
                AssetDatabase.SaveAssets();
                AssetDatabase.ImportAsset(prefabPath, ImportAssetOptions.ForceSynchronousImport);
                GameObject reloadedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                ValidateCityPrefab(reloadedPrefab, collisionMeshes, expectedVisualPosition,
                    expectedVisualRotation, expectedVisualScale);
                prefab = reloadedPrefab;
            }
            catch (Exception exception)
            {
                foreach (Mesh mesh in collisionMeshes)
                    if (mesh != null && !AssetDatabase.Contains(mesh)) UnityEngine.Object.DestroyImmediate(mesh);
                Debug.LogError("Velocity Rush could not create city prefab '" + id + "': " + exception.Message);
                UnityEngine.Object.DestroyImmediate(root);
                RemoveGeneratedCityPrefab(prefabPath);
                return null;
            }
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        private static void RemoveGeneratedCityPrefab(string prefabPath)
        {
            if (!File.Exists(prefabPath)) return;
            if (!AssetDatabase.DeleteAsset(prefabPath))
                throw new InvalidOperationException("Could not remove stale generated city prefab: " + prefabPath);
        }

        private static void SaveCollisionMeshes(string id, List<Mesh> collisionMeshes)
        {
            string folder = CityCollisionOutput + "/" + SafeName(id);
            EnsureFolder(folder);
            HashSet<string> paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Mesh mesh in collisionMeshes)
            {
                if (mesh == null) continue;
                string path = folder + "/" + SafeName(mesh.name) + ".asset";
                if (!paths.Add(path))
                    throw new InvalidOperationException("Duplicate city collision mesh path: " + path);
                // The old city prefab was removed before regeneration. Remove its generated
                // mesh asset too, so the new MeshCollider cannot retain a stale object reference.
                if (File.Exists(path) && !AssetDatabase.DeleteAsset(path))
                    throw new InvalidOperationException("Could not replace city collision mesh: " + path);
                AssetDatabase.CreateAsset(mesh, path);
                if (AssetDatabase.GetAssetPath(mesh) != path)
                    throw new InvalidOperationException("Could not persist city collision mesh: " + path);
            }
            AssetDatabase.SaveAssets();
        }

        private static void ValidateCityPrefab(GameObject prefab, List<Mesh> collisionMeshes,
            Vector3 expectedPosition, Quaternion expectedRotation, Vector3 expectedScale)
        {
            if (prefab == null) throw new InvalidOperationException("The saved city prefab could not be reloaded.");
            Transform visualRoot = prefab.transform.Find("RepoCityVisual");
            if (visualRoot == null) throw new InvalidOperationException("The saved city prefab lost RepoCityVisual.");
            if (Vector3.Distance(visualRoot.localPosition, expectedPosition) > .0001f ||
                Quaternion.Angle(visualRoot.localRotation, expectedRotation) > .01f ||
                Vector3.Distance(visualRoot.localScale, expectedScale) > .0001f)
                throw new InvalidOperationException("The saved city prefab changed the imported visual root transform.");
            int generatedColliders = 0;
            foreach (MeshCollider collider in prefab.GetComponentsInChildren<MeshCollider>(true))
            {
                if (!CitySurfaceUtility.IsGeneratedSurfaceCollider(collider)) continue;
                generatedColliders++;
                if (collider.sharedMesh == null || string.IsNullOrEmpty(AssetDatabase.GetAssetPath(collider.sharedMesh)))
                    throw new InvalidOperationException("A generated city collider lost its mesh reference: " + collider.name);
            }
            if (generatedColliders != collisionMeshes.Count)
                throw new InvalidOperationException("The saved city prefab has " + generatedColliders +
                    " generated colliders; expected " + collisionMeshes.Count + ".");
        }

        private static void CreateWheel(Transform parent, string name, Vector3 position, float radius)
        {
            GameObject wheelRoot = new GameObject(name);
            wheelRoot.transform.SetParent(parent, false);
            wheelRoot.transform.localPosition = position;
            WheelCollider wheel = wheelRoot.AddComponent<WheelCollider>();
            wheel.radius = radius;
            wheel.mass = 20f;
            wheel.suspensionDistance = WheelSuspensionDistance;
            JointSpring spring = wheel.suspensionSpring;
            spring.spring = 36000f;
            spring.damper = 4500f;
            spring.targetPosition = .5f;
            wheel.suspensionSpring = spring;

            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            visual.name = "Visual";
            visual.transform.SetParent(wheelRoot.transform, false);
            visual.transform.localPosition = Vector3.down * (WheelSuspensionDistance * .5f);
            visual.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            visual.transform.localScale = new Vector3(radius * 2f, .18f, radius * 2f);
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

        private static void AddApproximateCityColliders(GameObject root, List<Mesh> collisionMeshes)
        {
            // A box around a ground/road/bridge mesh is a solid volume, not a road surface. Replace
            // imported surface colliders with material-specific collision meshes and reserve boxes
            // for buildings/obstacles. Street furniture is not the asphalt surface.
            foreach (Collider existingCollider in root.GetComponentsInChildren<Collider>(true))
                if (CitySurfaceUtility.IsGroundOrRoad(existingCollider.transform, root.transform) ||
                    IsStreetFurniture(existingCollider.transform, root.transform))
                    UnityEngine.Object.DestroyImmediate(existingCollider);

            int trackLayer = LayerMask.NameToLayer("Track");
            if (trackLayer < 0)
                throw new InvalidOperationException("Velocity Rush needs a named Track layer before importing city surfaces.");
            HashSet<GameObject> processed = new HashSet<GameObject>();
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || processed.Contains(filter.gameObject)) continue;
                processed.Add(filter.gameObject);
                if (IsStreetFurniture(filter.transform, root.transform)) continue;
                if (CitySurfaceUtility.IsGroundOrRoad(filter.transform, root.transform))
                {
                    // Never put the visual renderer's whole mixed-material mesh on Track. The
                    // factory creates one collider per submesh, with water omitted.
                    foreach (Collider surfaceCollider in filter.gameObject.GetComponents<Collider>())
                        UnityEngine.Object.DestroyImmediate(surfaceCollider);
                    if (trackLayer >= 0 && filter.gameObject.layer == trackLayer)
                        filter.gameObject.layer = 0;
                    collisionMeshes.AddRange(CitySurfaceColliderFactory.Create(filter, root.transform, trackLayer));
                    continue;
                }
                if (filter.gameObject.GetComponent<Collider>() != null) continue;
                BoxCollider boxCollider = filter.gameObject.AddComponent<BoxCollider>();
                boxCollider.center = filter.sharedMesh.bounds.center;
                boxCollider.size = filter.sharedMesh.bounds.size;
            }
        }

        private static bool IsStreetFurniture(Transform candidate, Transform root)
        {
            for (Transform current = candidate; current != null; current = current.parent)
            {
                string name = current.name;
                if (name.StartsWith("Street", System.StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("Waterfront", System.StringComparison.OrdinalIgnoreCase)) return true;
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
            OpenWorldDefinition[] result = new OpenWorldDefinition[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                ModelEntry selected = FindModel(models, RequiredCityModelIds[i]);
                if (selected == null) Debug.LogWarning("No imported full-city model '" + RequiredCityModelIds[i] + "' for " + names[i] +
                    ". No other city or primitive was substituted; its definition will show a missing-model warning.");

                string path = OpenWorldData + "/OpenWorld_" + ids[i] + ".asset";
                OpenWorldDefinition definition = AssetDatabase.LoadAssetAtPath<OpenWorldDefinition>(path);
                bool isNewDefinition = definition == null;
                if (isNewDefinition)
                {
                    definition = ScriptableObject.CreateInstance<OpenWorldDefinition>();
                    AssetDatabase.CreateAsset(definition, path);
                }
                definition.id = ids[i];
                definition.displayName = names[i];
                definition.cityModel = selected == null ? null : selected.Prefab;
                if (isNewDefinition)
                {
                    definition.worldSize = CityWorldSize;
                    definition.roadWidth = 14f;
                    definition.spawnPosition = new Vector3(0f, 1f, -CityWorldSize * .3f);
                    definition.spawnEuler = new Vector3(0f, 90f, 0f);
                    definition.addCityColliders = true;
                    definition.raceLaps = 1;
                    definition.missionCheckpointCount = 5;
                }
                // Keep authored spawn/route/settings on an existing definition. Only fill missing
                // hints; OpenWorldManager resolves them against the actual imported road graph.
                float hintSize = Mathf.Max(60f, definition.worldSize);
                if (definition.raceWaypoints == null || definition.raceWaypoints.Length < 4)
                    definition.raceWaypoints = CreateRacePositions(hintSize);
                if (definition.missionPositions == null || definition.missionPositions.Length == 0)
                    definition.missionPositions = CreateMissionPositions(hintSize);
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
            return value.Replace('/', '_').Replace('\\', '_').Replace(':', '_').Replace(' ', '_');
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
