using System.Collections.Generic;
using UnityEngine;

namespace VelocityRush.OpenWorld
{
    internal delegate bool OpenWorldSurfaceSampler(Vector3 position, out Vector3 surface);

    /// <summary>
    /// A small road graph sampled from the actual physics colliders. Authored positions are hints,
    /// never assumed road heights. Edges are accepted only when a downward road raycast succeeds
    /// along the complete segment and no solid obstacle is above that road.
    /// </summary>
    internal sealed class OpenWorldRoadGraph
    {
        private sealed class Node
        {
            public Vector3 Position;
            public int X;
            public int Z;
        }

        private sealed class Frame
        {
            public int Node;
            public int NextEdge;
            public Frame(int node) { Node = node; NextEdge = 0; }
        }

        private readonly List<Node> nodes = new List<Node>();
        private readonly Dictionary<long, int> lookup = new Dictionary<long, int>();
        private readonly List<int[]> edges = new List<int[]>();
        private readonly OpenWorldSurfaceSampler sampler;
        private readonly Bounds bounds;
        private readonly float spacing;
        private readonly float heightTolerance;

        private OpenWorldRoadGraph(Bounds bounds, float spacing, OpenWorldSurfaceSampler sampler)
        {
            this.bounds = bounds;
            this.spacing = spacing;
            this.sampler = sampler;
            heightTolerance = Mathf.Max(2f, spacing * .35f);
        }

        public int Count => nodes.Count;

        public static OpenWorldRoadGraph Build(Bounds bounds, float spacing, OpenWorldSurfaceSampler sampler)
        {
            if (sampler == null || bounds.size.x < .1f || bounds.size.z < .1f) return null;
            spacing = Mathf.Clamp(spacing, 4f, 16f);
            OpenWorldRoadGraph graph = new OpenWorldRoadGraph(bounds, spacing, sampler);
            int minX = Mathf.FloorToInt(bounds.min.x / spacing);
            int maxX = Mathf.CeilToInt(bounds.max.x / spacing);
            int minZ = Mathf.FloorToInt(bounds.min.z / spacing);
            int maxZ = Mathf.CeilToInt(bounds.max.z / spacing);
            float queryHeight = bounds.max.y + 25f;

            for (int z = minZ; z <= maxZ; z++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    Vector3 query = new Vector3(x * spacing, queryHeight, z * spacing);
                    if (!sampler(query, out Vector3 surface)) continue;
                    int index = graph.nodes.Count;
                    graph.nodes.Add(new Node { Position = surface, X = x, Z = z });
                    graph.lookup.Add(Key(x, z), index);
                    graph.edges.Add(null);
                }
            }
            if (graph.nodes.Count < 3) return null;

