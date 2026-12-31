using UnityEngine;

namespace VelocityRush.Polish
{
    /// <summary>Allocates no objects: solves a two-bone chain using each bone's local up axis.</summary>
    public static class TwoBoneIkSolver
    {
        public static void Solve(Transform root, Transform middle, Transform end, Vector3 target, Vector3 poleTarget)
        {
            if (root == null || middle == null || end == null) return;
            Vector3 rootPosition = root.position;
            float upperLength = Vector3.Distance(rootPosition, middle.position);
            float lowerLength = Vector3.Distance(middle.position, end.position);
            if (upperLength < .0001f || lowerLength < .0001f) return;

            Vector3 toTarget = target - rootPosition;
            float targetDistance = toTarget.magnitude;
            if (targetDistance < .0001f) return;
            Vector3 direction = toTarget / targetDistance;
            float minimumDistance = Mathf.Abs(upperLength - lowerLength) + .001f;
            float maximumDistance = upperLength + lowerLength - .001f;
            if (maximumDistance <= minimumDistance) return;
            float distance = Mathf.Clamp(targetDistance, minimumDistance, maximumDistance);

            float cosine = Mathf.Clamp((upperLength * upperLength + distance * distance - lowerLength * lowerLength) /
                (2f * upperLength * distance), -1f, 1f);
            float sine = Mathf.Sqrt(Mathf.Max(0f, 1f - cosine * cosine));
            Vector3 poleDirection = poleTarget - rootPosition;
            poleDirection -= direction * Vector3.Dot(poleDirection, direction);
            if (poleDirection.sqrMagnitude < .0001f)
            {
                poleDirection = Vector3.Cross(direction, Vector3.up);
                if (poleDirection.sqrMagnitude < .0001f) poleDirection = Vector3.Cross(direction, Vector3.right);
            }
            poleDirection.Normalize();

            Vector3 middleDirection = direction * cosine + poleDirection * sine;
            Vector3 middlePosition = rootPosition + middleDirection * upperLength;
            Vector3 endPosition = rootPosition + direction * distance;
            PointBone(root, rootPosition, middlePosition);
            PointBone(middle, middlePosition, endPosition);
            end.position = endPosition;
        }

        private static void PointBone(Transform bone, Vector3 from, Vector3 to)
        {
            bone.position = from;
            Vector3 direction = to - from;
            if (direction.sqrMagnitude < .000001f) return;
            Quaternion delta = Quaternion.FromToRotation(bone.up, direction.normalized);
            bone.rotation = delta * bone.rotation;
        }
    }
}
