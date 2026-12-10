Shader "RackRun/ThroughReceiverGlow"
{
    Properties
    {
        _GlowColor("Glow Color", Color) = (0.18, 0.92, 1.0, 0.85)
        _PulseSpeed("Pulse Speed", Float) = 4.2
        _RimPower("Rim Power", Range(0.5, 4.0)) = 1.6
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+50" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "ThroughGlowForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _GlowColor;
                float _PulseSpeed;
                half _RimPower;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }
            half4 frag(Varyings IN) : SV_Target
            {
                half3 N = normalize(IN.normalWS);
                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                half rim = pow(1.0h - abs(dot(N, V)), _RimPower);
                half pulse = 0.72h + 0.28h * sin(_Time.y * _PulseSpeed);
                half3 col = _GlowColor.rgb * (0.85h + 0.75h * rim) * pulse;
                half a = saturate(_GlowColor.a * (0.42h + 0.58h * rim) * pulse);
                return half4(col, a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ThroughGlow2D"
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _GlowColor;
                float _PulseSpeed;
                half _RimPower;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }
            half4 frag(Varyings IN) : SV_Target
            {
                half3 N = normalize(IN.normalWS);
                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                half rim = pow(1.0h - abs(dot(N, V)), _RimPower);
                half pulse = 0.72h + 0.28h * sin(_Time.y * _PulseSpeed);
                half3 col = _GlowColor.rgb * (0.85h + 0.75h * rim) * pulse;
                half a = saturate(_GlowColor.a * (0.42h + 0.58h * rim) * pulse);
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
