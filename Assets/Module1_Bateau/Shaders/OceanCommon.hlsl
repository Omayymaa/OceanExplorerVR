#ifndef OCEAN_EXPLORER_COMMON_INCLUDED
#define OCEAN_EXPLORER_COMMON_INCLUDED

// Globals pushed by OceanSystem.cs and SkyController.cs.
// Waves: x,y = direction (xz), z = steepness, w = wavelength (m)
float4 _OceanWaves[2];
float _OceanTime;
float4 _OceanSunDir;      // xyz = direction towards the sun
float4 _OceanSunColor;    // rgb = sun radiance
float4 _SkyZenithColor;
float4 _SkyHorizonColor;
float4 _SkyGroundColor;
float _CloudCoverage;
float _CloudDensity;
float _CloudScale;
float4 _OceanCalmZone;
float _NightAmount;       // 0 = day, 1 = night (stars, set by DayNightController)

float OceanHash13(float3 p3)
{
    p3 = frac(p3 * 0.1031);
    p3 += dot(p3, p3.zyx + 31.32);
    return frac((p3.x + p3.y) * p3.z);
}

// Twinkling star field on the celestial sphere
float3 OceanStars(float3 dir)
{
    if (_NightAmount <= 0.001 || dir.y <= 0.0) return 0;
    float3 p = dir * 260.0;
    float3 cell = floor(p);
    float h = OceanHash13(cell);
    if (h < 0.982) return 0;
    float3 centre = cell + 0.5 + (float3(OceanHash13(cell + 7.1), OceanHash13(cell + 3.3), OceanHash13(cell + 5.9)) - 0.5) * 0.6;
    float d = length(p - centre);
    float star = saturate(1.0 - d * 2.6);
    star *= star;
    float twinkle = 0.7 + 0.3 * sin(_OceanTime * (2.0 + h * 9.0) + h * 40.0);
    float3 tint = lerp(float3(0.75, 0.82, 1.0), float3(1.0, 0.9, 0.75), OceanHash13(cell + 1.7));
    return tint * star * twinkle * (h - 0.982) * 220.0 * _NightAmount * saturate(dir.y * 5.0);
}    // xy = centre (xz), z = radius, w = fade distance

// Sheltered water (harbour): waves are reduced inside the zone
float OceanCalmFactor(float2 p)
{
    float d = distance(p, _OceanCalmZone.xy);
    return lerp(0.22, 1.0, saturate((d - _OceanCalmZone.z) / max(_OceanCalmZone.w, 1.0)));
}

#define OCEAN_TWO_PI 6.28318530718

void GerstnerWave(float4 wave, float2 p, float fade, inout float3 tangent, inout float3 binormal, inout float3 disp)
{
    float steep = wave.z * fade;
    float k = OCEAN_TWO_PI / max(wave.w, 0.01);
    float c = sqrt(9.81 / k);
    float2 d = normalize(wave.xy);
    float f = k * (dot(d, p) - c * _OceanTime);
    float a = steep / k;
    float s, co;
    sincos(f, s, co);
    tangent += float3(-d.x * d.x * steep * s, d.x * steep * co, -d.x * d.y * steep * s);
    binormal += float3(-d.x * d.y * steep * s, d.y * steep * co, -d.y * d.y * steep * s);
    disp += float3(d.x * a * co, a * s, d.y * a * co);
}

// ---------------------------------------------------------------- noise
float OceanHash12(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float OceanValueNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = OceanHash12(i);
    float b = OceanHash12(i + float2(1, 0));
    float c = OceanHash12(i + float2(0, 1));
    float d = OceanHash12(i + float2(1, 1));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

float OceanFbm3(float2 p)
{
    float v = 0.0, a = 0.5;
    [unroll] for (int i = 0; i < 3; i++) { v += a * OceanValueNoise(p); p = p * 2.07 + float2(17.1, 9.3); a *= 0.5; }
    return v;
}

float OceanFbm6(float2 p)
{
    float v = 0.0, a = 0.5;
    [unroll] for (int i = 0; i < 6; i++) { v += a * OceanValueNoise(p); p = p * 2.07 + float2(17.1, 9.3); a *= 0.5; }
    return v;
}

// ---------------------------------------------------------------- sky
float3 OceanSkyColor(float3 dir)
{
    float3 sunDir = normalize(_OceanSunDir.xyz);
    float y = dir.y;
    float3 sky;
    if (y >= 0)
    {
        float t = pow(saturate(y), 0.42);
        sky = lerp(_SkyHorizonColor.rgb, _SkyZenithColor.rgb, t);
    }
    else
    {
        sky = lerp(_SkyHorizonColor.rgb, _SkyGroundColor.rgb, saturate(-y * 5.0));
    }
    float sd = saturate(dot(dir, sunDir));
    // Mie-like forward scattering halo around the sun
    sky += _OceanSunColor.rgb * (pow(sd, 6.0) * 0.10 + pow(sd, 48.0) * 0.35 + pow(sd, 600.0) * 1.2);
    // Bright haze band at the horizon
    sky += _SkyHorizonColor.rgb * 0.15 * pow(1.0 - abs(y), 12.0);
    return sky;
}

// Returns cloud colour (rgb) and coverage (a)
float4 OceanClouds(float3 dir, bool highQuality)
{
    if (dir.y <= 0.0) return float4(0, 0, 0, 0);
    float3 sunDir = normalize(_OceanSunDir.xyz);
    float2 uv = dir.xz / (dir.y + 0.12) * _CloudScale + _OceanTime * float2(0.0035, 0.0018);
    float n = highQuality ? OceanFbm3(uv) + 0.055 : OceanFbm3(uv);   // VR : 3 octaves au lieu de 6 ; +0.055 garde la meme quantite de nuages
    float coverage = saturate(_CloudCoverage);
    float density = saturate((n - (1.0 - coverage)) / max(0.22, 0.5 * (1.0 - coverage) + 0.05)) * _CloudDensity;
    // Fake self-shadowing: sample towards the sun
    float n2 = highQuality ? OceanFbm3(uv + sunDir.xz * 0.06) + 0.055 : OceanFbm3(uv + sunDir.xz * 0.06);
    float shade = saturate(0.55 + (n - n2) * 4.0);
    float sd = saturate(dot(dir, sunDir));
    float3 lit = _OceanSunColor.rgb * 0.30 + _SkyZenithColor.rgb * 0.55;
    float3 shadowCol = _SkyHorizonColor.rgb * 0.62 + _SkyZenithColor.rgb * 0.12;
    float3 col = lerp(shadowCol, lit, shade);
    // Silver lining when looking near the sun
    col += _OceanSunColor.rgb * pow(sd, 10.0) * (1.0 - density) * 0.6;
    float horizonFade = saturate(dir.y * 7.0);
    return float4(col, saturate(density) * horizonFade);
}

#endif
