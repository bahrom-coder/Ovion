#ifndef OVION_TOON_CORE_INCLUDED
#define OVION_TOON_CORE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "OvionAtmosphere.hlsl"

// Per-material data. Identical in every pass so the SRP Batcher can batch all toon materials.
CBUFFER_START(UnityPerMaterial)
    half4 _BaseColor;
    half4 _ShadeColor;
    half4 _RimColor;
    half4 _EmissionColor;
    half4 _OutlineColor;
    half _UseVertexColor;
    half _Wind;
    half _OutlineWidth;
    half _Gloss;    // 0 = matte, 1 = glossy stylised highlight
    half _Detail;   // 0 = flat colour, 1 = full world-space surface detail (terrain)
    half _Pad;
CBUFFER_END

// Globals driven by DayNightCycle / WeatherSystem.
float4 _OvionWind;            // xy = direction, z = strength (0..1+)
half4 _OvionAmbientSky;
half4 _OvionAmbientGround;
float _OvionCloudCoverage;    // 0 clear .. 1 overcast (WeatherSystem)
float _OvionCloudShadows;     // cloud shadow strength from the graphics preset (0 = off)

struct ToonAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    half4 color       : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct ToonVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS   : TEXCOORD1;
    half4 color       : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

// Wind sway grows with object-space height so trunks stay planted while canopies move.
float3 OvionApplyWind(float3 positionOS, float3 positionWS)
{
    float h = max(0.0, positionOS.y);
    float phase = _Time.y * 1.6 + positionWS.x * 0.21 + positionWS.z * 0.17;
    float sway = sin(phase) * 0.6 + sin(phase * 2.3) * 0.4;
    float amount = _Wind * _OvionWind.z * h * h * 0.006 * (0.55 + 0.45 * sway);
    positionWS.xz += _OvionWind.xy * amount;
    return positionWS;
}

half3 OvionAmbient(float3 normalWS)
{
    half t = saturate(normalWS.y * 0.5 + 0.5);
    return lerp(_OvionAmbientGround.rgb, _OvionAmbientSky.rgb, t);
}

// Cheap 2D value noise for world-space surface detail.
float OvionHash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float OvionValueNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = OvionHash21(i), b = OvionHash21(i + float2(1, 0));
    float c = OvionHash21(i + float2(0, 1)), d = OvionHash21(i + float2(1, 1));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

// Soft shadows of the sky's clouds drifting over the land. Uses the same coverage and wind as the sky,
// projected along the sun so shadows slide across slopes. Three noise taps: cheap enough for Medium+.
half OvionCloudShadow(float3 positionWS)
{
    if (_OvionCloudShadows <= 0.001) return 1.0;
    float3 sunDir = normalize(_OvionSunDirection.xyz);
    if (sunDir.y <= 0.02) return 1.0;
    // Project onto a cloud layer ~300 m above the ground along the light direction.
    float2 p = positionWS.xz + sunDir.xz / sunDir.y * (300.0 - positionWS.y * 0.5);
    float2 drift = (_OvionWind.xy * (0.3 + _OvionWind.z)) * _Time.y * 2.2 + float2(_Time.y * 0.7, 0);
    p = (p + drift) * 0.0045;
    float n = OvionValueNoise(p) * 0.55 + OvionValueNoise(p * 2.1 + 7.3) * 0.3 + OvionValueNoise(p * 4.7 + 1.9) * 0.15;
    float cover = lerp(0.6, 0.32, saturate(_OvionCloudCoverage));
    half s = (half)smoothstep(cover, cover + 0.16, n);
    // Fade out with sun height: no long smeared shadows at dawn and dusk.
    s *= (half)smoothstep(0.02, 0.25, sunDir.y);
    return 1.0 - s * _OvionCloudShadows;
}

// Breaks up flat vertex colours: macro tint patches, mid-scale mottling, fine grain, and layered
// strata on steep rock. Pure arithmetic, no textures, so it costs little on integrated GPUs.
half3 OvionSurfaceDetail(half3 albedo, float3 positionWS, float3 normalWS)
{
    float macro = OvionValueNoise(positionWS.xz * 0.035);
    float mid = OvionValueNoise(positionWS.xz * 0.42);
    float fine = OvionValueNoise(positionWS.xz * 2.3);
    // Directional brush-stroke streaks: stretched noise reads like painted grass on the ground.
    float stroke = OvionValueNoise(float2(positionWS.x * 1.1 + positionWS.z * 0.35, positionWS.z * 4.2 - positionWS.x * 0.9));
    half variation = (half)((macro - 0.5) * 0.36 + (mid - 0.5) * 0.22 + (fine - 0.5) * 0.1 + (stroke - 0.5) * 0.12);
    // Painterly hue shifts: sunny patches lean warm yellow-green, dim patches lean cool blue-green.
    half3 tinted = albedo * (1.0 + variation * _Detail);
    tinted = lerp(tinted, tinted * half3(1.08, 1.02, 0.84), (half)saturate((macro - 0.5) * 2.2) * 0.45 * _Detail);
    tinted = lerp(tinted, tinted * half3(0.88, 0.98, 1.1), (half)saturate((0.5 - macro) * 2.2) * 0.35 * _Detail);
    half steep = (half)smoothstep(0.82, 0.55, normalWS.y);
    half strata = (half)(0.9 + 0.1 * sin(positionWS.y * 2.6 + mid * 5.0));
    tinted *= lerp(1.0, strata, steep * _Detail);
    return tinted;
}

