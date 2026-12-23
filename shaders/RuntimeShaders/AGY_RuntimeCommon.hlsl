#ifndef AGY_RUNTIME_COMMON_INCLUDED
#define AGY_RUNTIME_COMMON_INCLUDED

// Real-time URP (Unity 6000.0 D3D11/D3D12 reversed-Z) shared shader library for AgyShaders
float4x4 unity_MatrixVP;
float4x4 unity_MatrixInvVP;
float4x4 unity_ObjectToWorld;
float3   _WorldSpaceCameraPos;
float4   _ZBufferParams;
float4   _ProjectionParams;
float4   _ScaledScreenParams;
float4   _ScaleBiasRt;
float4   unity_OrthoParams;

Texture2D    _CameraDepthTexture;
Texture2D    _CameraNormalsTexture;
Texture2D    _CameraOpaqueTexture;
Texture2D    _MainLightShadowmapTexture;
SamplerState sampler_PointClamp;
SamplerState sampler_LinearClamp;
SamplerState sampler_LinearRepeat;
SamplerState sampler_TrilinearClamp;
SamplerState sampler_TrilinearRepeat;
SamplerComparisonState sampler_LinearClampCompare;

float4x4 _MainLightWorldToShadow[5];
float4 _MainLightPosition;
float4 _MainLightColor;
float4 unity_AmbientSky;
float4   _CascadeShadowSplitSpheres0;
float4   _CascadeShadowSplitSpheres1;
float4   _CascadeShadowSplitSpheres2;
float4   _CascadeShadowSplitSpheres3;
float4   _CascadeShadowSplitSphereRadii;

Texture2D    _AGY_NoiseTex;     // 256^2 RGBA32: R billow FBM, G detail FBM, B smooth perlin, A caustic web
Texture3D    _AGY_Cloud3D;      // 64^3 RGBA32 3D Perlin-Worley volume
TextureCube  _AGY_SkyCube;      // Optional original room skybox cubemap

// ---- Sky Palette & Atmospheric Globals ----
float4 _AGY_CelestialDir;       // xyz: direction toward Sun/Moon, w: isNight (0 day/sunset, 1 night)
float4 _AGY_CelestialCol;       // rgb: direct sun/moon color, w: corona glow strength
float4 _AGY_SkyZenith;          // rgb: zenith sky color, w: overcast amount (0..1)
float4 _AGY_SkyMid;             // rgb: mid-elevation sky color, w: stars amount
float4 _AGY_SkyHorizon;         // rgb: horizon atmospheric color, w: milky way amount
float4 _AGY_SkyGlow;            // rgb: sunset/twilight gold or rose band, w: sky sun-band spread

float4 _AGY_CloudLit;           // rgb: cloud sunlit top color, w: cloud coverage (0..1)
float4 _AGY_CloudShade;         // rgb: cloud shadow belly color, w: cloud density (0..2)
float4 _AGY_CloudRim;           // rgb: cloud twilight rim glow, w: cirrus amount (0..1)
float4 _AGY_AmbCol;             // rgb: scene ambient equator color, w: time (s)

// ---- Runtime Flags & Controls ----
// x: outdoor (0 indoor, 1 outdoor), y: shadowsValid (0/1), z: cloudSteps (24..72), w: normalsValid (0/1)
float4 _AGY_RuntimeFlags;
// x: opaqueValid (0/1), y: rainIntensityScale (0..2), z: skyOrigBlend (0..1), w: shaftScale (0..2)
float4 _AGY_RuntimeTune;
// Skybox cubemap orientation (for optional original sky blend)
float4 _AGY_SkyRot0;            // xyz: row0, w: skyCubeValid (0/1)
float4 _AGY_SkyRot1;            // xyz: row1, w: cos(rot)
float4 _AGY_SkyRot2;            // xyz: row2, w: sin(rot)
float4 _AGY_SkyCubeTint;        // rgb: tint * exposure, w: unused
float4 _AGY_SkyPal;             // w: 0 = preset sky colours; otherwise the blur level at which the room's own sky gives the colours
float _AGY_Dusk;                // 1 at the sunset hour
float4 _AGY_SkyFx;              // x: aurora (0 = this room has none, 1 = the room's own aurora is drawn by the sky)
float _AGY_ExpComp;             // sky/sea/fog colours were authored for a fixed exposure; this rescales them to the hour's real one
float4 _AGY_Guard;              // x: game bloom threshold, y: sky tone top, z: sky tone knee, w: cap for light the mod adds

// ---- Fog, AO, Contact Shadow, Shafts, Rain ----
float4 _AGY_FogParams;          // x: density, y: startDist (m), z: heightFalloff, w: maxOpacity
float4 _AGY_MistParams;         // x: seaMistDensity, y: seaLevel, z: forwardScatter, w: rainVeil
float4 _AGY_AtmoParams;         // x: aoStrength, y: aoRadius, z: shaftStrength, w: wetGround (0..1)
float4 _AGY_AOTint;             // rgb: shadow/AO tint, w: rain (0..1)

// ---- Water ----
float4 _AGY_WaterDeep;          // rgb: deep ocean color, w: fogOnWater
float4 _AGY_WaterShallow;       // rgb: shallow water tint, w: subtle shore glow
float4 _AGY_WaterAbsorb;        // rgb: Beer-Lambert RGB absorption / m, w: refraction strength
float4 _AGY_WaterWave;          // x: 3D waveAmp (m), y: bumpiness, z: speed, w: foamStrength
float4 _AGY_WaterOptics;        // x: reflStrength, y: glitterStrength, z: causticStrength, w: tideAmp (m)
float4 _AGY_WaterDir;           // xy: wind dir, z: wetSandGlaze, w: baseWaterY
float4 _AGY_WaterSSS;           // rgb: wave crest subsurface scatter tint, w: sssStrength

// ---- Local Lights (up to 48 lamps / spotlights / monitors / lanterns) ----
float4 _AGY_GlowParams;         // x: count, y: bounceStrength, z: airHaloStrength, w: waterStreakStrength
float4 _AGY_GlowPos[128];        // xyz: world pos, w: range
float4 _AGY_GlowCol[128];        // rgb: linear HDR color, w: >0 candle flickerPhase, <=0 steady LED/screen
float4 _AGY_GlowAux[128];        // x: lighting strength, y: source radius (m), z: warmth, w: cos of the pool half-angle (-1 = all round)
float4 _AGY_GlowLit[128];        // rgb: the colour of the light this lamp gives (worked out once, not per pixel), w: strength factor
float4 _AGY_HaloTile[144];       // per screen tile (16x9): x = first entry in _AGY_HaloIdx, y = how many lamps can glow there
float4 _AGY_HaloIdx[1023];       // lamp indices, four to a vector
float4 _AGY_HaloRight, _AGY_HaloUp, _AGY_HaloFwd;   // camera axes; w: 1/tan(half fov) across, up; valid
float4 _AGY_LampGridP;           // xy: grid origin (world xz), z: 1/cell size, w: valid
Texture2D _AGY_LampGrid;         // per cell: r = first entry in the list, g = number of lamps
Texture2D _AGY_LampList;         // lamp indices
// The same for the sea's lamp reflections, whose reach is 3.2x a lamp's range (LanternWaterStreaks): 32x32 cells,
// list 256 wide. xy: origin, z: 1/cell size, w: valid.
float4 _AGY_WLampGridP;
Texture2D _AGY_WLampGrid;
Texture2D _AGY_WLampList;
float4 _AGY_CoverTint;          // rgb: tint of the base light under cover, w: how much of it replaces the original hue
float4 _AGY_AvatarP;            // x: character mask valid, zw: its texel size
Texture2D _AGY_AvatarDepth;
float4 _AGY_LampDay;            // x: 1 in full clear daylight (lamp light on open ground is then not worked out), y: lamp level under a roof, z: top level under a roof
float4 _AGY_LampBase;           // rgb: baseline irradiance used to estimate surface colour, w: brightest a lamp-lit surface may get
float4 _AGY_CoverP0;            // xy: cover map centre (world xz), z: 1/(2*halfExtent), w: enabled
float4 _AGY_CoverP1;            // x: map top Y, y: depth range (m), z: light kept under full cover, w: debug view
float4 _AGY_CoverP2;            // x: depth of the height above which all cover counts the same
Texture2D _AGY_CoverTex;
Texture2D _AGY_CoverMom;         // blurred (depth, depth^2) of the cover map, with mips
float4 _AGY_GlowDir[128];        // xyz: spot/downlight aim dir (unit), w: cos(outerHalfAngle) or -1 for omnidirectional

// ---- Utilities ----
float AGY_Luma(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)); }

