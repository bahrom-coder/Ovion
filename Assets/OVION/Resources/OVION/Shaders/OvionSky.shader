Shader "Ovion/Sky"
{
    // Procedural anime sky: gradient with horizon haze that matches the terrain fog, sun disc with
    // a wide Mie-style glow, drifting two-layer clouds lit by the sun, moon disc and twinkling stars.
    Properties
    {
        _ZenithColor ("Zenith", Color) = (0.25, 0.5, 0.95, 1)
        _HorizonColor ("Horizon", Color) = (0.75, 0.88, 1, 1)
        _GroundColor ("Ground", Color) = (0.35, 0.38, 0.45, 1)
        _SunColor ("Sun Color", Color) = (1, 0.95, 0.8, 1)
        _SunDirection ("Sun Direction", Vector) = (0, 1, 0, 0)
        _MoonDirection ("Moon Direction", Vector) = (0, -1, 0, 0)
        _StarIntensity ("Star Intensity", Float) = 0
        _SunSize ("Sun Size", Float) = 0.035
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunColor;
                float4 _SunDirection;
                float4 _MoonDirection;
                half _StarIntensity;
                half _SunSize;
            CBUFFER_END
            half4 _OvionFogColor;
            float4 _OvionWind;
            float _OvionCloudCoverage;   // 0 clear .. 1 overcast
            float _OvionDaylight;        // 0 night .. 1 day

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float Hash3(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Hash2(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash2(i), Hash2(i + float2(1, 0)), f.x), lerp(Hash2(i + float2(0, 1)), Hash2(i + float2(1, 1)), f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float s = 0.0, a = 0.5;
                for (int k = 0; k < 5; k++)
                {
                    s += Noise(p) * a;
                    p = p * 2.03 + float2(17.1, 9.2);
                    a *= 0.5;
                }
                return s;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half up = d.y;
                half3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(saturate(up), 0.5));
                // Low haze band blends into the terrain fog so the far edge of the world disappears softly.
                half haze = pow(1.0 - saturate(up), 10.0);
                sky = lerp(sky, _OvionFogColor.rgb, haze * 0.85);
                half3 col = up >= 0 ? sky : lerp(_OvionFogColor.rgb, _GroundColor.rgb, saturate(-up * 3.0));

                float3 sunDir = normalize(_SunDirection.xyz);
                half sunDot = dot(d, sunDir);
                half sunVisible = saturate(sunDir.y + 0.25);
                half sunDisc = smoothstep(1.0 - _SunSize * 0.02, 1.0 - _SunSize * 0.015, sunDot);
                half sunGlow = pow(saturate(sunDot), 96.0) * 0.7 + pow(saturate(sunDot), 10.0) * 0.22 + pow(saturate(sunDot), 2.0) * 0.06;
                col += _SunColor.rgb * sunGlow * sunVisible;

                float3 moonDir = normalize(_MoonDirection.xyz);
                half moonDot = dot(d, moonDir);
                // A large anime moon with soft maria (darker patches) and a wide halo.
                half moon = smoothstep(0.9965, 0.9972, moonDot);
                float3 mp = d - moonDir * moonDot;
                half maria = Noise(mp.xz * 260.0 + mp.y * 130.0) * 0.35 + Noise(mp.xz * 90.0) * 0.25;
                moon *= 1.0 - maria * 0.6;
                half moonGlow = pow(saturate(moonDot), 300.0) * 0.5 + pow(saturate(moonDot), 30.0) * 0.12;

                if (_StarIntensity > 0.001 && up > 0.0)
                {
                    float3 cell = floor(d * 220.0);
                    float h = Hash3(cell);
                    half star = step(0.9965, h);
                    half twinkle = 0.6 + 0.4 * sin(_Time.y * (2.0 + h * 6.0) + h * 40.0);
                    col += star * twinkle * _StarIntensity * saturate(up * 3.0);
                }

                // Clouds: project onto a plane above the camera, two layers drifting with the wind.
                half cloud = 0.0;
                half3 cloudCol = 0;
                if (up > 0.0)
                {
                    float2 p = d.xz / (up + 0.12);
                    float2 drift = (_OvionWind.xy * (0.3 + _OvionWind.z)) * _Time.y * 0.01 + float2(_Time.y * 0.003, 0);
                    float n1 = Fbm(p * 0.9 + drift);
                    float n2 = Fbm(p * 2.3 - drift * 1.7 + n1 * 0.6);
                    float n = n1 * 0.7 + n2 * 0.3;
                    float cover = lerp(0.62, 0.3, saturate(_OvionCloudCoverage));
                    cloud = smoothstep(cover, cover + 0.18, n) * smoothstep(0.0, 0.18, up);
                    // Thicker parts are darker underneath; the sun side and edges catch light.
                    half thickness = saturate((n - cover) * 3.0);
                    half sunSide = pow(saturate(sunDot * 0.5 + 0.5), 3.0);
                    half3 lit = lerp(_HorizonColor.rgb * 1.1 + 0.15 * _OvionDaylight, _SunColor.rgb * 1.3, sunSide * sunVisible * 0.6);
                    half3 shade = lerp(_ZenithColor.rgb, _HorizonColor.rgb, 0.5) * lerp(0.55, 0.8, _OvionDaylight);
                    shade = lerp(shade, shade * 0.6, saturate(_OvionCloudCoverage - 0.5) * 2.0);
                    cloudCol = lerp(lit, shade, thickness * 0.75);
                    // Silver lining around the sun.
                    cloudCol += _SunColor.rgb * pow(saturate(sunDot), 24.0) * (1.0 - thickness) * sunVisible * 0.8;
                    cloud *= 0.92;
                    col = lerp(col, cloudCol, cloud);
                }

                // Sun and moon discs show through thin cloud only.
                col += _SunColor.rgb * sunDisc * 4.0 * sunVisible * (1.0 - cloud * 0.9);
                col += half3(0.85, 0.9, 1.0) * (moon * 1.5 + moonGlow) * saturate(moonDir.y + 0.1) * (1.0 - cloud * 0.8);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
