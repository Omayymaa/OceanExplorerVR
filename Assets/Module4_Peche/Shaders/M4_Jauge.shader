// Jauge de tension : barre arrondie vert -> jaune -> rouge, dessinée sur un seul quad.
Shader "OceanExplorer/M4_Jauge"
{
    Properties
    {
        _Valeur ("Tension", Range(0, 1)) = 0.5
        _Tire ("Le poisson tire", Range(0, 1)) = 0
        _Fondu ("Fondu", Range(0, 1)) = 1
        _Vert ("Vert", Color) = (0.35, 0.78, 0.45, 1)
        _Jaune ("Jaune", Color) = (1.0, 0.80, 0.25, 1)
        _Rouge ("Rouge", Color) = (0.92, 0.25, 0.18, 1)
        _Fond ("Fond", Color) = (0.10, 0.13, 0.18, 0.55)
        _Ratio ("Largeur / hauteur", Float) = 6
    }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Valeur, _Tire, _Fondu, _Ratio;
                half4 _Vert, _Jaune, _Rouge, _Fond;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }
            // distance à une capsule horizontale centrée
            float Capsule(float2 p, float demi, float r) { p.x -= clamp(p.x, -demi, demi); return length(p) - r; }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = (i.uv - 0.5) * float2(_Ratio, 1);
                float demi = _Ratio * 0.5 - 0.5;
                float d = Capsule(p, demi, 0.40);
                float aa = max(fwidth(p.y), 0.01) * 1.2;

                // fond + contour blanc qui pulse quand le poisson tire
                half4 c = _Fond;
                c.a *= 1 - smoothstep(-aa, aa, d);
                float pulse = _Tire * (0.65 + 0.35 * sin(_Time.y * 12));
                float bord = 1 - smoothstep(0.03, 0.03 + aa, abs(d + 0.03));
                half3 couleurBord = lerp(half3(1, 1, 1) * 0.85, half3(1, 1, 1), pulse);
                float alphaBord = bord * (0.45 + 0.55 * pulse);

                // remplissage
                float x = saturate((p.x + demi + 0.3) / (2 * demi + 0.6));
                half3 plein = lerp(_Vert.rgb, _Jaune.rgb, smoothstep(0.40, 0.60, x));
                plein = lerp(plein, _Rouge.rgb, smoothstep(0.74, 0.82, x));
                float dedans = (1 - smoothstep(-aa, aa, d + 0.13)) * step(x, _Valeur);
                c.rgb = lerp(c.rgb, plein, dedans);
                c.a = max(c.a, dedans * 0.95);
                // petit repère du début de la zone rouge
                float repere = (1 - smoothstep(0.02, 0.02 + aa, abs(x - 0.8) * _Ratio)) * step(d, -0.10);
                c.rgb = lerp(c.rgb, half3(1, 1, 1), repere * 0.7);
                c.a = max(c.a, repere * 0.7);

                c.rgb = lerp(c.rgb, couleurBord, alphaBord);
                c.a = max(c.a, alphaBord) * _Fondu;
                return c;
            }
            ENDHLSL
        }
    }
}
