// Reused from Lockwork's AKM/GasFlow shader, upgraded with both UniversalForward and Universal2D passes
// so expanding propellant gas & muzzle blast ribbons render cleanly on both 3D and 2D URP renderers.
Shader "RackRun/GasFlow"
{
    Properties
    {
        _Front("Front (u)", Range(0,1)) = 0
        _Back("Back (u)", Range(0,1)) = 0
        _Pressure("Pressure", Range(0,1)) = 0
        _Scroll("Scroll", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest("ZTest", Float) = 8
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+25" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "GasForward"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Front;
                half _Back;
                half _Pressure;
                float _Scroll;
            CBUFFER_END

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };

            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_TRANSFER_INSTANCE_ID(i, o);
                o.cs = TransformObjectToHClip(i.pos.xyz);
                o.uv = i.uv;
                return o;
            }

            inline half noise1(float x) { return frac(sin(floor(x) * 12.9898) * 43758.5453); }
            inline half vnoise(float x) { float f = frac(x); f = f * f * (3.0 - 2.0 * f); return lerp(noise1(x), noise1(x + 1.0), f); }

            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half u = i.uv.x;
                half v = abs(i.uv.y * 2.0h - 1.0h);
                half mask = (1.0h - smoothstep(_Front - 0.03h, _Front + 0.02h, u)) * smoothstep(_Back - 0.03h, _Back + 0.02h, u);
                half body = 1.0h - v * v;
                float n = vnoise(u * 34.0 - _Scroll) * 0.6 + vnoise(u * 89.0 - _Scroll * 1.7) * 0.4;
                half p = saturate(_Pressure * (0.55h + 0.45h * (half)n));
                half3 c = lerp(half3(0.08, 0.18, 0.55), half3(1.0, 0.38, 0.06), saturate(p * 2.2h));
                c = lerp(c, half3(1.0, 0.94, 0.76), saturate(p * 2.2h - 1.1h));
                return half4(c * mask * body * (0.28h + 2.4h * p), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Gas2D"
            Tags { "LightMode"="Universal2D" }
            Blend One One
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Front;
                half _Back;
                half _Pressure;
                float _Scroll;
            CBUFFER_END

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };

            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_TRANSFER_INSTANCE_ID(i, o);
                o.cs = TransformObjectToHClip(i.pos.xyz);
                o.uv = i.uv;
                return o;
            }

            inline half noise1(float x) { return frac(sin(floor(x) * 12.9898) * 43758.5453); }
            inline half vnoise(float x) { float f = frac(x); f = f * f * (3.0 - 2.0 * f); return lerp(noise1(x), noise1(x + 1.0), f); }

            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half u = i.uv.x;
                half v = abs(i.uv.y * 2.0h - 1.0h);
                half mask = (1.0h - smoothstep(_Front - 0.03h, _Front + 0.02h, u)) * smoothstep(_Back - 0.03h, _Back + 0.02h, u);
                half body = 1.0h - v * v;
                float n = vnoise(u * 34.0 - _Scroll) * 0.6 + vnoise(u * 89.0 - _Scroll * 1.7) * 0.4;
                half p = saturate(_Pressure * (0.55h + 0.45h * (half)n));
                half3 c = lerp(half3(0.08, 0.18, 0.55), half3(1.0, 0.38, 0.06), saturate(p * 2.2h));
                c = lerp(c, half3(1.0, 0.94, 0.76), saturate(p * 2.2h - 1.1h));
                return half4(c * mask * body * (0.28h + 2.4h * p), 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
