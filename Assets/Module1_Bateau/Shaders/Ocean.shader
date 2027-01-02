Shader "OceanExplorer/Ocean"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.10, 0.55, 0.55, 1)
        _DeepColor ("Deep Color", Color) = (0.006, 0.07, 0.13, 1)
        _ScatterColor ("Scatter Color", Color) = (0.06, 0.55, 0.48, 1)
        _FoamColor ("Foam Color", Color) = (0.92, 0.95, 0.97, 1)
        _DepthFade ("Depth Fade (m)", Float) = 7
        _Clarity ("Clarity (m)", Float) = 3.5
        [NoScaleOffset] _NormalMap ("Detail Normal Map", 2D) = "bump" {}
        _NormalTiling ("Normal Tiling", Float) = 0.045
        _NormalStrength ("Normal Strength", Range(0, 2)) = 0.55
        _NormalSpeed ("Normal Speed", Float) = 1.0
        [NoScaleOffset] _FoamTex ("Foam Texture", 2D) = "white" {}
        _FoamTiling ("Foam Tiling", Float) = 0.12
        _CrestFoam ("Crest Foam", Range(0, 2)) = 0.55
        _ShoreFoamDepth ("Shore Foam Depth (m)", Float) = 1.4
        _Smoothness ("Smoothness", Range(0, 1)) = 0.93
        _RefractionStrength ("Refraction", Range(0, 0.2)) = 0.035
        _SSSStrength ("Subsurface", Range(0, 3)) = 1.1
        _ReflectionStrength ("Reflection", Range(0, 1.5)) = 1.0
        _SpecularStrength ("Sun Specular", Range(0, 4)) = 1.6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "OceanForward"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            ZTest LEqual
            Cull Off
            Blend One SrcAlpha   // VR : le fond marin passe par transparence, sans copie de l'ecran (Opaque Texture)

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "OceanCommon.hlsl"

            TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
            TEXTURE2D(_FoamTex);   SAMPLER(sampler_FoamTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor;
                float4 _DeepColor;
                float4 _ScatterColor;
                float4 _FoamColor;
                float _DepthFade;
                float _Clarity;
                float _NormalTiling;
                float _NormalStrength;
                float _NormalSpeed;
                float _FoamTiling;
                float _CrestFoam;
                float _ShoreFoamDepth;
                float _Smoothness;
                float _RefractionStrength;
                float _SSSStrength;
                float _ReflectionStrength;
                float _SpecularStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 waveData   : TEXCOORD2; // x = normalised height, y = fog factor
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float dist = distance(posWS.xz, _WorldSpaceCameraPos.xz);
                float calm = OceanCalmFactor(posWS.xz);
                float3 tangent = float3(1, 0, 0);
                float3 binormal = float3(0, 0, 1);
                float3 disp = 0;
                float ampSum = 0.0001;
                [unroll] for (int w = 0; w < 2; w++)
                {
                    float4 wave = _OceanWaves[w];
                    // Fade short waves with distance to avoid aliasing on the coarse far grid
                    float fade = saturate(2.0 - dist / (wave.w * 9.0)) * calm;
                    GerstnerWave(wave, posWS.xz, fade, tangent, binormal, disp);
                    ampSum += wave.z / (OCEAN_TWO_PI / max(wave.w, 0.01));
                }
                posWS += disp;
                o.positionWS = posWS;
                o.normalWS = normalize(cross(binormal, tangent));
                o.positionCS = TransformWorldToHClip(posWS);
                o.waveData = float2(disp.y / ampSum, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 posWS = i.positionWS;
                float3 camToPos = posWS - _WorldSpaceCameraPos;
                float dist = length(camToPos);
                float3 V = -camToPos / max(dist, 0.0001);
                float3 N = normalize(i.normalWS);

                // ---------------- detail normals (two scrolling layers)
                float t = _OceanTime * _NormalSpeed;
                float2 uv1 = posWS.xz * _NormalTiling + t * float2(0.021, 0.013);
                float2 uv2 = posWS.xz * _NormalTiling * 2.37 + t * float2(-0.017, 0.026);
                float2 uv3 = posWS.xz * _NormalTiling * 0.21 + t * float2(0.004, -0.006);
                float3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv1));
                float3 n2 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv2));
                float3 n3 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv3));
                float detailFade = lerp(0.35, 1.0, saturate(1.0 - dist / 450.0));
                float2 dn = (n1.xy + n2.xy * 0.6 + n3.xy * 0.8) * _NormalStrength * detailFade;
                N = normalize(N + float3(dn.x, 0, dn.y));
                // Flatten towards the horizon to keep reflections stable
                N = normalize(lerp(N, float3(0, 1, 0), saturate(dist / 2500.0) * 0.6));

                // ---------------- lighting
                float4 shadowCoord = TransformWorldToShadowCoord(posWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);
                float shadow = lerp(1.0, mainLight.shadowAttenuation, saturate(1.0 - dist / 160.0));
                float3 lightCol = mainLight.color;

                float NdotV = saturate(dot(N, V));
                float fresnel = 0.02 + 0.98 * pow(1.0 - NdotV, 5.0);
                fresnel = saturate(fresnel * _ReflectionStrength);

                // ---------------- reflection (analytic sky + clouds)
                float3 R = reflect(-V, N);
                R.y = abs(R.y) + 0.02;
                R = normalize(R);
                float3 refl = OceanSkyColor(R);
                float4 cl = OceanClouds(R, false);
                refl = lerp(refl, cl.rgb, cl.a);

                // ---------------- refraction & water column
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                float surfEye = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float thickness = max(sceneEye - surfEye, 0.0);

                // Convert view-ray thickness to an approximate vertical depth
                float vertical = thickness * saturate(V.y + 0.15);

                float depthFactor = 1.0 - exp(-vertical / max(_DepthFade, 0.01));
                float3 waterCol = lerp(_ShallowColor.rgb, _DeepColor.rgb, depthFactor);

                float3 ambient = SampleSH(float3(0, 1, 0));
                float diffuse = saturate(dot(float3(0, 1, 0), L)) * 0.55 + 0.25;
                float3 body = waterCol * (lightCol * diffuse * lerp(0.55, 1.0, shadow) + ambient * 0.6);

                // Subsurface scattering through wave crests
                float crest = saturate(i.waveData.x * 0.5 + 0.5);
                float3 Hs = normalize(L + N * 0.55);
                float sss = pow(saturate(dot(V, -Hs)), 4.0) * (0.35 + crest * 0.9);
                sss += pow(1.0 - NdotV, 3.0) * crest * 0.25;
                body += _ScatterColor.rgb * lightCol * sss * _SSSStrength * shadow;

                // Transmit what is under the surface in shallow water
                float transmittance = exp(-vertical / max(_Clarity, 0.01));
                float seabed = transmittance * 0.9;                 // part du fond marin visible
                float3 underwater = body * (1.0 - seabed);

                // ---------------- sun specular (GGX)
                float3 H = normalize(L + V);
                float NdotH = saturate(dot(N, H));
                float NdotL = saturate(dot(N, L));
                float rough = max(1.0 - _Smoothness, 0.02);
                float a2 = rough * rough * rough * rough;
                float dd = NdotH * NdotH * (a2 - 1.0) + 1.0;
                float D = a2 / (PI * dd * dd + 1e-5);
                float LdotH = saturate(dot(L, H));
                float Fs = 0.02 + 0.98 * pow(1.0 - LdotH, 5.0);
                float spec = min(D * Fs * NdotL * 0.25 / max(LdotH * LdotH, 0.1), 40.0);
                float3 specular = lightCol * spec * shadow * _SpecularStrength;

                // ---------------- foam
                float foamTex = SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex, posWS.xz * _FoamTiling + t * float2(0.006, 0.004)).r;
                float foamTex2 = SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex, posWS.xz * _FoamTiling * 0.37 - t * float2(0.003, 0.005)).r;
                float crestFoam = saturate((i.waveData.x - 0.62) * 2.6) * _CrestFoam;
                float shoreBand = saturate(1.0 - thickness * saturate(V.y + 0.2) / max(_ShoreFoamDepth, 0.01));
                float shoreFoam = shoreBand * shoreBand * (0.6 + 0.4 * sin(thickness * 6.0 - _OceanTime * 1.8));
                float foamMask = max(crestFoam, shoreFoam);
                float pattern = saturate(foamTex * 1.3 - 0.3) * saturate(foamTex2 * 1.6 - 0.25);
                float foam = saturate(foamMask * (pattern * 2.2 + shoreFoam * 0.5));
                foam *= saturate(1.0 - dist / 700.0) * 0.9;

                // ---------------- compose
                float3 col = lerp(underwater, refl, fresnel) + specular;
                float3 foamLit = _FoamColor.rgb * (lightCol * (NdotL * 0.6 + 0.3) * lerp(0.6, 1.0, shadow) + ambient * 0.8);
                col = lerp(col, foamLit, foam);
                col = MixFog(col, i.waveData.y);
                float through = seabed * (1.0 - fresnel) * (1.0 - foam) * dot(lerp(float3(1, 1, 1), _ShallowColor.rgb * 1.6, 0.55), 0.3333);
                #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                through *= ComputeFogIntensity(i.waveData.y);
                #endif
                return half4(col, saturate(through));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
