using System;
using System.Collections.Generic;
using UnityEngine;

namespace VelocityRush.Polish
{
    /// <summary>
    /// Deterministic Bridson Poisson-disc scattering on XZ surfaces. Generation happens once,
    /// never in Update, and only objects created by this component are cleared on regeneration.
    /// Assign an art prefab; no primitive vegetation is silently substituted.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(200)]
    public sealed class PoissonScatter : MonoBehaviour
    {
        [Header("Content")]
        [SerializeField] private GameObject prefab;
        [SerializeField, Min(1)] private int maxPoints = 128;
        [SerializeField] private bool generateOnStart = true;
        [SerializeField] private bool alignToNormal = true;
        [SerializeField] private Vector2 scaleRange = new Vector2(.75f, 1.25f);

        [Header("Region")]
        [Tooltip("World-space offset from this transform to the center of the XZ scatter region.")]
        [SerializeField] private Vector3 center = Vector3.zero;
        [SerializeField] private Vector2 size = new Vector2(80f, 80f);
        [SerializeField, Min(.1f)] private float minDistance = 3f;
        [SerializeField] private int seed = 12345;

        [Header("Surface sampling")]
        [SerializeField] private LayerMask surfaceMask = ~0;
        [SerializeField] private LayerMask avoidMask;
        [SerializeField] private bool avoidTrackLayer = true;
        [SerializeField] private bool allowTrackSurface;
        [SerializeField, Min(.1f)] private float raycastHeight = 100f;
        [SerializeField, Range(0f, 1f)] private float minSurfaceNormal = .55f;
        [SerializeField] private bool useFallbackSurface = true;
        [SerializeField] private float fallbackHeight;

        [Header("Perlin density")]
        [SerializeField] private bool usePerlinDensity = true;
        [SerializeField, Min(.0001f)] private float densityScale = .08f;
        [SerializeField, Range(0f, 1f)] private float densityThreshold = .1f;

        private readonly List<GameObject> generated = new List<GameObject>();
        private Transform generatedRoot;

        public int GeneratedCount => generated.Count;
        public GameObject Prefab => prefab;

        private void Start()
        {
            if (generateOnStart) Scatter();
        }

        [ContextMenu("Scatter Now")]
        public void Scatter()
        {
            if (prefab == null)
            {
                Debug.LogWarning("PoissonScatter needs an art prefab assigned on " + name + ".", this);
                return;
            }

            Physics.SyncTransforms();
            EnsureGeneratedRoot();
            ClearGeneratedChildren();

            Vector3 worldCenter = GetWorldCenter();
            Vector2 regionSize = new Vector2(Mathf.Max(.1f, size.x), Mathf.Max(.1f, size.y));
            Vector2 minimum = new Vector2(worldCenter.x - regionSize.x * .5f, worldCenter.z - regionSize.y * .5f);
            float spacing = Mathf.Max(.1f, minDistance);
            System.Random random = new System.Random(seed);
            PointGrid grid = new PointGrid(minimum, regionSize, spacing);
            List<Vector2> points = new List<Vector2>();
            List<int> active = new List<int>();

            Vector2 first = minimum + new Vector2((float)random.NextDouble() * regionSize.x, (float)random.NextDouble() * regionSize.y);
            grid.Add(first, points);
            active.Add(0);

            while (active.Count > 0 && points.Count < Mathf.Max(1, maxPoints))
            {
                int activeIndex = random.Next(active.Count);
                Vector2 origin = points[active[activeIndex]];
                bool found = false;
                for (int attempt = 0; attempt < 30; attempt++)
                {
                    float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                    float radius = spacing * (1f + (float)random.NextDouble());
                    Vector2 candidate = origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                    if (candidate.x < minimum.x || candidate.x > minimum.x + regionSize.x ||
                        candidate.y < minimum.y || candidate.y > minimum.y + regionSize.y) continue;
                    if (!grid.IsFarEnough(candidate, points)) continue;
                    grid.Add(candidate, points);
                    active.Add(points.Count - 1);
                    found = true;
                    break;
                }
                if (!found) active.RemoveAt(activeIndex);
            }

            for (int i = 0; i < points.Count; i++)
            {
                if (!TryGetSurface(points[i], out Vector3 position, out Vector3 normal)) continue;
                float yaw = (float)random.NextDouble() * 360f;
                Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
                if (alignToNormal) rotation = Quaternion.FromToRotation(Vector3.up, normal) * rotation;
                float scale = Mathf.Lerp(scaleRange.x, scaleRange.y, (float)random.NextDouble());
                GameObject instance = Instantiate(prefab, position, rotation);
                instance.name = prefab.name + "_Poisson_" + generated.Count;
                instance.transform.SetParent(generatedRoot, true);
                instance.transform.localScale = prefab.transform.localScale * scale;
                generated.Add(instance);
            }
        }

