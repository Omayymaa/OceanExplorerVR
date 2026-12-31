// Surface de l'eau du vivier : transparente, turquoise claire, petites facettes qui ondulent.
Shader "OceanExplorer/M4_Vivier_Eau"
{
    Properties
    {
        _Color ("Couleur", Color) = (0.35, 0.85, 0.82, 0.30)
        _Reflet ("Reflet du ciel", Color) = (1, 0.88, 0.68, 0.75)
        _Hauteur ("Hauteur des ondulations", Range(0, 0.02)) = 0.004
        _Vitesse ("Vitesse", Range(0, 5)) = 1.6
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _Reflet;
                float _Hauteur, _Vitesse;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float t = _Time.y * _Vitesse;
                ws.y += _Hauteur * (sin(ws.x * 23 + t) + sin(ws.z * 19 - t * 1.3) + 0.6 * sin((ws.x + ws.z) * 37 + t * 1.9));
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(cross(ddy(i.positionWS), ddx(i.positionWS)));   // une normale par facette
                n *= sign(n.y);
                float3 vue = normalize(GetCameraPositionWS() - i.positionWS);
                half fresnel = pow(1 - saturate(dot(n, vue)), 4);
                half facette = saturate((n.x + n.z) * 2.5 + 0.5);                    // facettes plus ou moins claires
                half4 c = _Color;
                c.rgb *= 0.85 + 0.3 * facette;
                c.a *= 0.7 + 0.6 * facette;
                return lerp(c, _Reflet, fresnel * _Reflet.a);
            }
            ENDHLSL
        }
    }
}
