using UnityEngine;

namespace VelocityRush.Polish
{
    /// <summary>Publishes shared wind uniforms used by VelocityRush/Wind materials.</summary>
    [DisallowMultipleComponent]
    public sealed class WindController : MonoBehaviour
    {
        [SerializeField] private Vector2 direction = new Vector2(1f, 0.25f);
        [SerializeField, Min(0f)] private float strength = 0.35f;
        [SerializeField, Min(0f)] private float speed = 1.2f;
        [SerializeField, Min(0f)] private float turbulence = 0.12f;
        [SerializeField, Min(0.0001f)] private float noiseScale = 0.15f;
        [SerializeField] private float baseHeight;
        [SerializeField, Min(0.001f)] private float heightRange = 4f;

        private static readonly int DirectionId = Shader.PropertyToID("_VRWindDirection");
        private static readonly int StrengthId = Shader.PropertyToID("_VRWindStrength");
        private static readonly int SpeedId = Shader.PropertyToID("_VRWindSpeed");
        private static readonly int TurbulenceId = Shader.PropertyToID("_VRWindTurbulence");
        private static readonly int NoiseScaleId = Shader.PropertyToID("_VRWindNoiseScale");
        private static readonly int BaseHeightId = Shader.PropertyToID("_VRWindBaseHeight");
        private static readonly int HeightRangeId = Shader.PropertyToID("_VRWindHeightRange");

        private void OnEnable() => Apply();

        private void OnValidate() => Apply();

        public void SetWind(Vector2 windDirection, float windStrength, float windSpeed, float windTurbulence)
        {
            direction = windDirection;
            strength = Mathf.Max(0f, windStrength);
            speed = Mathf.Max(0f, windSpeed);
            turbulence = Mathf.Max(0f, windTurbulence);
            Apply();
        }

        public void Apply()
        {
            Vector2 normalizedDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            Shader.SetGlobalVector(DirectionId, new Vector4(normalizedDirection.x, 0f, normalizedDirection.y, 0f));
            Shader.SetGlobalFloat(StrengthId, Mathf.Max(0f, strength));
            Shader.SetGlobalFloat(SpeedId, Mathf.Max(0f, speed));
            Shader.SetGlobalFloat(TurbulenceId, Mathf.Max(0f, turbulence));
            Shader.SetGlobalFloat(NoiseScaleId, Mathf.Max(0.0001f, noiseScale));
            Shader.SetGlobalFloat(BaseHeightId, baseHeight);
            Shader.SetGlobalFloat(HeightRangeId, Mathf.Max(0.001f, heightRange));
        }
    }
}
