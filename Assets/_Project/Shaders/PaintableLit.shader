// Paintable Lit (URP)
// A surface that starts grey and reveals its "true colour" wherever it has been painted.
// The painted area is stored per-object in a mask texture (laid out on UV2), which
// PaintableSurface creates at runtime and feeds in through a MaterialPropertyBlock.
//
// Everything a designer cares about (true colour, grey look, edge sharpness) is a
// material property, so each material asset in Assets/_Project/Materials is editable.
Shader "AWWC/Paintable Lit"
{
    Properties
    {
        [MainColor] _BaseColor ("True Colour", Color) = (1, 1, 1, 1)
        [MainTexture] _BaseMap ("True Colour Texture (optional, UV0)", 2D) = "white" {}

        [Header(Unpainted Look)]
        _UnpaintedBrightness ("Unpainted Brightness", Range(0, 1)) = 0.72
        _UnpaintedContrast ("Unpainted Contrast", Range(0, 1)) = 0.3

        [Header(Paint)]
        _EdgeSharpness ("Paint Edge Sharpness", Range(1, 64)) = 12
        _PaintedSaturation ("Painted Saturation Boost", Range(0, 2)) = 1.1

        [Header(Surface)]
        _Smoothness ("Smoothness", Range(0, 1)) = 0.15

        [Header(Editor)]
        [Toggle] _PreviewPainted ("Preview Fully Painted (editor only helper)", Float) = 0

        [HideInInspector][NoScaleOffset] _PaintMask ("Paint Mask (runtime)", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _UnpaintedBrightness;
            half _UnpaintedContrast;
            half _EdgeSharpness;
            half _PaintedSaturation;
            half _Smoothness;
            half _PreviewPainted;
        CBUFFER_END

        TEXTURE2D(_BaseMap);    SAMPLER(sampler_BaseMap);
        TEXTURE2D(_PaintMask);  SAMPLER(sampler_PaintMask);
        // Set per renderer by PaintableSurface: xy = 1 / mask size.
        float4 _PaintMaskTexel;
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv0        : TEXCOORD0;
                float2 uv2        : TEXCOORD1; // Unity's "uv2" channel (lightmap UVs) lives in TEXCOORD1
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv0        : TEXCOORD2;
                float2 uv2        : TEXCOORD3;
                half   fogFactor  : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv0 = TRANSFORM_TEX(input.uv0, _BaseMap);
                o.uv2 = input.uv2;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            // Max of a 3x3 neighbourhood: hides the thin unpainted seams at UV island borders.
            half SamplePaintMask(float2 uv)
            {
                float2 t = _PaintMaskTexel.xy * 1.5;
                half m = SAMPLE_TEXTURE2D(_PaintMask, sampler_PaintMask, uv).r;
                m = max(m, SAMPLE_TEXTURE2D(_PaintMask, sampler_PaintMask, uv + float2( t.x, 0)).r);
                m = max(m, SAMPLE_TEXTURE2D(_PaintMask, sampler_PaintMask, uv + float2(-t.x, 0)).r);
                m = max(m, SAMPLE_TEXTURE2D(_PaintMask, sampler_PaintMask, uv + float2(0,  t.y)).r);
                m = max(m, SAMPLE_TEXTURE2D(_PaintMask, sampler_PaintMask, uv + float2(0, -t.y)).r);
                m = max(m, SAMPLE_TEXTURE2D(_PaintMask, sampler_PaintMask, uv + float2( t.x,  t.y)).r);
                m = max(m, SAMPLE_TEXTURE2D(_PaintMask, sampler_PaintMask, uv + float2(-t.x,  t.y)).r);
                m = max(m, SAMPLE_TEXTURE2D(_PaintMask, sampler_PaintMask, uv + float2( t.x, -t.y)).r);
                m = max(m, SAMPLE_TEXTURE2D(_PaintMask, sampler_PaintMask, uv + float2(-t.x, -t.y)).r);
                return m;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                half3 trueColour = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv0).rgb * _BaseColor.rgb;
                half lum = dot(trueColour, half3(0.299h, 0.587h, 0.114h));
                half3 painted = saturate(lerp(lum.xxx, trueColour, _PaintedSaturation));
                half3 grey = saturate(_UnpaintedBrightness + (lum - 0.5h) * _UnpaintedContrast).xxx;

                half mask = SamplePaintMask(input.uv2);
                mask = saturate((mask - 0.5h) * _EdgeSharpness + 0.5h);
                mask = max(mask, _PreviewPainted);
                half3 albedo = lerp(grey, painted, mask);

                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half atten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                half ndl = saturate(dot(n, mainLight.direction));
                half3 diffuse = albedo * mainLight.color * ndl * atten;

                float3 h = normalize(mainLight.direction + v);
                half specPow = exp2(10.0h * _Smoothness + 1.0h);
                half3 spec = mainLight.color * pow(saturate(dot(n, h)), specPow) * _Smoothness * 0.25h * atten;

                half3 ambient = albedo * SampleSH(n);
                half3 colour = diffuse + spec + ambient;
                colour = MixFog(colour, input.fogFactor);
                return half4(colour, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                positionCS = ApplyShadowClamping(positionCS);
                return positionCS;
            }

            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 DepthVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half DepthFrag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
            };

            Varyings DNVert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 DNFrag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                    float2 remapped = saturate(octNormalWS * 0.5 + 0.5);
                    return half4(PackFloat2To888(remapped), 0.0);
                #else
                    return half4(normalWS, 0.0);
                #endif
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
