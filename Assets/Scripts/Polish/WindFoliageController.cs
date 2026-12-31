using UnityEngine;

namespace VelocityRush.Polish
{
    /// <summary>Preserves a foliage renderer's base texture/color while using the shared wind shader.</summary>
    [DisallowMultipleComponent]
    public sealed class WindFoliageController : MonoBehaviour
    {
        [SerializeField] private Renderer targetRenderer;
        [SerializeField] private Texture baseMap;
        [SerializeField] private Color baseColor = Color.white;
        [SerializeField, Range(0f, 1f)] private float cutoff = .35f;

        private MaterialPropertyBlock propertyBlock;

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int CutoffId = Shader.PropertyToID("_Cutoff");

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
            propertyBlock.SetTexture(BaseMapId, baseMap != null ? baseMap : Texture2D.whiteTexture);
            propertyBlock.SetColor(BaseColorId, baseColor);
            propertyBlock.SetFloat(CutoffId, Mathf.Clamp01(cutoff));
            targetRenderer.SetPropertyBlock(propertyBlock);
        }
    }
}
