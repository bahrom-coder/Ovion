Shader "Ovion/Water"
{
    // Stylised water: layered waves, depth-tinted colour (turquoise shallows to deep blue), shoreline
    // foam, sky reflection with fresnel, a sharp sun glint and the shared atmospheric haze.
    // Depth effects need the camera depth texture; when it is off (Low quality) the shader falls back
    // to a view-angle tint so it still looks right.
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.25, 0.78, 0.85, 0.72)
        _DeepColor ("Deep Color", Color) = (0.08, 0.32, 0.6, 0.85)
        _WaveHeight ("Wave Height", Float) = 0.18
        _WaveScale ("Wave Scale", Float) = 0.12
        _Sparkle ("Sparkle", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "OvionAtmosphere.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half _WaveHeight;
                half _WaveScale;
                half _Sparkle;
            CBUFFER_END
            half4 _OvionAmbientSky;
            float _OvionDepthAvailable; // 1 when the camera renders a depth texture

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            float WaveAt(float2 p, float t)
            {
                return sin(p.x * _WaveScale + t * 1.3) * 0.5 + sin((p.x + p.y) * _WaveScale * 0.7 + t * 0.9) * 0.35
                     + sin(p.y * _WaveScale * 1.6 - t * 1.7) * 0.15;
            }

            // Small fast ripples in the pixel shader add detail without extra vertices.
            float2 Ripples(float2 p, float t)
            {
                float2 a = float2(sin(p.x * 1.7 + t * 2.1 + sin(p.y * 0.9)), cos(p.y * 1.9 - t * 1.8 + sin(p.x * 1.1)));
                float2 b = float2(sin(p.y * 3.3 - t * 2.7), cos(p.x * 3.1 + t * 2.4));
                return a * 0.6 + b * 0.4;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float t = _Time.y;
                float h = WaveAt(ws.xz, t);
                ws.y += h * _WaveHeight;
                float e = 0.5;
                float hx = WaveAt(ws.xz + float2(e, 0), t) - h;
                float hz = WaveAt(ws.xz + float2(0, e), t) - h;
                o.normalWS = normalize(float3(-hx * _WaveHeight * 4.0, 1.0, -hz * _WaveHeight * 4.0));
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float dist = length(i.positionWS - _WorldSpaceCameraPos);
                // Ripples fade with distance so far water stays calm instead of aliasing.
                float rippleFade = saturate(1.0 - dist / 120.0);
                float2 r = Ripples(i.positionWS.xz, t) * 0.06 * rippleFade;
                float3 n = normalize(i.normalWS + float3(r.x, 0, r.y));
                Light mainLight = GetMainLight();
                half fresnel = pow(1.0 - saturate(dot(n, v)), 4.0);

                // Water depth under this pixel (metres along the view ray, roughly).
                half depth01 = fresnel;
                half foam = 0.0;
                if (_OvionDepthAvailable > 0.5)
                {
                    float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                    float sceneEye = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                    float surfEye = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                    float waterDepth = max(0.0, sceneEye - surfEye);
                    depth01 = saturate(1.0 - exp(-waterDepth * 0.35));
                    // Shoreline foam: a band where the water meets the ground, broken up by moving noise.
                    float band = saturate(1.0 - waterDepth / 0.9);
                    float breakup = 0.5 + 0.5 * sin(i.positionWS.x * 2.3 + t * 1.5) * sin(i.positionWS.z * 2.1 - t * 1.2);
                    foam = smoothstep(0.35, 0.75, band * (0.6 + 0.6 * breakup)) * rippleFade;
                }

                half3 water = lerp(_ShallowColor.rgb, _DeepColor.rgb, depth01);
                half lightAmount = 0.35 + 0.65 * saturate(mainLight.direction.y + 0.2);
                half3 col = water * lightAmount * mainLight.color + water * _OvionAmbientSky.rgb * 0.45;

                // Sky reflection: horizon haze at grazing angles, zenith-ish ambient looking down.
                float3 refl = reflect(-v, n);
                half3 skyRefl = lerp(_OvionFogColor.rgb, _OvionAmbientSky.rgb * 1.4, saturate(refl.y * 2.0));
                col = lerp(col, skyRefl, fresnel * 0.75);

                // Sun glint.
                float3 h = normalize(mainLight.direction + v);
                half spec = pow(saturate(dot(n, h)), 220.0);
                col += mainLight.color * smoothstep(0.25, 0.6, spec) * _Sparkle * 1.6;

                col = lerp(col, half3(0.95, 0.98, 1.0) * (0.55 + 0.45 * lightAmount), foam);
                half alpha = saturate(lerp(_ShallowColor.a * 0.75, _DeepColor.a, depth01) + fresnel * 0.25 + foam);
                col = OvionApplyFog(col, i.positionWS);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
