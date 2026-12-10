#ifndef OVION_ATMOSPHERE_INCLUDED
#define OVION_ATMOSPHERE_INCLUDED

// Atmospheric (aerial-perspective) fog shared by every OVION shader. Driven by DayNightCycle.
//  * Exponential-squared density, thinned with altitude, so valleys hold haze and peaks stand out.
//  * In-scattering: looking towards the sun the haze turns the sun's colour.
//  * Fade-out: terrain is fully hazed by the end of the view distance, matching the sky's horizon.
half4 _OvionFogColor;       // rgb: haze colour (equals the sky horizon)
half4 _OvionFogSunColor;    // rgb: haze colour when looking into the sun
float4 _OvionFogParams;     // x: density, y: height falloff (1/m), z: base height (m), w: fade-out distance (0 = none)
float4 _OvionSunDirection;  // xyz: direction towards the sun (or moon at night)

half OvionFogAmount(float3 positionWS, out float3 viewDirWS)
{
    float3 toP = positionWS - _WorldSpaceCameraPos;
    float d = length(toP);
    viewDirWS = toP / max(d, 1e-4);
    float avgHeight = (positionWS.y + _WorldSpaceCameraPos.y) * 0.5 - _OvionFogParams.z;
    float heightK = exp(-max(avgHeight, 0.0) * _OvionFogParams.y);
    float fd = _OvionFogParams.x * d;
    float fog = 1.0 - exp(-fd * fd * heightK);
    if (_OvionFogParams.w > 0.0)
        fog = max(fog, smoothstep(_OvionFogParams.w * 0.78, _OvionFogParams.w, d));
    return (half)saturate(fog);
}

half3 OvionFogColorFor(float3 viewDirWS)
{
    half sun = pow(saturate(dot(viewDirWS, normalize(_OvionSunDirection.xyz))), 8.0);
    return lerp(_OvionFogColor.rgb, _OvionFogSunColor.rgb, sun);
}

half3 OvionApplyFog(half3 color, float3 positionWS)
{
    float3 viewDirWS;
    half fog = OvionFogAmount(positionWS, viewDirWS);
    return lerp(color, OvionFogColorFor(viewDirWS), fog);
}

#endif
