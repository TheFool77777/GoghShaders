Shader "AGY/RuntimeWater"
{
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest LEqual
        Blend One SrcAlpha, Zero One

        Pass
        {
            Name "AGYRuntimeWater"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local __ AGY_WX
            #pragma only_renderers d3d11
            #pragma target 4.5
            #include "AGY_RuntimeCommon.hlsl"

            struct v2f
            {
                float4 pos     : SV_Position;
                float3 wp      : TEXCOORD0;
                float  waveH   : TEXCOORD1;
                float  tideCur : TEXCOORD2;
            };

            void EvalGerstner3D(float2 xz, float t, float ampScale, out float3 disp)
            {
                float2 wd = normalize(_AGY_WaterDir.xy);
                disp = 0;
                const float angles[6] = { 0.0, 0.48, -0.58, 1.04, -0.92, 1.62 };
                const float freqs[6]  = { 0.22, 0.37, 0.56, 0.84, 1.18, 1.58 };
                const float amps[6]   = { 0.38, 0.24, 0.16, 0.10, 0.07, 0.05 };
                const float speeds[6] = { 1.05, 1.38, 1.72, 2.08, 2.45, 2.82 };
                const float steep[6]  = { 0.28, 0.25, 0.22, 0.18, 0.15, 0.12 };

                for (int i = 0; i < 6; i++)
                {
                    float ca = cos(angles[i]), sa = sin(angles[i]);
                    float2 d = float2(wd.x * ca - wd.y * sa, wd.x * sa + wd.y * ca);
                    float a = amps[i] * ampScale;
                    float ph = dot(d, xz) * freqs[i] - t * speeds[i] + i * 2.13;
                    disp.xz += d * (steep[i] * a * cos(ph));
                    disp.y  += a * sin(ph);
                }
            }

            // One wave on the beach. ph 0..1 -> how far down the beach the edge stands, 0 at the top of the run, 1 at the
            // bottom. The water runs up fast and slows to a stop, hangs a moment, then draws back steadily until the next
            // wave meets it: the edge is never at rest.
            float SwashCurve(float ph)
            {
                float up = saturate(ph / 0.36);
                float back = saturate((ph - 0.36) / 0.64);
                return ph < 0.36 ? (1.0 - up) * (1.0 - up) : lerp(back, back * back * (3.0 - 2.0 * back), 0.5);
            }
            // The sea at the shore is one thing: its level. A wave arrives, the water runs up the beach quickly and draws
            // back slowly, baring the sand it covered, and then the next wave arrives. Everything else at the shore (the
            // foam front, the lace left behind, the wet sand, the glow of the edge) is read off that one level.
            // The beaches of this game are steep under the waterline (10 cm in the first half metre, then 1 in 2), so
            // the level has to fall about half a metre for the edge to travel a metre and a half. With a 20 cm swing the
            // edge moved 40 cm: the water never seemed to draw back at all.
            // Returns the phase of the wave at this place: 0 as it arrives, 0.36 at the top of the run, 1 just before the next.
            float SwashPhase(float2 xz, float t, out float waveId)
            {
                float along = AGY_Noise(xz * 0.030).b * 0.65 + AGY_Noise(xz * 0.011 + 0.37).r * 0.35;
                // A slow sea: a wave about every eight seconds, but never on the beat. The clock itself runs unevenly
                // (two slow drifts that never line up), so the gaps wander between six and eleven seconds, and each
                // stretch of shore is a second or two ahead of or behind the next.
                float th = t * 0.115 + 0.080 * sin(t * 0.240) + 0.075 * sin(t * 0.143 + 1.7) + along * 0.30;
                waveId = floor(th);
                return th - waveId;
            }
            float EvalTideOffset(float2 xz, float t)
            {
                return 0.0;
            }

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                float3 wp = mul(unity_ObjectToWorld, float4(vertex.xyz, 1.0)).xyz;
                float t = _AGY_AmbCol.w * _AGY_WaterWave.z;
                float distCam = length(wp.xz - _WorldSpaceCameraPos.xz);
                float farAtten = 1.0 / (1.0 + distCam * distCam * 0.000014);
                float shoreRamp = smoothstep(13.0, 30.0, length(vertex.xz));
                float amp = _AGY_WaterWave.x * shoreRamp * farAtten;

                float3 disp;
                EvalGerstner3D(wp.xz, t, amp, disp);
                float tide = EvalTideOffset(wp.xz, t);

                // Keep near-island water mesh ceiling strictly below flat beach/room floor (y=0.00)
                // while giving TideAmp enough vertical sweep (12cm) for lively 1-2m horizontal wave run-up along the beach slope!
                float maxSwashLift = _AGY_WaterOptics.w * 1.32;
                wp.xz += disp.xz;
                wp.y = _AGY_WaterDir.w + maxSwashLift + disp.y * shoreRamp;

                o.wp = wp;
                o.waveH = disp.y;
                o.tideCur = tide;
                o.pos = mul(unity_MatrixVP, float4(wp, 1.0));
                return o;
            }

            float2 SpectralWaveSlope(float2 p, float t, float footprint, out float crestHeight)
            {
                float2 wd = normalize(_AGY_WaterDir.xy);
                float freq = 0.58;
                float amp = 1.0, spd = 1.15, tot = 0.0;
                float2 g = 0;
                float hAcc = 0.0;
                for (int i = 0; i < 16; i++)
                {
                    float a = (frac(i * 0.61803399) * 2.0 - 1.0) * 1.48;
                    float ca = cos(a), sa = sin(a);
                    float2 d = float2(wd.x * ca - wd.y * sa, wd.x * sa + wd.y * ca);
                    float th = dot(d, p) * freq - t * spd + i * 2.31;
                    float w = exp(sin(th) - 1.0);
                    float dw = w * cos(th);
                    float fl = footprint * freq * 0.88;
                    float lod = 1.0 / (1.0 + fl * fl);
                    g += d * (dw * amp * freq * lod);
                    hAcc += w * amp * lod;
                    p -= d * (dw * amp * 0.14 / freq);
                    tot += amp;
                    freq *= 1.17;
                    amp *= 0.83;
                    spd *= 1.06;
                }
                crestHeight = saturate(hAcc / max(tot * 0.62, 1e-3));
                return g / tot;
            }

            float RainRippleSingle(float2 p, float t, float seed)
            {
                float2 cell = floor(p);
                float2 f = frac(p) - 0.5;
                float h = AGY_Hash12(cell + seed);
                if (h < 0.30) return 0.0;
                float ph = frac(t * (0.88 + h * 0.62) + h * 9.7);
                float2 c = (float2(AGY_Hash12(cell + seed + 3.1), AGY_Hash12(cell + seed + 9.7)) - 0.5) * 0.46;
                float d = length(f - c);
                float rad = ph * 0.45;
                return sin((d - rad) * 42.0) * exp(-abs(d - rad) * 18.0) * smoothstep(0.0, 0.12, ph) * (1.0 - ph) * (1.0 - ph);
            }

            float RainRipple(float2 p, float t)
            {
                return RainRippleSingle(p, t, 2.3) * 0.62 + RainRippleSingle(p * 1.65 + 4.7, t * 1.15, 19.1) * 0.42;
            }

            float3 ComputeWaterNormal(float3 wp, float dist, float calm, float2 gx, float2 gy, out float2 slope, out float crestHeight)
            {
                float t = _AGY_AmbCol.w * _AGY_WaterWave.z;
                float rain = _AGY_AOTint.w * _AGY_RuntimeTune.y;
                float bump = _AGY_WaterWave.y * calm * (1.0 + 0.20 * saturate(rain));
                float footprint = max(length(gx), length(gy));
                float2 g = SpectralWaveSlope(wp.xz, t, footprint, crestHeight) * bump * 0.85;
                {
                    // three long swells running with the wind: the sea heaves, it is not a still sheet with ripples on it
                    float2 wd = normalize(_AGY_WaterDir.xy);
                    float2 d1 = wd, d2 = float2(wd.x * 0.88 - wd.y * 0.47, wd.x * 0.47 + wd.y * 0.88), d3 = float2(wd.x * 0.83 + wd.y * 0.56, -wd.x * 0.56 + wd.y * 0.83);
                    float sw = _AGY_WaterWave.x * 2.3 * lerp(0.45, 1.0, calm) / (1.0 + footprint * 0.6);
                    g += d1 * (cos(dot(d1, wp.xz) * 0.42 - t * 1.25) * 0.42 * 0.38 * sw);
                    g += d2 * (cos(dot(d2, wp.xz) * 0.71 - t * 1.62 + 2.1) * 0.71 * 0.22 * sw);
                    g += d3 * (cos(dot(d3, wp.xz) * 1.10 - t * 2.02 + 4.3) * 1.10 * 0.12 * sw);
                }

                float2 m1 = AGY_NoiseGrad(wp.xz * 0.45 + t * float2(0.024, 0.015), gx * 0.45, gy * 0.45).rb;
                float2 m2 = AGY_NoiseGrad(wp.xz * 0.92 - t * float2(0.019, 0.027), gx * 0.92, gy * 0.92).br;
                g += (m1 + m2 - 1.0) * (0.14 * bump / (1.0 + dist * 0.045));

                if (rain > 0.01 && dist < 38.0)
                {
                    float2 rp = wp.xz * 2.2;
                    float tm = _AGY_AmbCol.w;
                    float r0 = RainRipple(rp, tm);
                    float rx = RainRipple(rp + float2(0.028, 0), tm);
                    float rz = RainRipple(rp + float2(0, 0.028), tm);
                    g += float2(rx - r0, rz - r0) / 0.028 * 0.030 * saturate(rain) / (1.0 + dist * 0.075);
                }

                slope = g;
                return normalize(float3(-g.x, 1.0, -g.y));
            }

            float3 EnhanceSeabedUnderWater(float3 refrCol, float3 bedPos, float depth, float bedShadow)
            {
                float mask = smoothstep(0.02, 0.18, depth) * exp(-depth * 0.22);
                if (mask <= 0.005) return refrCol;

                float2 warp = (AGY_Noise(bedPos.xz * 0.14).rb - 0.5) * 1.4;
                float2 rp = bedPos.xz + warp;
                float radial = length(rp - float2(-3.0, -2.8));
                float r1 = sin(radial * 4.6 + AGY_Noise(rp * 0.28).g * 2.6);
                float r2 = sin(dot(rp, float2(0.75, 0.66)) * 6.2 + AGY_Noise(rp * 0.45 + 0.3).r * 2.0);
                float ripple = r1 * 0.65 + r2 * 0.35;
                float rippleShade = 1.0 + ripple * (0.11 * (0.4 + 0.6 * bedShadow));

                float patchN = AGY_Noise(bedPos.xz * 0.085 + 0.31).r * 0.65 + AGY_Noise(bedPos.xz * 0.27 + 0.17).g * 0.35;
                float darkPatch = smoothstep(0.50, 0.78, patchN) * smoothstep(0.32, 1.15, depth);
                float3 patchTint = lerp(float3(1.0, 1.0, 1.0), float3(0.58, 0.68, 0.64), darkPatch * 0.55);

                return refrCol * lerp(float3(1, 1, 1), patchTint * rippleShade, mask);
            }

            float CausticSample(float2 p, float t)
            {
                p += (AGY_Noise(p * 0.068 + t * 0.005).rb - 0.5) * 1.4;
                float a = AGY_Noise(p * 0.22 + t * float2(0.025, 0.012)).a;
                float b = AGY_Noise(float2(p.y, -p.x) * 0.30 + t * float2(-0.018, 0.022) + 0.41).a;
                return a * a * a + b * b * b * 0.80;
            }

            float3 ChromaticCaustics(float2 cp, float t, float depth)
            {
                float disp = 0.045 * saturate(depth * 0.65);
                float cR = CausticSample(cp + float2(disp, disp * 0.5), t);
                float cG = CausticSample(cp, t);
                float cB = CausticSample(cp - float2(disp, -disp * 0.5), t);
                return float3(cR, cG, cB);
            }

            float4 TraceCleanSSR(float3 origin, float3 dir, float waterY, float2 pixel)
            {
                if (_AGY_RuntimeTune.x < 0.5 || unity_OrthoParams.w > 0.5 || dir.y < 0.015) return 0;
                float stepLen = 0.24;
                float3 rp = origin + dir * (0.14 + stepLen * AGY_IGN(pixel));
                float3 prev = rp;
                for (int i = 0; i < 20; i++)
                {
                    prev = rp;
                    rp += dir * stepLen;
                    float3 s = AGY_ProjectToUV(rp);
                    if (s.z <= 0.05 || s.x < 0.0 || s.x > 1.0 || s.y < 0.0 || s.y > 1.0) return 0;

                    float raw = _CameraDepthTexture.SampleLevel(sampler_PointClamp, s.xy, 0).r;
                    if (raw <= 1e-6) { stepLen *= 1.22; continue; }
                    float diff = s.z - AGY_LinearEyeDepth(raw);
                    if (diff > 0.0)
                    {
                        float maxThick = stepLen * 1.6 + 0.28;
                        if (diff > maxThick) return 0;
                        float3 a = prev, b = rp;
                        for (int k = 0; k < 4; k++)
                        {
                            float3 m = (a + b) * 0.5;
                            float3 ms = AGY_ProjectToUV(m);
                            float mr = _CameraDepthTexture.SampleLevel(sampler_PointClamp, ms.xy, 0).r;
                            if (mr > 1e-6 && ms.z - AGY_LinearEyeDepth(mr) > 0.0) b = m; else a = m;
                        }
                        if (b.y < waterY + 0.16) return 0;
                        float3 hs = AGY_ProjectToUV(b);
                        float2 e = min(hs.xy, 1.0 - hs.xy);
                        float edgeFade = saturate(min(e.x, e.y) * 7.0);
                        float thickFade = smoothstep(maxThick, maxThick * 0.20, diff);
                        float heightFade = smoothstep(waterY + 0.16, waterY + 0.55, b.y);
                        float distFade = 1.0 - smoothstep(14.0, 34.0, length(b - origin));
                        float3 c = _CameraOpaqueTexture.SampleLevel(sampler_LinearClamp, hs.xy, 0).rgb;
                        return float4(c, edgeFade * thickFade * heightFade * distFade * 0.72);
                    }
                    stepLen *= 1.22;
                }
                return 0;
            }

            float3 LanternWaterStreaks(float3 wp, float3 n, float3 V, float sharp)
            {
                int count = (int)_AGY_GlowParams.x;
                if (count <= 0 || _AGY_GlowParams.w <= 0.001) return 0;
                float t = _AGY_AmbCol.w;
                float3 sum = 0;
                float3 nSoft = normalize(lerp(n, float3(0, 1, 0), 0.42));
                int wOff, wN;
                AGY_WLampCell(wp, count, wOff, wN);
                for (int q = 0; q < wN; q++)
                {
                    int i = AGY_WLampAt(wOff, q);
                    float3 lp = _AGY_GlowPos[i].xyz;
                    float range = _AGY_GlowPos[i].w * 3.2;
                    float3 toL = lp - wp;
                    float dist2 = dot(toL, toL);
                    if (dist2 > range * range || toL.y < -0.5) continue;
                    float3 L = toL * rsqrt(dist2 + 0.08);
                    float3 H = normalize(L + V);
                    float nh = saturate(dot(n, H));
                    float nhS = saturate(dot(nSoft, H));
                    float att = saturate(1.0 - dist2 / (range * range));
                    att = att * att / (1.0 + dist2 * 0.04);
                    float streak = pow(nhS, 50.0) * 0.12 + (pow(nh, 280.0) * 0.50 + smoothstep(0.997, 0.9996, nh) * 0.55) * sharp;
                    float3 lc = _AGY_GlowCol[i].rgb; lc /= max(max(lc.r, max(lc.g, lc.b)), 1e-3);
                    lc = lerp(lc, float3(1.0, 0.58, 0.26), 0.78);
                    sum += lc * (streak * att * AGY_Flicker(_AGY_GlowCol[i].w, t));
                }
                sum *= _AGY_GlowParams.w;
                float sm = max(sum.r, max(sum.g, sum.b));
                if (sm > 0.0) sum *= 0.20 * (1.0 - exp(-sm / 0.20)) / sm;
                return sum;
            }

            float OrganicFoamNoise(float2 xz, float tm)
            {
                float2 warp = (AGY_Noise(xz * 0.22 + tm * 0.006).rb - 0.5) * 1.0;
                float n1 = AGY_Noise(xz * 0.36 + warp + tm * float2(0.012, 0.008)).r;
                float n2 = AGY_Noise(xz * 0.95 - warp * 0.6 - tm * float2(0.015, 0.011)).g;
                float n3 = AGY_Noise(xz * 2.25 + tm * float2(0.020, -0.014)).b;
                return saturate(n1 * 0.46 + n2 * 0.34 + n3 * 0.20);
            }

            float4 frag(v2f i) : SV_Target
            {
                // Project world pos with the exact unity_MatrixVP inverted by AGY_WorldFromDepth -> guaranteed 100% UV match on D3D11/D3D12 URP!
                float2 uv = saturate(AGY_ProjectToUV(i.wp).xy);

                float2 gx = ddx(i.wp.xz), gy = ddy(i.wp.xz);
                float3 ro = _WorldSpaceCameraPos;
                float3 rv = i.wp - ro;
                float dist = length(rv);
                float3 V = -rv / max(dist, 1e-4);
                float3 L = normalize(_AGY_CelestialDir.xyz);
                float tm = _AGY_AmbCol.w;

                float surfEye = AGY_LinearEyeDepth(i.pos.z);
                float rawScene = _CameraDepthTexture.SampleLevel(sampler_PointClamp, uv, 0).r;
                bool hasBed = rawScene > 1e-6;
                float3 bedPos = hasBed ? AGY_WorldFromDepth(uv, rawScene) : float3(i.wp.x, -50.0, i.wp.z);

                // Hard elevation safety guard: never draw water or wet-sand over elevated dry beach terrace / room floors (y >= 0.00)
                float maxHighWaterY = _AGY_WaterDir.w + _AGY_WaterOptics.w * 1.24;
                if (hasBed && bedPos.y > maxHighWaterY) discard;

                // hStill: how far the bed lies under the high-water mark. The wave draws the level down from that mark.
                float hStill = hasBed ? (maxHighWaterY - bedPos.y) : 40.0;
                // The same, straight down from this point of the surface, read from the top-down map of the room.
                // Where the water stands is a matter of the surface and the bed under it, not of the line of sight: the
                // beach falls away under the waterline more steeply than one looks at it from the land, so along the line
                // of sight the bared sand was hidden behind the top of the beach and the edge hardly moved on screen.
                float hDown = hStill;
                float slopeDown = -1.0;
                if (_AGY_CoverP0.w > 0.5)
                {
                    float tx = 1.0 / (_AGY_CoverP0.z * 1024.0);
                    float2 st = (i.wp.xz - _AGY_CoverP0.xy) / tx - 0.5;
                    float2 cf = frac(st);
                    float2 c0 = (floor(st) + 0.5) * tx + _AGY_CoverP0.xy;
                    float c00 = AGY_CoverHeight(c0), c10 = AGY_CoverHeight(c0 + float2(tx, 0.0));
                    float c01 = AGY_CoverHeight(c0 + float2(0.0, tx)), c11 = AGY_CoverHeight(c0 + float2(tx, tx));
                    float cMax = max(max(c00, c10), max(c01, c11)), cMin = min(min(c00, c10), min(c01, c11));
                    // (not under a tree, a roof or a lamp, whose top the map shows instead of the bed; not off the map)
                    if (cMin > -900.0 && cMax < maxHighWaterY + 0.30)
                    {
                        hDown = maxHighWaterY - lerp(lerp(c00, c10, cf.x), lerp(c01, c11, cf.x), cf.y);
                        float2 cg = float2(lerp(c10 - c00, c11 - c01, cf.y), lerp(c01 - c00, c11 - c10, cf.x)) / tx;
                        slopeDown = clamp(length(cg), 0.03, 0.50);
                    }
                }
                float waveId;
                float swPh = SwashPhase(i.wp.xz, tm * _AGY_WaterWave.z, waveId);
                float swRise = 1.0 - smoothstep(0.29, 0.40, swPh);
                float swDrain = smoothstep(0.36, 0.95, swPh);
                // No two waves reach as far up the beach, and one wave does not reach equally far along the whole shore.
                float swAmp = saturate(0.46 + 0.36 * frac(sin(waveId * 12.9898) * 43758.5453)
                                     + 0.26 * AGY_Noise(i.wp.xz * 0.045 + waveId * float2(7.31, 3.17)).g);
                // Nor does the water draw back equally far each time: the next wave meets it sooner or later.
                // (keyed on the wave that ends the draw-back, so the level is continuous where one wave hands over)
                float swMeet = swPh < 0.36 ? waveId : waveId + 1.0;
                float swBot = 0.60 + 0.40 * frac(sin(swMeet * 78.233) * 43758.5453);
                float drawD = _AGY_WaterOptics.w * 8.2;
                // (the top of these beaches is the gentlest part: the power keeps the edge moving evenly along the sand)
                float swC = SwashCurve(swPh);
                float swDrop = drawD * pow(1.0 - (1.0 - swC) * swAmp, 1.8) * lerp(1.0, swBot, swC * swC);
                // the draw-down belongs to the beach face; the open water beyond it keeps its level
                float swHere = 1.0 - smoothstep(drawD * 0.90, drawD * 1.60, hDown);
                // Night shoreline: the water's edge glows (violet-blue light with a pale core), as this sea does in the game.
                float glowK = _AGY_WaterShallow.w;
                const float3 glowHalo = float3(0.056, 0.051, 0.240);
                const float3 glowCore = float3(0.200, 0.190, 0.262);
                float instWaterY = maxHighWaterY - swDrop * swHere + i.waveH * 0.30;
                float waterDepth = slopeDown > 0.0 ? hDown - swDrop * swHere + i.waveH * 0.30 : (hasBed ? (instWaterY - bedPos.y) : 40.0);
                // (seen from very low the sand through the gap would be the open sea bed, or nothing: no gap there)
                if (waterDepth <= 0.0 && slopeDown > 0.0 && (!hasBed || hStill > 2.0)) waterDepth = 0.03;
                float swashMargin = hDown;
                // How far this place is from the water's edge along the sand: its depth over the slope of the bed here
                // (+ in the water, - on the bared sand). Foam, film and the glow of the edge are so many centimetres wide
                // on the sand, whatever its slope: by depth alone a level sandbar an inch under water was all edge, and
                // turned into a white sheet each time a wave covered it.
                float3 bedN = cross(ddy(bedPos), ddx(bedPos));
                float bedSlope = slopeDown > 0.0 ? slopeDown : (hasBed ? clamp(length(bedN.xz) / max(abs(bedN.y), 1e-5), 0.03, 0.50) : 0.50);
                float edgeDist = waterDepth / bedSlope;

                // The bands of foam that roll in belong to the water round the land. Out at sea the bed is level and they
                // had one phase for the whole sea, which lit up and went dark every two seconds: out there the foam is steady.
                float islandR = length(i.wp.xz - float2(unity_ObjectToWorld._m03, unity_ObjectToWorld._m23));
                float rollK = 1.0 - smoothstep(17.0, 31.0, islandR);
                // (no two crests alike: each line bends and breaks along its length)
                // Out at sea the foam comes and goes in patches. Each patch has its own moment (they all had the same one:
                // the whole sea lit up and went dark together every two seconds) and takes its time.
                float farPh = (AGY_Noise(i.wp.xz * 0.0130 + 0.13).r + AGY_Noise(i.wp.xz * 0.0041 + 0.57).g) * 9.0 - tm * 0.55;

                float foamN = OrganicFoamNoise(i.wp.xz, tm);
                float comp = AGY_Comp();

                // ========= 1. WET-SAND SWASH ZONE (Dynamic receding wave film & lacy foam) =========
                if (waterDepth <= 0.0)
                {
                    if (swashMargin <= 0.0 || _AGY_WaterDir.z <= 0.005) discard;
                    // film: the sheet of water the wave has only just left (it shines); above it the sand is damp (darker, dull)
                    float film = exp(edgeDist / 0.16);
                    // The damp sand ends softly at the high-water mark.
                    float rimFade = smoothstep(0.0, 0.035, swashMargin);
                    float wet = saturate(0.62 + 0.38 * film) * _AGY_WaterDir.z * rimFade * lerp(0.50, 1.0, smoothstep(1.0, 4.5, dist));

                    float2 jn = (AGY_Noise(bedPos.xz * 1.5).rb - 0.5) * 0.035 * (1.0 - film * 0.68);
                    float3 nWet = normalize(float3(jn.x, 1.0, jn.y));
                    float3 R = reflect(-V, nWet);
                    R.y = abs(R.y);
                    float3 refl = AGY_EvaluateSky(R, i.pos.xy, false) / comp * lerp(1.0, 0.60, saturate(_AGY_SkyZenith.w));
                    float4 ssr = TraceCleanSSR(bedPos + float3(0, 0.02, 0), R, instWaterY, i.pos.xy);
                    refl = lerp(refl, ssr.rgb / comp, ssr.a);
                    float isNightW = _AGY_CelestialDir.w;
                    refl *= lerp(float3(1, 1, 1), float3(0.96, 0.97, 1.0), isNightW);
                    // A thin film on sand only shows a soft warm smear of a lantern, not a mirror image.
                    refl += LanternWaterStreaks(bedPos, normalize(lerp(nWet, float3(0, 1, 0), 0.5)), V, 0.12) * 0.80;

                    float fres = 0.05 + 0.95 * pow(1.0 - saturate(dot(V, nWet)), 4.2);
                    float k = saturate(fres * (0.30 + 0.95 * film) + film * 0.14) * wet;

                    float lace = smoothstep(0.42, 0.76, film * 0.75 + foamN * 0.58) * film * _AGY_WaterWave.w * 0.78 * rimFade;
                    // the front of a wave running up is a full band of foam; what it leaves behind as it drains is lace that thins out
                    lace = saturate(lace * lerp(0.85, 1.60, swRise));
                    float below = saturate(-waterDepth / max(drawD, 0.02));     // 0 at the water's edge, 1 at the top of the run
                    float left = (1.0 - swDrain) * (1.0 - swRise) * smoothstep(1.0, 0.75, below + swDrain * 0.6);
                    lace = saturate(lace + smoothstep(0.52, 0.74, foamN + 0.22 * left) * left * 0.55 * _AGY_WaterWave.w * rimFade);
                    float shBed = AGY_SunVisibility(bedPos);
                    float isNight = _AGY_CelestialDir.w;
                    float3 waterAmb = isNight > 0.5 ? min(_AGY_AmbCol.rgb, float3(0.16, 0.18, 0.28)) : _AGY_AmbCol.rgb;
                    float celScale = lerp(0.52, 0.22, isNight);
                    float3 foamBase = lerp(float3(0.58, 0.66, 0.94), float3(0.95, 0.97, 1.0), 1.0 - isNight * 0.50);
                    float3 foamCol = foamBase * (0.52 + 0.48 * shBed) * (waterAmb * 0.85 + _AGY_CelestialCol.rgb * celScale)
                                   + _AGY_WaterShallow.rgb * (_AGY_WaterShallow.w * 0.24);

                    { float fm = max(foamCol.r, max(foamCol.g, foamCol.b)); float fcap = (_AGY_Guard.x > 0.01 ? _AGY_Guard.x : 0.8) * 0.90; if (fm > fcap) foamCol *= fcap / fm; }
                    float3 add = refl * k * (1.0 - lace) + foamCol * lace;
                    if (isNight > 0.5)
                        add = add / (1.0 + max(add - 0.42, 0.0) * 2.20);
                    // the glow lies on the film at the water's edge and fades up the wet sand
                    if (glowK > 0.001)
                        // the sand the water has left is dull: the light stays with the water
                        add += (glowCore * exp(edgeDist / 0.05) + glowHalo * (exp(edgeDist / 0.10) * 0.55)) * (glowK * rimFade);
                    // wet sand is darker than dry sand
                    float keep = (1.0 - 0.30 * wet) * (1.0 - k) * (1.0 - lace);
                    return float4(AGY_ToneTo(max(add, 0.0) * comp, 1.30), keep);
                }

                // ========= 2. OPEN WATER =========
                float calm = saturate(waterDepth * 1.35 + 0.14);
                float2 slope;
                float crestH;
                float3 n = ComputeWaterNormal(i.wp, dist, calm, gx, gy, slope, crestH);
                float surfShadow = AGY_SunVisibility(i.wp) * AGY_CloudShadowAt(i.wp);

                float refrMask = smoothstep(0.03, 0.38, waterDepth);
                float refrAmt = _AGY_WaterAbsorb.w * 0.024 * refrMask / max(surfEye, 0.9);
                float2 ruv = clamp(uv + n.xz * refrAmt, 0.001, 0.999);
                float rRaw = _CameraDepthTexture.SampleLevel(sampler_PointClamp, ruv, 0).r;
                float rEye = AGY_LinearEyeDepth(rRaw);
                float validRefr = smoothstep(0.0, 0.12, rEye - surfEye);
                ruv = lerp(uv, ruv, validRefr);
                rRaw = _CameraDepthTexture.SampleLevel(sampler_PointClamp, ruv, 0).r;
                float3 rBed = rRaw > 1e-6 ? AGY_WorldFromDepth(ruv, rRaw) : bedPos;
                float rDepth = rRaw > 1e-6 ? max(instWaterY - rBed.y, 0.0) : 40.0;

                // Away from the shore the sea deepens even where the modelled seabed stays shallow.
                float farDeep = max(dist - 10.0, 0.0) * 0.10;
                float pathLen = rDepth / max(abs(V.y), 0.25) + farDeep;
                float3 trans = exp(-pathLen * _AGY_WaterAbsorb.rgb);
                float shallowF = exp(-(rDepth + farDeep) * 0.90);
                float3 body = lerp(_AGY_WaterDeep.rgb, _AGY_WaterShallow.rgb, shallowF * 0.88);
                body *= (0.55 + 0.45 * surfShadow);
                body = lerp(dot(body, float3(0.30, 0.52, 0.18)).xxx, body, lerp(0.95, 1.0, _AGY_CelestialDir.w));

                float3 under;
                if (_AGY_RuntimeTune.x > 0.5)
                {
                    float3 refr = _CameraOpaqueTexture.SampleLevel(sampler_LinearClamp, ruv, 0).rgb / comp;
                    refr *= lerp(1.0, 0.60, _AGY_CelestialDir.w);     // a moonlit seabed stays dim under the water
                    if (rDepth < 12.0)
                    {
                        float shBed = AGY_SunVisibility(rBed) * AGY_CloudShadowAt(rBed);
                        refr = EnhanceSeabedUnderWater(refr, rBed, rDepth, shBed);
                        if (_AGY_WaterOptics.z > 0.001)
                        {
                            float2 cp = rBed.xz + L.xz / max(L.y, 0.30) * rDepth + slope * 0.42;
                            float3 caust = ChromaticCaustics(cp * 3.7, tm * _AGY_WaterWave.z, rDepth);
                            // light patterns need a high sun: they fade at sunset and are barely there under the moon
                            caust *= lerp(smoothstep(0.10, 0.42, L.y), 0.30, _AGY_CelestialDir.w);
                            float cFade = smoothstep(0.02, 0.18, rDepth) * exp(-rDepth * 0.34);
                            float3 cLight = _AGY_CelestialCol.rgb * (0.28 + 0.72 * shBed);
                            refr += cLight * (caust * 0.15 * _AGY_WaterOptics.z * cFade);
                        }
                    }
                    under = refr * trans + body * (1.0 - trans);
                }
                else
                {
                    under = body;
                }

                // Wave-crest subsurface scattering (emerald/gold backlight through thin wave peaks!)
                float backView = pow(saturate(dot(-V, L)), 3.0) * 0.75 + 0.25;
                float sssMask = saturate(crestH * 1.25 + smoothstep(0.08, 0.85, rDepth) * 0.25) * (1.0 - _AGY_SkyZenith.w * 0.72);
                under += _AGY_WaterSSS.rgb * (_AGY_WaterSSS.w * sssMask * backView * (0.25 + 0.75 * surfShadow) * 0.52);

                // Luminous shoreline emerald/violet-cyan glow matching Gogh's dreamy night waterline
                float shoreGlowMask = exp(-rDepth * 1.9) * smoothstep(0.0, 0.04, rDepth);
                under += _AGY_WaterShallow.rgb * (shoreGlowMask * _AGY_WaterShallow.w * 0.30);

                // Reflections (sky + clean above-water SSR + Fresnel)
                float3 nr = normalize(lerp(n, float3(0, 1, 0), saturate(0.26 + dist * 0.0032)));
                float3 R = reflect(-V, nr);
                R.y = abs(R.y);
                float3 skyR = AGY_EvaluateSky(R, i.pos.xy, false) / comp;
                float4 ssr = TraceCleanSSR(i.wp, R, instWaterY, i.pos.xy);
                float3 refl = lerp(skyR * lerp(1.0, 0.62, saturate(_AGY_SkyZenith.w)), ssr.rgb / comp, ssr.a);
                // At night the sea stays darker and bluer than the sky it mirrors.
                refl *= lerp(float3(1, 1, 1), float3(0.96, 0.97, 1.0), _AGY_CelestialDir.w);

                float nv = saturate(dot(V, n));
                float fresnel = 0.025 + 0.975 * pow(1.0 - nv, 4.8);
                fresnel = saturate(fresnel * _AGY_WaterOptics.x);
                float3 col = lerp(under, refl, fresnel);

                // Sun / Moon glitter path on ocean waves (calibrated at night to stay silvery-crisp below 0.80 Bloom threshold!)
                float isNight = _AGY_CelestialDir.w;
                float3 H = normalize(L + V);
                float nh = saturate(dot(n, H));
                float spark = smoothstep(0.9985, 0.9996, nh) * lerp(6.5, 1.35, isNight) / (1.0 + dist * 0.045)
                            + pow(nh, 340.0) * lerp(1.9, 0.55, isNight) + pow(nh, 44.0) * lerp(0.08, 0.03, isNight);
                // Close to the eye the moon only lays a soft sheen on the water, no big white facets.
                spark *= lerp(1.0, lerp(0.45, 1.0, smoothstep(0.8, 5.0, dist)), isNight);
                spark *= (1.0 - _AGY_SkyZenith.w * 0.86) * smoothstep(-0.02, 0.06, L.y);
                col += _AGY_CelestialCol.rgb * (spark * surfShadow * _AGY_WaterOptics.y);

                // Warm lantern water streaks
                float3 ng = normalize(lerp(n, nr, saturate(dist * 0.024)));
                float3 lantern = LanternWaterStreaks(i.wp, ng, V, 0.40);

                // Lively inward-rolling surf waves & lacy organic foam along the moving shoreline & rocks
                if (_AGY_WaterWave.w > 0.001 && hasBed)
                {
                    float edge = exp(-edgeDist / 0.26);
                    // (foam over the shallows as deep as they are; a level bar an inch under water is not all foam)
                    float band = exp(-waterDepth / 0.42) * lerp(saturate(waterDepth / 0.08), 1.0, saturate(bedSlope / 0.12));
                    // Out at sea the foam is a steady texture. Round the land there are no trains of lines rolling through the
                    // shallows: the foam there belongs to the edge of the water and moves with it.
                    float waveBand = lerp(smoothstep(0.42, 0.84, sin(waterDepth * 6.0 + foamN * 3.8 + farPh) * 0.5 + 0.5), 0.17, rollK) * exp(-waterDepth / 2.2) * 0.85;
                    // thick where the wave has just come in, thin while it draws back
                    float washK = lerp(1.0, 0.42 + 0.58 * exp(-swPh * 2.6), rollK);
                    float nightFoam = 1.0;
                    // a wave running up pushes a thicker band of foam ahead of it
                    float foam = saturate(edge * (0.72 + 0.45 * foamN) * lerp(0.90, 1.35, swRise)
                                        + smoothstep(0.40, 0.76, band * 0.78 + foamN * 0.58) * band * 0.82 * washK
                                        + waveBand * (0.45 + 0.55 * foamN) * nightFoam);
                    float3 waterAmb = isNight > 0.5 ? min(_AGY_AmbCol.rgb, float3(0.16, 0.18, 0.28)) : _AGY_AmbCol.rgb;
                    float celScale = lerp(0.56, 0.22, isNight);
                    float3 foamTint = lerp(float3(0.60, 0.68, 0.96), float3(1.0, 0.99, 0.97), 1.0 - isNight * 0.48);
                    float3 foamCol = foamTint * (0.48 + 0.52 * surfShadow) * (waterAmb * 0.85 + _AGY_CelestialCol.rgb * celScale)
                                   + _AGY_WaterShallow.rgb * (_AGY_WaterShallow.w * 0.24);
                    // broken, lacy foam instead of a solid ribbon
                    float lacy = AGY_Noise(i.wp.xz * 3.1 + float2(tm * 0.04, -tm * 0.03)).g * 0.55 + AGY_Noise(i.wp.xz * 9.0 - tm * 0.05).r * 0.45;
                    foam *= lerp(0.72, 1.0, smoothstep(0.30, 0.62, lacy + edge * 0.30));
                    // Night surf is a thin band of blue light, not a white sheet.
                    { float fm = max(foamCol.r, max(foamCol.g, foamCol.b)); float fcap = (_AGY_Guard.x > 0.01 ? _AGY_Guard.x : 0.8) * 0.90; if (fm > fcap) foamCol *= fcap / fm; }
                    // Right at the eye foam is thin lace, never a white sheet.
                    foam *= lerp(0.75, 1.0, smoothstep(0.8, 4.0, dist));
                    col = lerp(col, foamCol, saturate(foam * _AGY_WaterWave.w * 0.92));
                }

                // Atmospheric distance fog & warm air halos over water
                float4 fog = AGY_AtmosphereFog(ro, -V, dist);
                col = lerp(col, fog.rgb / comp, fog.a * _AGY_WaterDeep.w);

                // Keep night ocean waves & surf gleaming naturally without tripping 0.80/1.50 Bloom whiteout!
                if (isNight > 0.5)
                    col = col / (1.0 + max(col - 0.48, 0.0) * 1.90);
                // The glowing waterline: a pale core right at the edge, a wide violet-blue glow over the shallows, and a
                // fainter line of light on each wave that rolls in behind it.
                if (glowK > 0.001 && hasBed)
                {
                    float gRoll = lerp(smoothstep(0.55, 0.92, sin(waterDepth * 7.5 + foamN * 3.8 + farPh * 0.8) * 0.5 + 0.5), 0.27, rollK) * exp(-waterDepth / 1.1);
                    col += (glowCore * exp(-edgeDist / 0.22) + glowHalo * (exp(-waterDepth / 0.42) * 0.95 * lerp(0.40, 1.0, saturate(bedSlope / 0.12)) + gRoll * 0.38)) * glowK;
                }
                // Lantern light on the water keeps its own warm colour.
                col += lantern;

                col = AGY_ToneTo(max(col, 0.0) * comp, 1.30);
                // The horizon. Sea and sky are one world: in the last degrees under the horizon the far sea dissolves into
                // the air, and where the sea ends it is exactly the sky that stands behind it, so no line is left between
                // the two. (The sea's own tone, its night tint and its fog each differed a little from the sky's, and the
                // sum of those was a dark rule drawn along the edge of the sea.)
                // The sky is already in the picture, with its haze and light shafts: the sea takes the colour that stands
                // just above the horizon in this same direction, rather than painting a second sky that would not quite match.
                {
                    float3 seaC = unity_ObjectToWorld._m03_m13_m23;
                    float hz = (1.0 - smoothstep(0.010, 0.046, V.y)) * smoothstep(30.0, 110.0, dist);
                    hz = max(hz, smoothstep(250.0, 410.0, length(i.wp.xz - seaC.xz)));
                    if (hz > 0.002)
                    {
                        float hl = max(length(V.xz), 1e-4);
                        float3 dH = normalize(float3(-V.x / hl, 0.002, -V.z / hl));
                        float2 uvH = AGY_ProjectToUV(ro + dH * 900.0).xy;
                        bool open = uvH.x > 0.002 && uvH.x < 0.998 && uvH.y > 0.002 && uvH.y < 0.998
                                 && _CameraDepthTexture.SampleLevel(sampler_PointClamp, uvH, 0).r <= 1e-6;
                        // (a tree or a rock stands in front of that piece of sky: the sky as it is computed)
                        float3 skyH = open ? _CameraOpaqueTexture.SampleLevel(sampler_LinearClamp, uvH, 0).rgb
                                           : AGY_EvaluateSky(dH, i.pos.xy, false);
                        // ...and the light the air adds in front of the sky (the picture of the sky read above is taken before it)
                        float skyBright = max(skyH.r, max(skyH.g, skyH.b));
                        skyH += VolumetricLightShafts(ro, dH, 32.0, i.pos.xy, true) * lerp(0.35, 1.0, 1.0 - smoothstep(0.50, 0.80, skyBright));
                        col = lerp(col, skyH, hz);
                    }
                }
                col += AGY_GlowInAir(ro, -V, dist);
                // Rain falling between the eye and the sea.
                if (_AGY_AOTint.w > 0.05) col = AGY_RainOver(col, WorldRainStreaks(ro, -V, dist, _AGY_AmbCol.w) * 1.5, false);
                return float4(max(col, 0.0), 0.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
