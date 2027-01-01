#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using VelocityRush.OpenWorld;

namespace VelocityRush.EditorTools
{
    /// <summary>
    /// Builds collision-only submesh objects for imported city surfaces. The visual mesh and
    /// hierarchy stay intact, while each material gets an independent collider and layer.
    /// </summary>
    internal static class CitySurfaceColliderFactory
    {
        public static List<Mesh> Create(MeshFilter filter, Transform cityRoot, int trackLayer)
        {
            List<Mesh> meshes = new List<Mesh>();
            List<GameObject> objects = new List<GameObject>();
            try
            {
                Mesh source = filter.sharedMesh;
                if (source == null) return meshes;
                MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
                Material[] materials = renderer != null ? renderer.sharedMaterials : null;
                bool road = CitySurfaceUtility.IsRoadOrBridge(filter.transform, cityRoot);
                int physicalLayer = trackLayer >= 0 && filter.gameObject.layer == trackLayer
                    ? 0 : filter.gameObject.layer;
                string filterKey = GetFilterKey(filter, cityRoot);
                bool hasCollision = false;

                for (int i = 0; i < source.subMeshCount; i++)
                {
                    Material material = materials != null && i < materials.Length ? materials[i] : null;
                    SubMeshDescriptor descriptor = source.GetSubMesh(i);
                    if (descriptor.topology != MeshTopology.Triangles || descriptor.indexCount == 0)
                    {
                        if (!CitySurfaceUtility.IsWaterMaterial(material))
                            throw new NotSupportedException("City surface submesh " + i + " is not triangles: " + filter.name);
                        continue;
                    }
                    // Water remains visible but has no physical or route collider. Other
                    // submeshes are kept separate so sidewalks cannot become road waypoints.
                    if (CitySurfaceUtility.IsWaterMaterial(material)) continue;

                    string materialName = material != null ? material.name : "Default";
                    // The stable hierarchy key makes the eventual .asset path repeatable when
                    // the importer is run again. BaseVertex is applied explicitly when reading indices.
                    string collisionName = "CityCollision_" + i + "_" + filterKey + "_" + materialName;
                    Mesh collision = CreateCollisionMesh(source, i, collisionName);
                    meshes.Add(collision);

                    GameObject child = new GameObject(CitySurfaceUtility.GeneratedColliderPrefix +
                        i + "_" + SafeName(filterKey) + "_" + SafeName(materialName));
                    objects.Add(child);
                    child.transform.SetParent(filter.transform, false);
                    bool drivable = CitySurfaceUtility.IsDrivableMaterial(material, road);
                    child.layer = drivable && trackLayer >= 0 ? trackLayer : physicalLayer;
                    MeshCollider collider = child.AddComponent<MeshCollider>();
                    collider.sharedMesh = collision;
                    collider.convex = false;
                    collider.isTrigger = false;
                    collider.enabled = true;
                    hasCollision = true;
                }

                if (!hasCollision && !CitySurfaceUtility.IsWaterSurface(filter))
                    throw new InvalidOperationException("No usable triangular city surface collider was created for " + filter.name);
                return meshes;
            }
            catch
            {
                foreach (GameObject obj in objects)
                    if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
                foreach (Mesh mesh in meshes)
                    if (mesh != null) UnityEngine.Object.DestroyImmediate(mesh);
                throw;
            }
        }

        private static string GetFilterKey(MeshFilter filter, Transform cityRoot)
        {
            List<string> parts = new List<string>();
            for (Transform current = filter.transform; current != null && current != cityRoot; current = current.parent)
                parts.Add(current.name + "[" + current.GetSiblingIndex() + "]");
            parts.Reverse();
            return string.Join("/", parts.ToArray());
        }

        private static string SafeName(string value)
        {
            return value.Replace('/', '_').Replace('\\', '_').Replace(' ', '_');
        }

        private static Mesh CreateCollisionMesh(Mesh source, int submesh, string name)
        {
            // glTFast can discard CPU mesh data after import. The editor-only MeshUtility
            // snapshot bypasses that read/write check, so collision generation does not depend
            // on a global GLTFAST_KEEP_MESH_DATA define or on Player import readability.
            Vector3[] sourceVertices = Array.Empty<Vector3>();
            int[] sourceTriangles = Array.Empty<int>();
            using (Mesh.MeshDataArray dataArray = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(source))
            {
                Mesh.MeshData data = dataArray[0];
                var vertexData = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
                var indexData = new NativeArray<int>(data.GetSubMesh(submesh).indexCount, Allocator.Temp);
                try
                {
                    data.GetVertices(vertexData);
                    data.GetIndices(indexData, submesh, true);
                    sourceVertices = vertexData.ToArray();
                    sourceTriangles = indexData.ToArray();
                }
                finally
                {
                    vertexData.Dispose();
                    indexData.Dispose();
                }
            }
            if (sourceVertices.Length == 0 || sourceTriangles.Length == 0)
                throw new InvalidOperationException("Empty city surface mesh: " + name);

            int[] remap = new int[sourceVertices.Length];
            for (int i = 0; i < remap.Length; i++) remap[i] = -1;
            List<Vector3> vertices = new List<Vector3>(sourceTriangles.Length);
            List<int> triangles = new List<int>(sourceTriangles.Length);
            for (int i = 0; i < sourceTriangles.Length; i++)
            {
                int oldIndex = sourceTriangles[i];
                if (oldIndex < 0 || oldIndex >= sourceVertices.Length)
                    throw new InvalidOperationException("Invalid city surface vertex index: " + name);
                int newIndex = remap[oldIndex];
                if (newIndex < 0)
                {
                    newIndex = vertices.Count;
                    remap[oldIndex] = newIndex;
                    vertices.Add(sourceVertices[oldIndex]);
                }
                triangles.Add(newIndex);
            }

            Mesh collision = new Mesh
            {
                name = name,
                indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            try
            {
                collision.vertices = vertices.ToArray();
                collision.triangles = triangles.ToArray();
                collision.RecalculateBounds();
                // Keep a CPU copy for MeshCollider cooking in Editor and Player builds.
                collision.UploadMeshData(false);
                return collision;
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(collision);
                throw;
            }
        }
    }
}
#endif
