// Brillance dorée de guidage : posée par-dessus un objet, elle respire doucement et une lueur monte.
// L'intensité générale (_M4_Brillance, de 0 à 1) est donnée par le script M4_GuideHighlight.
Shader "OceanExplorer/M4_Brillance"
{
    Properties
    {
        [HDR] _Couleur ("Couleur", Color) = (1, 0.80, 0.25, 1)
        _Voile ("Force du voile", Range(0, 1)) = 0.28
        _Bord ("Force des bords", Range(0, 2)) = 0.8
        _Lueur ("Force de la lueur qui monte", Range(0, 2)) = 0.7
        _Fondu ("Hauteur du fondu (0 = aucun)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Couleur;
                half _Voile, _Bord, _Lueur;
                float _Fondu;
            CBUFFER_END
            float _M4_Brillance;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float hauteur : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.hauteur = v.positionOS.y;
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 vue = normalize(GetCameraPositionWS() - i.positionWS);
                half bord = 1 - saturate(abs(dot(normalize(i.normalWS), vue)));
                half respire = 0.7 + 0.3 * sin(_Time.y * 3.2);
                half bande = 1 - saturate(abs(frac(i.positionWS.y * 0.9 - _Time.y * 0.45) - 0.5) * 7);

                half a = (_Voile + _Bord * bord * bord) * respire + _Lueur * bande * bande * 0.5;
                if (_Fondu > 0) a *= saturate(1 - i.hauteur / _Fondu);
                a = saturate(a) * _M4_Brillance;
                return half4(_Couleur.rgb * a, a * 0.35);   // un peu de voile, surtout de la lumière ajoutée
            }
            ENDHLSL
        }
    }
}
