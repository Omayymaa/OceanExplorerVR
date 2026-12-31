// Halo lumineux additif, toujours tourné vers la caméra (lampe du phare).
Shader "OceanExplorer/M4_Halo"
{
    Properties { [HDR] _Color ("Couleur", Color) = (1, 0.75, 0.4, 1) }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend One One ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 centre = TransformObjectToWorld(float3(0, 0, 0));
                float taille = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                float3 avant = normalize(GetCameraPositionWS() - centre);
                float3 droite = normalize(cross(float3(0, 1, 0), avant));
                float3 haut = cross(avant, droite);
                float3 ws = centre + (droite * v.positionOS.x + haut * v.positionOS.y) * taille + avant * 1.5;
                o.positionCS = TransformWorldToHClip(ws);
                o.uv = v.uv * 2 - 1;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half r = saturate(1 - length(i.uv));
                return half4(_Color.rgb * (r * r * r + r * r * 0.15), 0);
            }
            ENDHLSL
        }
    }
}
