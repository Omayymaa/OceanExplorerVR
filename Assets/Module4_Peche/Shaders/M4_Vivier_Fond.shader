// Intérieur du vivier : lumière douce sans vraie lampe (gratuit sur Quest), avec des reflets d'eau qui bougent.
Shader "OceanExplorer/M4_Vivier_Fond"
{
    Properties
    {
        _Bas ("Couleur du fond", Color) = (0.30, 0.74, 0.72, 1)
        _Haut ("Couleur en haut", Color) = (0.55, 0.92, 0.86, 1)
        _Lumiere ("Reflets", Color) = (1, 0.96, 0.80, 1)
        _Force ("Force des reflets", Range(0, 1)) = 0.35
        _Echelle ("Taille des reflets", Range(5, 60)) = 26
        _Niveau ("Niveau de l'eau (local)", Float) = 0.355
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Bas, _Haut, _Lumiere;
                float _Force, _Echelle, _Niveau;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 local : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.local = v.positionOS.xyz;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half h = saturate(i.local.y / _Niveau);
                half3 c = lerp(_Bas.rgb, _Haut.rgb, h);

                // Reflets : deux ondes déformées, on ne garde que leurs crêtes
                float2 p = (i.local.xz + i.local.y * 0.6) * _Echelle;
                float t = _Time.y * 0.8;
                p += 0.9 * sin(p.yx * 0.7 + float2(t, -t * 1.2));
                half r = 1 - abs(sin(p.x + t * 0.5) * 0.5 + sin(p.y - t * 0.4) * 0.5);
                r *= r; r *= r; r *= r;
                c += _Lumiere.rgb * (r * _Force * (1 - 0.5 * h));

                // Au-dessus de l'eau : le bois mouillé, plus sombre
                c = lerp(c, half3(0.36, 0.24, 0.16), step(_Niveau, i.local.y));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
