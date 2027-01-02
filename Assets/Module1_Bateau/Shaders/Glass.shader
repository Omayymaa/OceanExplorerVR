Shader "OceanExplorer/Glass"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.55, 0.68, 0.72, 1)
        _Opacity ("Base Opacity", Range(0, 1)) = 0.08
        _ReflectionStrength ("Reflection", Range(0, 2)) = 0.9
        _Smoothness ("Smoothness", Range(0, 1)) = 0.96
        _Dirt ("Dirt / Salt", Range(0, 1)) = 0.12
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "GlassForward"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "OceanCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Opacity;
                float _ReflectionStrength;
                float _Smoothness;
                float _Dirt;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fog : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, bool isFront : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 N = normalize(i.normalWS) * (isFront ? 1.0 : -1.0);
                float3 V = normalize(_WorldSpaceCameraPos - i.positionWS);
                float NdotV = saturate(dot(N, V));
                float fresnel = 0.04 + 0.96 * pow(1.0 - NdotV, 5.0);

                float3 R = reflect(-V, N);
                float3 refl = OceanSkyColor(normalize(float3(R.x, abs(R.y), R.z)));
                // Interior reflections are darker than the open sky
                refl *= (R.y < 0.0) ? 0.25 : 0.8;

                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);
                float rough = max(1.0 - _Smoothness, 0.02);
                float a2 = rough * rough * rough * rough;
                float NdotH = saturate(dot(N, H));
                float dd = NdotH * NdotH * (a2 - 1.0) + 1.0;
                float spec = min(a2 / (PI * dd * dd + 1e-5) * saturate(dot(N, L)) * 0.25, 1.2) * 0.45;

                // Subtle salt / dirt pattern
                float dirt = OceanFbm3(i.positionWS.xz * 3.1 + i.positionWS.y * 2.3) * _Dirt;

                float3 col = _Tint.rgb * (SampleSH(N) * 0.5 + mainLight.color * 0.15);
                col = lerp(col, refl, fresnel * _ReflectionStrength) + mainLight.color * spec;
                col += dirt * mainLight.color * 0.25;
                float alpha = saturate(_Opacity + fresnel * _ReflectionStrength * 0.7 + spec * 0.15 + dirt * 0.4);
                col = MixFog(col, i.fog);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