float AGY_Hash12(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float AGY_Hash13(float3 p3)
{
    p3 = frac(p3 * 0.1031);
    p3 += dot(p3, p3.zyx + 31.32);
    return frac((p3.x + p3.y) * p3.z);
}

float AGY_IGN(float2 pixel)
{
    return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
}

float4 AGY_Noise(float2 uv)
{
    return _AGY_NoiseTex.SampleLevel(sampler_LinearRepeat, uv, 0);
}

float4 AGY_NoiseGrad(float2 uv, float2 dx, float2 dy)
{
    return _AGY_NoiseTex.SampleGrad(sampler_TrilinearRepeat, uv, dx, dy);
}

float AGY_LinearEyeDepth(float raw)
{
    if (unity_OrthoParams.w > 0.5)
    {
        float4 p = mul(unity_MatrixInvVP, float4(0, 0, raw, 1));
        float3 w = p.xyz / p.w;
        float4 n = mul(unity_MatrixInvVP, float4(0, 0, 1, 1));
        return length(w - n.xyz / n.w);
    }
    return 1.0 / (_ZBufferParams.z * raw + _ZBufferParams.w);
}

float3 AGY_WorldFromDepth(float2 uv, float raw)
{
    float flipY = _ProjectionParams.x < 0.0 ? -1.0 : 1.0;
    float4 clip = float4(uv.x * 2.0 - 1.0, (uv.y * 2.0 - 1.0) * flipY, raw, 1.0);
    float4 w = mul(unity_MatrixInvVP, clip);
    return w.xyz / w.w;
}

float3 AGY_ProjectToUV(float3 worldPos)
{
    float flipY = _ProjectionParams.x < 0.0 ? -1.0 : 1.0;
    float4 clip = mul(unity_MatrixVP, float4(worldPos, 1.0));
    float2 ndc = clip.xy / max(clip.w, 1e-5);
    return float3(ndc.x * 0.5 + 0.5, 0.5 + ndc.y * 0.5 * flipY, clip.w);
}

// The direction of the game's own key light: the one its shadows fall along. (The sun or moon the sky shows can stand
// somewhere else: over the sea, where the room's own sky paints it.)
float3 AGY_KeyDir()
{
    float3 k = _MainLightPosition.xyz;
    return dot(k, k) > 0.25 ? normalize(k) : normalize(_AGY_CelestialDir.xyz);
}

// ---- URP Real Cascaded Main Light Shadow Map Query ----
float AGY_SunVisibility(float3 positionWS)
{
    if (_AGY_RuntimeFlags.y < 0.5) return 1.0;

    float3 d0 = positionWS - _CascadeShadowSplitSpheres0.xyz;
    float3 d1 = positionWS - _CascadeShadowSplitSpheres1.xyz;
    float3 d2 = positionWS - _CascadeShadowSplitSpheres2.xyz;
    float3 d3 = positionWS - _CascadeShadowSplitSpheres3.xyz;
    float4 dist2 = float4(dot(d0, d0), dot(d1, d1), dot(d2, d2), dot(d3, d3));
    float4 w = float4(dist2 < _CascadeShadowSplitSphereRadii);
    w.yzw = saturate(w.yzw - w.xyz);
    int cascade = (int)(4.0 - dot(w, float4(4, 3, 2, 1)));
    if (cascade > 3) return 1.0;

    float4 sc = mul(_MainLightWorldToShadow[cascade], float4(positionWS, 1.0));
    if (sc.z <= 0.0 || sc.z >= 1.0) return 1.0;
    return _MainLightShadowmapTexture.SampleCmpLevelZero(sampler_LinearClampCompare, sc.xy, sc.z);
}

// One wind for everything that drifts: clouds of every layer, their shadows on the ground, and the sea's waves all go the
// same way. (Each layer had its own direction and speed: the big shapes slid one way, their detail lagged far behind, and
// both went against the waves.)
float2 AGY_WindDir() { return normalize(_AGY_WaterDir.xy + float2(1e-4, 0.0)); }
static const float AGY_CLOUD_DRIFT = 0.045;     // cloud shell units per second: a calm drift

float AGY_CloudShadowAt(float3 wp)
{
    if (_AGY_RuntimeFlags.x < 0.5) return 1.0;
    float cStr = saturate(_AGY_CloudLit.w * 0.34) * (1.0 - _AGY_SkyZenith.w * 0.85);
    if (cStr <= 0.005) return 1.0;
    float3 L = normalize(_AGY_CelestialDir.xyz);
    float2 projXZ = wp.xz + L.xz / max(L.y, 0.25) * 18.0;
    float2 uv = (projXZ - AGY_WindDir() * (0.22 * _AGY_AmbCol.w)) * 0.011;
    float c = AGY_Noise(uv).r;
    return 1.0 - cStr * smoothstep(0.42, 0.78, c);
}

// =========================================================================
// SKY: Rich Atmospheric Gradient + Curved Towering 3D Perlin-Worley Clouds
// =========================================================================
// The room's own sky cubemap (only used by the optional SkyOrigBlend slider).
float3 AGY_OrigSky(float3 dir, float lod)
{
    float3 cd = float3(dot(_AGY_SkyRot0.xyz, dir), dot(_AGY_SkyRot1.xyz, dir), dot(_AGY_SkyRot2.xyz, dir));
    return max(_AGY_SkyCube.SampleLevel(sampler_TrilinearClamp, cd, lod).rgb * _AGY_SkyCubeTint.rgb, 0.0);
}

// The hue of the room's own sky in one direction, its strongest channel at 1. It is blurred only a little (about two
// degrees): the violet of the open sky, the pink of the glow and the colour of a painted cloud each stay what they are.
// The wide blur that gives the gradient mixes all three into one grey-blue.
float3 AGY_RoomSkyHue(float3 dir)
{
    float3 d = normalize(float3(dir.x, max(dir.y, 0.05), dir.z));
    float lod = max(_AGY_SkyPal.w - 1.5, 0.0);
    // Four looks a degree and a half apart: one look shows the texels of that blur level, and the edge of a cube face.
    float3 tx = normalize(cross(float3(0.0, 1.0, 0.0), d) + float3(1e-4, 0.0, 0.0));
    float3 ty = cross(d, tx);
    float3 c = AGY_OrigSky(d + (tx + ty) * 0.026, lod) + AGY_OrigSky(d + (tx - ty) * 0.026, lod)
             + AGY_OrigSky(d - (tx + ty) * 0.026, lod) + AGY_OrigSky(d - (tx - ty) * 0.026, lod);
    // Scaled by the mean of its luminance and its strongest channel: by the strongest channel alone a pale patch comes
    // out a third brighter than a strong orange next to it, and the painted cloud shows as a blot.
    return c / max(sqrt(AGY_Luma(c) * max(c.r, max(c.g, c.b))), 1e-5);
}

// A hue scaled to luminance 1, for giving a cloud that colour at the cloud's own brightness. A deep violet at
// luminance 1 has a blue of 6; its saturation is limited so that the strongest channel stays at 4.5.
float3 AGY_HueAtLuma(float3 c)
{
    float3 h = c / max(AGY_Luma(c), 1e-4);
    float m = max(h.r, max(h.g, h.b));
    return m > 4.5 ? 1.0 + (h - 1.0) * (3.5 / (m - 1.0)) : h;
}

// The colour of the room's afterglow on this side of the sky: sixteen looks along its horizon, weighted by how far each
// hue is from the sky overhead, by how bright it is and by how near it is. Under a violet night sky this finds the pink
// of the glow; at dusk pink away from the sun and orange toward it.
float3 AGY_RoomGlowHue(float3 dir)
{
    float2 az = normalize(dir.xz + float2(1e-5, 0.0));
    float lodZ = max(_AGY_SkyPal.w, 6.0);
    float3 z = AGY_OrigSky(float3(0.0, 1.0, 0.0), lodZ);
    z /= max(max(z.r, max(z.g, z.b)), 1e-4);
    float3 acc = 0; float wsum = 1e-4;
    for (int i = 0; i < 16; i++)
    {
        float a = i * 0.3927 + 0.11;
        float3 c = AGY_OrigSky(normalize(float3(cos(a), 0.11, sin(a))), max(_AGY_SkyPal.w - 1.0, 0.0));
        float m = max(c.r, max(c.g, c.b));
        float3 h = c / max(m, 1e-4);
        float w = length(h - z) * sqrt(m);
        float near = 0.5 + 0.5 * (cos(a) * az.x + sin(a) * az.y);
        w = w * w * w * (0.12 + near * near * near * near);
        acc += h * w; wsum += w;
    }
    return acc / wsum;
}

// Soft highlight shoulder: the game has no tonemapper and blooms everything above 0.8, so sky colours
// roll off below 1.0 instead of running into HDR whiteout.
float AGY_Comp() { return _AGY_ExpComp > 0.01 ? _AGY_ExpComp : 1.0; }

// The two extra kinds of weather. x: snow (0..1), y: fireworks (0..1), z: the compass direction the show stands in (radians),
// w: the level of the sea (far below everything where the room has none).
float4 _AGY_Weather;
//AGY_WX_TEST_LINE
float4 AGY_Wx()
{
#ifdef AGY_WX_TEST
    return AGY_WX_TEST;
#else
    return _AGY_Weather;
#endif
}
// The level the room's exposure turns into white (rooms differ by more than a stop). For what is drawn straight into the
// picture: inside the sky, colours are still to be multiplied by AGY_Comp().
float AGY_TopLevel() { return _AGY_Guard.y > 0.01 ? _AGY_Guard.y : 0.40; }

float3 AGY_ToneTo(float3 c, float topMul)
{
    float m = max(c.r, max(c.g, c.b));
    float top = (_AGY_Guard.y > 0.01 ? _AGY_Guard.y : 0.92) * topMul;
    float knee = _AGY_Guard.y > 0.01 ? _AGY_Guard.z : 0.58;
    if (m <= knee) return c;
    float mm = knee + (top - knee) * (1.0 - exp(-(m - knee) / (top - knee)));
    // What is far over the top (the sun itself) goes toward white, so it stays the brightest thing: with its colour
    // kept it came out darker than the pale glow round it.
    float over = saturate((m - top * 6.0) / (top * 10.0));
    return lerp(c * (mm / m), mm * lerp(float3(1.0, 1.0, 1.0), c / m, 0.40), over);
}
float3 AGY_SkyTone(float3 c) { return AGY_ToneTo(c, 1.0); }

// The room's own sky, blurred until only its colour layout is left: which colour sits at which height and in which
// direction, and where its light is. None of its shapes survive this; the clouds stay the mod's own.
float3 AGY_RoomSkyColour(float3 dir)
{
    float3 d = normalize(float3(dir.x, max(dir.y, 0.03), dir.z));
    float lod = max(_AGY_SkyPal.w, 6.0);
    float3 wide = AGY_OrigSky(d, lod + 1.5);
    float3 tight = AGY_OrigSky(d, lod);
    float3 dv = tight - wide;
    // The wide blur is the gradient. What the narrower one has above it is the sky's light (the glow over the horizon,
    // the side the sun is on) and is kept in full; what it has below it is the mass of a painted cloud and is mostly dropped.
    // By day it is the other way round: the light patches are the painted white clouds, and the blue between them is the
    // sky. Blurred in, they left a pale, milky sky where the room's own is a clear blue.
    float dayK = (1.0 - _AGY_CelestialDir.w) * smoothstep(0.26, 0.40, normalize(_AGY_CelestialDir.xyz).y) * smoothstep(0.10, 0.45, d.y);
    float3 c = max(wide + max(dv, 0.0) * lerp(1.20, 0.20, dayK) + min(dv, 0.0) * lerp(0.35, 1.0, dayK), 0.0);
    float cl = AGY_Luma(c);
    float3 r = max(lerp(cl.xxx, c, 1.0 + 0.32 * dayK) * (1.0 - 0.10 * dayK), 0.0);
    // At night and at dusk the brightness stays this smooth gradient, but the hue is the room's own at that spot.
    float dayAll = (1.0 - _AGY_CelestialDir.w) * smoothstep(0.26, 0.40, normalize(_AGY_CelestialDir.xyz).y);
    float3 h = AGY_RoomSkyHue(dir);
    return lerp(r, h * sqrt(AGY_Luma(r) * max(r.r, max(r.g, r.b))), 0.85 * (1.0 - dayAll));
}

float3 AGY_PresetGradient(float3 dir)
{
    float y = saturate(dir.y);
    float3 L = normalize(_AGY_CelestialDir.xyz);
    float tMid = smoothstep(0.0, 0.15, y);
    float tZen = smoothstep(0.11, 0.40, y);
    float3 col = lerp(_AGY_SkyHorizon.rgb, _AGY_SkyMid.rgb, tMid);
    col = lerp(col, _AGY_SkyZenith.rgb, tZen);

    float2 hDir = normalize(dir.xz + 1e-5);
    float2 hSun = normalize(L.xz + 1e-5);
    float azAlign = saturate(dot(hDir, hSun) * 0.5 + 0.5);
    float spread = max(_AGY_SkyGlow.w, 1.0);
    float horBand = exp(-y * 9.5) * (0.30 + 0.70 * pow(azAlign, spread));
    float sunHorizCore = exp(-y * 16.0) * pow(azAlign, spread * 2.8) * (1.0 - _AGY_SkyZenith.w * 0.85);
    col += _AGY_SkyGlow.rgb * (horBand * 0.85 * (1.0 - _AGY_SkyZenith.w * 0.88) + sunHorizCore * 0.65);
    return col;
}

float3 AGY_SkyGradient(float3 dir)
{
    float3 L = normalize(_AGY_CelestialDir.xyz);
    float cosL = saturate(dot(dir, L));

    float3 col = AGY_PresetGradient(dir);
    // Colours, gradient and light of the sky follow the room's own sky; under a rain deck the preset greys stay.
    float pal = (_AGY_SkyPal.w > 0.5 && _AGY_SkyRot0.w > 0.5) ? saturate(1.0 - _AGY_SkyZenith.w * 1.1) : 0.0;
    if (pal > 0.01)
    {
        col = lerp(col, AGY_RoomSkyColour(dir) / AGY_Comp(), pal);
        col *= lerp(1.0, 0.84, pal * _AGY_CelestialDir.w * smoothstep(0.12, 0.70, dir.y));
    }

    float mie = (pow(cosL, 8.0) * 0.06 + pow(cosL, 42.0) * 0.14 + pow(cosL, 200.0) * 0.24)
              * (1.0 - _AGY_SkyZenith.w * 0.88)
              * lerp(1.0, 0.14, _AGY_CelestialDir.w) * lerp(1.0, 0.80, pal);
    col += _AGY_CelestialCol.rgb * (mie * _AGY_CelestialCol.w * 0.55 * smoothstep(-0.04, 0.06, dir.y));

    if (dir.y < 0.0)
        col = lerp(col, lerp(_AGY_SkyHorizon.rgb, col, pal) * 0.65, saturate(-dir.y * 5.0));

    // Optional blend with original room skybox cubemap if user adjusts SkyOrigBlend > 0
    if (_AGY_SkyRot0.w > 0.5 && _AGY_RuntimeTune.z > 0.001)
        col = lerp(col, AGY_OrigSky(dir, 0.0), saturate(_AGY_RuntimeTune.z));

    return max(col, 0.0);
}

// The angle one pixel covers (set by the sky pass): a star is never drawn smaller than a pixel, or it flickers as the view moves.
static float g_AGY_SkyPx = 0.0010;

// Star colours of another sky: ice blue and white as the ground, and among them gold, rose, violet, sea green and ember.
float3 AGY_StarTint(float k)
{
    float3 c = lerp(float3(0.50, 0.72, 1.0), float3(1.0, 1.0, 1.0), smoothstep(0.0, 0.30, k));
    c = lerp(c, float3(1.0, 0.84, 0.46), smoothstep(0.36, 0.46, k));
    c = lerp(c, float3(1.0, 0.50, 0.70), smoothstep(0.52, 0.60, k));
    c = lerp(c, float3(0.70, 0.52, 1.0), smoothstep(0.66, 0.74, k));
    c = lerp(c, float3(0.40, 1.0, 0.84), smoothstep(0.80, 0.86, k));
    c = lerp(c, float3(1.0, 0.46, 0.22), smoothstep(0.92, 0.97, k));
    return lerp(float3(1.0, 1.0, 1.0), c, 0.60);
}

// One layer of stars. scale: cells per radian. Of the stars in a layer a few are bright and most are faint; the bright
// ones are larger and (glow > 0) have a soft glow round them.
float3 AGY_StarLayer(float3 dir, float scale, float seed, float density, float sizeLo, float sizeHi, float gain, float glow, float t)
{
    float3 p = dir * scale + seed;
    float3 c = floor(p);
    float h = AGY_Hash13(c);
    float thr = 1.0 - density;
    if (h < thr) return 0;
    float u = (h - thr) / max(density, 1e-4);
    float h2 = AGY_Hash13(c + 17.3), h3 = AGY_Hash13(c + 41.9);
    float3 f = frac(p) - 0.5 - (float3(h2, h3, frac(h2 * 37.7 + h3 * 11.3)) - 0.5) * 0.30;
    float d2 = dot(f, f);
    float mag = u * u;
    float r0 = lerp(sizeLo, sizeHi, mag);
    float r = min(max(r0, g_AGY_SkyPx * scale * 0.80), 0.20);
    float core = exp(-d2 / (r * r)) * min(1.0, (r0 * r0) / (r * r) * 3.0 + 0.25);
    float dist = sqrt(d2);
    float halo = glow * mag * exp(-dist / (r * 1.6)) * 0.16 * saturate(1.0 - dist / 0.34);
    float tw = 1.0 + (0.08 + 0.26 * h3) * sin(t * (1.2 + 3.8 * h2) + h * 311.0);
    return AGY_StarTint(frac(h2 * 7.31 + h3)) * ((core + halo) * (0.16 + 0.84 * mag) * gain * tw);
}

// A few dozen stars brighter than the rest: a point and a small glow (no rays: those belong to a lens, not to a sky).
float3 AGY_JewelStars(float3 dir, float t)
{
    const float scale = 7.0;
    float3 p = dir * scale + 5.7;
    float3 c = floor(p);
    float h = AGY_Hash13(c);
    if (h < 0.93) return 0;
    float h2 = AGY_Hash13(c + 17.3), h3 = AGY_Hash13(c + 41.9);
    float3 f = frac(p) - 0.5 - (float3(h2, h3, frac(h2 * 37.7 + h3 * 11.3)) - 0.5) * 0.40;
    float d2 = dot(f, f);
    float pxc = g_AGY_SkyPx * scale;
    float rc = max(0.011 + 0.008 * h2, pxc * 0.9);
    float core = exp(-d2 / (rc * rc));
    float glow = exp(-sqrt(d2) / 0.030) * 0.07;
    float tw = 1.0 + 0.14 * sin(t * (0.9 + 2.0 * h2) + h * 97.0);
    return lerp(float3(1.0, 1.0, 1.0), AGY_StarTint(h3), 0.70) * ((core * 1.25 + glow) * tw * (0.60 + 0.50 * h2));
}

float3 AGY_StarField(float3 dir, float t, float mwMask)
{
    float3 sum = AGY_JewelStars(dir, t);
    sum += AGY_StarLayer(dir, 36.0, 3.1, 0.030, 0.040, 0.090, 0.90, 1.0, t);                        // the few bright ones, with a glow
    sum += AGY_StarLayer(dir.zxy, 92.0, 13.7, 0.034, 0.050, 0.120, 0.50, 0.25, t);                  // clear stars
    sum += AGY_StarLayer(dir.yzx, 205.0, 41.2, 0.030 + 0.085 * mwMask, 0.070, 0.140, 0.22, 0.0, t); // faint ones, thicker in the band
    if (mwMask > 0.02)
    {
        // The band is made of stars: what reads as the Milky Way is their number, not a painted haze.
        sum += AGY_StarLayer(dir, 300.0, 77.7, 0.30 * mwMask, 0.10, 0.16, 0.15, 0.0, t);
        sum += AGY_StarLayer(dir.zxy, 430.0, 19.3, 0.36 * mwMask, 0.10, 0.15, 0.10, 0.0, t);
    }
    return sum;
}

// The Milky Way: an arc of light across the sky, widest and warmest at the galaxy's centre, with clouds of stars, dark
// lanes of dust winding along its middle, and here and there a rose or teal cloud of gas.
// bandMask: where the band is (there are more faint stars in it).
float3 AGY_MilkyWay(float3 dir, out float bandMask)
{
    bandMask = 0.0;
    float amt = _AGY_SkyHorizon.w;
    if (amt <= 0.005 || dir.y < 0.02) return 0;
    // A low arch right across the sky on the moon's side (top of the arch some 39 degrees up), not a column standing
    // on the horizon. Its bright centre lies a little to one side of the moon.
    float3 axis = normalize(float3(0.624, 0.782, 0.0));
    float b = dot(dir, axis);
    if (abs(b) > 0.62) return 0;
    float3 t1 = float3(0.0, 0.0, 1.0);
    float3 t2 = cross(axis, t1);
    float lon = atan2(dot(dir, t2), dot(dir, t1));
    float3 cdir = t1 * cos(-1.88) + t2 * sin(-1.88);
    float cd = dot(dir, cdir);
    float bulge = exp(-(1.0 - saturate(cd)) / 0.075);
    float away = smoothstep(0.25, 1.25, 1.0 - cd);                 // along the band, away from the centre

    // A broad soft river of light: it wanders a little, swells at the centre and thins along its length.
    float wander = AGY_Noise(float2(lon * 0.16 + 0.31, 0.37)).r - 0.5;
    float bb = b - wander * 0.06;
    float width = lerp(0.012, 0.046, bulge);
    float band = exp(-bb * bb / width);
    float halo = exp(-bb * bb / (width * 4.5));

    // Clouds of stars: soft round masses of uneven size. (Stretched along the band they read as streaks of high cloud.)
    float2 q = float2(lon, bb);
    float m = AGY_Noise(q * 0.60 + 0.20).r * 0.55 + AGY_Noise(q * 1.35 + 0.31).g * 0.30 + AGY_Noise(q * 3.10 + 0.57).g * 0.15;
    float starClouds = 0.55 + 0.90 * smoothstep(0.30, 0.72, m);

    // Dust: a dark rift near the middle, broken into patches, and a few dark clouds beside it.
    float off = (AGY_Noise(float2(lon * 0.22 + 0.67, 0.11)).b - 0.5) * 0.05 + 0.006;
    float lb = bb - off;
    float riftW = lerp(0.0012, 0.0050, bulge);
    float patch = smoothstep(0.34, 0.62, AGY_Noise(q * float2(0.9, 2.2) + float2(0.45, 0.30)).r * 0.6 + AGY_Noise(q * 2.6 + 0.77).b * 0.4);
    float dark = saturate(exp(-lb * lb / riftW) * patch * 0.85 + smoothstep(0.55, 0.80, AGY_Noise(q * 1.9 + 0.13).b) * band * 0.22);

    float light = (band * starClouds * (0.45 + 1.00 * bulge) * lerp(1.0, 0.45, away) + halo * 0.10) * (1.0 - dark * 0.80);

    // Blue-violet at the edges, pale in the dense parts, warm at the galaxy's centre; here and there a rose or teal cloud of gas.
    // (another galaxy than ours: its arms run from sea blue to violet and magenta along the band, its heart is gold)
    float armHue = smoothstep(0.30, 0.70, AGY_Noise(float2(lon * 0.13 + 0.21, 0.63)).g);
    float3 edgeC = lerp(float3(0.22, 0.62, 1.0), float3(0.80, 0.34, 1.0), armHue);
    float3 c = lerp(edgeC, float3(0.80, 0.86, 1.0), saturate(band * starClouds * 0.7));
    c = lerp(c, float3(1.0, 0.76, 0.46), saturate(bulge * band * 1.1));
    c = lerp(c, float3(0.95, 0.60, 0.45), dark * 0.45);
    float clear = band * (1.0 - dark);
    float3 res = c * light
               + float3(1.0, 0.26, 0.52) * (smoothstep(0.62, 0.90, AGY_Noise(q * 2.2 + 0.83).r) * clear * 0.20)
               + float3(0.16, 0.86, 0.90) * (smoothstep(0.64, 0.90, AGY_Noise(q * 2.0 + 0.41).g) * clear * 0.11);
    bandMask = saturate(band * starClouds * (0.50 + 0.80 * bulge) * (1.0 - dark * 0.90));
    return res * (0.040 * amt * smoothstep(0.03, 0.24, dir.y));
}

// Colour in the night sky itself: wide soft fields of violet, teal and rose over the base gradient, so the sky is not
// one flat blue behind the stars.
float3 AGY_NightColours(float3 dir)
{
    float k = _AGY_CelestialDir.w * saturate(_AGY_SkyMid.w);
    if (k <= 0.01 || dir.y < 0.0) return 0;
    float2 p = dir.xz / (dir.y + 0.55);
    float n1 = AGY_Noise(p * 0.085 + 0.13).b;
    float n2 = AGY_Noise(p * 0.060 + float2(0.61, 0.27)).b;
    float n3 = AGY_Noise(p * 0.110 + float2(0.23, 0.71)).r;
    float high = smoothstep(0.08, 0.50, dir.y);
    float3 c = float3(0.44, 0.10, 0.62) * smoothstep(0.46, 0.80, n1)
             + float3(0.05, 0.30, 0.55) * (smoothstep(0.48, 0.82, n2) * 0.55)
             + float3(0.62, 0.16, 0.34) * (smoothstep(0.52, 0.84, n3) * 0.55);
    return c * (0.010 * k * high);
}

// The room's aurora, drawn by the sky itself so that it hangs behind the clouds: three long curtains, one behind the
// other, on the side of the sky away from the moon. Seen from above a curtain is a thin line that meanders and folds;
// the sky is cut in level slices and the line is looked up in each, which stands it up as a sheet. Folds, bright
// stretches and rays are functions of the place along the line, so they stand upright.
#define AGY_AURORA_STEPS 48
float3 AGY_Aurora(float3 dir, float2 pixel, float t)
{
    float amt = _AGY_SkyFx.x * _AGY_CelestialDir.w;
#ifdef AGY_AURORA_FORCE
    amt = _AGY_CelestialDir.w;
#endif
    if (amt <= 0.01 || dir.y < 0.05) return 0;
    float3 L = normalize(_AGY_CelestialDir.xyz);
    float2 face = -normalize(L.xz + float2(1e-4, 0.0));
    face = float2(face.x * 0.643 + face.y * 0.766, face.y * 0.643 - face.x * 0.766);
    float az = smoothstep(-0.50, 0.10, dot(normalize(dir.xz + 1e-5), face));
    az = lerp(az, 1.0, smoothstep(0.78, 0.96, dir.y));
    if (az <= 0.002) return 0;

    float2 dxz = dir.xz / (dir.y + 0.10);
    float ds = length(dxz) * (18.0 / AGY_AURORA_STEPS);
    float jit = AGY_IGN(pixel + 7.0);
    float drift = t * 0.0035;
    static const float3 ARC[3] = { float3(0.17, 23.0, 0.13), float3(-0.31, 35.0, 0.41), float3(0.44, 50.0, 0.77) };   // turn, distance, seed
    float3 sum = 0;
    [loop] for (int i = 0; i < AGY_AURORA_STEPS; i++)
    {
        float fi = (i + jit) / AGY_AURORA_STEPS;                    // 0: the curtain's lower edge, 1: where its rays end
        float2 p = dxz * lerp(9.0, 27.0, fi);
        // Green along the lower edge (brightest right at it), teal and blue above, violet to rose where the rays end.
        float3 c = lerp(float3(0.12, 1.00, 0.42), float3(0.10, 0.62, 0.95), smoothstep(0.06, 0.34, fi));
        c = lerp(c, float3(0.56, 0.24, 1.00), smoothstep(0.28, 0.70, fi));
        c = lerp(c, float3(0.95, 0.26, 0.72), smoothstep(0.62, 1.00, fi));
        c += float3(0.45, 0.90, 0.60) * (exp(-fi * 20.0) * 0.8);
        float edge = smoothstep(0.0, 0.045, fi);
        for (int k = 0; k < 3; k++)
        {
            float cs = cos(ARC[k].x), sn = sin(ARC[k].x), s = ARC[k].z;
            float2 nrm = float2(face.x * cs - face.y * sn, face.x * sn + face.y * cs);
            float v = dot(p, nrm) - ARC[k].y;
            if (abs(v) > 20.0) continue;
            float u = dot(p, float2(-nrm.y, nrm.x));
            float line0 = (AGY_Noise(float2(u * 0.0065 + s + drift * 0.6, s * 1.7)).r - 0.5) * 26.0
                        + sin(u * 0.50 + s * 9.0 + drift * 4.0) * 1.3
                        + (AGY_Noise(float2(u * 0.035 + s * 2.0 - drift, 0.63)).g - 0.5) * 5.0;
            float w = 0.45 + 0.022 * ARC[k].y;
            float d = v - line0;
            float sheet = exp(-d * d / (w * w));
            if (sheet < 0.003) continue;
            // bright stretches and gaps along the curtain; it ends at both sides
            float along = (0.22 + 0.78 * smoothstep(0.22, 0.58, AGY_Noise(float2(u * 0.011 + s * 3.0 + drift * 0.8, 0.21 + s)).b)) * (1.0 - smoothstep(48.0, 85.0, abs(u)));
            float ray = AGY_Noise(float2(u * 0.11 + s * 5.0 + drift * 2.0, 0.47)).g;
            float reach = lerp(0.20, 1.0, ray * ray);
            sum += c * (sheet * along * edge * exp(-fi / reach * 3.0) * (0.50 + 0.95 * ray) * min(ds / w, 1.2));
        }
    }
    float moonOff = 1.0 - smoothstep(0.80, 0.96, dot(dir, L));
    return sum * (amt * 0.13 * az * moonOff * smoothstep(0.05, 0.16, dir.y));
}

float3 AGY_CelestialBody(float3 dir)
{
    float3 L = normalize(_AGY_CelestialDir.xyz);
    float cosT = dot(dir, L);
    float over = _AGY_SkyZenith.w;
    float vis = saturate(1.0 - over * 1.35) * smoothstep(-0.02, 0.03, dir.y);
    if (vis <= 0.001) return 0;

    float isNight = _AGY_CelestialDir.w;
    float3 res = 0;

    float cPos = saturate(cosT);
    float glow = (pow(cPos, 320.0) * 0.42 + pow(cPos, 54.0) * 0.14 + pow(cPos, 12.0) * 0.04)
               * _AGY_CelestialCol.w * lerp(1.0, 0.20, isNight);
    float3 glowCol = _AGY_CelestialCol.rgb * glow * vis;
    if (isNight > 0.5)
    {
        // The moon's glow is set against the moon's own disc (which is set against the level the room's exposure
        // turns into white): just under half as bright at the limb, gone within a few of its widths, and a faint wide veil.
        float th = sqrt(max(2.0 * (1.0 - cosT), 0.0));
        float3 hueN = _AGY_CelestialCol.rgb / max(max(_AGY_CelestialCol.r, max(_AGY_CelestialCol.g, _AGY_CelestialCol.b)), 1e-4);
        float topN = (_AGY_Guard.y > 0.01 ? _AGY_Guard.y : 0.40) / AGY_Comp();
        float gN = 0.40 * exp(-max(th - 0.020, 0.0) / 0.014) + 0.10 * exp(-th / 0.075) + 0.03 * exp(-th / 0.25);
        glowCol = hueN * (topN * 0.90 * gN * vis);
    }

    float angRad = isNight > 0.5 ? 0.020 : 0.022;
    if (cosT > 0.992)
    {
        float3 t1 = normalize(cross(L, float3(0, 1, 0.001)));
        float3 t2 = cross(L, t1);
        float2 q = float2(dot(dir, t1), dot(dir, t2)) / angRad;
        float r = length(q);
        float disc = smoothstep(1.03, 0.93, r);
        if (disc > 0.001)
        {
            float limb = 1.0 - 0.25 * r * r;
            float surf = 1.0;
            if (isNight > 0.5)
            {
                float maria = AGY_Noise(q * 0.34 + 0.37).b * 0.6 + AGY_Noise(q * 0.78 + 0.19).r * 0.4;
                surf = lerp(0.74, 1.03, smoothstep(0.26, 0.74, maria));
            }
            float br = 2.3;
            float3 body = _AGY_CelestialCol.rgb;
            if (isNight > 0.5)
            {
                // The moon is a disc with its seas showing, bright but not burnt out: it is set against the level the
                // room's exposure turns into white (rooms differ by more than a stop), and the glow round it stays
                // outside the disc.
                float top = (_AGY_Guard.y > 0.01 ? _AGY_Guard.y : 0.40) / AGY_Comp();
                br = top * 0.90 / max(body.r, max(body.g, body.b));
                glowCol *= 1.0 - disc * 0.88;
            }
            // The sun itself is hotter and whiter than the light it gives.
            if (isNight < 0.5) body = lerp(body, max(body.r, max(body.g, body.b)) * float3(1.0, 0.90, 0.72), 0.55);
            res += body * (disc * limb * surf * br * vis);
        }
    }
    res += glowCol;
    return res;
}

// =========================================================================
// CURVED PLANETARY VOLUMETRIC CLOUD SHELL (Silky Smooth Sculpted Cumulonimbus)
// =========================================================================
static const float CLOUD_PLANET_R = 64.0;
static const float CLOUD_BASE_H   = 1.35;
static const float CLOUD_THICK_H  = 3.45;

float AGY_RaySphereOuter(float3 ro, float3 rd, float radius)
{
    float b = dot(ro, rd);
    float c = dot(ro, ro) - radius * radius;
    float disc = max(b * b - c, 0.0);
    return max(-b + sqrt(disc), 0.0);
}

float AGY_TowerCloudDensity(float3 shellPos, float3 rayDir, float t, bool detail, out float hfOut)
{
    float h = length(shellPos) - CLOUD_PLANET_R;
    float hf = (h - CLOUD_BASE_H) / CLOUD_THICK_H;
    hfOut = saturate(hf);
    if (hf <= 0.0 || hf >= 1.0) return 0.0;

    // the whole cloud moves as one body with the wind; "wind" below is only a very slow change of its shape
    float2 wind = float2(0.0006, 0.0003) * t;
    float2 xz = shellPos.xz - AGY_WindDir() * (AGY_CLOUD_DRIFT * t) + float2(0.42, -0.26) * (hf * hf);
    float radialDist = length(shellPos.xz);
    float over = _AGY_SkyZenith.w;

    float ringMask = lerp(smoothstep(2.6, 7.0, radialDist) * (1.0 - smoothstep(22.0, 32.0, radialDist)), 1.0, over);
    float3 L = normalize(_AGY_CelestialDir.xyz);
    // The sky is a little more open toward the sun or moon, over a wide stretch and gently: the weather there, not a
    // hole. (Nearly all cloud was taken away inside seven degrees of it and none outside seventeen: every cloud that
    // came near was cut along that circle, and the cut turned with the view.) A cloud may cross the disc now; the disc
    // shows through its thin parts (AGY_EvaluateSky).
    float bodyClear = lerp(1.0 - smoothstep(0.78, 1.0, dot(rayDir, L)) * 0.34, 1.0, over);

    float2 wuv = xz * 0.038 + wind;
    float w1 = AGY_Noise(wuv).r;
    float w2 = AGY_Noise(wuv * 2.25 + 0.41).b;
    float weather = w1 * 0.68 + w2 * 0.32;

    // On a clear night the clouds keep to the horizon: the upper sky belongs to the stars, the Milky Way and the aurora.
    float cov = saturate(_AGY_CloudLit.w * (lerp(0.46, 0.20, _AGY_CelestialDir.w * (1.0 - saturate(over * 2.0))) + lerp(0.74, 0.62, _AGY_CelestialDir.w * (1.0 - saturate(over * 2.0))) * ringMask) * bodyClear);
    float lo = lerp(0.75, 0.16, cov);
    float macro = saturate((weather - lo) / max(0.86 - lo, 0.15));
    // A rain deck has thin places but no holes: no patch of clear sky showing through an overcast.
    macro = max(macro, 0.36 * saturate(over * 1.6 - 0.4));
    if (macro <= 0.001) return 0.0;

    float bottomFade = smoothstep(0.0, 0.09, hf);
    float subLobe = AGY_Noise(wuv * 3.1 + 0.63).g;
    // A cloud only stands tall where the whole mass is broad; a narrow puff stays low (no thin column above the rest).
    float macroB = saturate((w1 - lo) / max(0.86 - lo, 0.15));
    float towerTall = lerp(min(macro, macroB * 1.15), macro, over);
    float towerTop = saturate(0.20 + pow(towerTall, 0.54) * 0.78 + subLobe * 0.10 * towerTall);
    towerTop = min(towerTop, lerp(0.90 + 0.08 * subLobe, 1.0, over));
    // A cloud close to the viewer is seen from the side: kept low there, or a small one reads as a column standing in the sky.
    {
        towerTop *= lerp(lerp(0.78, 1.0, smoothstep(4.0, 12.0, radialDist)), 1.0, over);
    }
    float topFade = smoothstep(towerTop, max(towerTop - 0.26, 0.03), hf);
    float heightMask = bottomFade * topFade;

    float3 uvw = float3(xz * 0.21 + wind * 1.1, hf * 1.95);
    float4 c3d = _AGY_Cloud3D.SampleLevel(sampler_TrilinearRepeat, uvw, 0);
    float shape = saturate(macro * (0.34 + 0.88 * c3d.r) * heightMask);
    if (shape <= 0.002) return 0.0;

    if (detail)
    {
        float3 duvw = float3(xz * 0.62 + wind * 1.4 + hf * float2(0.16, -0.12), hf * 2.55);
        float4 det1 = _AGY_Cloud3D.SampleLevel(sampler_TrilinearRepeat, duvw, 0);
        float4 det2 = _AGY_Cloud3D.SampleLevel(sampler_TrilinearRepeat, duvw * 2.30 + 0.37, 0);
        float worley = c3d.g * 0.28 + det1.g * 0.44 + det2.b * 0.28;
        float erode = lerp(0.56, 0.20, over) * (0.30 + 0.48 * hf);
        shape = saturate((shape - (1.0 - worley) * erode) / max(1.0 - erode * 0.60, 0.26));
        // A fair-weather cloud has a firm edge against the sky; a rain deck stays soft.
        shape = smoothstep(lerp(0.07, 0.03, saturate(over * 2.0)), lerp(0.36, 0.52, saturate(over * 2.0)), shape);
    }
    return shape;
}

float AGY_CloudLightScattering(float lightOD, float cosL)
{
    float ms = exp(-lightOD) * 0.64
             + exp(-lightOD * 0.32) * 0.26
             + exp(-lightOD * 0.10) * 0.14;
    float powder = 1.0 - exp(-lightOD * 2.4);
    float powderMix = lerp(1.0, 0.58 + 0.82 * powder, saturate(cosL * 0.75 + 0.25) * (1.0 - _AGY_SkyZenith.w * 0.78));
    return saturate(ms * powderMix);
}

float4 AGY_VolumetricClouds(float3 dir, float t, float2 pixel, bool full)
{
    // An overcast deck closes the sky right down to the sea: no strip of clear sky left at the horizon.
    if (_AGY_CloudLit.w <= 0.01 || dir.y < -0.06) return 0;
    // Far clouds stand on the horizon, as they do in any real sky: the cloud field goes on to the edge of the world and
    // only thins into the haze there. (Faded out to nothing below a fixed height, every cloud ended on the same level
    // line and a bare strip of sky was left between the clouds and the sea, whatever the view.)
    // What is seen just under the horizon, down to where the sea begins, is the foot of those same clouds.
    float underHor = smoothstep(-0.06, -0.03, dir.y);
    dir = normalize(float3(dir.x, max(dir.y, _AGY_SkyZenith.w > 0.5 ? 0.006 : 0.004), dir.z));

    float3 ro = float3(0.0, CLOUD_PLANET_R, 0.0);
    float t0 = AGY_RaySphereOuter(ro, dir, CLOUD_PLANET_R + CLOUD_BASE_H);
    float t1 = AGY_RaySphereOuter(ro, dir, CLOUD_PLANET_R + CLOUD_BASE_H + CLOUD_THICK_H);
    float pathLen = min(t1 - t0, 18.0);
    if (pathLen <= 0.05) return 0;

    float haze = lerp(exp(-max(t0 - 9.0, 0.0) * 0.045), 1.0, saturate(_AGY_SkyZenith.w)) * lerp(lerp(0.52, 1.0, smoothstep(0.0, 0.040, dir.y)), 1.0, saturate(_AGY_SkyZenith.w)) * underHor;
    if (haze < 0.01) return 0;

    float3 L = normalize(_AGY_CelestialDir.xyz);
    float3 lightDir = normalize(float3(L.x, max(L.y, 0.22), L.z));
    float cosL = saturate(dot(dir, L));

    float hg1 = 0.05 / pow(max(1.42 - 1.26 * cosL, 0.05), 1.5);
    float hg2 = 0.20 / pow(max(1.09 - 0.60 * cosL, 0.05), 1.5);
    float silver = saturate(hg1 * 0.34 + hg2 * 0.20);
    float horGlowMask = smoothstep(0.32, 0.02, dir.y);
    float rainSuppress = 1.0 - _AGY_SkyZenith.w * 0.76;

    // At night the clouds take their hue from the room's own sky (their brightness stays the preset's): the sky high up
    // for their body, with some of the moon's colour on the lit side, and the glow over the horizon on their underside.
    // (With fixed colours they were violet in every room, also under a teal sky.)
    float3 cLit = _AGY_CloudLit.rgb, cShade = _AGY_CloudShade.rgb, cRim = _AGY_CloudRim.rgb;
    float palAll = (_AGY_SkyPal.w > 0.5 && _AGY_SkyRot0.w > 0.5) ? saturate(1.0 - _AGY_SkyZenith.w * 1.1) : 0.0;
    float palN = palAll * _AGY_CelestialDir.w;
    float palDusk = palAll * (1.0 - _AGY_CelestialDir.w) * (1.0 - smoothstep(0.26, 0.40, L.y));
    // The colour the room's painter gave this part of the sky: pink where the afterglow is, violet or blue above it.
    float3 hLoc = 1.0, hGlow = 1.0;
    if (palN + palDusk > 0.01)
    {
        hLoc = AGY_HueAtLuma(AGY_RoomSkyHue(dir));
        hGlow = AGY_HueAtLuma(AGY_RoomGlowHue(dir));
    }
    if (palN > 0.01)
    {
        float3 hd = normalize(float3(dir.x, 0.0, dir.z) + float3(1e-4, 0.0, 0.0));
        float3 skyHi = AGY_RoomSkyColour(normalize(hd + float3(0.0, 0.50, 0.0)));
        float3 skyLo = AGY_RoomSkyColour(normalize(hd + float3(0.0, 0.04, 0.0)));
        float3 hHi = AGY_HueAtLuma(skyHi);
        float3 hLo = AGY_HueAtLuma(skyLo);
        float3 hBody = lerp(hHi, hLoc, 0.50);
        float3 hMoon = _AGY_CelestialCol.rgb / max(AGY_Luma(_AGY_CelestialCol.rgb), 1e-4);
        cLit = lerp(cLit, lerp(hBody, hMoon, 0.45) * AGY_Luma(cLit), palN);
        cShade = lerp(cShade, hBody * (AGY_Luma(cShade) * 1.25), palN);
        // The underside and the low edges take the afterglow: pink under a violet sky.
        cRim = lerp(cRim, lerp(hLo, hGlow, 0.65) * (AGY_Luma(cRim) * 1.60), palN);
    }
    if (palDusk > 0.01)
    {
        // At dusk the preset is one orange for the whole sky; the room's own has pink and lilac cloud over a blue sky
        // and orange only toward the sun.
        // A cloud that took the hue of the sky behind it was a grey smear on it: it takes the glow's colour instead.
        float3 hHiD = AGY_HueAtLuma(AGY_RoomSkyHue(normalize(float3(dir.x, 0.75, dir.z))));
        cLit = lerp(cLit, lerp(hGlow, hLoc, 0.25) * AGY_Luma(cLit), 0.80 * palDusk);
        cShade = lerp(cShade, lerp(hGlow, hHiD, 0.55) * AGY_Luma(cShade), 0.70 * palDusk);
        cRim = lerp(cRim, hGlow * AGY_Luma(cRim), 0.50 * palDusk);
    }

    if (!full)
    {
        float hf;
        float3 p = ro + dir * (t0 + pathLen * 0.28);
        float d = AGY_TowerCloudDensity(p, dir, t, false, hf);
        if (d <= 0.005) return 0;
        float hfL;
        float dl = AGY_TowerCloudDensity(p + lightDir * 0.65, dir, t, false, hfL);
        float sunT = AGY_CloudLightScattering(dl * _AGY_CloudShade.w * 2.6, cosL);
        float3 c = lerp(cShade, cLit, saturate(sunT * 0.85 * rainSuppress + hf * 0.25));
        c += cRim * (horGlowMask * (0.28 + 0.72 * sunT) * rainSuppress);
        float a = saturate(d * _AGY_CloudShade.w * 1.45) * haze;
        return float4(c * a, a);
    }

    // A closed rain deck is smooth and dim: it needs neither the fine march nor the long light walk of a sunlit cumulus.
    bool heavy = _AGY_SkyZenith.w > 0.6;
    int steps = clamp((int)_AGY_RuntimeFlags.z, 24, 72);
    if (heavy) steps = (steps * 5) / 8;
    float dt = pathLen / steps;
    float rayT = t0 + dt * (0.25 + 0.55 * AGY_IGN(pixel + 19.0));
    float sigma = _AGY_CloudShade.w * 3.6;

    float T = 1.0;
    float3 acc = 0;

    [loop] for (int i = 0; i < steps; i++)
    {
        float3 p = ro + dir * rayT;
        float hf;
        float d = AGY_TowerCloudDensity(p, dir, t, true, hf);
        if (d > 0.002)
        {
            float dummy;
            float odL;
            float d2 = AGY_TowerCloudDensity(p + lightDir * 0.58, dir, t, false, dummy);
            float d4 = AGY_TowerCloudDensity(p + lightDir * 2.10, dir, t, false, dummy);
            [branch] if (heavy) odL = (d2 * 0.92 + d4 * 1.92) * _AGY_CloudShade.w * 2.4;
            else
            {
                float d1 = AGY_TowerCloudDensity(p + lightDir * 0.24, dir, t, false, dummy);
                float d3 = AGY_TowerCloudDensity(p + lightDir * 1.20, dir, t, false, dummy);
                odL = (d1 * 0.36 + d2 * 0.56 + d3 * 0.82 + d4 * 1.10) * _AGY_CloudShade.w * 3.3;
            }
            float sunT = AGY_CloudLightScattering(odL, cosL);

            float3 shade = cShade * (0.68 + 0.42 * hf);
            float3 lit = cLit * (0.86 + 0.26 * hf);
            float litK = saturate(sunT * 0.92 * rainSuppress + hf * 0.20);
            // By moonlight a cloud is a dark body with a lit edge, not an evenly pale one.
            litK = lerp(litK, litK * litK, _AGY_CelestialDir.w * 0.75);
            float3 sampleCol = lerp(shade, lit, litK);
            sampleCol += cRim * (horGlowMask * (0.26 + 0.74 * sunT) * (1.22 - 0.65 * hf) * rainSuppress);
            sampleCol += _AGY_CelestialCol.rgb * (silver * sunT * (1.0 - _AGY_SkyZenith.w * 0.85) * lerp(0.38, 0.24, _AGY_CelestialDir.w));

            float stepA = 1.0 - exp(-d * sigma * dt);
            acc += sampleCol * (stepA * T);
            T *= 1.0 - stepA;
            if (T < 0.015) break;
        }
        rayT += dt;
    }

    // Low over the sea the way through a closed deck is many times longer than the stretch that is marched: it is
    // opaque there. (Left as marched, the far edge thinned out and a pale strip of bare sky showed on the sea line.)
    {
        float a0 = 1.0 - T;
        float closeK = saturate(_AGY_SkyZenith.w * 1.25) * saturate((t1 - t0 - 40.0) / 80.0);
        if (a0 > 0.03 && closeK > 0.0) { float a1 = a0 + (1.0 - a0) * closeK; acc *= a1 / a0; T = 1.0 - a1; }
    }
    float alpha = (1.0 - T) * haze;
    float distAir = saturate(1.0 - exp(-max(t0 - 8.5, 0.0) * 0.035));
    float3 horAir = AGY_SkyGradient(normalize(float3(dir.x, max(dir.y * 0.65, 0.02), dir.z)));
    // (under a closed deck the far cloud stays cloud-grey: lightening it toward the horizon colour left a pale strip on the sea line)
    // The clouds that stand on the horizon are the farthest ones: they take much of the colour of the air in front of
    // them and read as pale shapes in the haze, not as crisp bodies sitting on the sea.
    float horAirK = (1.0 - smoothstep(0.0, 0.060, dir.y)) * 0.52 * (1.0 - saturate(_AGY_SkyZenith.w));
    float3 finalCloud = lerp(acc * haze, horAir * alpha, max(distAir * lerp(0.36, 0.10, saturate(_AGY_SkyZenith.w)), horAirK));
    return float4(finalCloud, alpha);
}

float4 AGY_CirrusLayer(float3 dir, float t)
{
    float amt = _AGY_CloudRim.w * (1.0 - _AGY_SkyZenith.w * 0.85);
    if (amt <= 0.005 || dir.y < 0.06) return 0;

    float2 p = dir.xz / (dir.y + 0.14);
    // high cloud drifts with the same wind, slower to the eye because it is far up
    p -= AGY_WindDir() * (0.012 * t);
    float2 q = float2(p.x * 0.86 + p.y * 0.50, p.y * 0.86 - p.x * 0.50);
    float2 wind = float2(0.0004, 0.0002) * t;
    q += (AGY_Noise(q * 0.065 + wind * 0.5).rb - 0.5) * 1.1;
    float a = AGY_Noise(q * float2(0.065, 0.17) + wind).r;
    float b = AGY_Noise(q * float2(0.17, 0.38) + wind * 1.5 + 0.41).g;
    float d = saturate((a * 0.58 + b * 0.42 - 0.48) * 2.8);
    d = d * d;
    float alpha = d * smoothstep(0.08, 0.34, dir.y) * amt * 0.58 * lerp(1.0, 0.60, _AGY_CelestialDir.w);
    float3 c = lerp(_AGY_CloudLit.rgb, _AGY_CloudRim.rgb + _AGY_CloudLit.rgb * 0.55, 0.38);
    return float4(c * alpha, alpha);
}

// Shooting stars (clear nights only): a bright head, a tail that goes from white to cyan, and now and then a larger,
// slower, greener one. Not every turn has one, so they come at uneven moments.
float3 AGY_Meteors(float3 dir, float t)
{
    float3 sum = 0;
    for (int k = 0; k < 3; k++)
    {
        float period = 7.0 + 4.3 * k;
        float tt = t / period + k * 0.37;
        float n = floor(tt);
        float ph = frac(tt);
        float h0 = AGY_Hash12(float2(n + 1.7, 91.3 + k * 7.9));
        if (h0 < 0.80) continue;
        float big = step(0.90, h0);
        float life = lerp(0.85, 1.70, big) / period;
        if (ph > life) continue;
        float a = ph / life;
        float h1 = AGY_Hash12(float2(n, 17.1 + k * 31.7));
        float h2 = AGY_Hash12(float2(n + 3.3, 5.7 + k * 13.1));
        float h3 = AGY_Hash12(float2(n + 7.9, 41.3 + k * 3.7));
        float az = h1 * 6.2831853;
        float el = 0.34 + 0.66 * h2;
        float3 s0 = float3(cos(az) * cos(el), sin(el), sin(az) * cos(el));
        float3 side = normalize(cross(s0, float3(0.0, 1.0, 0.0)));
        float3 down = cross(side, s0);
        float3 tang = normalize(side * (h3 * 2.0 - 1.0) + down * 0.75);
        float len = lerp(0.24 + 0.16 * h3, 0.60, big);
        float3 head = normalize(s0 + tang * (len * a));
        float3 tail = normalize(s0 + tang * (len * max(a - 0.45, 0.0)));
        float3 pa = dir - tail;
        float3 ba = head - tail;
        float hseg = saturate(dot(pa, ba) / max(dot(ba, ba), 1e-6));
        float3 dd = pa - ba * hseg;
        float d2 = dot(dd, dd);
        float wd = max(0.0014, g_AGY_SkyPx * 1.2) * lerp(1.0, 1.8, big);
        float core = exp(-d2 / (wd * wd));
        float glow = exp(-sqrt(d2) / (wd * 4.0)) * 0.10;
        float3 hd = dir - head;
        float flare = exp(-dot(hd, hd) / (wd * wd * 5.0));
        float env = smoothstep(0.0, 0.12, a) * (1.0 - smoothstep(0.70, 1.0, a));
        float3 tailCol = lerp(float3(0.72, 0.86, 1.0), float3(0.70, 1.0, 0.86), big);
        float3 colM = lerp(tailCol, float3(1.0, 0.97, 0.90), hseg * hseg);
        sum += colM * (((core + glow) * hseg * hseg * 1.5 + flare * 0.30) * env * lerp(1.0, 1.5, big));
    }
    return sum;
}

// =========================================================================
// THE SKY OF ANOTHER WORLD: three small worlds beside the moon, and a far galaxy
// =========================================================================

// Where the sunlight on the bodies in the sky comes from. By day that is the sun; at night the sun is under the world,
// opposite the full moon.
float3 AGY_SkySunDir()
{
    float3 L = normalize(_AGY_CelestialDir.xyz);
    return _AGY_CelestialDir.w > 0.5 ? normalize(float3(-L.x, -L.y * 0.6 - 0.25, -L.z)) : L;
}

// One small world in the sky. kind 0: bare rock with a pale cap, 1: a world of air with cloud belts, 2: ice.
// rgb: its light, a: its disc. It stands beyond this world's air, so the sky's own light lies in front of it: its
// unlit side is not dark, it has exactly the colour of the sky, and only the stars are missing there.
float4 AGY_SmallWorld(float3 dir, float3 M, float mR, float3 S, float night, float dayK, int kind, float3 tint)
{
    float cm = dot(dir, M);
    if (cm < 0.995) return 0;
    float rm = sqrt(max(1.0 - cm * cm, 0.0)) / mR;
    float pm = g_AGY_SkyPx / mR;
    float md = 1.0 - smoothstep(1.0 - pm * 1.5, 1.0 + pm * 1.5, rm);
    if (md <= 0.001) return 0;
    float3 n = normalize((cm - sqrt(max(cm * cm - (1.0 - mR * mR), 0.0))) * dir - M);
    float mu0 = dot(n, S);
    float mu = saturate(dot(n, -dir));
    float3 rt = normalize(cross(float3(0.0, 1.0, 0.0), M));
    float3 up = cross(M, rt);
    float2 q = float2(dot(n, rt), dot(n, up));
    float2 so = M.xz * 3.1;
    float2 fx = float2(pm, 0.0);
    float lit; float3 c;
    if (kind == 1)
    {
        // sunlight on air: a soft terminator, and dimmer at the limb
        float term = smoothstep(lerp(-0.22, -0.06, night), 0.16, mu0);
        lit = term * pow(saturate(mu0 * 0.86 + 0.14), 0.80) * (0.45 + 0.55 * pow(mu, 0.45));
        float3 ax = normalize(up * 0.92 + rt * 0.39);
        float lat = dot(n, ax) + (AGY_NoiseGrad(q * 0.30 + so, fx * 0.30, fx.yx * 0.30).r - 0.5) * 0.06;
        float p = AGY_NoiseGrad(float2(0.137, lat * 0.55 + 0.31), float2(0.0, pm * 0.55), float2(0.0, 0.0)).r;
        c = tint * lerp(0.74, 1.0, smoothstep(0.34, 0.66, p));
        c = lerp(c, float3(0.90, 0.94, 0.98), smoothstep(0.30, 0.70, p) * 0.30);
    }
    else
    {
        // sunlight on bare ground: a sharp terminator, and as bright at the limb as in the middle
        lit = smoothstep(lerp(-0.14, -0.02, night), 0.07, mu0) * pow(saturate(mu0 * 0.92 + 0.08), 0.60);
        float mare = AGY_NoiseGrad(q * 0.22 + so, fx * 0.22, fx.yx * 0.22).r;
        float rough = AGY_NoiseGrad(q * 0.60 + so.yx, fx * 0.60, fx.yx * 0.60).g;
        float alb = lerp(0.56, 1.0, smoothstep(0.22, 0.72, mare)) * (0.82 + 0.36 * rough);
        if (kind == 2) alb = lerp(0.82, 1.0, alb);
        c = tint * alb;
        if (kind == 0) c = lerp(c, float3(0.96, 0.94, 0.90), smoothstep(0.66, 0.96, q.y * 0.92 + q.x * 0.30 + (rough - 0.5) * 0.30) * 0.55);
    }
    c = lerp(c, lerp(float3(1.0, 1.0, 1.0), c, 0.50), dayK);          // by day paler, in the blue
    return float4(c * (lit * md), md);
}

// rgb: their light (to add to the sky), a: how much of what lies behind them (stars, galaxy) they hide.
float4 AGY_OtherWorld(float3 dir, float t)
{
    float vis = saturate(1.0 - _AGY_SkyZenith.w * 1.35) * smoothstep(-0.02, 0.03, dir.y);
    if (vis <= 0.001 || dir.x > -0.5) return 0;

    float night = _AGY_CelestialDir.w;
    float3 S = AGY_SkySunDir();
    float dayK = (1.0 - night) * smoothstep(0.26, 0.40, S.y);
    float duskK = (1.0 - night) * (1.0 - dayK);
    float top = (_AGY_Guard.y > 0.01 ? _AGY_Guard.y : 0.40) / AGY_Comp();
    float3 sunHue = _AGY_CelestialCol.rgb / max(max(_AGY_CelestialCol.r, max(_AGY_CelestialCol.g, _AGY_CelestialCol.b)), 1e-4);
    float3 lightC = lerp(float3(1.0, 1.0, 1.0), sunHue, 0.60 * duskK);

    // a small blue world of air low down, and its speck of an ice moon (a second moon beside the white one was one too many)
    float4 b = AGY_SmallWorld(dir, normalize(float3(-0.783, 0.292, 0.549)), 0.021, S, night, dayK, 1, float3(0.60, 0.84, 0.94));
    float4 c = AGY_SmallWorld(dir, normalize(float3(-0.735, 0.345, 0.583)), 0.009, S, night, dayK, 2, float3(0.94, 0.95, 1.0));
    float3 add = b.rgb * 0.58 + c.rgb * 0.68;
    float occ = max(b.a, c.a);

    // Low in the sky their light comes through more of this world's air: dimmer and redder.
    float3 ext = lerp(float3(0.42, 0.31, 0.26), float3(1.0, 1.0, 1.0), smoothstep(0.0, 0.20, dir.y));
    return float4(add * lightC * ext * (top * lerp(0.72, 1.0, night) * vis), occ * vis);
}

// A spiral galaxy seen at a slant, high on the other side of the sky. To the eye a galaxy is a soft oval glow with a
// bright heart; its arms are only a little brighter than what lies between them, and they are broken and patchy.
float3 AGY_FarGalaxy(float3 dir)
{
    float amt = _AGY_SkyHorizon.w;
    float3 G = float3(0.557, 0.766, -0.321);
    float cg = dot(dir, G);
    if (amt <= 0.005 || cg < 0.955) return 0;
    float3 gx = normalize(cross(float3(0.0, 1.0, 0.0), G));
    float3 gy = cross(G, gx);
    float2 q = float2(dot(dir, gx), dot(dir, gy)) / 0.27;
    q = float2(q.x * 0.825 - q.y * 0.565, q.x * 0.565 + q.y * 0.825);
    q.y /= 0.40;
    float r = length(q);
    if (r >= 1.0) return 0;
    float th = atan2(q.y, q.x);
    float n1 = AGY_Noise(q * 0.42 + 0.17).r, n2 = AGY_Noise(q * 0.95 + 0.52).g;
    float arms = pow(0.5 + 0.5 * cos(2.0 * (th - 2.3 * log(r + 0.08)) + (n1 - 0.5) * 2.4), 1.3);
    float disk = exp(-r * 3.3);
    float bulge = exp(-r * r * 110.0);
    float light = bulge * 0.90 + disk * lerp(0.42, 1.0, arms) * (0.40 + 1.20 * n2) * 0.80;
    light *= 1.0 - 0.45 * arms * smoothstep(0.55, 0.80, n1) * (1.0 - bulge);             // dust along the arms
    float3 c = lerp(float3(0.62, 0.72, 1.0), float3(1.0, 0.88, 0.70), saturate(bulge * 1.5 + disk * 0.35));
    c += float3(1.0, 0.42, 0.62) * (arms * smoothstep(0.62, 0.86, n2) * 0.22);
    return c * (light * (1.0 - smoothstep(0.55, 1.0, r)) * 0.060 * amt);
}

// =========================================================================
// FIREWORKS: a show over the water. Six mortars fire in turn; each shell climbs, bursts into a ball, a ring or a
// weeping willow of stars, hangs, and dies glittering.
// =========================================================================
static const int AGY_FW_SLOTS = 8;

float3 AGY_FwHue(float h)
{
    h = frac(h) * 7.0;
    float3 c = float3(1.0, 0.16, 0.10);                        // red
    c = lerp(c, float3(1.0, 0.60, 0.14), step(1.0, h));        // gold
    c = lerp(c, float3(0.20, 1.0, 0.30), step(2.0, h));        // green
    c = lerp(c, float3(0.22, 0.45, 1.0), step(3.0, h));        // blue
    c = lerp(c, float3(0.72, 0.28, 1.0), step(4.0, h));        // purple
    c = lerp(c, float3(1.0, 0.30, 0.62), step(5.0, h));        // pink
    c = lerp(c, float3(0.86, 0.93, 1.0), step(6.0, h));        // silver
    return c;
}

// How much of the show there is: all of it at night, most of it at dusk, none by day.
float AGY_FwAmount()
{
    float fw = saturate(AGY_Wx().y);
    if (fw <= 0.01) return 0.0;
    float night = _AGY_CelestialDir.w;
    float dusk = 1.0 - smoothstep(0.26, 0.40, normalize(_AGY_CelestialDir.xyz).y);
    return fw * lerp(dusk * 0.80, 1.0, night);
}

// The shell of one mortar. s: seconds since it burst (negative while it climbs), rise: 0..1 of the climb.
// kind: x willow, y ring, z changes colour.
void AGY_FwShell(int k, float t, out float s, out float rise, out float3 C, out float rMax, out float life, out float3 kind, out float3 c1, out float3 c2, out float seed)
{
    float period = 3.1 + 0.53 * k + 0.6 * frac(k * 0.618);
    float tt = t / period + k * 0.371;
    float n = floor(tt);
    float u = frac(tt) * period;
    float h1 = AGY_Hash12(float2(n, 3.1 + k * 17.7)), h2 = AGY_Hash12(float2(n + 5.3, 9.7 + k * 3.3));
    float h3 = AGY_Hash12(float2(n + 11.9, 1.3 + k * 29.1)), h4 = AGY_Hash12(float2(n + 2.1, 47.5 + k * 7.7));
    float h5 = AGY_Hash12(float2(n + 23.3, 13.9 + k * 5.1));
    const float riseT = 1.15;
    s = u - riseT;
    rise = saturate(u / riseT);
    float az = AGY_Wx().z + (h1 - 0.5) * 1.25;
    float el = 0.25 + 0.30 * h2;
    C = float3(sin(az) * cos(el), sin(el), cos(az) * cos(el));
    float willow = step(0.70, h4) * step(h4, 0.86);
    kind = float3(willow, step(0.86, h4), step(0.36, h4) * step(h4, 0.70));
    rMax = lerp(0.15, 0.27, h3) * lerp(1.0, 1.15, willow);
    life = min(lerp(2.6, 3.8, willow), period - riseT - 0.10);
    c1 = lerp(AGY_FwHue(h5), float3(1.0, 0.66, 0.26), willow);
    c2 = AGY_FwHue(h5 * 7.13 + 0.31);
    seed = h1 * 91.7 + k * 3.3;
}

// The light the whole show throws at this moment (on the clouds, the sea and the beach).
float3 AGY_FireworksFlash(float t)
{
#if !defined(AGY_WX)
    return 0; // no rain, snow, wet ground or fireworks: compiled out (the code below returns this too)
#endif
    float amt = AGY_FwAmount();
    if (amt <= 0.01) return 0;
    float3 sum = 0;
    for (int k = 0; k < AGY_FW_SLOTS; k++)
    {
        float s, rise, rMax, life, seed; float3 C, kind, c1, c2;
        AGY_FwShell(k, t, s, rise, C, rMax, life, kind, c1, c2, seed);
        if (s < 0.0 || s > life) continue;
        float3 cc = lerp(c1, c2, kind.z * smoothstep(life * 0.35, life * 0.60, s));
        sum += lerp(cc, float3(1.0, 1.0, 1.0), 0.25) * (exp(-s * 3.5) + 0.30 * pow(saturate(1.0 - s / life), 1.3));
    }
    return sum * amt;
}

// fullDetail: every star of every shell. Otherwise (what the sea mirrors) only the glow of each burst.
float3 AGY_Fireworks(float3 dir, float t, bool fullDetail)
{
#if !defined(AGY_WX)
    return 0; // no rain, snow, wet ground or fireworks: compiled out (the code below returns this too)
#endif
    float amt = AGY_FwAmount();
    if (amt <= 0.01 || dir.y < -0.02) return 0;
    float lvl = AGY_TopLevel() * 1.6;
    float w = max(0.0019, g_AGY_SkyPx * 1.5);
    float3 sum = 0;
    for (int k = 0; k < AGY_FW_SLOTS; k++)
    {
        float s, rise, rMax, life, seed; float3 C, kind, c1, c2;
        AGY_FwShell(k, t, s, rise, C, rMax, life, kind, c1, c2, seed);
        float cdt = dot(dir, C);
        if (cdt < 0.45) continue;
        float3 tx = normalize(cross(float3(0.0, 1.0, 0.0), C));
        float3 ty = cross(C, tx);
        float2 q = float2(dot(dir, tx), dot(dir, ty));
        if (s < 0.0)
        {
            if (!fullDetail) continue;
            // the shell climbing: a thin gold line under the place where it will burst
            float e = 1.0 - (1.0 - rise) * (1.0 - rise);
            float yh = -asin(C.y) * (1.0 - e) * 0.92;
            float2 pa = q - float2(sin(rise * 9.0 + seed) * 0.004, yh - 0.045), ba = float2(0.0, 0.045);
            float hs = saturate(dot(pa, ba) / dot(ba, ba));
            float2 dd = pa - ba * hs;
            sum += float3(1.0, 0.72, 0.36) * (exp(-dot(dd, dd) / (w * w * 0.6)) * hs * hs * 0.55 * (1.0 - rise * 0.6) * lvl);
            continue;
        }
        if (s > life) continue;
        float ring = kind.y;
        float drag = lerp(3.0, 1.9, kind.x);
        float sagK = lerp(0.006, 0.016, kind.x);
        float trail = lerp(lerp(lerp(0.50, 0.30, kind.z), 1.15, kind.x), 0.16, ring);
        float s0 = max(s - trail, 0.0);
        float R = rMax * (1.0 - exp(-s * drag)), R0 = rMax * (1.0 - exp(-s0 * drag));
        float sag = sagK * s * s, sag0 = sagK * s0 * s0;
        float env = pow(saturate(1.0 - s / life), 1.2);
        float3 cc = lerp(c1, c2, kind.z * smoothstep(life * 0.35, life * 0.60, s));
        cc = lerp(cc, float3(1.0, 1.0, 1.0), 0.40 * exp(-s * 2.5));
        float2 qc = q + float2(0.0, sag);
        float qr2 = dot(qc, qc);
        // the flash of the burst, and its smoke lit from inside
        sum += lerp(cc, float3(1.0, 1.0, 1.0), 0.6) * (exp(-dot(q, q) / (rMax * rMax * 0.10)) * exp(-s * 6.0) * 1.3 * lvl);
        sum += cc * (exp(-qr2 / (R * R * 0.9 + 1e-5)) * env * (fullDetail ? 0.07 : 0.42) * lvl);
        if (!fullDetail) continue;
        float lim = R * 1.16 + 0.03;
        if (qr2 > lim * lim) continue;
        float3 inC = lerp(c2, float3(1.0, 1.0, 1.0), 0.30);
        float3 acc = 0;
        const int N = 64;
        for (int i = 0; i < N; i++)
        {
            float fi = i + 0.5;
            float hi = frac(sin(fi * 12.9898 + seed * 78.233) * 43758.5453);
            float z = 1.0 - 2.0 * fi / N;
            float ph = fi * 2.399963 + seed;
            float2 d2 = float2(cos(ph), sin(ph)) * sqrt(saturate(1.0 - z * z));
            // (a ball has a smaller ball of another colour inside it)
            bool inner = (i % 3) == 2 && ring < 0.5 && kind.x < 0.5;
            float sp = inner ? 0.52 : 0.90 + 0.20 * hi;
            if (ring > 0.5) { float pr = fi * (6.2831853 / N) + seed; d2 = float2(cos(pr), sin(pr) * 0.40); d2 = float2(d2.x * 0.92 - d2.y * 0.39, d2.x * 0.39 + d2.y * 0.92); sp = 1.0; }
            float2 p1 = d2 * (R * sp) - float2(0.0, sag);
            float2 p0 = d2 * (R0 * sp) - float2(0.0, sag0);
            float2 pa = q - p0, ba = p1 - p0;
            float hs = saturate(dot(pa, ba) / max(dot(ba, ba), 1e-9));
            float2 dd = pa - ba * hs;
            float2 dh = q - p1;
            float core = exp(-dot(dd, dd) / (w * w)) * hs * hs * 0.85 + exp(-dot(dh, dh) / (w * w * 2.4)) * 1.3;
            // as they die they glitter
            float tw = s > life * 0.45 ? 0.50 + 0.50 * sin(t * 31.0 + fi * 5.7) : 1.0;
            acc += (inner ? inC : cc) * (core * tw * (0.55 + 0.55 * hi));
        }
        sum += acc * (env * 1.5 * lvl);
    }
    return sum * amt;
}

float3 AGY_EvaluateSky(float3 dir, float2 pixel, bool fullDetail)
{
    float t = _AGY_AmbCol.w;
    float3 col = AGY_SkyGradient(dir);
    float comp = AGY_Comp();
    float above = smoothstep(-0.02, 0.03, dir.y);
    float3 body = 0;

    if (fullDetail)
    {
        float mwMask = 0.0;
        float clearSky = 1.0 - _AGY_SkyZenith.w * 0.92;
        float4 world = AGY_OtherWorld(dir, t);
        float open = 1.0 - world.a;                                  // what the giant and its moon do not cover
        col += AGY_NightColours(dir) * (clearSky * above);
        if (_AGY_SkyHorizon.w > 0.005)
            col += (AGY_MilkyWay(dir, mwMask) + AGY_FarGalaxy(dir)) * (clearSky * above * (1.0 - world.a * 0.35));
        mwMask *= open;

        if (_AGY_SkyMid.w > 0.005)
        {
            body = AGY_CelestialBody(dir);
            float starFade = smoothstep(0.06, 0.28, dir.y) * saturate(1.0 - AGY_Luma(col + body) * 2.0);
            // (only where they can show: the weight is 0 at and under the horizon and behind the giant)
            float starW = _AGY_SkyMid.w * clearSky * starFade * open;
            [branch] if (starW > 0.0)
                col += AGY_StarField(dir, t, mwMask) * starW;

            float meteorW = clearSky * smoothstep(0.10, 0.30, dir.y) * saturate(1.0 - _AGY_SkyZenith.w * 2.0);
            [branch] if (_AGY_CelestialDir.w > 0.5 && meteorW > 0.0)
                col += AGY_Meteors(dir, t) * meteorW;
        }

        col += world.rgb;
        col += AGY_Aurora(dir, pixel, t) * (clearSky * above);
        if (_AGY_SkyMid.w <= 0.005) body = AGY_CelestialBody(dir);
        col += body;
        col *= comp;

        float4 cirrus = AGY_CirrusLayer(dir, t);
        cirrus.rgb = AGY_SkyTone(cirrus.rgb * comp);
        col = col * (1.0 - cirrus.a) + cirrus.rgb;
    }
    else
    {
        // (the sea and wet ground mirror the giant too)
        col += AGY_OtherWorld(dir, t).rgb;
        col *= comp;
    }

    float4 clouds = AGY_VolumetricClouds(dir, t, pixel, fullDetail);
    // Clouds roll off below the game's bloom threshold.
    float ca = max(clouds.a, 1e-4);
    clouds.rgb = AGY_SkyTone(clouds.rgb / ca * comp) * ca;
    col = col * (1.0 - clouds.a) + clouds.rgb;
    // The sun and the moon are far brighter than the sky: a veil of cloud that hides the sky behind it only dims them.
    // Through the thin edge of a cloud the disc is still there; behind its body it is gone.
    float through = max(1.0 - clouds.a, 0.0);
    col += body * (comp * (pow(through, 0.30) - through));
    // The show throws its light on the clouds.
    col += clouds.rgb * AGY_FireworksFlash(t) * 0.55;

    // (the shells burst below the clouds, in front of everything, and are not toned down: they are meant to glare)
    return AGY_ToneTo(max(col, 0.0), lerp(1.12, 1.50, _AGY_CelestialDir.w)) + AGY_Fireworks(dir, t, fullDetail);
}

// =========================================================================
// ATMOSPHERIC DEPTH FOG + LOW SEA MIST (Outdoor Aerial Perspective)
// =========================================================================
float4 AGY_AtmosphereFog(float3 ro, float3 rd, float dist)
{
    if (_AGY_RuntimeFlags.x < 0.5) return 0;

    float startD = _AGY_FogParams.y;
    float dEff = max(dist - startD, 0.0);
    float falloff = max(_AGY_FogParams.z, 1e-4);

    float od = 0.0;
    if (_AGY_FogParams.x > 0.0001 && dEff > 0.0)
    {
        float h0 = max(ro.y + rd.y * startD, -0.5);
        float k = rd.y * falloff;
        float integral = abs(k) > 1e-4 ? (1.0 - exp(-clamp(k * dEff, -24.0, 24.0))) / k : dEff;
        od += _AGY_FogParams.x * exp(-clamp(h0 * falloff, -4.0, 20.0)) * max(integral, 0.0) * smoothstep(0.0, 5.5, dEff);
    }

    if (_AGY_MistParams.x > 0.0001 && dist > 7.5)
    {
        float dMist = max(dist - 7.5, 0.0);
        float hm = (ro.y + rd.y * 7.5) - _AGY_MistParams.y;
        float km = rd.y * 0.50;
        float intM = abs(km) > 1e-4 ? (1.0 - exp(-clamp(km * dMist, -24.0, 24.0))) / km : dMist;
        float mistOD = _AGY_MistParams.x * exp(-clamp(max(hm, -0.4) * 0.50, -2.0, 18.0)) * max(intM, 0.0);
        od += mistOD * smoothstep(0.0, 9.0, dMist);
    }

    // Mist is not an even sheet: slow banks of it drift with the wind.
    {
        float3 pe = ro + rd * min(dist, 70.0);
        float2 mq = (pe.xz - AGY_WindDir() * (0.50 * _AGY_AmbCol.w)) * 0.018;
        float bank = AGY_Noise(mq).r * 0.65 + AGY_Noise(mq * 2.3 + 0.37).g * 0.35;
        od *= lerp(0.62, 1.38, smoothstep(0.25, 0.75, bank));
    }
    float amount = min(1.0 - exp(-max(od, 0.0)), _AGY_FogParams.w);
    // The sun or moon shows through the haze as a clear disc.
    amount *= 1.0 - 0.80 * smoothstep(0.99950, 0.99985, dot(rd, normalize(_AGY_CelestialDir.xyz))) * saturate(1.0 - _AGY_SkyZenith.w * 1.35);
    if (amount <= 0.0005) return 0;

    float hl = max(length(rd.xz), 0.05);
    float3 hdir = normalize(float3(rd.x / hl, 0.035 + 0.11 * saturate(rd.y), rd.z / hl));
    float3 fogCol = AGY_SkyGradient(hdir) * (0.96 * AGY_Comp()) * lerp(1.0, 0.46, saturate(_AGY_SkyZenith.w));
    float3 L = normalize(_AGY_CelestialDir.xyz);
    float fwd = pow(saturate(dot(rd, L)), 4.0) * _AGY_MistParams.z * (1.0 - _AGY_SkyZenith.w * 0.72);
    fogCol += _AGY_CelestialCol.rgb * (fwd * 0.22 * AGY_Comp());
    {
        // Fog is haze, not a light source: it stays under the bloom threshold.
        float fm = max(fogCol.r, max(fogCol.g, fogCol.b));
        float cap = (_AGY_Guard.w > 0.01 ? _AGY_Guard.w : 0.6) * 0.92;
        if (fm > cap) fogCol *= cap / fm;
    }

    return float4(fogCol, amount);
}

// ---- Warm Lamp Flicker, Air Halo & Soft Multi-Light Bounce ----
float AGY_Flicker(float phase, float t)
{
    if (phase <= 0.0) return 1.0; // steady LED / ceiling light / screen
    return 0.96 + 0.04 * sin(t * 2.5 + phase) * cos(t * 1.7 + phase * 1.6);
}

float AGY_SpotCone(int idx, float3 lightToSurfDir, float r2)
{
    float outerCos = _AGY_GlowDir[idx].w;
    // Values <= -1.5 encode a light already handled by an active Unity Light (omnidirectional or spot)
    if (outerCos <= -1.5) outerCos += 2.0;
    if (outerCos <= -0.5) return 1.0;
    float cosA = dot(lightToSurfDir, _AGY_GlowDir[idx].xyz);
    float innerCos = lerp(outerCos, 1.0, 0.60);
    float cone = smoothstep(outerCos - 0.34, innerCos, cosA);
    cone *= cone;
    // Soft spill right next to fixture housing so ceiling/fixture rim catches gentle light
    return cone;
}

float3 AGY_GlowInAir(float3 ro, float3 rd, float sceneDist)
{
    int count = (int)_AGY_GlowParams.x;
    if (count <= 0 || _AGY_GlowParams.z <= 0.001) return 0;
    float t = _AGY_AmbCol.w;
    float3 sum = 0;
    // Only the lamps whose glow can reach this part of the screen (lists built per frame for 16x9 screen tiles).
    int nL = count, off = 0;
    bool tiled = _AGY_HaloFwd.w > 0.5;
    if (tiled)
    {
        float2 tn = float2(dot(rd, _AGY_HaloRight.xyz) * _AGY_HaloRight.w, dot(rd, _AGY_HaloUp.xyz) * _AGY_HaloUp.w) / max(dot(rd, _AGY_HaloFwd.xyz), 1e-4);
        int2 tg = clamp((int2)floor((tn * 0.5 + 0.5) * float2(16.0, 9.0)), int2(0, 0), int2(15, 8));
        float2 oc = _AGY_HaloTile[tg.y * 16 + tg.x].xy;
        off = (int)(oc.x + 0.5);
        nL = (int)(oc.y + 0.5);
    }
    for (int q = 0; q < nL; q++)
    {
        int i = q;
        if (tiled) { int k = off + q; i = (int)(_AGY_HaloIdx[k >> 2][k & 3] + 0.5); }
        float3 lp = _AGY_GlowPos[i].xyz;
        float range = _AGY_GlowPos[i].w;
        float3 toL = lp - ro;
        float tl = dot(toL, rd);
        if (tl < 0.05) continue;
        float tc = clamp(tl, 0.0, sceneDist);
        float3 q = ro + rd * tc - lp;
        float d2 = dot(q, q);
        float maxR2 = range * range * 0.055;
        if (d2 > maxR2) continue;

        float3 side = ro + rd * tl - lp;
        float hh = max(length(side), 0.10);
        float aNear = atan(tl / hh);
        float vis = saturate((atan((sceneDist + 0.22 - tl) / hh) + aNear) / max(1.5707963 + aNear, 1e-3));

        float w = 1.0 - d2 / maxR2;
        w *= w;
        // The glow is light in the air: none of it is painted on the ceiling or wall the lamp is fixed to.
        w *= smoothstep(0.06, 0.95, sceneDist - tl);
        float core = 0.014 / (d2 + 0.014);
        float aura = 0.09 / (d2 + 0.09);
        float flick = AGY_Flicker(_AGY_GlowCol[i].w, t);
        sum += _AGY_GlowCol[i].rgb * ((core * core * 0.32 + aura * 0.05) * w * vis * flick);
    }
    float3 halo = sum * _AGY_GlowParams.z;
    // Softly compress overlapping bulb halos so dense rooms never trigger bloom whiteout
    return halo / (1.0 + halo * 2.40);
}

void AGY_SoftLampLighting(float3 p, float3 n, float3 V, float2 pixel, out float3 diffOut, out float3 specOut, out float maskOut)
{
    diffOut = 0;
    specOut = 0;
    maskOut = 0;
    int count = (int)_AGY_GlowParams.x;
    if (count <= 0 || _AGY_GlowParams.y <= 0.001) return;
    float t = _AGY_AmbCol.w;

    // Pure 3D world-space per-pixel multi-light evaluation (100% view-independent: ZERO camera-angle flicker!)
    // Lights already driven by a real Unity Forward Light encode _AGY_GlowDir[i].w <= -1.5 so they do NOT double-light diffuse!
    for (int i = 0; i < count; i++)
    {
        float3 lp = _AGY_GlowPos[i].xyz;
        float range = _AGY_GlowPos[i].w;
        float3 d = lp - p;
        float r2 = dot(d, d);
        float invR2Max = rcp(max(range * range, 0.25));
        float x = r2 * invR2Max;
        if (x >= 1.0) continue;

        float invR = rsqrt(r2 + 0.04);
        float3 lDir = d * invR;
        float cone = 1.0;
        float outerCos = _AGY_GlowAux[i].w;
        if (outerCos > -0.5)
        {
            float cosA = dot(-lDir, _AGY_GlowDir[i].xyz);
            cone = smoothstep(outerCos - 0.14, lerp(outerCos, 1.0, 0.40), cosA);
            // a faint glow on the ceiling right around the fitting
            cone = max(cone, 0.20 * saturate(1.0 - r2 * 0.55));
            if (cone <= 0.003) continue;
        }

        float rawNdl = dot(n, lDir);
        float ndl = saturate((rawNdl + 0.25) / 1.25);
        ndl *= ndl * 0.35 + 0.65;

        float fall = 1.0 - x;
        fall *= fall;
        float att = fall / (1.0 + r2 * 0.42);
        float k = att * ndl * cone;

        // Every lamp contributes to night contrast mask (keeps areas near ANY lamp warmly bright)
        maskOut += k;

        // Skip adding extra diffuse bounce for lamps ALREADY lit by a Real Unity Light (prevents double-lighting & avatar bleed!)
        bool hasRealLight = _AGY_GlowDir[i].w <= -1.5;
        if (hasRealLight) continue;

        float3 lc = _AGY_GlowCol[i].rgb * AGY_Flicker(_AGY_GlowCol[i].w, t);
        diffOut += lc * k;

        if (rawNdl > 0.0)
        {
            float3 H = normalize(lDir + V);
            float nh = saturate(dot(n, H));
            float sp = pow(nh, 22.0) * saturate(rawNdl) * att * cone;
            specOut += lc * (sp * 0.10);
        }
    }
    diffOut *= _AGY_GlowParams.y;
    specOut *= _AGY_GlowParams.y;
}

#endif


// ============================================================================================================
// Cover map: height of the highest surface above each spot of the room (top-down capture).
float AGY_CoverHeight(float2 xz)
{
    float2 uv = (xz - _AGY_CoverP0.xy) * _AGY_CoverP0.z + 0.5;
    if (uv.x < 0.002 || uv.y < 0.002 || uv.x > 0.998 || uv.y > 0.998) return -1000.0;
    float raw = _AGY_CoverTex.SampleLevel(sampler_PointClamp, uv, 0).r;
    return _AGY_CoverP1.x - (1.0 - raw) * _AGY_CoverP1.y;
}

// Share of the neighbourhood (at one blur level) that has nothing above the given depth.
float AGY_CoverOpen(float2 uv, float lod, float dRecv)
{
    float2 m = _AGY_CoverMom.SampleLevel(sampler_TrilinearClamp, uv, lod).rg;
    float diff = dRecv - m.x;
    if (diff <= 0.0) return 1.0;
    float var = max(m.y - m.x * m.x, 0.0015);
    float pOpen = var / (var + diff * diff);
    return saturate((pOpen - 0.10) / 0.90);
}

// 1 = open to the sky, 0 = deep under a roof / canopy. Soft: sky light still comes in sideways near an edge.
float AGY_SkyVis(float3 p, float3 n)
{
    if (_AGY_CoverP0.w < 1.5) return 1.0;
    // (The surface direction here is one per polygon. Only a real underside - a ceiling - may count as "facing down":
    //  with a low threshold the lower polygons of every round thing went grey and dark, each one on its own.)
    float down = smoothstep(0.60, 0.88, -n.y);
    float2 xz = p.xz + n.xz * 0.10;
    float2 uv = (xz - _AGY_CoverP0.xy) * _AGY_CoverP0.z + 0.5;
    float edge = min(min(uv.x, uv.y), min(1.0 - uv.x, 1.0 - uv.y));
    if (edge <= 0.0) return 1.0;
    // A surface facing down (a ceiling) is covered by its own slab; one facing up is tested just above itself.
    float y = p.y + lerp(0.12, -0.45, down);
    float dRecv = _AGY_CoverP1.x - y;
    float vNear = AGY_CoverOpen(uv, 1.4, dRecv);
    float vFar = AGY_CoverOpen(uv, 3.4, dRecv);
    float vis = smoothstep(0.04, 0.90, vNear * 0.60 + vFar * 0.40);
    // Nothing that faces down sees the sky.
    vis *= 1.0 - down;
    return lerp(1.0, vis, saturate(edge * 30.0));
}

// Point test for things in the air (rain, shafts): is there anything above this position?
float AGY_OpenAbove(float3 pos)
{
    if (_AGY_CoverP0.w < 0.5) return 1.0;
    // A little wider than the point itself: slats, vines and roof edges shelter what is under them.
    float h = AGY_CoverHeight(pos.xz);
    h = max(h, max(AGY_CoverHeight(pos.xz + float2(0.55, 0.0)), AGY_CoverHeight(pos.xz - float2(0.55, 0.0))));
    h = max(h, max(AGY_CoverHeight(pos.xz + float2(0.0, 0.55)), AGY_CoverHeight(pos.xz - float2(0.0, 0.55))));
    return 1.0 - smoothstep(0.05, 0.45, h - pos.y);
}

// The lamps whose reach covers a spot (from the lamp grid): how many, and where their list starts (-1 = no grid, all lamps).
void AGY_LampCell(float3 p, out int off, out int nL)
{
    nL = (int)_AGY_GlowParams.x; off = -1;
    if (_AGY_LampGridP.w > 0.5)
    {
        off = 0;
        float2 g = (p.xz - _AGY_LampGridP.xy) * _AGY_LampGridP.z;
        if (g.x < 0.0 || g.y < 0.0 || g.x >= 32.0 || g.y >= 32.0) { nL = 0; return; }
        float2 oc = _AGY_LampGrid.Load(int3((int)g.x, (int)g.y, 0)).rg;
        off = (int)(oc.x + 0.5);
        nL = (int)(oc.y + 0.5);
    }
}
// The lamps whose sea reflection can reach this point: every lamp whose reach (in xz) touches the point's cell, in
// lamp order. Any other lamp is out of reach here, so leaving it out changes nothing.
void AGY_WLampCell(float3 p, int count, out int off, out int nL)
{
    nL = count; off = -1;
    if (_AGY_WLampGridP.w > 0.5)
    {
        off = 0;
        float2 g = (p.xz - _AGY_WLampGridP.xy) * _AGY_WLampGridP.z;
        if (g.x < 0.0 || g.y < 0.0 || g.x >= 32.0 || g.y >= 32.0) { nL = 0; return; }
        float2 oc = _AGY_WLampGrid.Load(int3((int)g.x, (int)g.y, 0)).rg;
        off = (int)(oc.x + 0.5);
        nL = (int)(oc.y + 0.5);
    }
}
int AGY_WLampAt(int off, int q)
{
    if (off < 0) return q;
    int a = off + q;
    return (int)(_AGY_WLampList.Load(int3(a & 255, a >> 8, 0)).r + 0.5);
}
int AGY_LampAt(int off, int q)
{
    if (off < 0) return q;
    int a = off + q;
    return (int)(_AGY_LampList.Load(int3(a & 127, a >> 7, 0)).r + 0.5);
}

// ============================================================================================================
// Lamp light. Every lamp lights every surface in its reach, per pixel: no per-object light limit.
// E is the irradiance arriving at the surface; domE/domDir/domDist describe the lamp that contributes most
// (used for its contact shadow).
// Colour of a lamp whose centre is right here (its own shade, glass or bulb), set by AGY_LampLight.
static float3 g_AGY_LampBody = float3(0.0, 0.0, 0.0);

void AGY_LampLight(float3 p, float3 n, float pre, out float3 E, out float3 domE, out float3 domDir, out float domDist)
{
    g_AGY_LampBody = float3(0.0, 0.0, 0.0);
    E = 0; domE = 0; domDir = float3(0, 1, 0); domDist = 0;
    int count = (int)_AGY_GlowParams.x;
    float gain = _AGY_GlowParams.y;
    if (count <= 0 || gain <= 0.001) return;
    float t = _AGY_AmbCol.w;
    float best = 0.0, sum3 = 0.0;
    float3 csum = float3(0.0, 0.0, 0.0);
    // Only the lamps that can reach this spot (from the lamp grid).
    int nL = count, off = 0;
    bool useGrid = _AGY_LampGridP.w > 0.5;
    if (useGrid)
    {
        float2 g = (p.xz - _AGY_LampGridP.xy) * _AGY_LampGridP.z;
        if (g.x < 0.0 || g.y < 0.0 || g.x >= 32.0 || g.y >= 32.0) return;
        float2 oc = _AGY_LampGrid.Load(int3((int)g.x, (int)g.y, 0)).rg;
        off = (int)(oc.x + 0.5);
        nL = (int)(oc.y + 0.5);
    }
    for (int q = 0; q < nL; q++)
    {
        int i = q;
        if (useGrid) { int a = off + q; i = (int)(_AGY_LampList.Load(int3(a & 127, a >> 7, 0)).r + 0.5); }
        float inten = _AGY_GlowAux[i].x;
        if (inten <= 0.001) continue;
        float3 d = _AGY_GlowPos[i].xyz - p;
        float r2 = dot(d, d);
        float range = _AGY_GlowPos[i].w;
        float x = r2 / max(range * range, 0.25);
        if (x >= 1.0) continue;
        float s = _AGY_GlowAux[i].y;
        float s2 = s * s;
        float win = 1.0 - x; win *= win;
        float att = win * s2 / (r2 + s2) * inten;
        // (the ground or the table a lamp stands on is not the lamp: painted in the lamp's colour it was a flat disc
        //  with a hard rim round every lantern on the sand)
        if (r2 < 0.25 && !(n.y > 0.55 && d.y > 0.10)) { float bg = 1.0 - r2 / 0.25; bg = bg * bg * (3.0 - 2.0 * bg); g_AGY_LampBody += _AGY_GlowLit[i].rgb * (bg * saturate(inten * 4.0)); }
        // (nothing below can make more than 2.5 x att of it: too little to count, so skip the rest)
        if (att * 2.5 <= 0.0004) continue;
        float3 lDir = d * rsqrt(r2 + 0.01);
        float cone = AGY_SpotCone(i, -lDir, r2);
        // (no early-out on the cone: the bounced part below does not depend on it)
        // Wrapped diffuse: lamp light is soft, and it must not depend on fine normal detail.
        // Close to a lamp the surface it is mounted on is not lit by it (no bright disc round a ceiling light).
        // Lamp light depends on distance only, never on which way a polygon faces: the scene's normals are per polygon,
        // and any facing term draws every polygon of a round or low-poly thing as its own patch.
        float ndl = 0.72;
        float k = att * ndl * cone;
        // A lamp set high throws most of its light straight down: a pool under it, less to the sides.
        if (d.y > 0.6) k *= lerp(1.0, lerp(0.70, 1.45, smoothstep(0.84, 0.995, d.y * rsqrt(r2 + 1e-4))), smoothstep(0.6, 1.0, d.y));
        // A downlight or spot is one of many in a ceiling: each gives a pool, not the room's whole light.
        if (_AGY_GlowAux[i].w >= -0.5) k *= 0.55;
        // Light that has bounced once off the room: no direction, wide and weak. It is what warms ceilings and
        // the sides of things that do not face a lamp.
        float ceilK = smoothstep(0.70, 0.90, -n.y);     // a ceiling, not the lower polygons of a piece of furniture
        k += win * inten * s2 / (r2 + s2 + 2.0) * 0.02 * (1.0 + 0.75 * ceilK);
        // A soft glow on the ceiling round each fixture, so a lit ceiling does not read as one dead flat sheet.
        k += win * ceilK * 0.035 / (r2 + 0.25);
        if (k <= 0.0004) continue;
        // White lamps give warm light (how warm depends on the kind of lamp); coloured lamps keep their colour and
        // count as accents, not room lighting. That colour is the same for every pixel, so the mod works it out once.
        float4 lit = _AGY_GlowLit[i];
        k *= lit.w;
        k *= AGY_Flicker(_AGY_GlowCol[i].w, t);
        // Lamps are not simply summed: where pools overlap the strongest one sets the level and the others add a little.
        // (Summed, a room with many lamps ends as one even level with no pool left in it.)
        float k3 = k * k * k;
        sum3 += k3; csum += lit.rgb * k3;
        if (k > best) { best = k; domDir = lDir; domDist = sqrt(r2); }
    }
    g_AGY_LampBody *= saturate(gain * pre * 1.5);
    if (sum3 <= 0.0) return;
    // (pre: the level of the place)
    E = csum / sum3 * (pow(sum3, 1.0 / 3.0) * gain * pre);
    // What would be missing if the strongest lamp were blocked: the part its shadow takes away.
    domE = E * (1.0 - pow(saturate(1.0 - best * best * best / sum3), 1.0 / 3.0));
}

// ============================================================================================================
// Rain streaks in the air between the eye and whatever is seen (shared by the atmosphere pass and the sea, which is
// drawn after that pass and would otherwise cover the rain in front of it).
float3 WorldRainStreaks(float3 ro, float3 rd, float sceneDist, float t)
{
#if !defined(AGY_WX)
    return 0; // no rain, snow, wet ground or fireworks: compiled out (the code below returns this too)
#endif
    if (_AGY_RuntimeFlags.x < 0.5) return 0;
    float rain = saturate(_AGY_AOTint.w * _AGY_RuntimeTune.y);
    if (rain <= 0.05) return 0;

    float horizLen = length(rd.xz);
    if (horizLen < 0.05) return 0;
    float az = atan2(rd.x, rd.z);

    const float radii[6]    = { 1.3,   2.5,   4.3,   6.9,  10.8,  16.2  };
    const float colWidth[6] = { 0.095, 0.125, 0.165, 0.22,  0.30,  0.42  };
    const float cellH[6]    = { 0.80,  0.94,  1.12,  1.34,  1.62,  2.00  };
    const float speeds[6]   = { 11.4,  10.6,  9.9,   9.2,   8.6,   8.0   };
    const float dropRad[6]  = { 0.0014, 0.0017, 0.0021, 0.0027, 0.0034, 0.0044 };
    const float layerW[6]   = { 0.26,  0.56,  0.90,  0.90,  0.74,  0.56  };

    float pxRad = 0.93 / max(_ScaledScreenParams.y, 360.0);
    float3 sum = 0;
    float windSlope = 0.125;

    for (int layer = 0; layer < 6; layer++)
    {
        float rCyl = radii[layer];
        float dHit = rCyl / horizLen;
        if (sceneDist < dHit) continue;

        float3 pos = ro + rd * dHit;
        float groundFade = smoothstep(-0.15, 0.35, pos.y - _AGY_MistParams.y);
        if (groundFade <= 0.001) continue;
        float depthFade = saturate((sceneDist - dHit) / (0.65 + rCyl * 0.07));

        float arcM = az * rCyl + pos.y * windSlope + sin(pos.y * 0.42 + t * 0.8 + layer) * 0.025;
        float fallM = pos.y + t * speeds[layer];

        float cw = colWidth[layer];
        float ch = cellH[layer];
        float2 uvGrid = float2(arcM / cw + layer * 17.3, fallM / ch + layer * 9.7);
        float colId = floor(uvGrid.x);

        float colRand = AGY_Hash12(float2(colId, layer * 41.3 + 5.1));
        uvGrid.y += colRand * 29.7;

        float2 cell = floor(uvGrid);
        float2 f = frac(uvGrid);
        float h = AGY_Hash12(cell + float2(layer * 67.1, layer * 23.9));

        float gust = 0.45 + 0.55 * AGY_Noise(float2(az * 1.6 + t * 0.06, layer * 0.19)).r;
        float threshold = lerp(0.76, 0.50, gust);
        if (h < threshold) continue;

        float cx = 0.15 + 0.70 * frac(h * 31.7);
        float dxMeters = abs(f.x - cx) * cw;

        float pxMeters = dHit * pxRad;
        float effHalfW = max(dropRad[layer], pxMeters * 1.18);
        float energyAA = saturate(dropRad[layer] / effHalfW);
        float horizProf = smoothstep(effHalfW, 0.0, dxMeters);
        horizProf *= horizProf;
        if (horizProf <= 0.001) continue;

        float sStart = 0.08 + 0.28 * frac(h * 73.1);
        float sLen   = (0.26 + 0.32 * frac(h * 137.3)) * lerp(0.45, 1.0, saturate((rCyl - 1.3) / 5.6));
        float sEnd   = min(sStart + sLen, 0.94);
        float vLocal = (f.y - sStart) / max(sEnd - sStart, 0.1);
        if (vLocal <= 0.0 || vLocal >= 1.0) continue;
        float vertProf = smoothstep(0.0, 0.18, vLocal) * smoothstep(1.0, 0.14, vLocal);
        vertProf *= 0.70 + 0.45 * exp(-vLocal * 4.2);

        float dropAlpha = 0.55 + 0.45 * frac(h * 193.7);
        float streak = horizProf * vertProf * energyAA * dropAlpha;
        if (streak <= 0.0005) continue;
        // (looked up last: only the few pixels that are on a streak need to know whether it is under a roof)
        float openAir = AGY_OpenAbove(pos);
        if (openAir <= 0.02) continue;

        float horBright = smoothstep(0.48, -0.05, rd.y) * smoothstep(-0.50, 0.04, rd.y);
        float3 dropCol = float3(0.36, 0.46, 0.68) * (0.20 + 0.24 * horBright);
        // By day the streaks are only a little lighter than the sky behind them.
        if (_AGY_CelestialDir.w < 0.5) dropCol = (0.62 + 0.38 * horBright).xxx; else dropCol *= 1.25;

        int lOff, count;
        AGY_LampCell(pos, lOff, count);
        for (int lq = 0; lq < count; lq++)
        {
            int li = AGY_LampAt(lOff, lq);
            float3 dl = _AGY_GlowPos[li].xyz - pos;
            float d2 = dot(dl, dl);
            float lr = _AGY_GlowPos[li].w * 0.62;
            if (d2 < lr * lr)
            {
                float w = 1.0 - d2 / (lr * lr);
                w = w * w * w;
                { float3 gc = _AGY_GlowCol[li].rgb; dropCol += gc / max(max(gc.r, max(gc.g, gc.b)), 1e-3) * (w * 0.10); }
            }
        }

        sum += dropCol * (streak * layerW[layer] * rain * groundFade * depthFade * openAir);
    }

    float squallA = AGY_Noise(float2(az * 1.15 + rd.y * 0.35 + t * 0.03, rd.y * 1.4 + t * 0.12)).b;
    float squallB = AGY_Noise(float2(az * 2.30 - rd.y * 0.55 - t * 0.02, rd.y * 2.2 + t * 0.18)).r;
    float squall = smoothstep(0.32, 0.84, squallA * 0.62 + squallB * 0.38);
    float squallFade = smoothstep(14.0, 48.0, sceneDist) * smoothstep(0.38, 0.04, rd.y) * smoothstep(-0.14, 0.08, rd.y);
    sum += float3(0.055, 0.072, 0.115) * (squall * squallFade * rain * 0.24);

    return sum;
}

// Falling snow: flakes in eight shells round the camera, each a soft dot that drifts on the wind and sways as it falls.
// Under a roof there is none. rgb: the flakes' light (already times what they cover), a: how much they cover.
float4 WorldSnow(float3 ro, float3 rd, float sceneDist, float t)
{
#if !defined(AGY_WX)
    return 0; // no rain, snow, wet ground or fireworks: compiled out (the code below returns this too)
#endif
    float snow = saturate(AGY_Wx().x);
    if (snow <= 0.02 || _AGY_RuntimeFlags.x < 0.5) return 0;
    float horizLen = length(rd.xz);
    if (horizLen < 0.08) return 0;
    float az = atan2(rd.x, rd.z);

    const float radii[8]  = { 0.9,    1.5,    2.4,    3.8,    5.8,   8.8,   13.0,  19.0  };
    const float cellS[8]  = { 0.22,   0.26,   0.32,   0.40,   0.52,  0.68,  0.90,  1.20  };
    const float flakeR[8] = { 0.0075, 0.0085, 0.0100, 0.0120, 0.015, 0.019, 0.024, 0.031 };
    const float speeds[8] = { 1.05,   0.95,   1.10,   0.90,   1.00,  0.92,  1.06,  0.96  };

    float pxRad = 0.93 / max(_ScaledScreenParams.y, 360.0);
    float night = _AGY_CelestialDir.w;
    float top = AGY_TopLevel();
    // (by day a flake is as light as anything in the picture; at night it is a pale grain the moon and the lamps pick out)
    float3 base = lerp(float3(0.98, 0.99, 1.0) * 1.04, float3(0.80, 0.84, 1.0) * 0.66, night) * top;
    float3 sum = 0; float cover = 0;
    for (int layer = 0; layer < 8; layer++)
    {
        float rCyl = radii[layer];
        float dHit = rCyl / horizLen;
        if (sceneDist < dHit) break;
        float3 pos = ro + rd * dHit;
        if (pos.y < _AGY_MistParams.y - 0.05) continue;
        float cs = cellS[layer];
        float2 g = float2(az * rCyl + t * 0.35 + pos.y * 0.30, pos.y + t * speeds[layer]) / cs + float2(layer * 17.3, layer * 9.7);
        float2 cell = floor(g);
        float2 f = frac(g);
        float h = AGY_Hash12(cell + float2(layer * 67.1, layer * 23.9));
        if (h < lerp(0.92, 0.34, snow)) continue;
        float h2 = frac(h * 31.7), h3 = frac(h * 73.1);
        float2 c = float2(0.26 + 0.48 * h2 + 0.15 * sin(t * (0.7 + 1.1 * h3) + h * 40.0), 0.25 + 0.50 * h3);
        float2 dm = (f - c) * cs;
        float d2 = dot(dm, dm);
        float fr = flakeR[layer] * (0.70 + 0.60 * h2);
        float eff = max(fr, dHit * pxRad * 1.1);
        if (d2 > eff * eff * 2.6) continue;
        float a = exp(-d2 / (eff * eff) * 2.2) * saturate(fr * fr / (eff * eff) * 1.6 + 0.14);
        a *= saturate((sceneDist - dHit) / (0.25 + rCyl * 0.05)) * (0.70 + 0.30 * h3);
        float openAir = AGY_OpenAbove(pos);
        if (openAir <= 0.02) continue;
        a *= openAir;
        float3 fc = base;
        // near a lamp the flakes catch its light
        int lOff, count;
        AGY_LampCell(pos, lOff, count);
        for (int lq = 0; lq < count; lq++)
        {
            int li = AGY_LampAt(lOff, lq);
            float3 dl = _AGY_GlowPos[li].xyz - pos;
            float dl2 = dot(dl, dl);
            float lr = _AGY_GlowPos[li].w * 0.70;
            if (dl2 < lr * lr)
            {
                float wl = 1.0 - dl2 / (lr * lr);
                float3 gc = _AGY_GlowCol[li].rgb;
                fc += gc / max(max(gc.r, max(gc.g, gc.b)), 1e-3) * (wl * wl * wl * 0.55 * top);
            }
        }
        sum += fc * (a * (1.0 - cover));
        cover += a * (1.0 - cover);
    }
    return float4(sum, cover);
}

// By day a streak is a fixed step darker than something bright behind it and lighter than something dark; at dusk and
// at night it is a light line. Sky, land and sea go by the same hour, so the rain does not change at the horizon.
float3 AGY_RainOver(float3 col, float3 rs, bool isSky)
{
#if !defined(AGY_WX)
    return col; // no rain, snow, wet ground or fireworks: compiled out (the code below returns this too)
#endif
    if (_AGY_CelestialDir.w > 0.5) return col + rs;
    float dayK = smoothstep(0.20, 0.34, _AGY_CelestialDir.y);
    float brightBg = isSky ? dayK : dayK * smoothstep(0.16, 0.30, AGY_Luma(col));
    col += rs * (col * 1.6 + 0.03) * (1.0 - brightBg);
    col *= 1.0 - min(rs.g * 12.0, 0.17) * brightBg;
    return col;
}

// ---- Light shafts in the air (sun or moon light cut by leaves, roofs and posts). Used by the atmosphere pass, and by the
// sea where it dissolves into the sky at the horizon: both must add the same light, or a line shows between them.
float3 VolumetricLightShafts(float3 ro, float3 rd, float maxDist, float2 pixel, bool isSky)
{
    float str = _AGY_AtmoParams.z * _AGY_RuntimeTune.w;
    if (str <= 0.001 || _AGY_RuntimeFlags.y < 0.5) return 0;
    // Sky seen at or above this height gets skyMask 0 below: the 24-step march would be multiplied by zero.
    if (isSky && rd.y >= 0.38) return 0;

    float3 L = normalize(_AGY_CelestialDir.xyz);
    float cosL = saturate(dot(rd, L));
    float g = 0.70;
    float phase = (1.0 - g * g) / pow(max(1.0 + g * g - 2.0 * g * cosL, 1e-3), 1.5);
    phase = min(phase, 3.6) * 0.14 + 0.025;

    float marchDist = min(maxDist, 32.0);
    const int STEPS = 24;
    float stepLen = marchDist / STEPS;
    float jit = AGY_IGN(pixel + 41.0);

    float lit = 0.0;
    for (int i = 0; i < STEPS; i++)
    {
        float t = (i + jit) * stepLen;
        float3 pos = ro + rd * t;
        float hWeight = exp(-max(pos.y - 1.4, 0.0) * 0.17);
        float wisp = 0.82 + 0.36 * AGY_Noise(pos.xz * 0.12 + float2(0.01, 0.005) * _AGY_AmbCol.w).b;
        lit += AGY_SunVisibility(pos) * hWeight * wisp;
    }
    lit /= STEPS;
    float night = _AGY_CelestialDir.w;
    lit = lerp(lit, lit * (1.0 - lit) * 4.0, night);

    float fill = 1.0 - exp(-marchDist * 0.068);
    float skyMask = isSky ? smoothstep(0.38, 0.03, rd.y) * 0.62 : 1.0;
    float3 nightTint = float3(0.55, 0.75, 1.0);
    // Over the horizon the lit air has the colour of the sky behind it: a pale blue veil there greyed the room's pink glow.
    if (isSky && _AGY_SkyPal.w > 0.5 && _AGY_SkyRot0.w > 0.5 && night > 0.01)
    {
        float3 hs = AGY_RoomSkyHue(rd);
        nightTint = lerp(nightTint, hs * (0.80 / max(hs.r, max(hs.g, hs.b))), 0.85);
    }
    return _AGY_CelestialCol.rgb * lerp(float3(1.0, 1.0, 1.0), nightTint, night) * (lit * phase * fill * str * skyMask);
}
