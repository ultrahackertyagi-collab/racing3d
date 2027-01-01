using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VelocityRush.Cars;
using VelocityRush.Core;
using VelocityRush.Data;
using VelocityRush.Race;
using VelocityRush.UI;

namespace VelocityRush.OpenWorld
{
    /// <summary>
    /// Builds a playable city session from an imported repo model. Free drive and missions use
    /// GameManager's existing player spawn; races reuse RaceManager, WaypointCircuit and AI cars.
    /// </summary>
    public class OpenWorldManager : MonoBehaviour
    {
        [SerializeField] private OpenWorldDefinition[] cities;
        [SerializeField] private Material roadMaterial;
        [SerializeField] private Material groundMaterial;
        [Tooltip("Create visible gameplay road strips when explicitly using the primitive gameplay surface.")]
        [SerializeField] private bool createGameplayRoad = true;
        [Tooltip("Use imported asphalt/road/bridge meshes as the drivable surface. Disable to use the primitive gameplay floor and roads instead.")]
        [SerializeField] private bool useImportedCitySurfaces = true;

        private readonly List<MissionCheckpoint> missionCheckpoints = new List<MissionCheckpoint>();
        private OpenWorldDefinition city;
        private GameObject cityInstance;
        private Transform playerSpawn;
        private CarController player;
        private RaceManager raceManager;
        private int nextMissionCheckpoint;
        private float elapsedSeconds;
        private bool missionActive;
        private bool modelMissing;
        private bool cityReady;
        private bool primitiveCityFallback;
        private bool roadGraphAttempted;
        private OpenWorldRoadGraph roadGraph;
        private Bounds cityBounds;

        private IEnumerator Start()
        {
            if (GameManager.Instance == null)
            {
                Debug.LogError("Velocity Rush OpenWorld needs the persistent GameManager service.");
                yield break;
            }

            LoadCitiesIfNeeded();
            RaceSession session = GameManager.Instance.CurrentSession;
            string cityId = session == null ? "manhattan" : session.CityId;
            city = FindCity(cityId);
            if (city == null)
            {
                Debug.LogError("Velocity Rush has no OpenWorldDefinition for city '" + cityId + "'.");
                yield break;
            }

            // Let the existing physics scene settle. BuildCity waits again after creating the
            // imported MeshColliders, before using them for spawn alignment or road-graph queries.
            yield return new WaitForFixedUpdate();
            yield return BuildCity();
            if (!cityReady) yield break;
            if (session != null && session.Mode == GameMode.OpenWorldRace) StartOpenWorldRace();
            else
            {
                SpawnPlayer();
                if (session != null && session.Mode == GameMode.Mission) StartMission();
                else ShowFreeDriveMessage();
            }
        }

        private void Update()
        {
            if (player == null && GameManager.Instance != null) player = GameManager.Instance.PlayerCar;
            if (player == null) return;
            if (missionActive)
            {
                elapsedSeconds += Time.deltaTime;
                UIManager ui = FindObjectOfType<UIManager>();
                if (ui != null) ui.SetTimer(elapsedSeconds);
            }
            if (player.transform.position.y < -20f) ResetPlayer();
        }

        public void RegisterMissionCheckpoint(int index)
        {
            if (!missionActive || index != nextMissionCheckpoint) return;
            if (index >= 0 && index < missionCheckpoints.Count)
                missionCheckpoints[index].gameObject.SetActive(false);

            nextMissionCheckpoint++;
            UIManager ui = FindObjectOfType<UIManager>();
            if (nextMissionCheckpoint >= missionCheckpoints.Count)
            {
                missionActive = false;
                if (ui != null) ui.ShowCountdown("MISSION COMPLETE");
                if (GameManager.Instance != null) GameManager.Instance.EndRace(RaceResult.Won, elapsedSeconds);
                return;
            }

            if (ui != null)
            {
                ui.SetLap(nextMissionCheckpoint + 1, missionCheckpoints.Count);
                ui.ShowCountdown("CHECKPOINT " + nextMissionCheckpoint + "/" + missionCheckpoints.Count);
            }
        }

