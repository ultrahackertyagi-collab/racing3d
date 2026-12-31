Shader "VelocityRush/AtmosphericScattering"
{
    Properties
    {
        _TopColor("Zenith Color", Color) = (0.08,0.24,0.55,1)
        _HorizonColor("Horizon Color", Color) = (0.55,0.72,0.88,1)
        _GroundColor("Ground Haze Color", Color) = (0.16,0.18,0.20,1)
        _SunColor("Sun Color", Color) = (1.0,0.82,0.55,1)
        _SunDirection("Sun Direction", Vector) = (0,-0.5,-1,0)
        _SunIntensity("Sun Intensity", Float) = 1.2
        _SunDiskPower("Sun Disk Power", Float) = 900
        _ScatteringStrength("Scattering Strength", Range(0,2)) = 0.7
        _MieScattering("Mie Scattering", Range(0,2)) = 0.35
        _RayleighHeight("Rayleigh Height", Float) = 3.5
        _Exposure("Exposure", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always
            Fog { Mode Off }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VelocityRushNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunColor;
                float4 _SunDirection;
                float _SunIntensity;
                float _SunDiskPower;
                float _ScatteringStrength;
                float _MieScattering;
                float _RayleighHeight;
                float _Exposure;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.direction = positionWS - _WorldSpaceCameraPos;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                float3 sunDirection = normalize(_SunDirection.xyz);
                float sunDot = saturate(dot(direction, sunDirection));
                float height01 = saturate(direction.y * 0.5 + 0.5);
                float3 color = lerp(_HorizonColor.rgb, _TopColor.rgb, pow(height01, 0.65));

                // Analytic Rayleigh/Mie-style approximation, kept cheap for mobile URP.
                float rayleigh = exp(-max(direction.y, 0.0) * max(_RayleighHeight, 0.01)) * _ScatteringStrength;
                color += _HorizonColor.rgb * rayleigh * 0.18;
                float sunDisk = pow(sunDot, max(_SunDiskPower, 1.0));
                float mie = pow(sunDot, 8.0) * _MieScattering;
                color += _SunColor.rgb * (sunDisk * _SunIntensity + mie * 0.35);

                // Very low-frequency noise breaks up banding without a texture lookup.
                float atmosphereNoise = VR_PerlinNoise2D(direction.xz * 3.0 + direction.y * 2.0);
                color *= 1.0 + atmosphereNoise * 0.015;
                color = lerp(_GroundColor.rgb, color, smoothstep(-0.18, 0.02, direction.y));
                color *= max(_Exposure, 0.01);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack "Skybox/Procedural"
}
