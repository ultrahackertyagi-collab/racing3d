using UnityEngine;
using VelocityRush.Cars;
using VelocityRush.Core;

namespace VelocityRush.CameraSystem
{
    public enum RaceCameraMode { Chase, Cinematic }

    /// <summary>Responsive camera without Cinemachine, keeping mobile dependency and CPU cost low.</summary>
    public class RaceCameraController : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private RaceCameraMode mode = RaceCameraMode.Chase;
        [SerializeField] private Vector3 chaseOffset = new Vector3(0f, 4.2f, -7.5f);
        [SerializeField] private Vector3 cinematicOffset = new Vector3(2.4f, 2.2f, -5f);
        [SerializeField] private float followSmoothTime = .16f;
        [SerializeField] private float rotationSharpness = 9f;
        [SerializeField] private float baseFov = 62f;
        [SerializeField] private float maxFov = 74f;

        private Vector3 velocity;
        private UnityEngine.Camera cachedCamera;
        private CarController car;

        private void Awake() => cachedCamera = GetComponent<UnityEngine.Camera>();

        private void OnEnable()
        {
            if (GameManager.Instance != null) GameManager.Instance.PlayerSpawned += SetTarget;
        }

        private void OnDisable()
        {
            if (GameManager.Instance != null) GameManager.Instance.PlayerSpawned -= SetTarget;
        }

        private void LateUpdate()
        {
            if (target == null && GameManager.Instance != null && GameManager.Instance.PlayerCar != null)
                SetTarget(GameManager.Instance.PlayerCar);
            if (target == null) return;

            FollowTarget(false);
            if (cachedCamera != null && car != null && car.Definition != null)
                cachedCamera.fieldOfView = Mathf.Lerp(baseFov, maxFov, Mathf.InverseLerp(0f, car.Definition.topSpeedKph, car.CurrentSpeedKph));
        }

        private void FollowTarget(bool snap)
        {
            Vector3 offset = mode == RaceCameraMode.Chase ? chaseOffset : cinematicOffset;
            Vector3 desiredPosition = target.TransformPoint(offset);
            if (snap)
            {
                transform.position = desiredPosition;
                velocity = Vector3.zero;
            }
            else
            {
                transform.position = Vector3.SmoothDamp(transform.position, desiredPosition, ref velocity, followSmoothTime);
            }

            Vector3 lookPoint = target.position + target.forward * (mode == RaceCameraMode.Chase ? 9f : 5f) + Vector3.up * 1.1f;
            Vector3 direction = lookPoint - transform.position;
            if (direction.sqrMagnitude < .0001f) return;
            Quaternion desiredRotation = Quaternion.LookRotation(direction, Vector3.up);
            transform.rotation = snap
                ? desiredRotation
                : Quaternion.Slerp(transform.rotation, desiredRotation, 1f - Mathf.Exp(-rotationSharpness * Time.deltaTime));
        }

        public void SetTarget(CarController controller)
        {
            car = controller;
            target = controller == null ? null : controller.transform;
            velocity = Vector3.zero;
            // Spawn happens after SnapToSurface, so the target pose is final. Snap once instead
            // of showing the old default camera pose while SmoothDamp catches up.
            if (target != null) FollowTarget(true);
        }

        public void ToggleMode()
        {
            mode = mode == RaceCameraMode.Chase ? RaceCameraMode.Cinematic : RaceCameraMode.Chase;
        }
    }
}
