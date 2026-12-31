using UnityEngine;

namespace VelocityRush.Polish
{
    /// <summary>Deterministic Perlin/fBm helpers for gameplay placement and procedural masks.</summary>
    public static class PerlinNoiseUtility
    {
        public static float Noise2D(Vector2 point, int seed = 0)
        {
            float offset = seed * 0.017f;
            return Mathf.PerlinNoise(point.x + offset, point.y + offset);
        }

        public static float Fbm2D(Vector2 point, int octaves = 4, int seed = 0)
        {
            int count = Mathf.Max(1, octaves);
            float amplitude = 0.5f;
            float frequency = 1f;
            float value = 0f;
            float normalizer = 0f;
            for (int i = 0; i < count; i++)
            {
                value += Noise2D(point * frequency, seed + i * 31) * amplitude;
                normalizer += amplitude;
                frequency *= 2.03f;
                amplitude *= 0.5f;
            }
            return normalizer > 0f ? value / normalizer : 0.5f;
        }
    }
}
