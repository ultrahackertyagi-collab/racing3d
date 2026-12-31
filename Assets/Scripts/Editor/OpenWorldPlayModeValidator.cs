#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using VelocityRush.Cars;
using VelocityRush.Core;
using VelocityRush.OpenWorld;
using VelocityRush.Race;

namespace VelocityRush.EditorTools
{
    /// <summary>Editor-only Play Mode checks for the currently loaded open-world session.</summary>
    public static class OpenWorldPlayModeValidatorMenu
    {
        [MenuItem("Velocity Rush/Validate Open World (current Play Mode city)", priority = 30)]
        private static void Run()
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogWarning("Velocity Rush validation: enter Play Mode after starting the desired city and mode, then run this command again.");
                return;
            }
            OpenWorldManager manager = UnityEngine.Object.FindObjectOfType<OpenWorldManager>();
            if (manager == null)
            {
                Debug.LogError("Velocity Rush validation needs an OpenWorldManager in the active scene.");
                return;
            }
            if (UnityEngine.Object.FindObjectOfType<OpenWorldPlayModeValidator>() != null)
            {
                Debug.LogWarning("Velocity Rush validation is already running in this scene.");
                return;
            }
            GameObject host = new GameObject("OpenWorldPlayModeValidator");
            host.transform.SetParent(manager.transform, false);
            OpenWorldPlayModeValidator validator = host.AddComponent<OpenWorldPlayModeValidator>();
            validator.Manager = manager;
            Debug.Log("Velocity Rush validation started for " + manager.name + ". Watch the Console for contact, driving, reset and route results.");
        }
    }

    public sealed class OpenWorldPlayModeValidator : MonoBehaviour
    {
        public OpenWorldManager Manager;

        private int failures;

        private IEnumerator Start()
        {
            yield return RunValidation();
        }

        private IEnumerator RunValidation()
        {
            yield return new WaitForSeconds(4f);
            if (Manager == null || GameManager.Instance == null)
            {
                Fail("OpenWorldManager or GameManager is unavailable.");
                yield break;
            }
            FieldInfo readyField = typeof(OpenWorldManager).GetField("cityReady", BindingFlags.Instance | BindingFlags.NonPublic);
            if (readyField != null && readyField.GetValue(Manager) is bool ready && !ready)
            {
                Fail("The city did not become ready; inspect the import/configuration error above.");
                yield break;
            }
            CarController car = GameManager.Instance.PlayerCar;
            if (car == null)
            {
                Fail("No player car was spawned.");
                yield break;
            }

            int trackLayer = LayerMask.NameToLayer("Track");
            if (trackLayer < 0)
            {
                Fail("The Track layer is missing.");
                yield break;
            }

            ValidateRoutes(Manager, trackLayer);
            yield return new WaitForSeconds(1f);
            CarController[] spawnedCars = UnityEngine.Object.FindObjectsOfType<CarController>();
            if (spawnedCars.Length == 0) Fail("No car was found for wheel-contact validation.");
            foreach (CarController spawnedCar in spawnedCars)
                ValidateWheelContacts(spawnedCar, trackLayer);
            yield return DriveAndReset(car, Manager, trackLayer);

            Debug.Log(failures == 0
                ? "VELOCITY RUSH OPEN WORLD VALIDATION PASSED for " + Manager.name
                : "VELOCITY RUSH OPEN WORLD VALIDATION FAILED: " + failures + " check(s).");
        }

        private void ValidateRoutes(OpenWorldManager manager, int trackLayer)
        {
            int checkedPoints = 0;
            WaypointCircuit[] circuits = manager.GetComponentsInChildren<WaypointCircuit>(true);
            foreach (WaypointCircuit circuit in circuits)
            {
                for (int i = 0; i < circuit.Count; i++)
                {
                    Transform waypoint = circuit.GetWaypoint(i);
                    if (waypoint == null) continue;
                    checkedPoints++;
                    if (!HasRoadBelow(waypoint.position, trackLayer, 2.5f))
                        Fail("Race waypoint " + i + " has no matching road hit at " + waypoint.position + ".");
                }
            }
            MissionCheckpoint[] checkpoints = manager.GetComponentsInChildren<MissionCheckpoint>(true);
            foreach (MissionCheckpoint checkpoint in checkpoints)
            {
                checkedPoints++;
                Vector3 roadHint = checkpoint.transform.position - Vector3.up * 1.5f;
                if (!HasRoadBelow(roadHint, trackLayer, 2.5f))
                    Fail("Mission checkpoint " + checkpoint.name + " has no matching road hit at " + roadHint + ".");
            }
            if (checkedPoints == 0)
                Debug.Log("VELOCITY RUSH validation: Free Drive has no route; run Mission or Open World Race for route checks.");
            else
                Debug.Log("VELOCITY RUSH validation: checked " + checkedPoints + " route point(s) against Track colliders.");
        }

        private void ValidateWheelContacts(CarController car, int trackLayer)
        {
            WheelCollider[] wheels = car.GetComponentsInChildren<WheelCollider>(true);
            int contacts = 0;
            int enabledWheels = 0;
            foreach (WheelCollider wheel in wheels)
            {
                if (!wheel.enabled) continue;
                enabledWheels++;
                if (wheel.GetGroundHit(out WheelHit hit) && hit.collider != null &&
                    hit.collider.gameObject.layer == trackLayer) contacts++;
            }
            bool passed = enabledWheels >= 4 && contacts == enabledWheels;
            Debug.Log("VELOCITY RUSH wheel contact for " + car.name + ": " + contacts + "/" + enabledWheels +
                " enabled wheels grounded; IsGrounded=" + car.IsGrounded + ".");
            if (!passed) Fail(car.name + ": expected all four enabled wheel colliders to contact the imported road.");
        }

        private IEnumerator DriveAndReset(CarController car, OpenWorldManager manager, int trackLayer)
        {
            VelocityRush.Input.InputManager input = VelocityRush.Input.InputManager.Instance;
            if (input != null)
            {
                input.ClearMobileInput();
                input.SetAccelerate(true);
            }
            else car.SetExternalInput(0f, 1f, 0f, false, false);
            car.SetInputEnabled(true);
            Vector3 start = car.transform.position;
            yield return new WaitForSeconds(1.5f);
            if (input != null) input.ClearMobileInput();
            else car.SetExternalInput(0f, 0f, 1f, false, false);
            float distance = Vector2.Distance(new Vector2(start.x, start.z),
                new Vector2(car.transform.position.x, car.transform.position.z));
            Debug.Log("VELOCITY RUSH driving: moved " + distance.ToString("0.00") + " m; speed=" + car.CurrentSpeedKph.ToString("0.0") + " km/h.");
            if (distance < .25f || car.transform.position.y < -20f)
                Fail("The player did not drive under real physics input.");

            FieldInfo spawnField = typeof(OpenWorldManager).GetField("playerSpawn", BindingFlags.Instance | BindingFlags.NonPublic);
            Transform spawn = spawnField == null ? null : spawnField.GetValue(manager) as Transform;
            if (spawn == null)
            {
                Fail("The manager has no reset spawn transform.");
                yield break;
            }
            Vector3 resetTarget = spawn.position;
            MethodInfo reset = typeof(OpenWorldManager).GetMethod("ResetPlayer", BindingFlags.Instance | BindingFlags.NonPublic);
            if (reset == null)
            {
                Fail("The manager reset method is missing.");
                yield break;
            }
            try { reset.Invoke(manager, null); }
            catch (Exception exception)
            {
                Fail("ResetPlayer threw: " + exception.Message);
                yield break;
            }
            yield return new WaitForSeconds(.75f);
            float horizontalError = Vector2.Distance(new Vector2(resetTarget.x, resetTarget.z),
                new Vector2(car.transform.position.x, car.transform.position.z));
            float heightError = Mathf.Abs(resetTarget.y - car.transform.position.y);
            bool road = HasRoadBelow(car.transform.position, trackLayer, 3f);
            Debug.Log("VELOCITY RUSH reset: horizontal error=" + horizontalError.ToString("0.00") +
                " m, height error=" + heightError.ToString("0.00") + " m, roadHit=" + road + ".");
            if (horizontalError > .75f || heightError > 3f || !road)
                Fail("Reset did not return the car to the same road surface pose.");
        }

        private static bool HasRoadBelow(Vector3 position, int trackLayer, float tolerance)
        {
            float originY = Mathf.Max(200f, position.y + 100f);
            Vector3 origin = new Vector3(position.x, originY, position.z);
            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, originY + 100f,
                    1 << trackLayer, QueryTriggerInteraction.Ignore)) return false;
            return Mathf.Abs(hit.point.y - position.y) <= tolerance;
        }

        private void Fail(string message)
        {
            failures++;
            Debug.LogError("VELOCITY RUSH validation FAIL: " + message);
        }
    }
}
#endif
