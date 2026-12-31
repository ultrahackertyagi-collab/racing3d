using System;
using System.Collections.Generic;
using UnityEngine;

namespace VelocityRush.Polish
{
    /// <summary>
    /// Wheel/suspension presentation IK. WheelColliders remain authoritative for physics.
    /// The normal Visual child follows the collider pose; optional two-bone strut chains can
    /// be assigned in the Inspector or discovered from named bones below each wheel.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public sealed class CarWheelIkController : MonoBehaviour
    {
        [Serializable]
        public sealed class SuspensionLink
        {
            public WheelCollider wheel;
            [Tooltip("Upper bone; its local up axis points toward the middle joint.")]
            public Transform upper;
            [Tooltip("Middle bone; its local up axis points toward the end effector.")]
            public Transform middle;
            public Transform endEffector;
            public Transform pole;
        }

        [SerializeField] private SuspensionLink[] suspensionLinks = new SuspensionLink[0];
        [SerializeField] private bool alignWheelVisuals = true;
        [SerializeField, Range(0f, 1f)] private float groundAlignment = .25f;
        [SerializeField] private bool solveSuspensionLinks = true;

        private WheelCollider[] wheels = new WheelCollider[0];
        private Transform[] wheelVisuals = new Transform[0];
        private Quaternion[] wheelVisualOffsets = new Quaternion[0];

        private void Awake()
        {
            CacheWheels();
            DiscoverSuspensionLinks();
        }

        private void LateUpdate()
        {
            if (wheels == null || wheels.Length == 0 || wheelVisuals == null || wheelVisuals.Length != wheels.Length) CacheWheels();
            for (int i = 0; i < wheels.Length; i++)
            {
                WheelCollider wheel = wheels[i];
                if (wheel == null) continue;
                wheel.GetWorldPose(out Vector3 position, out Quaternion rotation);
                if (alignWheelVisuals && wheelVisuals[i] != null)
                {
                    Quaternion visualRotation = GetVisualRotation(wheel, rotation) * wheelVisualOffsets[i];
                    wheelVisuals[i].SetPositionAndRotation(position, visualRotation);
                }
                SolveLinks(wheel, position);
            }
        }

        private void CacheWheels()
        {
            wheels = GetComponentsInChildren<WheelCollider>(true);
            wheelVisuals = new Transform[wheels.Length];
            wheelVisualOffsets = new Quaternion[wheels.Length];
            for (int i = 0; i < wheels.Length; i++)
            {
                wheelVisuals[i] = wheels[i] != null ? wheels[i].transform.Find("Visual") : null;
                wheelVisualOffsets[i] = Quaternion.identity;
                if (wheels[i] == null || wheelVisuals[i] == null) continue;
                wheelVisualOffsets[i] = Quaternion.Inverse(wheels[i].transform.rotation) * wheelVisuals[i].rotation;
            }
        }

        private Quaternion GetVisualRotation(WheelCollider wheel, Quaternion rotation)
        {
            if (!wheel.GetGroundHit(out WheelHit hit) || groundAlignment <= 0f) return rotation;
            Quaternion aligned = Quaternion.FromToRotation(Vector3.up, hit.normal) * rotation;
            return Quaternion.Slerp(rotation, aligned, groundAlignment);
        }

        [ContextMenu("Discover Suspension Links")]
        public void DiscoverSuspensionLinks()
        {
            CacheWheels();
            if (suspensionLinks != null && suspensionLinks.Length > 0) return;
            List<SuspensionLink> discovered = new List<SuspensionLink>();
            for (int i = 0; i < wheels.Length; i++)
            {
                WheelCollider wheel = wheels[i];
                if (wheel == null) continue;
                Transform upper = FindNamedBone(wheel.transform, "suspensionupper", "upperbone", "upper");
                Transform middle = FindNamedBone(wheel.transform, "suspensionmiddle", "middlebone", "middle");
                Transform end = FindNamedBone(wheel.transform, "suspensionend", "endeffector", "wheelend", "end");
                if (upper == null || middle == null || end == null) continue;
                Transform pole = FindNamedBone(wheel.transform, "suspensionpole", "pole");
                discovered.Add(new SuspensionLink
                {
                    wheel = wheel,
                    upper = upper,
                    middle = middle,
                    endEffector = end,
                    pole = pole
                });
            }
            suspensionLinks = discovered.ToArray();
        }

        private static Transform FindNamedBone(Transform root, params string[] names)
        {
            Transform[] candidates = root.GetComponentsInChildren<Transform>(true);
            for (int n = 0; n < names.Length; n++)
            {
                for (int i = 0; i < candidates.Length; i++)
                {
                    string normalized = candidates[i].name.Replace(" ", "").Replace("_", "").ToLowerInvariant();
                    if (normalized == names[n] || normalized.EndsWith(names[n], StringComparison.Ordinal)) return candidates[i];
                }
            }
            return null;
        }

        private void SolveLinks(WheelCollider wheel, Vector3 wheelPosition)
        {
            if (!solveSuspensionLinks || suspensionLinks == null) return;
            for (int i = 0; i < suspensionLinks.Length; i++)
            {
                SuspensionLink link = suspensionLinks[i];
                if (link == null || link.wheel != wheel || link.upper == null || link.middle == null || link.endEffector == null) continue;
                Transform pole = link.pole != null ? link.pole : transform;
                TwoBoneIkSolver.Solve(link.upper, link.middle, link.endEffector, wheelPosition, pole.position);
            }
        }
    }
}
