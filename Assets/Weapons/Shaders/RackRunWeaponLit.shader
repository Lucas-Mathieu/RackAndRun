Shader "RackRun/WeaponLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)
        _MetallicGlossMap("Metallic (R) Smoothness (A)", 2D) = "black" {}
        _Metallic("Metallic Scale", Range(0,1)) = 1.0
        _Smoothness("Smoothness Scale", Range(0,1)) = 1.0
        _OcclusionMap("Occlusion (G)", 2D) = "white" {}
        _OcclusionStrength("Occlusion Strength", Range(0,1)) = 1.0
        [Normal] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Float) = 1.0
        _HighlightColor("Hover Highlight (RGB, A=strength)", Color) = (0,0,0,0)
        _FixHighlightColor("Fix Guide Highlight (RGB, A=strength)", Color) = (0,0,0,0)
        _CutawayEnabled("Cutaway Plane Enabled", Float) = 0.0
        _CutawayPlane("Cutaway Plane (nx, ny, nz, d)", Vector) = (1,0,0,0)
        _CutawayBoxEnabled("Cutaway Window Enabled", Float) = 0.0
        _CutawayZAxis("Cutaway Forward Axis (xyz, -dot0)", Vector) = (0,0,1,0)
        _CutawayYAxis("Cutaway Up Axis (xyz, -dot0)", Vector) = (0,1,0,0)
        _CutawayWindow("Cutaway Window (zMin, zMax, yMin, yMax)", Vector) = (-1,1,-1,1)
        _CutawayStyle("Cutaway Style (cornerRadius, rimWidth, bevelWidth, interiorLift)", Vector) = (0.008, 0.0018, 0.0032, 1.0)
        _CutawayRimColor("Cutaway Machined Rim Color", Color) = (0.82, 0.86, 0.91, 1.0)
        [Enum(UnityEngine.Rendering.CullMode)] _CullMode("Cull Mode", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        // Pass 1: Full URP 3D PBR lighting (used by Renderer3D / standard URP 3D cameras)
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_CullMode]
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Metallic;
                half _Smoothness;
                half _OcclusionStrength;
                half _BumpScale;
                half4 _HighlightColor;
                half4 _FixHighlightColor;
                float _CutawayEnabled;
                float4 _CutawayPlane;
                float _CutawayBoxEnabled;
                float4 _CutawayZAxis;
                float4 _CutawayYAxis;
                float4 _CutawayWindow;
                float4 _CutawayStyle;
                half4 _CutawayRimColor;
            CBUFFER_END

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_MetallicGlossMap);
            TEXTURE2D(_OcclusionMap);
            TEXTURE2D(_BumpMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS    : TEXCOORD2;
                half4 tangentWS   : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float EvalCutaway(float3 posWS)
            {
                if (_CutawayEnabled < 0.5) return 10.0;
                float dist = dot(posWS, _CutawayPlane.xyz) + _CutawayPlane.w;
                if (_CutawayBoxEnabled > 0.5)
                {
                    float wz = dot(posWS, _CutawayZAxis.xyz) + _CutawayZAxis.w;
                    float wy = dot(posWS, _CutawayYAxis.xyz) + _CutawayYAxis.w;
                    float2 winCenter = 0.5 * float2(_CutawayWindow.x + _CutawayWindow.y, _CutawayWindow.z + _CutawayWindow.w);
                    float2 winHalf = max(float2(0.001, 0.001), 0.5 * float2(_CutawayWindow.y - _CutawayWindow.x, _CutawayWindow.w - _CutawayWindow.z));
                    float rad = min(_CutawayStyle.x, min(winHalf.x, winHalf.y) * 0.92);
                    float2 q = abs(float2(wz, wy) - winCenter) - (winHalf - rad);
                    float sdWin = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - rad;
                    if (dist < 0.0 && sdWin < 0.0) clip(-1.0);
                    if (dist < 0.0) return sdWin;
                    if (sdWin < 0.0) return dist;
                    return length(float2(dist, sdWin));
                }
                clip(dist);
                return dist;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.normalWS = nrm.normalWS;
                OUT.tangentWS = half4(nrm.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float edgeDist = EvalCutaway(IN.positionWS);

                half4 baseCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                half4 ms = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_BaseMap, IN.uv);
                half aoSample = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_BaseMap, IN.uv).g;
                half ao = lerp(1.0h, aoSample, _OcclusionStrength);
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, IN.uv), _BumpScale);

                half flip = facing < 0 ? -1.0h : 1.0h;
                half3 n = normalize(IN.normalWS) * flip;
                half3 t = normalize(IN.tangentWS.xyz);
                half3 b = cross(n, t) * IN.tangentWS.w;
                half3 normalWS = normalize(t * normalTS.x + b * normalTS.y + n * normalTS.z);

                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                // Clean machined cutaway styling:
                // 1) Interior backfaces get a softly lit matte-machined technical cavity tone (never a black hole!)
                // 2) Cut boundary gets a crisp, anti-aliased satin-steel machined bevel rim + subtle wall-thickness shadow
                half3 alb = baseCol.rgb;
                half met = saturate(ms.r * _Metallic);
                half sm  = saturate(ms.a * _Smoothness);
                half3 cutEmission = half3(0, 0, 0);

                if (_CutawayEnabled > 0.5)
                {
                    if (facing < 0)
                    {
                        half3 cavityTint = half3(0.32h, 0.36h, 0.41h);
                        alb = lerp(baseCol.rgb * 0.9h, cavityTint, 0.58h * _CutawayStyle.w);
                        met = lerp(met, 0.22h, 0.65h);
                        sm = lerp(sm, 0.34h, 0.65h);
                        ao = lerp(ao, 0.92h, 0.45h);
                        cutEmission += half3(0.035h, 0.042h, 0.052h) * _CutawayStyle.w;
                    }

                    float aa = max(fwidth(edgeDist), 0.00025);
                    float rimW = _CutawayStyle.y;
                    float bevW = _CutawayStyle.z;
                    half rimMask = (half)(1.0 - smoothstep(rimW - aa, rimW + aa, edgeDist));
                    half bevelShadow = (half)((1.0 - smoothstep(rimW, bevW + aa, edgeDist)) * (1.0 - rimMask));

                    // Subtle recessed edge line outside the machined rim gives perceived wall thickness
                    alb *= (1.0h - bevelShadow * 0.26h);

                    // Crisp machined satin-steel cutaway edge
                    alb = lerp(alb, _CutawayRimColor.rgb, rimMask * 0.92h);
                    met = lerp(met, 0.72h, rimMask);
                    sm  = lerp(sm, 0.78h, rimMask);
                    cutEmission += _CutawayRimColor.rgb * (rimMask * 0.14h);
                }

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = alb;
                surfaceData.metallic = met;
                surfaceData.smoothness = sm;
                surfaceData.occlusion = ao;
                surfaceData.alpha = 1.0h;
                surfaceData.normalTS = normalTS;
                surfaceData.specular = half3(0, 0, 0);
                half ndv = saturate(dot(normalWS, inputData.viewDirectionWS));
                half rim = pow(1.0h - ndv, 2.2h);
                surfaceData.emission = cutEmission
                                     + _HighlightColor.rgb * _HighlightColor.a * (0.35h + 0.95h * rim)
                                     + _FixHighlightColor.rgb * _FixHighlightColor.a * (0.45h + 1.15h * rim);

                return UniversalFragmentPBR(inputData, surfaceData);
            }
            ENDHLSL
        }

        // Pass 2: URP 2D Renderer studio PBR fallback
        Pass
        {
            Name "Universal2DFallback"
            Tags { "LightMode"="Universal2D" }
            Cull [_CullMode]
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Metallic;
                half _Smoothness;
                half _OcclusionStrength;
                half _BumpScale;
                half4 _HighlightColor;
                half4 _FixHighlightColor;
                float _CutawayEnabled;
                float4 _CutawayPlane;
                float _CutawayBoxEnabled;
                float4 _CutawayZAxis;
                float4 _CutawayYAxis;
                float4 _CutawayWindow;
                float4 _CutawayStyle;
                half4 _CutawayRimColor;
            CBUFFER_END

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_MetallicGlossMap);
            TEXTURE2D(_OcclusionMap);
            TEXTURE2D(_BumpMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS    : TEXCOORD2;
                half4 tangentWS   : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float EvalCutaway(float3 posWS)
            {
                if (_CutawayEnabled < 0.5) return 10.0;
                float dist = dot(posWS, _CutawayPlane.xyz) + _CutawayPlane.w;
                if (_CutawayBoxEnabled > 0.5)
                {
                    float wz = dot(posWS, _CutawayZAxis.xyz) + _CutawayZAxis.w;
                    float wy = dot(posWS, _CutawayYAxis.xyz) + _CutawayYAxis.w;
                    float2 winCenter = 0.5 * float2(_CutawayWindow.x + _CutawayWindow.y, _CutawayWindow.z + _CutawayWindow.w);
                    float2 winHalf = max(float2(0.001, 0.001), 0.5 * float2(_CutawayWindow.y - _CutawayWindow.x, _CutawayWindow.w - _CutawayWindow.z));
                    float rad = min(_CutawayStyle.x, min(winHalf.x, winHalf.y) * 0.92);
                    float2 q = abs(float2(wz, wy) - winCenter) - (winHalf - rad);
                    float sdWin = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - rad;
                    if (dist < 0.0 && sdWin < 0.0) clip(-1.0);
                    if (dist < 0.0) return sdWin;
                    if (sdWin < 0.0) return dist;
                    return length(float2(dist, sdWin));
                }
                clip(dist);
                return dist;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.normalWS = nrm.normalWS;
                OUT.tangentWS = half4(nrm.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float edgeDist = EvalCutaway(IN.positionWS);

                half4 baseCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                half4 ms = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_BaseMap, IN.uv);
                half aoSample = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_BaseMap, IN.uv).g;
                half ao = lerp(1.0h, aoSample, _OcclusionStrength);
                half metallic = saturate(ms.r * _Metallic);
                half smoothness = saturate(ms.a * _Smoothness);
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, IN.uv), _BumpScale);

                half flip = facing < 0 ? -1.0h : 1.0h;
                half3 n = normalize(IN.normalWS) * flip;
                half3 t = normalize(IN.tangentWS.xyz);
                half3 b = cross(n, t) * IN.tangentWS.w;
                half3 N = normalize(t * normalTS.x + b * normalTS.y + n * normalTS.z);
                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));

                half3 L1 = normalize(half3(0.45, 0.72, -0.52));
                half3 L2 = normalize(half3(-0.65, 0.30, -0.68));
                half3 H1 = normalize(L1 + V);
                half3 H2 = normalize(L2 + V);

                half ndl1 = saturate(dot(N, L1));
                half ndl2 = saturate(dot(N, L2));
                half ndh1 = saturate(dot(N, H1));
                half ndh2 = saturate(dot(N, H2));
                half ndv  = saturate(dot(N, V));

                half3 alb = baseCol.rgb;
                half3 cutEm = half3(0, 0, 0);
                if (_CutawayEnabled > 0.5)
                {
                    if (facing < 0)
                    {
                        alb = lerp(baseCol.rgb * 0.9h, half3(0.32h, 0.36h, 0.41h), 0.58h * _CutawayStyle.w);
                        metallic = lerp(metallic, 0.22h, 0.65h);
                        smoothness = lerp(smoothness, 0.34h, 0.65h);
                        cutEm += half3(0.035h, 0.042h, 0.052h) * _CutawayStyle.w;
                    }
                    float aa = max(fwidth(edgeDist), 0.00025);
                    float rimW = _CutawayStyle.y;
                    float bevW = _CutawayStyle.z;
                    half rimMask = (half)(1.0 - smoothstep(rimW - aa, rimW + aa, edgeDist));
                    half bevelShadow = (half)((1.0 - smoothstep(rimW, bevW + aa, edgeDist)) * (1.0 - rimMask));
                    alb *= (1.0h - bevelShadow * 0.26h);
                    alb = lerp(alb, _CutawayRimColor.rgb, rimMask * 0.92h);
                    metallic = lerp(metallic, 0.72h, rimMask);
                    smoothness = lerp(smoothness, 0.78h, rimMask);
                    cutEm += _CutawayRimColor.rgb * (rimMask * 0.14h);
                }

                half3 diffColor = alb * (1.0h - metallic * 0.88h);
                half3 specColor = lerp(half3(0.04, 0.04, 0.04), alb, metallic);
                half specPow = exp2(10.0h * smoothness + 1.0h);
                half fresnel = pow(1.0h - ndv, 5.0h);
                half3 F = specColor + (1.0h - specColor) * fresnel * smoothness;

                half3 hemi = lerp(half3(0.24, 0.26, 0.29), half3(0.54, 0.57, 0.62), N.y * 0.5h + 0.5h);
                half3 envSpec = lerp(half3(0.26, 0.28, 0.32), half3(0.76, 0.80, 0.85), saturate(reflect(-V, N).y * 0.5h + 0.5h));

                half ao2 = ao * ao;
                half3 col = diffColor * (hemi * ao + ndl1 * half3(1.15, 1.12, 1.08) + ndl2 * half3(0.45, 0.49, 0.56));
                col += F * (pow(ndh1, specPow) * (smoothness * 2.0h + 0.25h) * 1.1h * ao + pow(ndh2, specPow) * 0.45h * ao + envSpec * (0.22h + 0.45h * smoothness) * ao2);
                col *= lerp(0.62h, 1.0h, ao);
                half rim = pow(1.0h - ndv, 2.2h);
                col += cutEm
                     + _HighlightColor.rgb * _HighlightColor.a * (0.35h + 0.95h * rim)
                     + _FixHighlightColor.rgb * _FixHighlightColor.a * (0.45h + 1.15h * rim);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_CullMode]

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Metallic;
                half _Smoothness;
                half _OcclusionStrength;
                half _BumpScale;
                half4 _HighlightColor;
                half4 _FixHighlightColor;
                float _CutawayEnabled;
                float4 _CutawayPlane;
                float _CutawayBoxEnabled;
                float4 _CutawayZAxis;
                float4 _CutawayYAxis;
                float4 _CutawayWindow;
                float4 _CutawayStyle;
                half4 _CutawayRimColor;
            CBUFFER_END

            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings ShadowPassVertex(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nrmWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, _LightDirection));
                return OUT;
            }
            half4 ShadowPassFragment(Varyings IN) : SV_Target
            {
                if (_CutawayEnabled > 0.5)
                {
                    float dist = dot(IN.positionWS, _CutawayPlane.xyz) + _CutawayPlane.w;
                    if (_CutawayBoxEnabled > 0.5)
                    {
                        float wz = dot(IN.positionWS, _CutawayZAxis.xyz) + _CutawayZAxis.w;
                        float wy = dot(IN.positionWS, _CutawayYAxis.xyz) + _CutawayYAxis.w;
                        float2 winCenter = 0.5 * float2(_CutawayWindow.x + _CutawayWindow.y, _CutawayWindow.z + _CutawayWindow.w);
                        float2 winHalf = max(float2(0.001, 0.001), 0.5 * float2(_CutawayWindow.y - _CutawayWindow.x, _CutawayWindow.w - _CutawayWindow.z));
                        float rad = min(_CutawayStyle.x, min(winHalf.x, winHalf.y) * 0.92);
                        float2 q = abs(float2(wz, wy) - winCenter) - (winHalf - rad);
                        float sdWin = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - rad;
                        if (dist < 0.0 && sdWin < 0.0) clip(-1.0);
                    }
                    else
                    {
                        clip(dist);
                    }
                }
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_CullMode]

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Metallic;
                half _Smoothness;
                half _OcclusionStrength;
                half _BumpScale;
                half4 _HighlightColor;
                half4 _FixHighlightColor;
                float _CutawayEnabled;
                float4 _CutawayPlane;
                float _CutawayBoxEnabled;
                float4 _CutawayZAxis;
                float4 _CutawayYAxis;
                float4 _CutawayWindow;
                float4 _CutawayStyle;
                half4 _CutawayRimColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                return OUT;
            }
            half4 DepthFrag(Varyings IN) : SV_Target
            {
                if (_CutawayEnabled > 0.5)
                {
                    float dist = dot(IN.positionWS, _CutawayPlane.xyz) + _CutawayPlane.w;
                    if (_CutawayBoxEnabled > 0.5)
                    {
                        float wz = dot(IN.positionWS, _CutawayZAxis.xyz) + _CutawayZAxis.w;
                        float wy = dot(IN.positionWS, _CutawayYAxis.xyz) + _CutawayYAxis.w;
                        float2 winCenter = 0.5 * float2(_CutawayWindow.x + _CutawayWindow.y, _CutawayWindow.z + _CutawayWindow.w);
                        float2 winHalf = max(float2(0.001, 0.001), 0.5 * float2(_CutawayWindow.y - _CutawayWindow.x, _CutawayWindow.w - _CutawayWindow.z));
                        float rad = min(_CutawayStyle.x, min(winHalf.x, winHalf.y) * 0.92);
                        float2 q = abs(float2(wz, wy) - winCenter) - (winHalf - rad);
                        float sdWin = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - rad;
                        if (dist < 0.0 && sdWin < 0.0) clip(-1.0);
                    }
                    else
                    {
                        clip(dist);
                    }
                }
                return 0;
            }
            ENDHLSL
        }
    }
}
