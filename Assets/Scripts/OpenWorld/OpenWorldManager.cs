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
        [Tooltip("Create visible gameplay road strips. A collision-only gameplay floor is always created; imported ground/street/road colliders are disabled.")]
        [SerializeField] private bool createGameplayRoad = true;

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
            if (modelMissing)
                Debug.LogWarning("Velocity Rush city model is missing for '" + city.id + "'. The gameplay road is a visible fallback, not repo art.");
            else
            {
                cityInstance = Instantiate(city.cityModel, Vector3.zero, Quaternion.identity, root.transform);
                cityInstance.name = "RepoCityModel";
                ConfigureCityColliders(cityInstance);
            }

            playerSpawn = CreateSpawn(root.transform, city.spawnPosition, Quaternion.Euler(city.spawnEuler), "PlayerStart");
            // The gameplay surface is always needed, even when its visible road strips are off.
            // Imported ground/road boxes are disabled because their bounds can fill the spawn.
            CreateGameplayGround(root.transform);
            if (createGameplayRoad) CreateGameplayRoad(root.transform);
        }

        private void ConfigureCityColliders(GameObject instance)
        {
            foreach (Collider cityCollider in instance.GetComponentsInChildren<Collider>(true))
            {
                // Keep authored building colliders when requested, but never use a ground or
                // street bounding box as a solid obstacle. The gameplay surface supplies those.
                cityCollider.enabled = city.addCityColliders && !IsGroundOrRoad(cityCollider.transform, instance.transform);
            }
        }

        private static bool IsGroundOrRoad(Transform candidate, Transform cityRoot)
        {
            for (Transform current = candidate; current != null; current = current.parent)
            {
                string name = current.name;
                if (name.StartsWith("Ground", System.StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("Street", System.StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("Road", System.StringComparison.OrdinalIgnoreCase))
                    return true;
                if (current == cityRoot) break;
            }
            return false;
        }

        private void CreateGameplayGround(Transform root)
        {
            float size = Mathf.Max(60f, city.worldSize);
            Material ground = groundMaterial != null ? groundMaterial : roadMaterial;
            GameObject block = CreateBlock(root, "GameplayGround", new Vector3(0f, -.55f, 0f), new Vector3(size, .5f, size), ground);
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
            Vector3[] positions = city.raceWaypoints;
            if (positions == null || positions.Length < 4) positions = CreateDefaultRacePositions();
            GameObject root = new GameObject("OpenWorldRace");
            root.transform.SetParent(transform, false);
            Transform[] route = new Transform[positions.Length];
            for (int i = 0; i < positions.Length; i++)
                route[i] = CreateSpawn(root.transform, positions[i], Quaternion.identity, "Waypoint_" + i);

            Vector3 forward = (positions[1] - positions[0]).normalized;
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            Quaternion rotation = Quaternion.LookRotation(forward, Vector3.up);
            Transform start = CreateSpawn(root.transform, positions[0] + Vector3.up * .7f, rotation, "PlayerStart");
            Transform[] opponentStarts = new Transform[5];
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            for (int i = 0; i < opponentStarts.Length; i++)
            {
                Vector3 offset = -forward * (i + 1) * 4f + right * ((i % 2 == 0 ? -1f : 1f) * 2f);
                opponentStarts[i] = CreateSpawn(root.transform, positions[0] + offset + Vector3.up * .7f, rotation, "OpponentStart_" + i);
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
            player.transform.SetPositionAndRotation(playerSpawn.position, playerSpawn.rotation);
            if (player.Body != null)
            {
                // Keep the physics body and its interpolated transform on the same spawn pose.
                player.Body.position = playerSpawn.position;
                player.Body.rotation = playerSpawn.rotation;
                player.Body.WakeUp();
            }
            player.RepairFully();
        }
    }
}
