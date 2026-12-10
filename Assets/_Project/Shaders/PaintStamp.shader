// Paint Stamp (internal)
// Draws a paintable mesh "unwrapped" into its paint-mask render texture: each vertex is
// placed at its UV2 coordinate, and each texel works out how close its world position is
// to the current brush stroke. Painted texels are accumulated with a Max blend.
//
// Pass 0 "Stamp": paints the brush footprint (a rounded, swept rectangle with noisy edges).
// Pass 1 "Fill":  writes 1 everywhere the mesh covers UV space (used to measure coverage).
//
// The stroke parameters are global shader values set by PaintSystem before each stamp.
Shader "Hidden/AWWC/Paint Stamp"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float2 uv2        : TEXCOORD1;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS   : TEXCOORD1;
        };

        Varyings UnwrapVert(Attributes input)
        {
            Varyings o;
            float2 p = input.uv2 * 2.0 - 1.0;
            #if UNITY_UV_STARTS_AT_TOP
                p.y = -p.y;
            #endif
            o.positionCS = float4(p, 0.5, 1.0);
            o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            o.normalWS = TransformObjectToWorldNormal(input.normalOS);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "Stamp"
            BlendOp Max
            Blend One One

            HLSLPROGRAM
            #pragma vertex UnwrapVert
            #pragma fragment StampFrag

            float4 _AWWC_StampA;      // xyz: stroke start (world)
            float4 _AWWC_StampB;      // xyz: stroke end (world)
            float4 _AWWC_StampAxis;   // xyz: roller axis (world, unit), w: half width along the axis
            float4 _AWWC_StampShape;  // x: radius, y: edge softness, z: edge noise amount, w: noise frequency
            float4 _AWWC_StampFacing; // xyz: direction towards the painter, w: random seed

            float Hash31(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float ValueNoise(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash31(i + float3(0, 0, 0)), Hash31(i + float3(1, 0, 0)), f.x),
                                 lerp(Hash31(i + float3(0, 1, 0)), Hash31(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash31(i + float3(0, 0, 1)), Hash31(i + float3(1, 0, 1)), f.x),
                                 lerp(Hash31(i + float3(0, 1, 1)), Hash31(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            half4 StampFrag(Varyings input) : SV_Target
            {
                float3 axis = _AWWC_StampAxis.xyz;
                float halfWidth = _AWWC_StampAxis.w;
                float3 a = _AWWC_StampA.xyz;
                float3 b = _AWWC_StampB.xyz;

                // Split the texel offset into "along the roller axis" and "everything else".
                float3 q = input.positionWS - a;
                float along = dot(q, axis);
                float3 qPerp = q - axis * along;

                // Distance from qPerp to the stroke segment (with the axis component removed).
                float3 seg = (b - a);
                seg -= axis * dot(seg, axis);
                float segLenSq = max(dot(seg, seg), 1e-6);
                float t = saturate(dot(qPerp, seg) / segLenSq);
                float distPerp = length(qPerp - seg * t);

                // Recompute "along" relative to the matching point on the stroke so a moving
                // roller paints a straight band rather than a skewed one.
                float alongAtT = along - dot(b - a, axis) * t;
                float alongExcess = max(abs(alongAtT) - halfWidth, 0.0);
                float dist = sqrt(alongExcess * alongExcess + distPerp * distPerp);

                float3 np = input.positionWS * _AWWC_StampShape.w + _AWWC_StampFacing.w;
                float noise = ValueNoise(np) * 0.65 + ValueNoise(np * 2.7) * 0.35; // 0..1
                float radius = _AWWC_StampShape.x * (1.0 + (noise - 0.5) * 2.0 * _AWWC_StampShape.z);
                float value = saturate((radius - dist) / max(_AWWC_StampShape.y, 1e-4));

                // Don't paint the back of thin objects: faces pointing away from the painter are skipped.
                float facing = dot(normalize(input.normalWS), _AWWC_StampFacing.xyz);
                value *= saturate(facing * 5.0 + 1.0);

                return half4(value, value, value, value);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Fill"

            HLSLPROGRAM
            #pragma vertex UnwrapVert
            #pragma fragment FillFrag
            half4 FillFrag(Varyings input) : SV_Target { return 1; }
            ENDHLSL
        }
    }
}
