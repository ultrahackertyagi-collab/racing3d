Shader "VelocityRush/Wind"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)
        _Cutoff("Alpha Cutoff", Range(0,1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "VelocityRushNoise.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _Cutoff;
            CBUFFER_END

            // Global values are driven by WindController; _Time animates them in the shader.
            float _VRWindStrength;
            float _VRWindSpeed;
            float4 _VRWindDirection;
            float _VRWindTurbulence;
            float _VRWindNoiseScale;
            float _VRWindBaseHeight;
            float _VRWindHeightRange;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float fogCoord : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float heightMask = saturate((positionWS.y - _VRWindBaseHeight) / max(_VRWindHeightRange, 0.001));
                float2 direction2D = length(_VRWindDirection.xz) > 0.001 ? normalize(_VRWindDirection.xz) : float2(1.0, 0.0);
                float2 noisePoint = positionWS.xz * max(_VRWindNoiseScale, 0.0001);
                float noiseValue = VR_PerlinNoise2D(noisePoint + float2(_Time.y * _VRWindSpeed, _Time.y * _VRWindSpeed * 0.37));
                float gust = VR_Fbm2D(positionWS.xz * 0.035 + float2(_Time.y * 0.08, 0.0));
                float displacement = (noiseValue * _VRWindStrength + gust * _VRWindTurbulence) * heightMask;
                positionWS.xyz += float3(direction2D.x, 0.0, direction2D.y) * displacement;

                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionWS = positionWS;
                output.fogCoord = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 baseColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                clip(baseColor.a - _Cutoff);
                float3 normalWS = normalize(input.normalWS);
                Light mainLight = GetMainLight();
                half diffuse = saturate(dot(normalWS, mainLight.direction));
                half3 lighting = mainLight.color * mainLight.distanceAttenuation * diffuse + half3(0.18, 0.18, 0.18);
                half3 color = baseColor.rgb * lighting;
                color = MixFog(color, input.fogCoord);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
