// Contrast-adaptive sharpening (after AMD FidelityFX CAS) applied after post-processing, so the
// procedural, MSAA-resolved image reads crisp instead of soft. Strength comes from _OvionSharpness
// (set per graphics preset); 0 leaves the image untouched.
// The same pass adds screen-space light shafts (god rays): a radial march from each pixel towards the
// sun over a mask of bright, open sky (far-plane depth), so trees, peaks and islands cut visible beams.
// Strength: _OvionShafts (graphics preset); sun position and colour: _OvionSunScreen / _OvionShaftColor.
Shader "Ovion/Sharpen"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "Sharpen"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float _OvionSharpness;
            float _OvionShafts;          // 0 = off
            float _OvionDepthAvailable;  // 1 when the camera renders a depth texture
            float4 _OvionSunScreen;      // xy: sun viewport position, z: visibility 0..1
            half4 _OvionShaftColor;

            // Bright open sky at uv: far-plane depth, weighted by how bright the sky is there.
            half SkyLight(float2 uv)
            {
                float raw = SampleSceneDepth(uv);
            #if UNITY_REVERSED_Z
                half sky = raw <= 1e-5 ? 1.0 : 0.0;
            #else
                half sky = raw >= 1.0 - 1e-5 ? 1.0 : 0.0;
            #endif
                half3 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
                half lum = dot(c, half3(0.299, 0.587, 0.114));
                return sky * smoothstep(0.42, 0.95, lum);
            }

            half3 LightShafts(float2 uv)
            {
                float vis = _OvionSunScreen.z * _OvionShafts;
                if (vis <= 0.001 || _OvionDepthAvailable < 0.5) return 0;
                const int STEPS = 20;
                float2 toSun = _OvionSunScreen.xy - uv;
                // March at most ~60% of the screen: long beams near the sun, nothing at the far side.
                float2 stepUV = toSun * (0.62 / STEPS);
                float2 p = uv;
                half sum = 0.0, weight = 1.0;
                // Per-pixel jitter hides banding between the 20 taps.
                float jitter = frac(sin(dot(uv * _ScreenParams.xy, float2(12.9898, 78.233))) * 43758.5453);
                p += stepUV * jitter;
                [unroll] for (int k = 0; k < STEPS; k++)
                {
                    sum += SkyLight(p) * weight;
                    weight *= 0.93;
                    p += stepUV;
                }
                sum /= STEPS * 0.55;
                // Beams fade with distance from the sun on screen (aspect corrected).
                float2 d = toSun * float2(_ScreenParams.x / _ScreenParams.y, 1.0);
                half falloff = saturate(1.0 - length(d) * 0.6);
                return _OvionShaftColor.rgb * sum * falloff * falloff * vis * 1.8;
            }

            half3 Tap(float2 uv) { return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv).rgb; }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 centre = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);
                half3 shafts = LightShafts(uv);
                if (_OvionSharpness <= 0.001) return half4(centre.rgb + shafts, centre.a);
                float2 t = _BlitTexture_TexelSize.xy;
                half3 c = saturate(centre.rgb);
                half3 n = saturate(Tap(uv + float2(0, t.y)));
                half3 s = saturate(Tap(uv - float2(0, t.y)));
                half3 e = saturate(Tap(uv + float2(t.x, 0)));
                half3 w = saturate(Tap(uv - float2(t.x, 0)));
                half3 mn = min(c, min(min(n, s), min(e, w)));
                half3 mx = max(c, max(max(n, s), max(e, w)));
                // Less sharpening where local contrast is already high: no halos on hard edges.
                half3 amp = sqrt(saturate(min(mn, 1.0 - mx) / max(mx, 1e-4)));
                half3 wgt = -amp * lerp(0.125, 0.2, saturate(_OvionSharpness));
                half3 result = (c + (n + s + e + w) * wgt) / (1.0 + 4.0 * wgt);
                // Screen blend keeps beams from clipping already-bright sky to white.
                half3 lit = saturate(result);
                lit = 1.0 - (1.0 - lit) * (1.0 - saturate(shafts));
                return half4(lit, centre.a);
            }
            ENDHLSL
        }
    }
}
