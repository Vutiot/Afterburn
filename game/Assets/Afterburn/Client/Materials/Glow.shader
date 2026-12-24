// A bubble of light: bright at its rim, faint in the middle, and it breathes. For the Cargo, its Carrier and the
// place to deliver it. ZTest Always shows it through walls.
Shader "Afterburn/Glow"
{
    Properties
    {
        [HDR] _BaseColor ("Color", Color) = (1, 0.85, 0.15, 1)
        _Core ("Light in the middle", Range(0, 1)) = 0.12
        _Rim ("Sharpness of the rim", Range(0.5, 8)) = 2.5
        _Pulse ("Breaths per second", Range(0, 4)) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" }
        Pass
        {
            Blend One One
            ZWrite Off
            ZTest [_ZTest]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Core;
                half _Rim;
                half _Pulse;
                float _Cull;
                float _ZTest;
            CBUFFER_END

            struct Attributes
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 view : TEXCOORD1;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.position.xyz);
                output.position = TransformWorldToHClip(world);
                output.normal = TransformObjectToWorldNormal(input.normal);
                output.view = GetWorldSpaceViewDir(world);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half facing = saturate(abs(dot(normalize(input.normal), normalize(input.view))));
                half breath = 0.75 + 0.25 * sin(_Time.y * _Pulse * TWO_PI);
                half light = (_Core + pow(1 - facing, _Rim)) * breath;
                return half4(_BaseColor.rgb * (light * _BaseColor.a), 1);
            }
            ENDHLSL
        }
    }
}