        private void LoadCitiesIfNeeded()
        {
            if (cities == null || cities.Length == 0)
                cities = Resources.LoadAll<OpenWorldDefinition>("Data/OpenWorld");
        }

        private OpenWorldDefinition FindCity(string id)
        {
            OpenWorldDefinition definition = FindCityIn(cities, id);
            if (definition != null) return definition;
            // A scene saved before the first repo import can contain an empty/stale array.
            // Resolve the same stable city id from Resources instead of failing before BuildCity.
            return FindCityIn(Resources.LoadAll<OpenWorldDefinition>("Data/OpenWorld"), id);
        }

        private static OpenWorldDefinition FindCityIn(OpenWorldDefinition[] definitions, string id)
        {
            if (definitions == null || string.IsNullOrEmpty(id)) return null;
            foreach (OpenWorldDefinition definition in definitions)
                if (definition != null && string.Equals(definition.id, id, System.StringComparison.OrdinalIgnoreCase))
                    return definition;
            return null;
        }

        private GameObject ResolveCityModel(OpenWorldDefinition definition)
        {
            if (definition == null) return null;
            string resourcePath = GetCityModelResourcePath(definition.id);
            if (string.IsNullOrEmpty(resourcePath))
            {
                Debug.LogError("Velocity Rush has no required repo-model mapping for city '" + definition.id + "'.");
                return null;
            }

            // Always resolve the importer's canonical prefab. A serialized cityModel can be a
            // stale primitive prototype or another city's asset after an older scene is reused;
            // trusting it would let physics validation pass while the old visuals remain visible.
            GameObject requiredModel = Resources.Load<GameObject>(resourcePath);
            if (requiredModel == null)
            {
                Debug.LogError("Velocity Rush could not load the required repo city prefab at Resources/" +
                    resourcePath + " for '" + definition.id + "'. Run the repo-model importer in Edit Mode.");
                return null;
            }
            if (definition.cityModel != null && definition.cityModel != requiredModel)
                Debug.LogWarning("Velocity Rush replaced the stale serialized city reference for '" + definition.id +
                    "' with the required repo prefab " + resourcePath + ".");
            return requiredModel;
        }

        private static string GetCityModelResourcePath(string cityId)
        {
            if (string.Equals(cityId, "manhattan", System.StringComparison.OrdinalIgnoreCase))
                return "Models/Cities/midtown-manhattan";
            if (string.Equals(cityId, "los-angeles", System.StringComparison.OrdinalIgnoreCase))
                return "Models/Cities/downtown-los-angeles";
            if (string.Equals(cityId, "miami", System.StringComparison.OrdinalIgnoreCase))
                return "Models/Cities/brickell-miami";
            return null;
        }

