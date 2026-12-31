Shader "VelocityRush/Water"
{
    Properties
    {
        _BaseColor("Shallow Color", Color) = (0.08,0.35,0.42,1)
        _DeepColor("Deep Color", Color) = (0.015,0.08,0.14,1)
        _SkyColor("Reflection Color", Color) = (0.35,0.55,0.72,1)
        _FoamColor("Foam Color", Color) = (0.8,0.9,0.95,1)
        _WaveScale("Wave Scale", Float) = 0.18
        _WaveSpeed("Wave Speed", Float) = 0.7
        _NormalStrength("Normal Strength", Range(0,2)) = 0.55
        _FoamAmount("Foam Amount", Range(0,1)) = 0.22
        _ReflectionAmount("Reflection Amount", Range(0,1)) = 0.65
        _Smoothness("Specular Smoothness", Range(0.05,1)) = 0.72
        _Transparency("Base Transparency", Range(0,1)) = 0.72
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "VelocityRushNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _DeepColor;
                half4 _SkyColor;
                half4 _FoamColor;
                float _WaveScale;
                float _WaveSpeed;
                float _NormalStrength;
                float _FoamAmount;
                float _ReflectionAmount;
                float _Smoothness;
                float _Transparency;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogCoord : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float wave = VR_PerlinNoise2D(positionWS.xz * _WaveScale + float2(_Time.y * _WaveSpeed, 0.0));
                positionWS.y += wave * _NormalStrength * 0.08;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionWS = positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogCoord = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 flow = float2(_Time.y * _WaveSpeed, _Time.y * _WaveSpeed * 0.63);
                float broadNoise = VR_Fbm01_2D(input.positionWS.xz * _WaveScale + flow);
                float detailNoise = VR_Perlin01_2D(input.positionWS.xz * _WaveScale * 2.7 - flow * 1.3);
                float3 geometricNormal = normalize(input.normalWS);
                float3 normalWS = normalize(geometricNormal + float3((broadNoise - 0.5) * _NormalStrength, 0.0, (detailNoise - 0.5) * _NormalStrength));
                float3 viewDir = GetWorldSpaceViewDir(input.positionWS);
                float fresnel = pow(1.0 - saturate(dot(normalWS, viewDir)), 3.0);

                half3 color = lerp(_DeepColor.rgb, _BaseColor.rgb, broadNoise);
                color = lerp(color, _SkyColor.rgb, fresnel * _ReflectionAmount);
                Light mainLight = GetMainLight();
                float3 halfDir = normalize(mainLight.direction + viewDir);
                half specular = pow(saturate(dot(normalWS, halfDir)), max(4.0, _Smoothness * 128.0));
                color += mainLight.color * specular * mainLight.distanceAttenuation * 0.65;

                float foam = smoothstep(0.68, 0.92, broadNoise * 0.65 + detailNoise * 0.35) * _FoamAmount;
                color = lerp(color, _FoamColor.rgb, foam);
                half alpha = saturate(_Transparency + fresnel * 0.35 + foam * 0.5);
                color = MixFog(color, input.fogCoord);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
