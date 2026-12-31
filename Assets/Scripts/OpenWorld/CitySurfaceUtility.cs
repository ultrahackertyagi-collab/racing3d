using UnityEngine;

namespace VelocityRush.OpenWorld
{
    /// <summary>
    /// Shared classification for imported city surfaces and their generated collider layout.
    /// glTFast can combine several glTF primitives into one Unity mesh when their vertex layouts match.
    /// The editor import creates collider-only meshes per submesh; visual meshes are not split.
    /// </summary>
    public static class CitySurfaceUtility
    {
        public const string GeneratedColliderPrefix = "CitySurfaceCollider_";

        public static bool IsGroundOrRoad(Transform candidate, Transform cityRoot)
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

        public static bool IsRoadOrBridge(Transform candidate, Transform cityRoot)
        {
            for (Transform current = candidate; current != null; current = current.parent)
            {
                string name = current.name;
                if (name.StartsWith("Road", System.StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("Bridge", System.StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("Highway", System.StringComparison.OrdinalIgnoreCase))
                    return true;
                if (current == cityRoot) break;
            }
            return false;
        }

        public static bool IsWaterMaterial(Material material)
        {
            return material != null &&
                material.name.StartsWith("Water", System.StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsWaterSurface(MeshFilter filter)
        {
            MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
            if (renderer == null) return false;
            Material[] materials = renderer.sharedMaterials;
            if (materials == null || materials.Length == 0) return false;

            bool hasMaterial = false;
            foreach (Material material in materials)
            {
                if (material == null || !IsWaterMaterial(material)) return false;
                hasMaterial = true;
            }
            return hasMaterial;
        }

        public static bool IsDrivableSurface(MeshFilter filter, Transform root)
        {
            if (!IsGroundOrRoad(filter.transform, root)) return false;
            MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
            if (renderer == null) return false;
            Material[] materials = renderer.sharedMaterials;
            if (materials == null || materials.Length == 0) return false;

            bool road = IsRoadOrBridge(filter.transform, root);
            foreach (Material material in materials)
            {
                if (IsDrivableMaterial(material, road)) return true;
            }
            return false;
        }

        public static bool IsDrivableMaterial(Material material, bool road)
        {
            if (IsWaterMaterial(material) || material == null) return false;
            string name = material.name;
            // Never infer that a whole parent Road/Bridge node is asphalt. In particular,
            // sidewalks, curbs, railings and other ground details remain physical but not Track.
            if (name.IndexOf("sidewalk", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.StartsWith("Walk", System.StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Curb", System.StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Lawn", System.StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Plaza", System.StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Edge", System.StringComparison.OrdinalIgnoreCase)) return false;
            if (name.StartsWith("Asphalt", System.StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Paint", System.StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Road", System.StringComparison.OrdinalIgnoreCase)) return true;
            // Miami's bridge deck uses Matte; Stone and Metal also occur in railings and
            // side details, so they must not inherit drivability from the Bridges parent.
            return road && (name.StartsWith("Matte", System.StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Deck", System.StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Concrete", System.StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Bridge", System.StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Highway", System.StringComparison.OrdinalIgnoreCase));
        }

        public static bool IsGeneratedSurfaceCollider(Collider collider)
        {
            return collider != null && collider.gameObject.name.StartsWith(
                GeneratedColliderPrefix, System.StringComparison.Ordinal);
        }

        public static bool HasGeneratedSurfaceColliders(MeshFilter filter)
        {
            if (filter == null) return false;
            foreach (Transform child in filter.transform)
            {
                MeshCollider collider = child.GetComponent<MeshCollider>();
                if (IsGeneratedSurfaceCollider(collider)) return true;
            }
            return false;
        }

        public static int GetGeneratedSubmeshIndex(Collider collider)
        {
            if (!IsGeneratedSurfaceCollider(collider)) return -1;
            string name = collider.gameObject.name;
            int start = GeneratedColliderPrefix.Length;
            int end = name.IndexOf('_', start);
            if (end < 0) end = name.Length;
            int index;
            return int.TryParse(name.Substring(start, end - start), out index) ? index : -1;
        }
    }
}
