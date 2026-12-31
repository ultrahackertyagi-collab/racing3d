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
        [Tooltip("Create visible gameplay road strips when using the primitive/missing-model fallback.")]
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

        private void Start()
        {
            if (GameManager.Instance == null)
            {
                Debug.LogError("Velocity Rush OpenWorld needs the persistent GameManager service.");
                return;
            }

            LoadCitiesIfNeeded();
            RaceSession session = GameManager.Instance.CurrentSession;
            string cityId = session == null ? "manhattan" : session.CityId;
            city = FindCity(cityId);
            if (city == null)
            {
                Debug.LogError("Velocity Rush has no OpenWorldDefinition for city '" + cityId + "'.");
                return;
            }

            BuildCity();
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
            if (cities == null) return null;
            foreach (OpenWorldDefinition definition in cities)
                if (definition != null && string.Equals(definition.id, id, System.StringComparison.OrdinalIgnoreCase))
                    return definition;
            return null;
        }

        private void BuildCity()
        {
            GameObject root = new GameObject("OpenWorld_" + city.id);
            root.transform.SetParent(transform, false);
            modelMissing = city.cityModel == null;
            bool importedSurfaces = !modelMissing && useImportedCitySurfaces;
            if (modelMissing)
                Debug.LogWarning("Velocity Rush city model is missing for '" + city.id + "'. The gameplay road is a visible fallback, not repo art.");
            else
            {
                cityInstance = Instantiate(city.cityModel, Vector3.zero, Quaternion.identity, root.transform);
                cityInstance.name = "RepoCityModel";
                bool hasImportedSurface = ConfigureCityColliders(cityInstance, importedSurfaces);
                if (importedSurfaces && !hasImportedSurface)
                {
                    Debug.LogWarning("Velocity Rush found no usable imported road surface for '" + city.id +
                        "'. Using the primitive gameplay floor and roads instead.");
                    ConfigureCityColliders(cityInstance, false);
                    importedSurfaces = false;
                }
            }

            // Imported meshes already contain the city's varying road/terrain heights. Only the
            // fallback path creates the old flat gameplay floor and road strips.
            if (!importedSurfaces)
            {
                CreateGameplayGround(root.transform);
                if (createGameplayRoad) CreateGameplayRoad(root.transform);
            }
            Physics.SyncTransforms();
            Vector3 spawnPosition = ResolveSurfacePosition(city.spawnPosition);
            if (importedSurfaces && !TryGetSurface(spawnPosition, out Vector3 ignoredSurface))
            {
                Debug.LogWarning("Velocity Rush could not resolve the spawn for '" + city.id +
                    "'. Switching to the primitive gameplay surface.");
                ConfigureCityColliders(cityInstance, false);
                importedSurfaces = false;
                CreateGameplayGround(root.transform);
                if (createGameplayRoad) CreateGameplayRoad(root.transform);
                Physics.SyncTransforms();
                spawnPosition = ResolveSurfacePosition(city.spawnPosition);
            }
            playerSpawn = CreateSpawn(root.transform, spawnPosition,
                Quaternion.Euler(city.spawnEuler), "PlayerStart");
        }

        private bool ConfigureCityColliders(GameObject instance, bool importedSurfaces)
        {
            foreach (Collider cityCollider in instance.GetComponentsInChildren<Collider>(true))
            {
                bool groundOrRoad = IsGroundOrRoad(cityCollider.transform, instance.transform);
                bool streetFurniture = IsStreetFurniture(cityCollider.transform, instance.transform);
                // A ground/road/bridge box can fill the spawn with a solid volume. Replace it
                // with the actual static mesh below; building colliders remain optional as authored.
                // Vinish Street_* furniture is not the asphalt surface and is not meshed here.
                cityCollider.enabled = !groundOrRoad && !streetFurniture && city.addCityColliders;
            }
            if (!importedSurfaces) return false;

            bool hasDrivableSurface = false;
            foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || !IsGroundOrRoad(filter.transform, instance.transform)) continue;
                MeshCollider surface = filter.gameObject.GetComponent<MeshCollider>();
                if (surface == null) surface = filter.gameObject.AddComponent<MeshCollider>();
                surface.sharedMesh = filter.sharedMesh;
                surface.convex = false;
                surface.isTrigger = false;
                // Water is visual only; other ground meshes can still support the car.
                surface.enabled = !IsWaterSurface(filter);
                bool drivable = IsDrivableSurface(filter, instance.transform);
                if (drivable && !IsWaterSurface(filter)) hasDrivableSurface = true;
                int trackLayer = LayerMask.NameToLayer("Track");
                if (trackLayer >= 0)
                {
                    if (drivable) filter.gameObject.layer = trackLayer;
                    else if (filter.gameObject.layer == trackLayer) filter.gameObject.layer = 0;
                }
            }
            return hasDrivableSurface;
        }

        private static bool IsGroundOrRoad(Transform candidate, Transform cityRoot)
        {
            for (Transform current = candidate; current != null; current = current.parent)
            {
                string name = current.name;
                if (name.StartsWith("Ground", System.StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("Road", System.StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("Bridge", System.StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("Highway", System.StringComparison.OrdinalIgnoreCase))
                    return true;
                if (current == cityRoot) break;
            }
            return false;
        }

        private static bool IsWaterSurface(MeshFilter filter)
        {
            MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
            if (renderer == null) return false;
            Material[] materials = renderer.sharedMaterials;
            if (materials == null) return false;
            foreach (Material material in materials)
                if (material != null && material.name.StartsWith("Water", System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static bool IsDrivableSurface(MeshFilter filter, Transform root)
        {
            if (!IsGroundOrRoad(filter.transform, root)) return false;
            MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
            if (renderer == null) return true;
            Material[] materials = renderer.sharedMaterials;
            if (materials == null || materials.Length == 0) return true;

            bool bridgeOrHighway = HasNamedAncestor(filter.transform, root, "Bridge") ||
                HasNamedAncestor(filter.transform, root, "Highway");
            bool road = bridgeOrHighway || HasNamedAncestor(filter.transform, root, "Road");
            bool hasRoadMaterial = false;
            foreach (Material material in materials)
            {
                if (material == null) continue;
                string name = material.name;
                if (name.StartsWith("Water", System.StringComparison.OrdinalIgnoreCase)) return false;
                if (name.StartsWith("Asphalt", System.StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("Paint", System.StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("Road", System.StringComparison.OrdinalIgnoreCase))
                {
                    hasRoadMaterial = true;
                    continue;
                }
                // Do not mark a mixed-material Ground mesh as Track as a whole; that would
                // include sidewalks, lawns, curbs, plazas and water in the route mask.
                if (!road) return false;
            }
            return hasRoadMaterial || road;
        }

        private static bool HasNamedAncestor(Transform candidate, Transform root, string prefix)
        {
            for (Transform current = candidate; current != null; current = current.parent)
            {
                if (current.name.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase)) return true;
                if (current == root) break;
            }
            return false;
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
                // Keep a collision-only floor when the player chose the imported city visuals.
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

        private Vector3 ResolveSurfacePosition(Vector3 position)
        {
            float heightOffset = Mathf.Max(.3f, position.y);
            if (TryGetSurface(position, out Vector3 surface))
                return new Vector3(surface.x, surface.y + heightOffset, surface.z);

            // Authored rectangular routes can cross a gap or a building in a repo city. Search
            // nearby road/ground samples rather than spawning in empty space or on a rooftop.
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
                    best = new Vector3(surface.x, surface.y + heightOffset, surface.z);
                }
                if (bestDistance < float.MaxValue) break;
            }
            if (bestDistance == float.MaxValue)
                Debug.LogWarning("Velocity Rush could not find a Track surface near " + city.id +
                    " spawn/route point " + position + "; keeping the authored pose.");
            return best;
        }

        private bool TryGetSurface(Vector3 position, out Vector3 surface)
        {
            surface = Vector3.zero;
            int trackLayer = LayerMask.NameToLayer("Track");
            int surfaceMask = trackLayer >= 0 ? 1 << trackLayer : Physics.DefaultRaycastLayers;
            float originY = Mathf.Max(200f, position.y + 100f);
            Vector3 origin = new Vector3(position.x, originY, position.z);
            float rayDistance = originY + 100f;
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
            Vector3[] positions = city.missionPositions;
            if (positions == null || positions.Length == 0)
                positions = CreateDefaultMissionPositions();
            positions = ResolveSurfacePositions(positions);
            if (positions.Length < 2)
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
                marker.transform.localPosition = positions[i] + Vector3.up * 1.5f;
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
            Vector3[] positions = ResolveSurfacePositions(authoredPositions);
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
            Vector3 playerStart = ResolveSurfacePosition(authoredPositions[0] + Vector3.up * .7f);
            Transform start = CreateSpawn(root.transform, playerStart, rotation, "PlayerStart");
            Transform[] opponentStarts = new Transform[5];
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            for (int i = 0; i < opponentStarts.Length; i++)
            {
                Vector3 offset = -forward * (i + 1) * 4f + right * ((i % 2 == 0 ? -1f : 1f) * 2f);
                Vector3 desired = authoredPositions[0] + offset + Vector3.up * .7f;
                opponentStarts[i] = CreateSpawn(root.transform, ResolveSurfacePosition(desired), rotation,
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
            spawn.transform.localPosition = position;
            spawn.transform.localRotation = rotation;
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
            // Use the same wheel-aware surface pose as initial player/AI spawning.
            player.SnapToSurface(playerSpawn.position, playerSpawn.rotation);
            player.RepairFully();
        }
    }
}