        public void ClearScatter()
        {
            EnsureGeneratedRoot();
            ClearGeneratedChildren();
        }

        private bool TryGetSurface(Vector2 point, out Vector3 position, out Vector3 normal)
        {
            position = new Vector3(point.x, GetWorldCenter().y + fallbackHeight, point.y);
            normal = Vector3.up;
            Vector3 origin = new Vector3(point.x, GetWorldCenter().y + raycastHeight, point.y);
            bool hitSurface = Physics.Raycast(origin, Vector3.down, out RaycastHit hit, raycastHeight * 2f,
                surfaceMask.value, QueryTriggerInteraction.Ignore);
            if (hitSurface)
            {
                int layer = hit.collider.gameObject.layer;
                int trackLayer = LayerMask.NameToLayer("Track");
                if ((avoidTrackLayer && layer == trackLayer) || (avoidMask.value & (1 << layer)) != 0) return false;
                if (!allowTrackSurface && IsTrackSurface(hit.collider.gameObject.name)) return false;
                if (Vector3.Dot(hit.normal, Vector3.up) < minSurfaceNormal) return false;
                position = hit.point;
                normal = hit.normal;
            }
            else if (!useFallbackSurface)
            {
                return false;
            }

            if (usePerlinDensity && PerlinNoiseUtility.Noise2D(point * densityScale, seed) < densityThreshold) return false;
            return true;
        }

        private static bool IsTrackSurface(string objectName)
        {
            string value = objectName.ToLowerInvariant();
            return value.Contains("road") || value.Contains("track") || value.Contains("ramp") ||
                value.Contains("landing") || value.Contains("startline") || value.Contains("finish");
        }

        private Vector3 GetWorldCenter() => transform.position + center;

        private void EnsureGeneratedRoot()
        {
            generatedRoot = transform.Find("PoissonScatterGenerated");
            if (generatedRoot != null) return;
            GameObject root = new GameObject("PoissonScatterGenerated");
            root.transform.SetParent(transform, false);
            generatedRoot = root.transform;
        }

        private void ClearGeneratedChildren()
        {
            generated.Clear();
            if (generatedRoot == null) return;
            for (int i = generatedRoot.childCount - 1; i >= 0; i--)
            {
                GameObject child = generatedRoot.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(.2f, .8f, 1f, .8f);
            Gizmos.DrawWireCube(GetWorldCenter(), new Vector3(Mathf.Max(.1f, size.x), 1f, Mathf.Max(.1f, size.y)));
        }

        private sealed class PointGrid
        {
            private readonly float minimumX;
            private readonly float minimumZ;
            private readonly float cellSize;
            private readonly float spacingSquared;
            private readonly int width;
            private readonly int height;
            private readonly int[,] cells;

            public PointGrid(Vector2 minimum, Vector2 regionSize, float spacing)
            {
                minimumX = minimum.x;
                minimumZ = minimum.y;
                cellSize = spacing / Mathf.Sqrt(2f);
                spacingSquared = spacing * spacing;
                width = Mathf.Max(1, Mathf.CeilToInt(regionSize.x / cellSize) + 1);
                height = Mathf.Max(1, Mathf.CeilToInt(regionSize.y / cellSize) + 1);
                cells = new int[width, height];
                for (int x = 0; x < width; x++)
                    for (int z = 0; z < height; z++) cells[x, z] = -1;
            }

            public bool IsFarEnough(Vector2 point, List<Vector2> points)
            {
                int cellX = CellX(point.x);
                int cellZ = CellZ(point.y);
                int range = Mathf.CeilToInt(1f / Mathf.Sqrt(.5f));
                for (int x = Mathf.Max(0, cellX - range); x <= Mathf.Min(width - 1, cellX + range); x++)
                {
                    for (int z = Mathf.Max(0, cellZ - range); z <= Mathf.Min(height - 1, cellZ + range); z++)
                    {
                        int index = cells[x, z];
                        if (index >= 0 && (points[index] - point).sqrMagnitude < spacingSquared) return false;
                    }
                }
                return true;
            }

            public void Add(Vector2 point, List<Vector2> points)
            {
                int index = points.Count;
                points.Add(point);
                cells[CellX(point.x), CellZ(point.y)] = index;
            }

            private int CellX(float x) => Mathf.Clamp(Mathf.FloorToInt((x - minimumX) / cellSize), 0, width - 1);
            private int CellZ(float z) => Mathf.Clamp(Mathf.FloorToInt((z - minimumZ) / cellSize), 0, height - 1);
        }
    }
}
