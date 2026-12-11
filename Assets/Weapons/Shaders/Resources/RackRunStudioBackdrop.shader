Shader "RackRun/StudioBackdrop"
{
    Properties
    {
        _TopColor("Top Color", Color) = (0.86, 0.89, 0.92, 1)
        _CenterColor("Center Glow Color", Color) = (0.93, 0.95, 0.97, 1)
        _BottomColor("Bottom Color", Color) = (0.76, 0.80, 0.85, 1)
        _GridColor("Grid Color", Color) = (0.42, 0.56, 0.72, 0.0)
        _GridScale("Grid Scale", Float) = 22.0
        _MainTex("Backdrop Texture", 2D) = "white" {}
        _UseTex("Use Texture", Float) = 0.0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Background" }

        Pass
        {
            Name "Backdrop"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _CenterColor;
                half4 _BottomColor;
                half4 _GridColor;
                float _GridScale;
                float _UseTex;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                if (_UseTex > 0.5)
                {
                    half3 texCol = (half3)SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv).rgb;
                    return half4(texCol, 1.0h);
                }

                float2 uv = IN.uv;
                half3 grad = lerp(_BottomColor.rgb, _TopColor.rgb, (half)smoothstep(0.0, 1.0, uv.y));
                float2 d = (uv - float2(0.5, 0.52)) * float2(1.25, 1.0);
                half radial = (half)exp(-dot(d, d) * 2.6);
                half3 col = lerp(grad, _CenterColor.rgb, radial * 0.75h);

                if (_GridColor.a > 0.001h)
                {
                    float2 gp = uv * float2(_GridScale * 1.7778, _GridScale);
                    float2 fMinor = abs(frac(gp - 0.5) - 0.5) / max(fwidth(gp), 0.0005);
                    float minorLine = 1.0 - saturate(min(fMinor.x, fMinor.y));
                    float2 gpMaj = gp * 0.25;
                    float2 fMajor = abs(frac(gpMaj - 0.5) - 0.5) / max(fwidth(gpMaj), 0.0005);
                    float majorLine = 1.0 - saturate(min(fMajor.x, fMajor.y));
                    half g = saturate((half)(minorLine * 0.35 + majorLine * 0.85)) * _GridColor.a;
                    col = lerp(col, _GridColor.rgb, g);
                }

                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }
}