        private IEnumerator BuildCity()
        {
            cityReady = false;
            roadGraph = null;
            roadGraphAttempted = false;
            cityBounds = new Bounds(Vector3.zero, Vector3.zero);
            GameObject root = new GameObject("OpenWorld_" + city.id);
            root.transform.SetParent(transform, false);
            GameObject cityModel = ResolveCityModel(city);
            modelMissing = cityModel == null;
            if (modelMissing)
            {
                // Never make a missing import look like a successful city by drawing the old
                // primitive floor/roads underneath an empty scene. The importer must produce
                // this city's own prefab; another city is never a valid substitute either.
                Debug.LogError("Velocity Rush city model is missing for '" + city.id +
                    "'. Run Velocity Rush > Import Repo Models & Create Game in Edit Mode and resolve the import error. " +
                    "No primitive floor or other-city fallback was created.");
                yield break;
            }

            bool primitiveFallback = !useImportedCitySurfaces;
            primitiveCityFallback = primitiveFallback;
            if (primitiveFallback)
                Debug.LogWarning("Velocity Rush is using the explicitly selected primitive gameplay surface for '" + city.id +
                    "'; imported city visuals will not be shown.");
            else
            {
                cityInstance = Instantiate(cityModel, root.transform);
                // Do not reset the imported root with the position/rotation Instantiate overload.
                // The prefab and its child hierarchy already contain the authored city transform.
                cityInstance.transform.localPosition = cityModel.transform.localPosition;
                cityInstance.transform.localRotation = cityModel.transform.localRotation;
                cityInstance.transform.localScale = cityModel.transform.localScale;
                cityInstance.name = "RepoCityModel";
                if (cityInstance.transform.Find("RepoCityVisual") == null)
                {
                    Debug.LogError("Velocity Rush city prefab for '" + city.id +
                        "' does not contain the importer's RepoCityVisual hierarchy. Regenerate it; no stale art was accepted.");
                    yield break;
                }
                if (!ConfigureCityColliders(cityInstance, true))
                {
                    // Do not put a flat gameplay floor underneath imported art. That looks like
                    // floating city geometry and hides the actual collider/import problem.
                    Debug.LogError("Velocity Rush could not configure imported road surfaces for '" + city.id +
                        "'. Run Velocity Rush > Import Repo Models & Create Game in Unity and resolve the import error before Play Mode.");
                    yield break;
                }
            }

            // Imported meshes contain the city's authored road/terrain heights. Only the explicitly
            // selected primitive gameplay surface creates the old flat floor and road strips.
            if (primitiveFallback)
            {
                CreateGameplayGround(root.transform);
                if (createGameplayRoad) CreateGameplayRoad(root.transform);
            }
            Physics.SyncTransforms();
            if (!primitiveFallback) cityBounds = CalculateCityBounds(cityInstance);

            // ConfigureCityColliders runs after the first wait above. Give the newly instantiated
            // MeshColliders a physics step before using them for spawn or route raycasts.
            yield return new WaitForFixedUpdate();
            Physics.SyncTransforms();
            Vector3 spawnPosition = ResolveSurfacePosition(city.spawnPosition);
            if (!primitiveFallback && !TryGetSurface(spawnPosition, out Vector3 ignoredSurface))
            {
                Debug.LogError("Velocity Rush could not resolve a drivable imported road at the spawn for '" +
                    city.id + "'. Regenerate the city prefab or author a route on an asphalt surface; no primitive floor was substituted.");
                yield break;
            }
            playerSpawn = CreateSpawn(root.transform, spawnPosition,
                Quaternion.Euler(city.spawnEuler), "PlayerStart");
            cityReady = true;
        }

