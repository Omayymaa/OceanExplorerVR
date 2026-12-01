Shader "OceanExplorer/Sky"
{
    Properties
    {
        _SunSize ("Sun Angular Size", Range(0.002, 0.1)) = 0.012
        _SunIntensity ("Sun Disk Intensity", Float) = 25
        _Exposure ("Exposure", Float) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "OceanCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _SunSize;
                float _SunIntensity;
                float _Exposure;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float3 col = OceanSkyColor(dir);
                float sd = dot(dir, normalize(_OceanSunDir.xyz));
                float disk = smoothstep(cos(_SunSize * 1.15), cos(_SunSize), sd);
                col += _OceanSunColor.rgb * disk * _SunIntensity;
                col += OceanStars(dir);
                float4 cl = OceanClouds(dir, true);
                col = lerp(col, cl.rgb, cl.a);
                return half4(col * _Exposure, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
