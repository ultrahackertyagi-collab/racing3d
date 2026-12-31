Shader "VelocityRush/SplatMapping"
{
    Properties
    {
        _Splat0("Layer 0", 2D) = "white" {}
        _Splat1("Layer 1", 2D) = "white" {}
        _Splat2("Layer 2", 2D) = "white" {}
        _Splat3("Layer 3", 2D) = "white" {}
        _SplatMap("Authored Splat Mask (RGBA)", 2D) = "white" {}
        _UseSplatMap("Use Authored Mask", Float) = 0
        _UseTextures("Texture Layer Mask (bits 0-3)", Float) = 0
        _Color0("Layer 0 Color", Color) = (0.24,0.20,0.12,1)
        _Color1("Layer 1 Color", Color) = (0.10,0.12,0.14,1)
        _Color2("Layer 2 Color", Color) = (0.30,0.32,0.20,1)
        _Color3("Layer 3 Color", Color) = (0.42,0.38,0.28,1)
        _SplatWeights("Layer Weights", Vector) = (0.45,0.35,0.15,0.05)
        _Tiling("Texture Tiling", Float) = 8
        _NoiseScale("Noise Scale", Float) = 0.08
        _NoiseStrength("Noise Strength", Range(0,1)) = 0.65
        _Metallic("Metallic", Range(0,1)) = 0
        _Smoothness("Smoothness", Range(0,1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "VelocityRushNoise.hlsl"

            TEXTURE2D(_Splat0); SAMPLER(sampler_Splat0);
            TEXTURE2D(_Splat1); SAMPLER(sampler_Splat1);
            TEXTURE2D(_Splat2); SAMPLER(sampler_Splat2);
            TEXTURE2D(_Splat3); SAMPLER(sampler_Splat3);
            TEXTURE2D(_SplatMap); SAMPLER(sampler_SplatMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _SplatMap_ST;
                half4 _Color0;
                half4 _Color1;
                half4 _Color2;
                half4 _Color3;
                half4 _SplatWeights;
                float _UseSplatMap;
                float _UseTextures;
                float _Tiling;
                float _NoiseScale;
                float _NoiseStrength;
                float _Metallic;
                float _Smoothness;
            CBUFFER_END

            float VR_TextureEnabled(float mask, float layer)
            {
                return step(0.5, fmod(floor(mask / pow(2.0, layer)), 2.0));
            }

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
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fogCoord : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                output.positionWS = positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogCoord = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 mask = half4(1, 0, 0, 0);
                if (_UseSplatMap > 0.5)
                    mask = SAMPLE_TEXTURE2D(_SplatMap, sampler_SplatMap, TRANSFORM_TEX(input.uv, _SplatMap));

                float noiseValue = VR_Fbm01_2D(input.positionWS.xz * _NoiseScale);
                half blend = saturate(0.5 + (noiseValue - 0.5) * _NoiseStrength);
                half4 weights = _SplatWeights;
                if (_UseSplatMap > 0.5)
                {
                    weights *= mask;
                }
                else
                {
                    weights.x *= 1.0 - blend;
                    weights.y *= blend;
                    weights.z *= 1.0 - abs(blend - 0.5) * 2.0;
                    weights.w *= abs(blend - 0.5) * 2.0;
                }
                weights = saturate(weights);
                float weightSum = dot(weights, half4(1, 1, 1, 1));
                if (weightSum < 0.0001)
                {
                    weights = half4(1, 0, 0, 0);
                    weightSum = 1.0;
                }
                weights /= weightSum;

                half3 color0 = _Color0.rgb;
                half3 color1 = _Color1.rgb;
                half3 color2 = _Color2.rgb;
                half3 color3 = _Color3.rgb;
                float2 tiledUv = input.uv * _Tiling;
                if (VR_TextureEnabled(_UseTextures, 0.0) > 0.5) color0 = SAMPLE_TEXTURE2D(_Splat0, sampler_Splat0, tiledUv).rgb;
                if (VR_TextureEnabled(_UseTextures, 1.0) > 0.5) color1 = SAMPLE_TEXTURE2D(_Splat1, sampler_Splat1, tiledUv).rgb;
                if (VR_TextureEnabled(_UseTextures, 2.0) > 0.5) color2 = SAMPLE_TEXTURE2D(_Splat2, sampler_Splat2, tiledUv).rgb;
                if (VR_TextureEnabled(_UseTextures, 3.0) > 0.5) color3 = SAMPLE_TEXTURE2D(_Splat3, sampler_Splat3, tiledUv).rgb;
                half3 baseColor = color0 * weights.x + color1 * weights.y + color2 * weights.z + color3 * weights.w;

                float3 normalWS = normalize(input.normalWS);
                float3 viewDir = GetWorldSpaceViewDir(input.positionWS);
                Light mainLight = GetMainLight();
                half diffuse = saturate(dot(normalWS, mainLight.direction));
                float3 halfDir = normalize(mainLight.direction + viewDir);
                half specular = pow(saturate(dot(normalWS, halfDir)), max(4.0, _Smoothness * 128.0));
                half3 lighting = mainLight.color * mainLight.distanceAttenuation * diffuse + half3(0.18, 0.18, 0.18);
                half3 color = baseColor * lighting + mainLight.color * specular * (0.15 + _Metallic * 0.35);
                color = MixFog(color, input.fogCoord);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