        private static Bounds CalculateCityBounds(GameObject instance)
        {
            Bounds bounds = new Bounds(Vector3.zero, Vector3.zero);
            bool initialized = false;
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                if (!initialized) { bounds = renderer.bounds; initialized = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            return initialized ? bounds : new Bounds(Vector3.zero, Vector3.one);
        }

        private bool ConfigureCityColliders(GameObject instance, bool importedSurfaces)
        {
            int trackLayer = LayerMask.NameToLayer("Track");
            if (importedSurfaces && trackLayer < 0)
            {
                Debug.LogError("Velocity Rush cannot configure imported city surfaces without a named Track layer.");
                return false;
            }
            foreach (Collider cityCollider in instance.GetComponentsInChildren<Collider>(true))
            {
                bool generated = CitySurfaceUtility.IsGeneratedSurfaceCollider(cityCollider);
                bool groundOrRoad = generated || CitySurfaceUtility.IsGroundOrRoad(cityCollider.transform, instance.transform);
                bool streetFurniture = IsStreetFurniture(cityCollider.transform, instance.transform);
                // Imported surface colliders are rebuilt below. Building colliders remain optional
                // as authored; fallback mode disables every imported surface collider.
                cityCollider.enabled = !groundOrRoad && !streetFurniture && city.addCityColliders;
            }
            if (!importedSurfaces) return false;

            bool hasDrivableSurface = false;
            bool requiresRegeneratedPrefabs = false;
            foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || !CitySurfaceUtility.IsGroundOrRoad(filter.transform, instance.transform)) continue;
                MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
                Material[] materials = renderer != null ? renderer.sharedMaterials : null;
                bool waterOnly = CitySurfaceUtility.IsWaterSurface(filter);
                if (trackLayer >= 0 && filter.gameObject.layer == trackLayer)
                    filter.gameObject.layer = 0;

                if (CitySurfaceUtility.HasGeneratedSurfaceColliders(filter))
                {
                    bool road = CitySurfaceUtility.IsRoadOrBridge(filter.transform, instance.transform);
                    bool generatedDrivable = false;
                    foreach (MeshCollider surface in filter.GetComponentsInChildren<MeshCollider>(true))
                    {
                        if (!CitySurfaceUtility.IsGeneratedSurfaceCollider(surface) ||
                            surface.transform.parent != filter.transform) continue;
                        int submesh = CitySurfaceUtility.GetGeneratedSubmeshIndex(surface);
                        if (submesh < 0)
                        {
                            surface.enabled = false;
                            requiresRegeneratedPrefabs = true;
                            continue;
                        }
                        if (surface.sharedMesh == null)
                        {
                            surface.enabled = false;
                            requiresRegeneratedPrefabs = true;
                            continue;
                        }
                        Material material = materials != null && submesh < materials.Length ? materials[submesh] : null;
                        bool water = CitySurfaceUtility.IsWaterMaterial(material);
                        bool drivable = !water && CitySurfaceUtility.IsDrivableMaterial(material, road);
                        surface.enabled = !water;
                        surface.gameObject.layer = drivable && trackLayer >= 0 ? trackLayer : filter.gameObject.layer;
                        if (drivable && surface.enabled) generatedDrivable = true;
                    }
                    if (generatedDrivable) hasDrivableSurface = true;
                    else if (!waterOnly && CitySurfaceUtility.IsDrivableSurface(filter, instance.transform))
                        requiresRegeneratedPrefabs = true;
                    continue;
                }

                if (waterOnly) continue;
                // A legacy clustered renderer cannot represent per-material layers or omit water
                // triangles. Do not guess: ask the editor import to regenerate the city prefab.
                if (materials != null && materials.Length > 1)
                {
                    requiresRegeneratedPrefabs = true;
                    continue;
                }

                // Single-material legacy surfaces remain compatible with older generated prefabs.
                MeshCollider legacySurface = filter.gameObject.GetComponent<MeshCollider>();
                if (legacySurface == null) legacySurface = filter.gameObject.AddComponent<MeshCollider>();
                legacySurface.sharedMesh = filter.sharedMesh;
                legacySurface.convex = false;
                legacySurface.isTrigger = false;
                legacySurface.enabled = true;
                bool legacyDrivable = CitySurfaceUtility.IsDrivableSurface(filter, instance.transform);
                if (legacyDrivable) hasDrivableSurface = true;
                if (trackLayer >= 0)
                {
                    if (legacyDrivable) filter.gameObject.layer = trackLayer;
                    else if (filter.gameObject.layer == trackLayer) filter.gameObject.layer = 0;
                }
            }
            if (requiresRegeneratedPrefabs)
                Debug.LogWarning("Velocity Rush found a mixed-material city surface without generated collider meshes. " +
                    "Run Velocity Rush > Import Repo Models & Create Game in Unity before Play Mode.");
            return hasDrivableSurface && !requiresRegeneratedPrefabs;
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

        private void CreateGameplayGround(Transform root)
        {
            float size = Mathf.Max(60f, city.worldSize);
            Material ground = groundMaterial != null ? groundMaterial : roadMaterial;
            GameObject block = CreateBlock(root, "GameplayGround", new Vector3(0f, -.25f, 0f), new Vector3(size, .5f, size), ground);
            if (!createGameplayRoad)
            {
                // Keep a collision-only floor when visible gameplay road strips are disabled.
                Renderer renderer = block.GetComponent<Renderer>();
                if (renderer != null) renderer.enabled = false;
            }
        }

