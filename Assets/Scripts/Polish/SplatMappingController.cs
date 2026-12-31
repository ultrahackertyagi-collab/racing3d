using UnityEngine;

namespace VelocityRush.Polish
{
    /// <summary>Applies four-layer splat weights without instantiating a material per renderer.</summary>
    [DisallowMultipleComponent]
    public sealed class SplatMappingController : MonoBehaviour
    {
        [SerializeField] private Renderer targetRenderer;
        [SerializeField] private Texture2D[] layerTextures = new Texture2D[4];
        [SerializeField] private Texture2D splatMask;
        [SerializeField] private bool useAuthoredMask;
        [SerializeField] private bool useTextures;
        [SerializeField] private Color color0 = new Color(.24f, .20f, .12f);
        [SerializeField] private Color color1 = new Color(.10f, .12f, .14f);
        [SerializeField] private Color color2 = new Color(.30f, .32f, .20f);
        [SerializeField] private Color color3 = new Color(.42f, .38f, .28f);
        [SerializeField] private Vector4 weights = new Vector4(.45f, .35f, .15f, .05f);
        [SerializeField, Min(.001f)] private float tiling = 8f;
        [SerializeField, Min(.0001f)] private float noiseScale = .08f;
        [SerializeField, Range(0f, 1f)] private float noiseStrength = .65f;
        [SerializeField, Range(0f, 1f)] private float metallic;
        [SerializeField, Range(0f, 1f)] private float smoothness = .35f;

        private MaterialPropertyBlock propertyBlock;

        private static readonly int Splat0Id = Shader.PropertyToID("_Splat0");
        private static readonly int Splat1Id = Shader.PropertyToID("_Splat1");
        private static readonly int Splat2Id = Shader.PropertyToID("_Splat2");
        private static readonly int Splat3Id = Shader.PropertyToID("_Splat3");
        private static readonly int MaskId = Shader.PropertyToID("_SplatMap");
        private static readonly int UseMaskId = Shader.PropertyToID("_UseSplatMap");
        private static readonly int UseTexturesId = Shader.PropertyToID("_UseTextures");
        private static readonly int Color0Id = Shader.PropertyToID("_Color0");
        private static readonly int Color1Id = Shader.PropertyToID("_Color1");
        private static readonly int Color2Id = Shader.PropertyToID("_Color2");
        private static readonly int Color3Id = Shader.PropertyToID("_Color3");
        private static readonly int WeightsId = Shader.PropertyToID("_SplatWeights");
        private static readonly int TilingId = Shader.PropertyToID("_Tiling");
        private static readonly int NoiseScaleId = Shader.PropertyToID("_NoiseScale");
        private static readonly int NoiseStrengthId = Shader.PropertyToID("_NoiseStrength");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        private void Awake()
        {
            if (targetRenderer == null) targetRenderer = GetComponent<Renderer>();
            Apply();
        }

        private void OnValidate()
        {
            if (targetRenderer != null) Apply();
        }

        public void Apply()
        {
            if (targetRenderer == null) targetRenderer = GetComponent<Renderer>();
            if (targetRenderer == null) return;
            if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();
            targetRenderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetTexture(Splat0Id, GetTexture(0));
            propertyBlock.SetTexture(Splat1Id, GetTexture(1));
            propertyBlock.SetTexture(Splat2Id, GetTexture(2));
            propertyBlock.SetTexture(Splat3Id, GetTexture(3));
            propertyBlock.SetTexture(MaskId, splatMask != null ? splatMask : Texture2D.whiteTexture);
            propertyBlock.SetFloat(UseMaskId, useAuthoredMask && splatMask != null ? 1f : 0f);
            float textureMask = 0f;
            if (useTextures && layerTextures != null)
            {
                for (int i = 0; i < layerTextures.Length && i < 4; i++)
                    if (layerTextures[i] != null) textureMask += Mathf.Pow(2f, i);
            }
            propertyBlock.SetFloat(UseTexturesId, textureMask);
            propertyBlock.SetColor(Color0Id, color0);
            propertyBlock.SetColor(Color1Id, color1);
            propertyBlock.SetColor(Color2Id, color2);
            propertyBlock.SetColor(Color3Id, color3);
            propertyBlock.SetVector(WeightsId, weights);
            propertyBlock.SetFloat(TilingId, Mathf.Max(.001f, tiling));
            propertyBlock.SetFloat(NoiseScaleId, Mathf.Max(.0001f, noiseScale));
            propertyBlock.SetFloat(NoiseStrengthId, Mathf.Clamp01(noiseStrength));
            propertyBlock.SetFloat(MetallicId, Mathf.Clamp01(metallic));
            propertyBlock.SetFloat(SmoothnessId, Mathf.Clamp01(smoothness));
            targetRenderer.SetPropertyBlock(propertyBlock);
        }

        private Texture2D GetTexture(int index)
        {
            if (layerTextures == null || index >= layerTextures.Length || layerTextures[index] == null)
                return Texture2D.whiteTexture;
            return layerTextures[index];
        }
    }
}
