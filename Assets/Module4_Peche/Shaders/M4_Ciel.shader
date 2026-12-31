// Ciel de fin d'après-midi : dégradé doré -> bleu, avec un soleil bas et son halo.
// Pas de texture : très léger sur Quest, compatible Single Pass Instanced / Multiview.
Shader "OceanExplorer/M4_Ciel"
{
    Properties
    {
        _Horizon ("Couleur horizon (= brouillard)", Color) = (1.0, 0.76, 0.52, 1)
        _Milieu ("Couleur milieu", Color) = (0.86, 0.72, 0.68, 1)
        _Zenith ("Couleur zenith", Color) = (0.24, 0.45, 0.72, 1)
        _HauteurMilieu ("Hauteur du milieu", Range(0.05, 0.6)) = 0.22
        [HDR] _Soleil ("Couleur soleil", Color) = (1.0, 0.86, 0.60, 1)
        _TailleSoleil ("Taille soleil (degres)", Range(0.5, 6)) = 2.2
        _Halo ("Force du halo", Range(0, 1)) = 0.45
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Horizon, _Milieu, _Zenith, _Soleil;
                float _HauteurMilieu, _TailleSoleil, _Halo;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 d = normalize(i.dir);
                float h = saturate(d.y);
                half3 c = lerp(_Horizon.rgb, _Milieu.rgb, smoothstep(0.0, _HauteurMilieu, h));
                c = lerp(c, _Zenith.rgb, smoothstep(_HauteurMilieu * 0.6, 0.62, h));

                float s = saturate(dot(d, _MainLightPosition.xyz));
                float halo = pow(s, 6.0) * 0.45 + pow(s, 48.0) * 0.55;
                c += _Soleil.rgb * halo * _Halo * smoothstep(-0.02, 0.10, d.y);

                float bord = cos(radians(_TailleSoleil));
                float disque = smoothstep(bord - 0.0004, bord + 0.0002, dot(d, _MainLightPosition.xyz));
                c = lerp(c, _Soleil.rgb * 1.25, disque * step(0.0, d.y));

                // léger bruit contre les bandes de couleur
                c += (frac(sin(dot(i.positionCS.xy, float2(12.9898, 78.233))) * 43758.5453) - 0.5) / 255.0;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
