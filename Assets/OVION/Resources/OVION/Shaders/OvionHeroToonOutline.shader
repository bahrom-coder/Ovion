Shader "Ovion/HeroToonOutline"
{
    // Textured cel-shaded character shader with tangent-space normals, emission maps, and crisp
    // distance-scaled ink outlines. Used for textured hero characters (e.g. Bahrom.fbx).
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _BaseMap ("Base Map", 2D) = "white" {}
        _ShadeColor ("Shade Tint", Color) = (0.58, 0.60, 0.82, 1)
        _RimColor ("Rim Color (A = strength)", Color) = (0.85, 0.94, 1.0, 0.45)
        _EmissionColor ("Emission", Color) = (0, 0, 0, 0)
        _EmissionMap ("Emission Map", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1.0
        _Metallic ("Metallic", Range(0, 1)) = 0.0
        _Gloss ("Smoothness", Range(0, 1)) = 0.3
        _ShadowReceive ("Cast Shadow Strength", Range(0, 1)) = 1.0
        _HairSpec ("Anime Hair Halo", Range(0, 1)) = 0.0
        _OutlineColor ("Outline Color", Color) = (0.09, 0.07, 0.14, 1)
        _OutlineWidth ("Outline Width", Float) = 0.006
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex HeroToonVert
            #pragma fragment HeroToonFrag
            #pragma multi_compile _ _OVION_REALISTIC
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "OvionAtmosphere.hlsl"

            TEXTURE2D(_BaseMap);      SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissionMap);  SAMPLER(sampler_EmissionMap);
            TEXTURE2D(_BumpMap);      SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _ShadeColor;
                half4 _RimColor;
                half4 _EmissionColor;
                half4 _OutlineColor;
                half _BumpScale;
                half _Metallic;
                half _Gloss;
                half _ShadowReceive;
                half _HairSpec;
                half _OutlineWidth;
            CBUFFER_END

            half4 _OvionAmbientSky;
            half4 _OvionAmbientGround;
            float _OvionCloudCoverage;
            float _OvionCloudShadows;

            struct HeroAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct HeroVaryings
            {
                float4 positionCS  : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float3 tangentWS   : TEXCOORD2;
                float3 bitangentWS : TEXCOORD3;
                float2 uv          : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            half3 HeroAmbient(float3 normalWS)
            {
                half t = saturate(normalWS.y * 0.5 + 0.5);
                return lerp(_OvionAmbientGround.rgb, _OvionAmbientSky.rgb, t);
            }

            HeroVaryings HeroToonVert(HeroAttributes v)
            {
                HeroVaryings o = (HeroVaryings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                VertexPositionInputs posInputs = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs nrmInputs = GetVertexNormalInputs(v.normalOS, v.tangentOS);

                o.positionCS  = posInputs.positionCS;
                o.positionWS  = posInputs.positionWS;
                o.normalWS    = nrmInputs.normalWS;
                o.tangentWS   = nrmInputs.tangentWS;
                o.bitangentWS = nrmInputs.bitangentWS;
                o.uv          = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 HeroToonFrag(HeroVaryings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);

                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half3 albedo = _BaseColor.rgb * baseSample.rgb;

                float3 n = normalize(i.normalWS);
                if (abs(_BumpScale) > 0.001 && dot(i.tangentWS, i.tangentWS) > 0.001)
                {
                    half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale * 0.65);
                    float3x3 tbn = float3x3(normalize(i.tangentWS), normalize(i.bitangentWS), n);
                    n = normalize(mul(normalTS, tbn));
                }

                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                half aoDirect = 1.0, aoIndirect = 1.0;
            #if defined(_SCREEN_SPACE_OCCLUSION)
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                aoDirect = ao.directAmbientOcclusion;
                aoIndirect = ao.indirectAmbientOcclusion;
            #endif

                half ndl = dot(n, mainLight.direction);
                half rawShadow = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                half shadow = lerp(1.0, rawShadow, _ShadowReceive);

            #if defined(_OVION_REALISTIC)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = viewDir;
                inputData.shadowCoord = shadowCoord;
                inputData.bakedGI = HeroAmbient(n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = _Metallic;
                surface.smoothness = _Gloss;
                surface.occlusion = 1.0;
                surface.emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).rgb * _EmissionColor.rgb;
                surface.alpha = 1.0;
                surface.normalTS = half3(0, 0, 1);

                half4 pbr = UniversalFragmentPBR(inputData, surface);
                pbr.rgb = OvionApplyFog(pbr.rgb, i.positionWS);
                return half4(pbr.rgb, 1.0);
            #endif

                // Soft skin wrap vs crisp two-tone anime cel shading with warm subsurface terminator band.
                half edgeLow = lerp(-0.18, -0.04, _ShadowReceive);
                half edgeHigh = lerp(0.16, 0.08, _ShadowReceive);
                half core = smoothstep(edgeLow, edgeHigh, ndl);
                half lit = core * shadow;

                half3 ambient = HeroAmbient(n) * aoIndirect;
                half3 bounce = max(ambient * 1.65 + mainLight.color * 0.20, half3(0.38, 0.40, 0.50));
                half3 shadeColor = albedo * _ShadeColor.rgb * bounce;
                half3 litColor = albedo * (mainLight.color * aoDirect + ambient * 0.38);
                half3 color = lerp(shadeColor, litColor, lit);

                // Warm subsurface scatter band right along the terminator.
                half terminator = saturate(1.0 - abs(ndl - 0.02) * 9.0) * shadow;
                color += albedo * mainLight.color * terminator * half3(0.28, 0.11, 0.05);

                // Stylised anime hair halo highlight band (silky ring across crown/locks).
                if (_HairSpec > 0.01)
                {
                    float3 hh = normalize(viewDir + mainLight.direction + float3(0, 0.45, 0));
                    half band = smoothstep(0.68, 0.80, saturate(dot(n, hh)));
                    half upperMask = smoothstep(-0.2, 0.45, n.y);
                    half3 hairHaloTint = lerp(albedo * 2.2 + half3(0.14, 0.18, 0.30), half3(0.38, 0.60, 1.0), 0.30);
                    color += hairHaloTint * band * upperMask * _HairSpec * 0.45 * (0.55 + 0.45 * lit);
                }

                // Sharp specular on smooth metals/hair/leather; soft fabric sheen on matte woven cloth & skin.
                if (_Gloss > 0.44 || _Metallic > 0.20)
                {
                    float3 h = normalize(mainLight.direction + viewDir);
                    half ndh = saturate(dot(n, h));
                    half powExp = lerp(14.0, 96.0, _Gloss);
                    half spec = smoothstep(0.45, 0.56, pow(ndh, powExp));
                    half specStrength = lerp(0.14, 0.78, _Metallic) * lerp(0.32, 1.0, _Gloss);
                    half3 specTint = lerp(mainLight.color, albedo * mainLight.color * 1.30 + mainLight.color * 0.30, _Metallic);
                    color += specTint * spec * specStrength * lit;
                }
                else
                {
                    half velvet = pow(1.0 - saturate(dot(n, viewDir)), 2.4) * (1.0 - _Metallic);
                    color += albedo * velvet * 0.14 * (0.45 + 0.55 * saturate(ndl));
                }

                // Metallic cool sky reflection tint at grazing angles.
                if (_Metallic > 0.05)
                {
                    half fres = pow(1.0 - saturate(dot(n, viewDir)), 3.0);
                    color += albedo * _OvionAmbientSky.rgb * fres * _Metallic * 0.55;
                }

            #if defined(_ADDITIONAL_LIGHTS)
                uint lightCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < lightCount; ++li)
                {
                    Light l = GetAdditionalLight(li, i.positionWS);
                    half andl = saturate(dot(n, l.direction)) * l.distanceAttenuation;
                    color += albedo * l.color * smoothstep(0.05, 0.25, andl);
                }
            #endif

                // Subtle sky-tinted rim keeps hero silhouette readable even facing away from the sun.
                half rim = pow(1.0 - saturate(dot(n, viewDir)), 3.4);
                half lightWeight = lerp(0.28, 1.0, saturate(ndl * 0.5 + 0.5));
                color += _RimColor.rgb * _RimColor.a * rim * lightWeight * (0.65 + 0.35 * _OvionAmbientSky.rgb * 2.0);

                // Emissive cloak runes, eye glow, belt crystal & visor lines.
                half3 emSample = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).rgb;
                color += emSample * _EmissionColor.rgb;

                color = OvionApplyFog(color, i.positionWS);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex HeroOutlineVert
            #pragma fragment HeroOutlineFrag
            #pragma multi_compile_vertex _ _OVION_REALISTIC
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "OvionAtmosphere.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _ShadeColor;
                half4 _RimColor;
                half4 _EmissionColor;
                half4 _OutlineColor;
                half _BumpScale;
                half _Metallic;
                half _Gloss;
                half _ShadowReceive;
                half _HairSpec;
                half _OutlineWidth;
            CBUFFER_END

            struct OutlineAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct OutlineVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            OutlineVaryings HeroOutlineVert(OutlineAttributes v)
            {
                OutlineVaryings o = (OutlineVaryings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
            #if defined(_OVION_REALISTIC)
                o.positionWS = positionWS;
                o.positionCS = float4(2.0, 2.0, 2.0, 1.0);
                return o;
            #endif
                if (_OutlineWidth <= 0.0001)
                {
                    o.positionWS = positionWS;
                    o.positionCS = float4(2.0, 2.0, 2.0, 1.0);
                    return o;
                }
                float3 normalWS = normalize(TransformObjectToWorldNormal(v.normalOS));
                float camDist = length(_WorldSpaceCameraPos - positionWS);
                float scale = clamp(camDist * 0.25, 0.55, 2.2);
                positionWS += normalWS * (_OutlineWidth * scale);
                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                return o;
            }

            half4 HeroOutlineFrag(OutlineVaryings i) : SV_Target
            {
                return half4(OvionApplyFog(_OutlineColor.rgb, i.positionWS), 1.0);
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
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex HeroShadowVert
            #pragma fragment HeroShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            ShadowVaryings HeroShadowVert(ShadowAttributes v)
            {
                ShadowVaryings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = positionCS;
                return o;
            }

            half4 HeroShadowFrag(ShadowVaryings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex HeroDepthVert
            #pragma fragment HeroDepthFrag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            DepthVaryings HeroDepthVert(DepthAttributes v)
            {
                DepthVaryings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformWorldToHClip(TransformObjectToWorld(v.positionOS.xyz));
                return o;
            }

            half4 HeroDepthFrag(DepthVaryings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex HeroDepthNormalsVert
            #pragma fragment HeroDepthNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct DepthNormalsAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthNormalsVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
            };

            DepthNormalsVaryings HeroDepthNormalsVert(DepthNormalsAttributes v)
            {
                DepthNormalsVaryings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformWorldToHClip(TransformObjectToWorld(v.positionOS.xyz));
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 HeroDepthNormalsFrag(DepthNormalsVaryings i) : SV_Target
            {
            #if defined(_GBUFFER_NORMALS_OCT)
                float3 normalWS = normalize(i.normalWS);
                float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                float2 remapped = saturate(octNormalWS * 0.5 + 0.5);
                return half4(PackFloat2To888(remapped), 0.0);
            #else
                return half4(NormalizeNormalPerPixel(i.normalWS), 0.0);
            #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