        private void CreateGameplayRoad(Transform root)
        {
            float size = Mathf.Max(60f, city.worldSize);
            float radius = size * .3f;
            float roadLength = size * .7f;
            CreateBlock(root, "RoadSouth", new Vector3(0f, -.04f, -radius), new Vector3(roadLength, .12f, city.roadWidth), roadMaterial);
            CreateBlock(root, "RoadNorth", new Vector3(0f, -.04f, radius), new Vector3(roadLength, .12f, city.roadWidth), roadMaterial);
            CreateBlock(root, "RoadWest", new Vector3(-radius, -.04f, 0f), new Vector3(city.roadWidth, .12f, roadLength), roadMaterial);
            CreateBlock(root, "RoadEast", new Vector3(radius, -.04f, 0f), new Vector3(city.roadWidth, .12f, roadLength), roadMaterial);
            CreateBlock(root, "RoadCrossX", new Vector3(0f, -.03f, 0f), new Vector3(roadLength, .1f, city.roadWidth), roadMaterial);
            CreateBlock(root, "RoadCrossZ", new Vector3(0f, -.03f, 0f), new Vector3(city.roadWidth, .1f, roadLength), roadMaterial);
        }

        private static GameObject CreateBlock(Transform root, string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(root, false);
            block.transform.localPosition = position;
            block.transform.localScale = scale;
            int trackLayer = LayerMask.NameToLayer("Track");
            if (trackLayer >= 0) block.layer = trackLayer;
            if (material != null) block.GetComponent<Renderer>().sharedMaterial = material;
            return block;
        }

        private Vector3[] ResolveSurfacePositions(Vector3[] positions)
        {
            if (positions == null) return null;
            Vector3[] resolved = new Vector3[positions.Length];
            for (int i = 0; i < positions.Length; i++) resolved[i] = ResolveSurfacePosition(positions[i]);
            return resolved;
        }

        private float RouteSnapDistance()
        {
            float citySize = Mathf.Max(cityBounds.size.x, cityBounds.size.z);
            return Mathf.Max(80f, citySize * .12f);
        }

        private Vector3 ResolveSurfacePosition(Vector3 position)
        {
            // The returned Y is the actual collider hit. CarController.SnapToSurface performs
            // the wheel-aware spawn clearance; no city-wide height correction is applied here.
            if (roadGraph != null && roadGraph.TryResolve(position, RouteSnapDistance(), out Vector3 graphSurface))
                return graphSurface;
            if (TryGetSurface(position, out Vector3 surface)) return surface;

            // Primitive fallback scenes do not have a road graph. Search nearby ground samples
            // rather than spawning in empty space or on a rooftop.
            float searchRadius = Mathf.Clamp(Mathf.Max(60f, city.worldSize) * .08f, 8f, 32f);
            float bestDistance = float.MaxValue;
            Vector3 best = position;
            for (float distance = 4f; distance <= searchRadius; distance += 4f)
            {
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * Mathf.PI * .25f;
                    Vector3 candidate = new Vector3(position.x + Mathf.Sin(angle) * distance,
                        position.y, position.z + Mathf.Cos(angle) * distance);
                    if (!TryGetSurface(candidate, out surface)) continue;
                    float dx = candidate.x - position.x;
                    float dz = candidate.z - position.z;
                    float distanceSquared = dx * dx + dz * dz;
                    if (distanceSquared >= bestDistance) continue;
                    bestDistance = distanceSquared;
                    best = surface;
                }
                if (bestDistance < float.MaxValue) break;
            }
            if (bestDistance == float.MaxValue && !primitiveCityFallback)
            {
                // A preserved city transform may be centered away from the old gameplay hints.
                // Build the graph only in this exceptional case, then choose a real road sample.
                EnsureRoadGraph();
                float allCityDistance = Mathf.Max(cityBounds.size.x, cityBounds.size.z) * 2f + 1f;
                if (roadGraph != null && roadGraph.TryResolve(position, allCityDistance, out Vector3 citySurface))
                    return citySurface;
            }
            if (bestDistance == float.MaxValue)
                Debug.LogWarning("Velocity Rush could not find a Track surface near " + city.id +
                    " spawn/route point " + position + "; keeping the authored pose.");
            return best;
        }