            // Connect only neighboring samples with a continuously drivable segment. In
            // particular, do not connect two road pieces across a building or a vertical gap.
            for (int i = 0; i < graph.nodes.Count; i++)
            {
                Node node = graph.nodes[i];
                List<int> connected = new List<int>(8);
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        if (!graph.lookup.TryGetValue(Key(node.X + dx, node.Z + dz), out int other)) continue;
                        if (other == i || !graph.CanDriveSegment(node.Position, graph.nodes[other].Position)) continue;
                        connected.Add(other);
                    }
                }
                graph.edges[i] = connected.ToArray();
            }
            return graph;
        }

        public bool TryResolve(Vector3 hint, float maxDistance, out Vector3 position)
        {
            int index = FindNearestNode(hint, maxDistance);
            if (index < 0)
            {
                position = Vector3.zero;
                return false;
            }
            position = nodes[index].Position;
            return true;
        }

        /// <summary>
        /// Connects authored hints with shortest road paths. If those hints are not on one
        /// connected road network, a simple cycle in the sampled network is used instead.
        /// </summary>
        public bool TryBuildRoute(IList<Vector3> hints, bool closed, float snapDistance,
            out Vector3[] route, out string error)
        {
            route = null;
            error = string.Empty;
            if (hints == null || hints.Count == 0)
            {
                error = "No route hints were supplied.";
                return false;
            }

            List<int> hintNodes = new List<int>(hints.Count);
            bool allHintsResolved = true;
            foreach (Vector3 hint in hints)
            {
                int index = FindNearestNode(hint, snapDistance);
                if (index < 0)
                {
                    allHintsResolved = false;
                    break;
                }
                hintNodes.Add(index);
            }

            if (allHintsResolved && hintNodes.Count > 1)
            {
                List<int> path = new List<int>();
                bool connected = true;
                int segments = closed ? hintNodes.Count : hintNodes.Count - 1;
                for (int i = 0; i < segments; i++)
                {
                    int from = hintNodes[i];
                    int to = hintNodes[(i + 1) % hintNodes.Count];
                    List<int> segment = FindPath(from, to);
                    if (segment == null)
                    {
                        connected = false;
                        break;
                    }
                    AppendPath(path, segment);
                }
                if (connected && path.Count > 1)
                {
                    List<Vector3> points = SimplifyPath(path, hintNodes);
                    if (closed && points.Count > 1 && SamePoint(points[0], points[points.Count - 1]))
                        points.RemoveAt(points.Count - 1);
                    if (points.Count >= (closed ? 3 : 2) &&
                        HasDistinctPoints(points, closed ? points.Count : 2) && CanDriveRoute(points, closed))
                    {
                        route = points.ToArray();
                        return true;
                    }
                }
            }

            // A rectangular hint can land on different disconnected fragments. Use an actual
            // cycle rather than returning points that happen to have individual raycast hits.
            List<int> cycle = FindCycle();
            if (cycle != null && cycle.Count > 1)
            {
                List<Vector3> rawCycle = new List<Vector3>(cycle.Count);
                foreach (int index in cycle) rawCycle.Add(nodes[index].Position);
                if (rawCycle.Count > 1 && SamePoint(rawCycle[0], rawCycle[rawCycle.Count - 1]))
                    rawCycle.RemoveAt(rawCycle.Count - 1);
                List<Vector3> simplified = SimplifyPath(cycle, null);
                if (simplified.Count > 1 && SamePoint(simplified[0], simplified[simplified.Count - 1]))
                    simplified.RemoveAt(simplified.Count - 1);
                // A closed cycle must retain at least three distinct points. If simplification
                // would make it a back-and-forth segment, keep the ordered raw cycle instead.
                List<Vector3> points = HasDistinctPoints(simplified, 3) ? simplified : rawCycle;
                if (!closed && points.Count > 2)
                    points = SelectEvenlySpaced(points, Mathf.Min(5, points.Count));
                if (points.Count >= (closed ? 3 : 2) &&
                    HasDistinctPoints(points, closed ? points.Count : 2) && CanDriveRoute(points, closed))
                {
                    route = points.ToArray();
                    error = "The authored route was not connected; using a generated road cycle.";
                    return true;
                }
            }

            error = closed
                ? "No closed route could be formed from the imported road colliders."
                : "The mission hints could not be connected by the imported road colliders.";
            return false;
        }

        private int FindNearestNode(Vector3 position, float maxDistance)
        {
            float bestDistance = maxDistance * maxDistance;
            int best = -1;
            for (int i = 0; i < nodes.Count; i++)
            {
                Vector3 point = nodes[i].Position;
                float dx = point.x - position.x;
                float dz = point.z - position.z;
                float distance = dx * dx + dz * dz;
                if (distance > bestDistance) continue;
                bestDistance = distance;
                best = i;
            }
            return best;
        }

        private List<int> FindPath(int start, int goal)
        {
            if (start == goal) return new List<int> { start };
            int[] previous = new int[nodes.Count];
            for (int i = 0; i < previous.Length; i++) previous[i] = -1;
            Queue<int> queue = new Queue<int>();
            previous[start] = start;
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                foreach (int next in edges[current])
                {
                    if (previous[next] >= 0) continue;
                    previous[next] = current;
                    if (next == goal)
                    {
                        List<int> path = new List<int>();
                        int cursor = goal;
                        while (true)
                        {
                            path.Add(cursor);
                            if (cursor == start) break;
                            cursor = previous[cursor];
                        }
                        path.Reverse();
                        return path;
                    }
                    queue.Enqueue(next);
                }
            }
            return null;
        }

        private static void AppendPath(List<int> destination, List<int> segment)
        {
            int start = destination.Count > 0 && segment.Count > 0 && destination[destination.Count - 1] == segment[0] ? 1 : 0;
            for (int i = start; i < segment.Count; i++) destination.Add(segment[i]);
        }

        private List<Vector3> SimplifyPath(List<int> path, IList<int> requiredNodes)
        {
            List<Vector3> points = new List<Vector3>(path.Count);
            foreach (int index in path) points.Add(nodes[index].Position);
            if (points.Count <= 2) return points;

            List<Vector3> result = new List<Vector3>();
            result.Add(points[0]);
            int anchor = 0;
            while (anchor < points.Count - 1)
            {
                int next = anchor + 1;
                for (int candidate = points.Count - 1; candidate > anchor + 1; candidate--)
                {
                    // The last point of a closed path is its start. Never use that zero-length
                    // candidate to skip the entire loop during simplification.
                    if (SamePoint(points[anchor], points[candidate])) continue;
                    if (Vector3.Distance(points[anchor], points[candidate]) > spacing * 8f) continue;
                    if (SkipsRequiredNode(path, anchor, candidate, requiredNodes)) continue;
                    if (!CanDriveSegment(points[anchor], points[candidate])) continue;
                    next = candidate;
                    break;
                }
                result.Add(points[next]);
                anchor = next;
            }
            return result;
        }

        private static bool SkipsRequiredNode(List<int> path, int anchor, int candidate, IList<int> requiredNodes)
        {
            if (requiredNodes == null) return false;
            for (int i = anchor + 1; i < candidate; i++)
            {
                foreach (int required in requiredNodes)
                    if (path[i] == required) return true;
            }
            return false;
        }

        private bool CanDriveRoute(IList<Vector3> points, bool closed)
        {
            if (points == null || points.Count < 2) return false;
            for (int i = 0; i < points.Count - 1; i++)
                if (!CanDriveSegment(points[i], points[i + 1])) return false;
            return !closed || CanDriveSegment(points[points.Count - 1], points[0]);
        }

        private bool CanDriveSegment(Vector3 from, Vector3 to)
        {
            float distance = Vector3.Distance(from, to);
            if (distance < .01f) return true;
            int steps = Mathf.Max(1, Mathf.CeilToInt(distance / Mathf.Max(1f, spacing * .25f)));
            Vector3 previous = from;
            for (int i = 1; i <= steps; i++)
            {
                Vector3 expected = Vector3.Lerp(from, to, (float)i / steps);
                Vector3 query = new Vector3(expected.x, bounds.max.y + 25f, expected.z);
                if (!sampler(query, out Vector3 surface)) return false;
                if (Mathf.Abs(surface.y - previous.y) > heightTolerance) return false;
                previous = surface;
            }
            return true;
        }

        private List<int> FindCycle()
        {
            int[] state = new int[nodes.Count];
            int[] parent = new int[nodes.Count];
            for (int i = 0; i < parent.Length; i++) parent[i] = -1;

            for (int root = 0; root < nodes.Count; root++)
            {
                if (state[root] != 0 || edges[root].Length == 0) continue;
                Stack<Frame> stack = new Stack<Frame>();
                state[root] = 1;
                parent[root] = root;
                stack.Push(new Frame(root));
                while (stack.Count > 0)
                {
                    Frame frame = stack.Peek();
                    int[] adjacent = edges[frame.Node];
                    if (frame.NextEdge >= adjacent.Length)
                    {
                        state[frame.Node] = 2;
                        stack.Pop();
                        continue;
                    }
                    int next = adjacent[frame.NextEdge++];
                    if (next == parent[frame.Node]) continue;
                    if (state[next] == 1)
                    {
                        List<int> cycle = new List<int>();
                        int cursor = frame.Node;
                        cycle.Add(cursor);
                        while (cursor != next)
                        {
                            cursor = parent[cursor];
                            if (cursor < 0) break;
                            cycle.Add(cursor);
                        }
                        if (cycle[cycle.Count - 1] != next) continue;
                        cycle.Reverse();
                        cycle.Add(next);
                        return cycle;
                    }
                    if (state[next] != 0) continue;
                    state[next] = 1;
                    parent[next] = frame.Node;
                    stack.Push(new Frame(next));
                }
            }
            return null;
        }

        private static List<Vector3> SelectEvenlySpaced(List<Vector3> points, int count)
        {
            List<Vector3> result = new List<Vector3>(count);
            for (int i = 0; i < count; i++)
            {
                int index = Mathf.RoundToInt((float)i * (points.Count - 1) / Mathf.Max(1, count - 1));
                result.Add(points[index]);
            }
            return result;
        }

        private static bool SamePoint(Vector3 a, Vector3 b)
        {
            return (a - b).sqrMagnitude < .0001f;
        }

        private static bool HasDistinctPoints(List<Vector3> points, int required)
        {
            int distinct = 0;
            for (int i = 0; i < points.Count; i++)
            {
                bool seen = false;
                for (int j = 0; j < i; j++)
                    if (SamePoint(points[i], points[j])) { seen = true; break; }
                if (!seen) distinct++;
                if (distinct >= required) return true;
            }
            return false;
        }

        private static long Key(int x, int z)
        {
            return ((long)x << 32) | (uint)z;
        }
    }
}