ToonVaryings ToonVert(ToonAttributes v)
{
    ToonVaryings o = (ToonVaryings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_TRANSFER_INSTANCE_ID(v, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
    positionWS = OvionApplyWind(v.positionOS.xyz, positionWS);
    o.positionWS = positionWS;
    o.positionCS = TransformWorldToHClip(positionWS);
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
    // Vertex colours are authored as sRGB (like colour pickers); in a linear-space project they must be
    // converted, otherwise every vertex-coloured surface (terrain, trees, rocks) renders washed out.
    o.color = v.color;
#if !defined(UNITY_COLORSPACE_GAMMA)
    o.color.rgb = SRGBToLinear(v.color.rgb);
#endif
    return o;
}

// Stylised anime lighting:
//  * a soft cel terminator between the lit colour and a cool, tinted shade colour;
//  * shadowed areas are lit by the sky/ground ambient only (no double-counted ambient on lit faces);
//  * a thin warm band along the terminator, like light scattering just under the surface;
//  * an optional hard-edged stylised highlight.
half3 OvionShade(half3 albedo, float3 n, float3 v, Light light, half aoDirect, half aoIndirect, half cloudShadow)
{
    half ndl = dot(n, light.direction);
    half shadow = light.shadowAttenuation * light.distanceAttenuation * cloudShadow;
    half core = smoothstep(-0.02, 0.1, ndl);
    half lit = core * shadow;

    half3 ambient = OvionAmbient(n) * aoIndirect;
    half3 shadeColor = albedo * _ShadeColor.rgb * (ambient * 1.25 + light.color * 0.05);
    half3 litColor = albedo * (light.color * aoDirect + ambient * 0.32);
    half3 color = lerp(shadeColor, litColor, lit);

    half terminator = saturate(1.0 - abs(ndl - 0.04) * 10.0) * shadow;
    color += albedo * light.color * terminator * half3(0.32, 0.12, 0.05);

    if (_Gloss > 0.001)
    {
        float3 h = normalize(light.direction + v);
        half ndh = saturate(dot(n, h));
        half spec = smoothstep(0.5, 0.56, pow(ndh, 16.0 + _Gloss * 112.0));
        color += light.color * spec * _Gloss * lit * 0.55;
    }
    return color;
}

// ---------------- Realistic art style (global keyword _OVION_REALISTIC) ----------------
// Physically based shading through URP's own PBR path, plus procedural ground relief and soil patches.
float OvionReliefHeight(float2 p)
{
    return OvionValueNoise(p * 0.45) + OvionValueNoise(p * 1.8) * 0.5 + OvionValueNoise(p * 5.3) * 0.25;
}

float3 OvionDetailNormal(float3 positionWS, float3 n, half strength)
{
    const float e = 0.12;
    float2 p = positionWS.xz;
    float h0 = OvionReliefHeight(p);
    float hx = OvionReliefHeight(p + float2(e, 0));
    float hz = OvionReliefHeight(p + float2(0, e));
    float3 g = float3(hx - h0, 0, hz - h0) / e;
    return normalize(n - g * strength);
}

half4 OvionRealisticFrag(ToonVaryings i, half3 albedo, float3 n, float3 viewDir)
{
    if (_Detail > 0.001)
    {
        n = OvionDetailNormal(i.positionWS, n, 0.35 * _Detail);
        // Patches of bare soil on flat ground, damp darkening low down.
        float soil = smoothstep(0.62, 0.78, OvionValueNoise(i.positionWS.xz * 0.11 + 13.7)) * smoothstep(0.6, 0.9, n.y);
        albedo = lerp(albedo, half3(0.09, 0.065, 0.04), soil * 0.45 * _Detail);
    }
    InputData inputData = (InputData)0;
    inputData.positionWS = i.positionWS;
    inputData.normalWS = n;
    inputData.viewDirectionWS = viewDir;
    inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
    inputData.fogCoord = 0;
    inputData.vertexLighting = half3(0, 0, 0);
    inputData.bakedGI = OvionAmbient(n);
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
    inputData.shadowMask = half4(1, 1, 1, 1);

    SurfaceData surface = (SurfaceData)0;
    surface.albedo = albedo;
    surface.metallic = 0;
    surface.specular = half3(0, 0, 0);
    surface.smoothness = lerp(0.12, 0.9, _Gloss);
    surface.occlusion = 1;
    surface.emission = _EmissionColor.rgb;
    surface.alpha = 1;
    surface.normalTS = half3(0, 0, 1);

    half4 c = UniversalFragmentPBR(inputData, surface);
    // Cloud shadows: dim the direct-lit share of the result (ambient stays).
    half cloud = OvionCloudShadow(i.positionWS);
    c.rgb *= lerp(1.0, cloud, 0.75);
    c.rgb = OvionApplyFog(c.rgb, i.positionWS);
    return half4(c.rgb, 1.0);
}

half4 ToonFrag(ToonVaryings i) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    half3 albedo = _BaseColor.rgb * lerp(half3(1, 1, 1), i.color.rgb, _UseVertexColor);
    float3 n = normalize(i.normalWS);
    float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
    if (_Detail > 0.001) albedo = OvionSurfaceDetail(albedo, i.positionWS, n);
#if defined(_OVION_REALISTIC)
    return OvionRealisticFrag(i, albedo, n, viewDir);
#endif

    half aoDirect = 1.0, aoIndirect = 1.0;
#if defined(_SCREEN_SPACE_OCCLUSION)
    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
    aoDirect = ao.directAmbientOcclusion;
    aoIndirect = ao.indirectAmbientOcclusion;
#endif

    float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
    Light mainLight = GetMainLight(shadowCoord);
    half3 color = OvionShade(albedo, n, viewDir, mainLight, aoDirect, aoIndirect, OvionCloudShadow(i.positionWS));

#if defined(_ADDITIONAL_LIGHTS)
    uint lightCount = GetAdditionalLightsCount();
    for (uint li = 0u; li < lightCount; ++li)
    {
        Light l = GetAdditionalLight(li, i.positionWS);
        half ndl = saturate(dot(n, l.direction)) * l.distanceAttenuation;
        color += albedo * l.color * smoothstep(0.05, 0.2, ndl);
    }
#endif

    // Rim light on the lit side, tinted by the sky.
    half rim = pow(1.0 - saturate(dot(n, viewDir)), 4.0);
    half lightFacing = saturate(dot(n, mainLight.direction) * 0.5 + 0.5);
    color += _RimColor.rgb * _RimColor.a * rim * lightFacing * (0.6 + 0.4 * _OvionAmbientSky.rgb * 2.0);
    color += _EmissionColor.rgb;

    color = OvionApplyFog(color, i.positionWS);
    return half4(color, 1.0);
}

// ---------------- Shadow caster ----------------
float3 _LightDirection;
float3 _LightPosition;

struct ShadowVaryings
{
    float4 positionCS : SV_POSITION;
};

ShadowVaryings ToonShadowVert(ToonAttributes v)
{
    ShadowVaryings o;
    UNITY_SETUP_INSTANCE_ID(v);
    float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
    positionWS = OvionApplyWind(v.positionOS.xyz, positionWS);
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

half4 ToonShadowFrag(ShadowVaryings i) : SV_Target { return 0; }

// ---------------- Depth only ----------------
ShadowVaryings ToonDepthVert(ToonAttributes v)
{
    ShadowVaryings o;
    UNITY_SETUP_INSTANCE_ID(v);
    float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
    positionWS = OvionApplyWind(v.positionOS.xyz, positionWS);
    o.positionCS = TransformWorldToHClip(positionWS);
    return o;
}

half4 ToonDepthFrag(ShadowVaryings i) : SV_Target { return 0; }

// ---------------- Depth + normals (screen-space ambient occlusion) ----------------
struct DepthNormalsVaryings
{
    float4 positionCS : SV_POSITION;
    float3 normalWS : TEXCOORD0;
};

DepthNormalsVaryings ToonDepthNormalsVert(ToonAttributes v)
{
    DepthNormalsVaryings o;
    UNITY_SETUP_INSTANCE_ID(v);
    float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
    positionWS = OvionApplyWind(v.positionOS.xyz, positionWS);
    o.positionCS = TransformWorldToHClip(positionWS);
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
    return o;
}

half4 ToonDepthNormalsFrag(DepthNormalsVaryings i) : SV_Target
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

// ---------------- Inverted hull outline ----------------
struct OutlineVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
};

OutlineVaryings ToonOutlineVert(ToonAttributes v)
{
    OutlineVaryings o;
    UNITY_SETUP_INSTANCE_ID(v);
    float3 positionOS = v.positionOS.xyz + normalize(v.normalOS) * _OutlineWidth;
    float3 positionWS = TransformObjectToWorld(positionOS);
    o.positionWS = positionWS;
    o.positionCS = TransformWorldToHClip(positionWS);
#if defined(_OVION_REALISTIC)
    o.positionCS = float4(2.0, 2.0, 2.0, 1.0); // outside the clip volume: no ink outlines in the realistic style
#endif
    return o;
}

half4 ToonOutlineFrag(OutlineVaryings i) : SV_Target
{
    return half4(OvionApplyFog(_OutlineColor.rgb, i.positionWS), 1.0);
}

#endif