        private void EnsureRoadGraph()
        {
            if (roadGraphAttempted || primitiveCityFallback) return;
            roadGraphAttempted = true;
            float spacing = Mathf.Clamp(city.roadWidth * .75f, 6f, 12f);
            roadGraph = OpenWorldRoadGraph.Build(cityBounds, spacing, TryGetSurface);
            if (roadGraph == null || roadGraph.Count == 0)
                Debug.LogWarning("Velocity Rush could not sample a road graph for '" + city.id +
                    "'. Mission/race routes require valid imported road colliders.");
        }

        private bool TryResolveRoute(IList<Vector3> hints, bool closed, out Vector3[] positions, out string error)
        {
            positions = null;
            error = string.Empty;
            if (!primitiveCityFallback) EnsureRoadGraph();
            if (roadGraph == null)
            {
                if (!primitiveCityFallback)
                {
                    error = "The imported road graph is unavailable; regenerate the city colliders before starting a route.";
                    return false;
                }
                Vector3[] routeHints = hints == null ? new Vector3[0] : new List<Vector3>(hints).ToArray();
                positions = ResolveSurfacePositions(routeHints);
                if (positions == null || positions.Length == 0)
                {
                    error = "No route hints were supplied.";
                    return false;
                }
                return true;
            }
            return roadGraph.TryBuildRoute(hints, closed, RouteSnapDistance(), out positions, out error);
        }

        private bool TryResolvePosition(Vector3 position, out Vector3 resolved)
        {
            // Prefer the exact saved hit so reset does not move a valid spawn to a nearby grid node.
            if (TryGetSurface(position, out resolved)) return true;
            if (roadGraph != null && roadGraph.TryResolve(position, RouteSnapDistance(), out resolved)) return true;
            return false;
        }

        private bool TryGetSurface(Vector3 position, out Vector3 surface)
        {
            surface = Vector3.zero;
            int trackLayer = LayerMask.NameToLayer("Track");
            int surfaceMask = trackLayer >= 0 ? 1 << trackLayer : Physics.DefaultRaycastLayers;
            // Start above every imported renderer, not at a fixed gameplay height. Los Angeles
            // has geometry above 300 units; a fixed 200-unit origin can miss a roof and accept
            // an asphalt sample underneath a building. Include the query's explicit height too,
            // since road-graph samples are built from bounds.max.y.
            float originY = primitiveCityFallback
                ? Mathf.Max(200f, position.y + 100f)
                : Mathf.Max(cityBounds.max.y + 25f, position.y + 100f);
            float bottomY = primitiveCityFallback
                ? Mathf.Min(-100f, position.y - 100f)
                : Mathf.Min(cityBounds.min.y - 100f, position.y - 100f);
            Vector3 origin = new Vector3(position.x, originY, position.z);
            float rayDistance = Mathf.Max(1f, originY - bottomY);
            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit surfaceHit, rayDistance,
                    surfaceMask, QueryTriggerInteraction.Ignore)) return false;
            surface = surfaceHit.point;
            if (trackLayer < 0) return true;

            // Reject a road sample underneath a building roof/wall. Car colliders are ignored so
            // mission route resolution still works after the player has been spawned.
            RaycastHit[] solidHits = Physics.RaycastAll(origin, Vector3.down, rayDistance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float highestSolidY = float.NegativeInfinity;
            bool highestIsSurface = false;
            for (int i = 0; i < solidHits.Length; i++)
            {
                Collider collider = solidHits[i].collider;
                if (collider == null || collider.GetComponentInParent<CarController>() != null) continue;
                if (solidHits[i].point.y <= highestSolidY) continue;
                highestSolidY = solidHits[i].point.y;
                highestIsSurface = (surfaceMask & (1 << collider.gameObject.layer)) != 0;
            }
            return highestSolidY <= surface.y + .05f || highestIsSurface;
        }

        private void SpawnPlayer()
        {
            player = GameManager.Instance.SpawnPlayerAt(playerSpawn);
        }

        private void ShowFreeDriveMessage()
        {
            UIManager ui = FindObjectOfType<UIManager>();
            if (ui == null) return;
            ui.SetLap(1, 1);
            ui.ShowCountdown((modelMissing ? "CITY MODEL MISSING\n" : string.Empty) + "FREE DRIVE\n" + city.displayName);
            StartCoroutine(ClearMessageAfterDelay());
        }

        private IEnumerator ClearMessageAfterDelay()
        {
            yield return new WaitForSeconds(4f);
            UIManager ui = FindObjectOfType<UIManager>();
            if (ui != null && !missionActive) ui.ShowCountdown(string.Empty);
        }

        private void StartMission()
        {
            missionActive = true;
            nextMissionCheckpoint = 0;
            elapsedSeconds = 0f;
            Vector3[] hints = city.missionPositions;
            if (hints == null || hints.Length == 0) hints = CreateDefaultMissionPositions();
            if (!TryResolveRoute(hints, false, out Vector3[] positions, out string routeError))
            {
                Debug.LogError("Velocity Rush could not create a mission route for '" + city.id + "': " + routeError);
                missionActive = false;
                return;
            }
            if (!string.IsNullOrEmpty(routeError)) Debug.LogWarning(routeError);
            if (positions == null || positions.Length < 2)
            {
                Debug.LogError("Velocity Rush mission needs at least two checkpoint positions.");
                missionActive = false;
                return;
            }

            GameObject root = new GameObject("MissionCheckpoints");
            root.transform.SetParent(transform, false);
            for (int i = 0; i < positions.Length; i++)
            {
                GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                marker.name = "MissionCheckpoint_" + i;
                marker.transform.SetParent(root.transform, false);
                marker.transform.position = positions[i] + Vector3.up * 1.5f;
                marker.transform.localScale = Vector3.one * 3f;
                Collider trigger = marker.GetComponent<Collider>();
                trigger.isTrigger = true;
                MissionCheckpoint checkpoint = marker.AddComponent<MissionCheckpoint>();
                checkpoint.SetCheckpointIndex(i);
                missionCheckpoints.Add(checkpoint);
            }

            UIManager ui = FindObjectOfType<UIManager>();
            if (ui != null)
            {
                ui.SetLap(1, missionCheckpoints.Count);
                ui.SetTimer(0f);
                ui.ShowCountdown("MISSION\nReach the first marker");
            }
        }

        private Vector3[] CreateDefaultMissionPositions()
        {
            float radius = Mathf.Max(60f, city.worldSize) * .3f;
            int count = Mathf.Max(2, city.missionCheckpointCount);
            Vector3[] points = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                float angle = (i + 1) * Mathf.PI * 2f / count;
                points[i] = new Vector3(Mathf.Sin(angle) * radius, 0f, -Mathf.Cos(angle) * radius);
            }
            return points;
        }

        private void StartOpenWorldRace()
        {
            Vector3[] authoredPositions = city.raceWaypoints;
            if (authoredPositions == null || authoredPositions.Length < 4) authoredPositions = CreateDefaultRacePositions();
            if (!TryResolveRoute(authoredPositions, true, out Vector3[] positions, out string routeError))
            {
                Debug.LogError("Velocity Rush could not create an open-world race route for '" + city.id + "': " + routeError);
                return;
            }
            if (!string.IsNullOrEmpty(routeError)) Debug.LogWarning(routeError);
            if (positions == null || positions.Length < 3)
            {
                Debug.LogError("Velocity Rush open-world race needs at least three road waypoints.");
                return;
            }
            GameObject root = new GameObject("OpenWorldRace");
            root.transform.SetParent(transform, false);
            Transform[] route = new Transform[positions.Length];
            for (int i = 0; i < positions.Length; i++)
                route[i] = CreateSpawn(root.transform, positions[i], Quaternion.identity, "Waypoint_" + i);

            Vector3 forward = positions[1] - positions[0];
            forward.y = 0f;
            forward = forward.normalized;
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            Quaternion rotation = Quaternion.LookRotation(forward, Vector3.up);
            Transform start = CreateSpawn(root.transform, positions[0], rotation, "PlayerStart");
            playerSpawn = start;
            Transform[] opponentStarts = new Transform[5];
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            for (int i = 0; i < opponentStarts.Length; i++)
            {
                Vector3 offset = -forward * (i + 1) * 4f + right * ((i % 2 == 0 ? -1f : 1f) * 2f);
                Vector3 desired = positions[0] + offset;
                if (!TryResolvePosition(desired, out Vector3 opponentPosition))
                    opponentPosition = positions[(i + 1) % positions.Length];
                opponentStarts[i] = CreateSpawn(root.transform, opponentPosition, rotation,
                    "OpponentStart_" + i);
            }

            Checkpoint[] checkpoints = new Checkpoint[route.Length];
            for (int i = 0; i < route.Length; i++)
            {
                GameObject checkpointObject = new GameObject(i == 0 ? "FinishLine" : "Checkpoint_" + i);
                checkpointObject.transform.SetParent(root.transform, false);
                checkpointObject.transform.position = route[i].position + Vector3.up * 1.5f;
                BoxCollider trigger = checkpointObject.AddComponent<BoxCollider>();
                trigger.isTrigger = true;
                trigger.size = new Vector3(city.roadWidth, 4f, city.roadWidth);
                Checkpoint checkpoint = checkpointObject.AddComponent<Checkpoint>();
                checkpoint.SetCheckpointIndex(i);
                checkpoints[i] = checkpoint;
            }

            GameObject managerObject = new GameObject("RaceManager");
            managerObject.transform.SetParent(root.transform, false);
            raceManager = managerObject.AddComponent<RaceManager>();
            WaypointCircuit circuit = managerObject.AddComponent<WaypointCircuit>();
            circuit.SetWaypoints(route);
            raceManager.Configure(start, opponentStarts, checkpoints, circuit);
            raceManager.Begin();
            player = GameManager.Instance.PlayerCar;
        }

        private Vector3[] CreateDefaultRacePositions()
        {
            float radius = Mathf.Max(60f, city.worldSize) * .3f;
            return new[]
            {
                new Vector3(0f, .3f, -radius), new Vector3(radius, .3f, -radius),
                new Vector3(radius, .3f, 0f), new Vector3(radius, .3f, radius),
                new Vector3(0f, .3f, radius), new Vector3(-radius, .3f, radius),
                new Vector3(-radius, .3f, 0f), new Vector3(-radius, .3f, -radius)
            };
        }

        private static Transform CreateSpawn(Transform root, Vector3 position, Quaternion rotation, string name)
        {
            GameObject spawn = new GameObject(name);
            spawn.transform.SetParent(root, false);
            // Surface samples and renderer bounds are world-space; keep them world-space even
            // when the OpenWorldManager itself has a non-identity transform.
            spawn.transform.position = position;
            spawn.transform.rotation = rotation;
            return spawn.transform;
        }

        private void ResetPlayer()
        {
            if (player == null || playerSpawn == null) return;
            if (player.Body != null)
            {
                player.Body.velocity = Vector3.zero;
                player.Body.angularVelocity = Vector3.zero;
            }
            // Use the same wheel-aware surface pose as initial player/AI spawning. Re-resolve
            // the hit so a reset cannot silently place the car at an unresolved height.
            if (!TryResolvePosition(playerSpawn.position, out Vector3 resetPosition))
            {
                Debug.LogError("Velocity Rush could not resolve a road surface for reset in '" + city.id + "'.");
                return;
            }
            if (!player.SnapToSurface(resetPosition, playerSpawn.rotation))
            {
                Debug.LogError("Velocity Rush could not snap the player to the imported road during reset in '" + city.id + "'.");
                return;
            }
            player.RepairFully();
        }
    }
}
