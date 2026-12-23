Shader "AGY/RuntimeAtmosphere"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            Name "AGYRuntimeAtmosphere"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local __ AGY_WX
            #pragma only_renderers d3d11
            #pragma target 4.5
            #include "AGY_RuntimeCommon.hlsl"

            Texture2D _BlitTexture;
            float4 _BlitScaleBias;

            struct v2f
            {
                float4 pos : SV_Position;
                float2 uv  : TEXCOORD0;
            };

            v2f vert(uint id : SV_VertexID)
            {
                v2f o;
                float2 p = float2((id << 1) & 2, id & 2);
                o.pos = float4(p * 2.0 - 1.0, 1.0, 1.0);
                float2 uv = float2(p.x, 1.0 - p.y);
                o.uv = uv * _BlitScaleBias.xy + _BlitScaleBias.zw;
                return o;
            }

            float RawDepth(float2 uv)
            {
                return _CameraDepthTexture.SampleLevel(sampler_PointClamp, uv, 0).r;
            }

            // Edge-aware NaN-safe normal reconstruction from full opaque depth buffer
            float3 NormalFromDepth(float2 uv, float2 texel, float3 p, float raw, out float edgeClean)
            {
                float rl = RawDepth(uv - float2(texel.x, 0));
                float rr = RawDepth(uv + float2(texel.x, 0));
                float ru = RawDepth(uv - float2(0, texel.y));
                float rd = RawDepth(uv + float2(0, texel.y));

                float dl = abs(rl - raw);
                float dr = abs(rr - raw);
                float du = abs(ru - raw);
                float dd = abs(rd - raw);

                // Reject thin cutout foliage / RealToon outline depth discontinuities so GTAO & ContactShadow stay speckle-free
                float minJump = max(min(dl, dr), min(du, dd));
                edgeClean = 1.0 - smoothstep(raw * 0.012, raw * 0.040, minJump);

                float3 dx = dl < dr
                    ? p - AGY_WorldFromDepth(uv - float2(texel.x, 0), rl)
                    : AGY_WorldFromDepth(uv + float2(texel.x, 0), rr) - p;
                float3 dy = du < dd
                    ? p - AGY_WorldFromDepth(uv - float2(0, texel.y), ru)
                    : AGY_WorldFromDepth(uv + float2(0, texel.y), rd) - p;

                float3 c = cross(dy, dx);
                float len2 = dot(c, c);
                float3 viewDir = normalize(_WorldSpaceCameraPos - p);
                // (the limit has to be far below what a surface right in front of the eye gives: there one pixel is under a
                //  millimetre, and with a coarser limit every such surface was taken to face the viewer)
                float3 n = len2 > 1e-24 ? c * rsqrt(len2) : viewDir;
                return dot(n, viewDir) < 0.0 ? -n : n;
            }

            // Read URP signed world-space normal directly (fallback to depth normal when absent)
            float3 SceneNormal(float2 uv, float2 texel, float3 p, float raw, out float isSmoothFlat, out float edgeClean)
            {
                float3 nd = NormalFromDepth(uv, texel, p, raw, edgeClean);
                float3 n = nd;
                if (_AGY_RuntimeFlags.w > 0.5)
                {
                    float3 nt = _CameraNormalsTexture.SampleLevel(sampler_PointClamp, uv, 0).xyz;
                    float l2 = dot(nt, nt);
                    if (l2 > 0.30 && l2 < 1.70) n = nt * rsqrt(l2);
                    // Some surfaces are missing from the game's normal texture (it then holds whatever lies behind them, e.g.
                    // the roof above a ceiling) or are seen from their back: where it contradicts the shape the depth shows,
                    // the depth is right. Otherwise such a ceiling is lit and shaded as if it were the roof.
                    if (edgeClean > 0.5 && dot(n, nd) < 0.25) n = nd;
                }
                // Confirm broad smooth ground flatness (prevents rock benches & thin foliage from turning into puddle mirrors!)
                isSmoothFlat = smoothstep(0.90, 0.98, n.y) * smoothstep(0.88, 0.97, nd.y) * edgeClean;
                return n;
            }

            // =========================================================================
            // DUAL-SCALE HORIZON-BASED GTAO + Colored Multi-Bounce
            // =========================================================================
            float EvalGTAOScale(float2 uv, float2 pixel, float3 p, float3 n, float radius, int slices, int steps, float seedOff, float3 rayA, float3 rayX, float3 rayY)
            {
                float2 texel = 1.0 / _ScaledScreenParams.xy;
                float3 tAxis = normalize(cross(n, abs(n.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0)));
                float3 edge = AGY_ProjectToUV(p + tAxis * radius);
                float rUV = clamp(length(edge.xy - uv), texel.x * 3.0, 0.075);

                float rot = AGY_IGN(pixel + seedOff) * 3.14159265;
                float jit = AGY_IGN(pixel + seedOff + 71.0);
                float visAcc = 0.0;

                for (int s = 0; s < slices; s++)
                {
                    float ang = rot + (s / (float)slices) * 3.14159265;
                    float2 dirUV = float2(cos(ang), sin(ang)) * rUV;
                    float maxCos0 = -1.0, maxCos1 = -1.0;

                    for (int side = 0; side < 2; side++)
                    {
                        float sgn = side == 0 ? 1.0 : -1.0;
                        float bestC = -0.15;
                        for (int k = 1; k <= steps; k++)
                        {
                            float fracK = (k - 0.55 + 0.50 * jit) / steps;
                            float2 suv = uv + dirUV * (sgn * fracK * fracK);
                            if (suv.x <= 0.001 || suv.x >= 0.999 || suv.y <= 0.001 || suv.y >= 0.999) break;
                            float sr = RawDepth(suv);
                            if (sr <= 1e-6) continue;
                            // (same point as AGY_WorldFromDepth, from the view ray and the eye depth: far less work per tap)
                            float3 sp = _WorldSpaceCameraPos + (rayA + rayX * suv.x + rayY * suv.y) * AGY_LinearEyeDepth(sr);
                            float3 v = sp - p;
                            float d2 = dot(v, v);
                            if (d2 < 1e-6 || d2 > radius * radius * 2.25) continue;
                            float invD = rsqrt(d2);
                            float dist = d2 * invD;
                            float falloff = saturate(1.0 - dist / (radius * 1.35));
                            falloff *= falloff;
                            float hCos = dot(v * invD, n);
                            if (hCos > 0.04) bestC = max(bestC, lerp(-0.15, hCos, falloff));
                        }
                        if (side == 0) maxCos0 = bestC; else maxCos1 = bestC;
                    }
                    float occ0 = saturate((maxCos0 - 0.06) / 0.94);
                    float occ1 = saturate((maxCos1 - 0.06) / 0.94);
                    visAcc += 1.0 - 0.5 * (occ0 + occ1);
                }
                return saturate(visAcc / slices);
            }

            float3 MultiBounceAO(float vis, float3 albedoProxy)
            {
                float3 a =  2.0404 * albedoProxy - 0.3324;
                float3 b = -4.7951 * albedoProxy + 0.6417;
                float3 c =  2.7552 * albedoProxy + 0.6903;
                return saturate(max(vis.xxx, ((vis * a + b) * vis + c) * vis));
            }

            float3 ApplyDualScaleGTAO(float3 col, float2 uv, float2 pixel, float3 p, float3 n, float eyeDepth, float emitProtect)
            {
                float strength = _AGY_AtmoParams.x * (1.0 - emitProtect) * 0.50;
                if (strength <= 0.001 || eyeDepth > 42.0) return col;

                float fade = 1.0 - smoothstep(22.0, 42.0, eyeDepth);
                float rFine = max(_AGY_AtmoParams.y * 0.70, 0.26);
                float rWide = max(_AGY_AtmoParams.y * 2.75, 1.25);

                // View rays for a pixel, per unit of eye depth (so a tap needs no matrix).
                float3 rayA, rayX, rayY;
                {
                    float e0 = AGY_LinearEyeDepth(0.5);
                    float3 a = AGY_WorldFromDepth(float2(0.0, 0.0), 0.5), b = AGY_WorldFromDepth(float2(1.0, 0.0), 0.5), c = AGY_WorldFromDepth(float2(0.0, 1.0), 0.5);
                    rayA = (a - _WorldSpaceCameraPos) / e0; rayX = (b - a) / e0; rayY = (c - a) / e0;
                }
                float visFine = EvalGTAOScale(uv, pixel, p, n, rFine, 3, 3, 0.0, rayA, rayX, rayY);
                float visWide = EvalGTAOScale(uv, pixel, p, n, rWide, 2, 4, 19.3, rayA, rayX, rayY);

                float occFine = 1.0 - visFine;
                float occWide = 1.0 - visWide;
                float occ = saturate(occFine * 0.82 + occWide * 0.12 - occFine * occWide * 0.10);
                // A ceiling is a big even plane: wide occlusion only smears dark bands across it.
                occ *= lerp(1.0, 0.22, smoothstep(0.70, 0.90, -n.y));
                // Up under the roof (beams, ceiling recesses) it only makes soft dark smears.
                occ *= lerp(1.0, 0.30, smoothstep(2.25, 2.9, p.y - _AGY_MistParams.y));
                float vis = saturate(1.0 - occ * strength * 1.35 * fade);

                float3 albedoProxy = saturate(col / max(AGY_Luma(col) + 0.30, 0.30));
                float3 mb = MultiBounceAO(vis, albedoProxy);
                float3 tinted = lerp(_AGY_AOTint.rgb * 0.40 + 0.08, float3(1.0, 1.0, 1.0), mb);
                return col * lerp(tinted, mb, 0.52);
            }

            bool AvatarAt(float2 uv, float eyeD, float tol);

            float ContactShadow(float3 p, float3 n, float eyeDepth, float2 pixel)
            {
                if (_AGY_RuntimeFlags.y < 0.5 || eyeDepth > 26.0) return 1.0;
                float3 L = AGY_KeyDir();
                if (dot(n, L) < 0.06) return 1.0;

                float rayLen = lerp(0.45, 0.85, saturate(eyeDepth / 18.0));
                float jit = AGY_IGN(pixel + 53.0);
                float3 o = p + n * 0.022 + L * 0.018;
                float hit = 0.0;
                const int STEPS = 8;
                for (int s = 0; s < STEPS; s++)
                {
                    float t = rayLen * (s + 0.25 + 0.75 * jit) / STEPS;
                    float3 proj = AGY_ProjectToUV(o + L * t);
                    if (proj.x <= 0.002 || proj.x >= 0.998 || proj.y <= 0.002 || proj.y >= 0.998 || proj.z <= 0.05) break;
                    float raw = RawDepth(proj.xy);
                    if (raw <= 1e-6) continue;
                    float sceneEye = AGY_LinearEyeDepth(raw);
                    float diff = proj.z - sceneEye;
                    // (a character's shadow is drawn by AvatarCastShadow, whole and soft: here it was a dotted smear at its feet)
                    if (diff > 0.022 && diff < 0.26 && !AvatarAt(proj.xy, sceneEye, 0.02))
                        hit = max(hit, smoothstep(0.022, 0.070, diff) * (1.0 - smoothstep(0.16, 0.26, diff)));
                }
                float fade = 1.0 - smoothstep(14.0, 26.0, eyeDepth);
                return 1.0 - hit * 0.62 * fade;
            }

            // The shadow a character throws on the ground, along the game's key light. The key light does not reach the
            // characters' layer, so they cast none of their own: a character on open sand looked pasted onto it.
            float AvatarCastShadow(float3 p, float3 n, float eyeDepth, float2 pixel)
            {
                if (_AGY_RuntimeFlags.y < 0.5 || eyeDepth > 32.0) return 0.0;
                float3 L = AGY_KeyDir();
                if (dot(n, L) < 0.05 || L.y < 0.08) return 0.0;
                const int STEPS = 30;
                const float LEN = 1.9;
                float jit = AGY_IGN(pixel + 17.0);
                float3 o = p + n * 0.03;
                // How much of the way to the light runs through the character: full shadow behind its body, a soft edge
                // where the ray only grazes it. (One yes-or-no test per pixel gave a dotted shadow.)
                float sum = 0.0;
                for (int s = 0; s < STEPS; s++)
                {
                    float t = LEN * (s + jit) / STEPS;
                    float3 proj = AGY_ProjectToUV(o + L * t);
                    if (proj.x <= 0.002 || proj.x >= 0.998 || proj.y <= 0.002 || proj.y >= 0.998 || proj.z <= 0.05) break;
                    float r = _AGY_AvatarDepth.SampleLevel(sampler_PointClamp, proj.xy, 0).r;
                    if (r <= 1e-6) continue;
                    float dz = proj.z - AGY_LinearEyeDepth(r);
                    // (further from what casts it a shadow is lighter)
                    sum += smoothstep(0.010, 0.050, dz) * (1.0 - smoothstep(0.30, 0.42, dz)) * (1.0 - 0.55 * t / LEN);
                }
                float hit = saturate(sum / 1.7);
                return hit * hit * (3.0 - 2.0 * hit) * (1.0 - smoothstep(20.0, 32.0, eyeDepth));
            }

            bool AvatarAt(float2 uv, float eyeD, float tol)
            {
                float r = _AGY_AvatarDepth.SampleLevel(sampler_PointClamp, uv, 0).r;
                return r > 1e-6 && abs(AGY_LinearEyeDepth(r) - eyeD) < tol;
            }

            // Things between a surface and the lamp that lights it block that lamp (screen-space, short range).
            float LampShadow(float3 p, float3 n, float3 L, float lampDist, float eyeDepth, float2 pixel)
            {
                if (eyeDepth > 24.0 || lampDist < 0.70) return 1.0;
                float rayLen = min(lampDist - 0.50, 1.5);
                if (rayLen < 0.08) return 1.0;
                float jit = AGY_IGN(pixel + 17.0);
                float3 o = p + n * 0.03 + L * 0.03;
                float hit = 0.0;
                const int STEPS = 9;
                for (int s = 0; s < STEPS; s++)
                {
                    float t = rayLen * (s + 0.3 + 0.7 * jit) / STEPS;
                    float3 proj = AGY_ProjectToUV(o + L * t);
                    if (proj.x <= 0.002 || proj.x >= 0.998 || proj.y <= 0.002 || proj.y >= 0.998 || proj.z <= 0.05) break;
                    float raw = RawDepth(proj.xy);
                    if (raw <= 1e-6) continue;
                    float diff = proj.z - AGY_LinearEyeDepth(raw);
                    float thick = 0.10 + t * 0.30;
                    if (diff > 0.03 && diff < thick + 0.14)
                        hit = max(hit, smoothstep(0.03, 0.09, diff) * (1.0 - smoothstep(thick, thick + 0.14, diff)));
                }
                float fade = 1.0 - smoothstep(14.0, 24.0, eyeDepth);
                return 1.0 - hit * 0.78 * fade;
            }

            // Dual-scale soft expanding raindrop ripple rings for outdoor ground puddles
            float RainRingSingle(float2 p, float t, float seed)
            {
                float2 cell = floor(p);
                float2 f = frac(p) - 0.5;
                float h = AGY_Hash12(cell + seed);
                if (h < 0.34) return 0.0;
                float ph = frac(t * (0.85 + h * 0.55) + h * 11.3);
                float2 c = (float2(AGY_Hash12(cell + seed + 3.1), AGY_Hash12(cell + seed + 9.7)) - 0.5) * 0.44;
                float d = length(f - c);
                float rad = ph * 0.44;
                float ring = sin((d - rad) * 44.0) * exp(-abs(d - rad) * 20.0);
                float env = smoothstep(0.0, 0.12, ph) * (1.0 - ph) * (1.0 - ph);
                return ring * env;
            }

            float RainRingDual(float2 xz, float t)
            {
                return RainRingSingle(xz * 4.6, t, 1.7) * 0.55 + RainRingSingle(xz * 7.3 + 5.3, t * 1.18, 17.3) * 0.40;
            }

            // Clean short-range SSR for outdoor rain puddles (reflects lanterns, umbrellas, trees & walls on wet ground!)
            float4 TracePuddleSSR(float3 origin, float3 dir, float2 pixel)
            {
                if (unity_OrthoParams.w > 0.5 || dir.y < 0.01) return 0;
                float stepLen = 0.20;
                float3 rp = origin + dir * (0.12 + stepLen * AGY_IGN(pixel + 83.0));
                for (int i = 0; i < 14; i++)
                {
                    rp += dir * stepLen;
                    float3 s = AGY_ProjectToUV(rp);
                    if (s.z <= 0.05 || s.x <= 0.005 || s.x >= 0.995 || s.y <= 0.005 || s.y >= 0.995) return 0;
                    float raw = RawDepth(s.xy);
                    if (raw <= 1e-6) { stepLen *= 1.24; continue; }
                    float diff = s.z - AGY_LinearEyeDepth(raw);
                    if (diff > 0.0)
                    {
                        float maxThick = stepLen * 1.65 + 0.24;
                        if (diff > maxThick) return 0;
                        float2 e = min(s.xy, 1.0 - s.xy);
                        float edgeFade = saturate(min(e.x, e.y) * 8.0);
                        float thickFade = smoothstep(maxThick, maxThick * 0.20, diff);
                        float distFade = 1.0 - smoothstep(8.0, 22.0, length(rp - origin));
                        float3 c = _BlitTexture.SampleLevel(sampler_LinearClamp, s.xy, 0).rgb;
                        return float4(c, edgeFade * thickFade * distFade * 0.78);
                    }
                    stepLen *= 1.24;
                }
                return 0;
            }

            // All-Surface Outdoor Rain Wetness (mirror puddles + SSR + splash rings on flat ground; damp sheen on roofs/bark/rocks!)
            float3 WetSurfaces(float3 col, float3 p, float3 n, float3 V, float dist, float2 pixel, float t, float isSmoothFlat, float open)
            {
#if !defined(AGY_WX)
    return col; // no rain, snow, wet ground or fireworks: compiled out (the code below returns this too)
#endif
                if (_AGY_RuntimeFlags.x < 0.5) return col;
                // Only what the rain can reach gets wet.
                float wet = saturate(_AGY_AtmoParams.w * _AGY_RuntimeTune.y) * smoothstep(0.40, 0.88, open);
                if (wet > 0.01 && _AGY_CoverP0.w > 1.5)
                {
                    // A gap between two roofs is still shelter: test a wide neighbourhood (smooth, no texel steps).
                    float2 cuvW = (p.xz - _AGY_CoverP0.xy) * _AGY_CoverP0.z + 0.5;
                    wet *= smoothstep(0.45, 0.85, AGY_CoverOpen(cuvW, 4.2, _AGY_CoverP1.x - (p.y + 0.3)));
                }
                if (wet <= 0.01) return col;

                float upMask = smoothstep(0.55, 0.90, n.y);
                // Keep mirror puddles strictly near actual floor/ground height (keeps tabletops & elevated roofs from turning into puddles,
                // while still giving tabletops, umbrellas, wood roofs, and barrels subtle damp rain darkening & specular sheen!)
                float relGround = p.y - _AGY_MistParams.y;
                float nearFloor = smoothstep(0.75, 0.25, relGround) * smoothstep(-2.4, -0.25, relGround);
                float flatGround = isSmoothFlat * nearFloor * upMask;

                float pn = AGY_Noise(p.xz * 0.085).b * 0.52 + AGY_Noise(p.xz * 0.24 + 0.41).r * 0.30 + AGY_Noise(p.xz * 0.62 + 0.17).g * 0.18;
                float puddle = smoothstep(0.38, 0.66, pn) * flatGround * wet * smoothstep(0.80, 0.97, open) * smoothstep(0.86, 0.97, n.y);
                float sideStreak = AGY_Noise(float2(p.x * 3.2 + p.z * 3.2, p.y * 0.55 + t * 0.55)).r;

                // Wet porous darkening (wet sand/wood/stone visibly darken and become richer in rain without turning pitch-black!)
                float darken = lerp(0.80, lerp(0.74, 0.58, puddle), upMask);
                col *= lerp(1.0, darken, wet * (0.55 + 0.35 * upMask));

                float2 grain = (AGY_Noise(p.xz * 2.2).rb - 0.5) * 0.045 * (1.0 - puddle * 0.90);
                float3 nw = flatGround > 0.20
                    ? normalize(lerp(n, float3(0, 1, 0), (0.35 + 0.63 * puddle) * flatGround) + float3(grain.x, 0, grain.y) * flatGround)
                    : normalize(n + float3(0, (sideStreak - 0.5) * 0.045, 0));

                float nearF = saturate(1.0 - dist / 24.0);
                float splashRing = 0.0;
                if (nearF > 0.01 && puddle > 0.12)
                {
                    float r0 = RainRingDual(p.xz, t);
                    float rx = RainRingDual(p.xz + float2(0.024, 0), t);
                    float rz = RainRingDual(p.xz + float2(0, 0.024), t);
                    float2 rs = float2(rx - r0, rz - r0) / 0.024 * (0.014 * nearF * puddle);
                    nw = normalize(nw + float3(-rs.x, 0, -rs.y));
                    splashRing = saturate(max(r0, 0.0) * 1.10) * nearF * puddle * wet;
                }

                float3 R = reflect(-V, nw);
                R.y = max(R.y, 0.02);
                float3 refl = AGY_EvaluateSky(R, pixel, false);
                if (puddle > 0.18 && dist < 24.0)
                {
                    float4 ssr = TracePuddleSSR(p + float3(0, 0.03, 0), R, pixel);
                    refl = lerp(refl, ssr.rgb, ssr.a);
                }

                int count = (int)_AGY_GlowParams.x;
                float3 lampSpec = 0;
                float3 ringLight = _AGY_AmbCol.rgb * 0.55 + _AGY_CelestialCol.rgb * 0.25;
                float specExp = lerp(16.0, lerp(28.0, 160.0, puddle), flatGround);
                for (int i = 0; i < count; i++)
                {
                    float3 toL = _AGY_GlowPos[i].xyz - p;
                    float d2 = dot(toL, toL);
                    float mr = min(_AGY_GlowPos[i].w * 2.0, 9.0);
                    if (d2 > mr * mr || _AGY_GlowAux[i].x <= 0.001) continue;
                    float3 L = toL * rsqrt(d2 + 0.06);
                    float ndl = saturate(dot(nw, L) * 0.85 + 0.15);
                    if (ndl <= 0.001) continue;
                    float3 H = normalize(L + V);
                    float sp = pow(saturate(dot(nw, H)), specExp) * ndl;
                    float att = saturate(1.0 - d2 / (mr * mr));
                    float wAtt = att * att / (1.0 + d2 * 0.06);
                    float3 lc = _AGY_GlowCol[i].rgb;
                    lc = lerp(lc / max(max(lc.r, max(lc.g, lc.b)), 1e-3), float3(1.0, 0.74, 0.46), 0.5);
                    lampSpec += lc * (sp * wAtt);
                    ringLight += lc * (wAtt * 0.30);
                }

                // Realistic wet Fresnel that remains clearly visible even at top-down 35-50 degree gameplay angles!
                float nv = saturate(dot(V, nw));
                float fres = lerp(0.05 + 0.18 * puddle, 0.72, pow(1.0 - nv, 3.2));
                float propGloss = lerp(0.18 + 0.12 * sideStreak, 0.30, upMask);
                float gloss = lerp(propGloss, lerp(0.28, 0.78, puddle), flatGround);
                float k = saturate(fres * gloss) * wet * 0.72;
                float3 outCol = lerp(col, refl, k * lerp(0.28, 1.0, flatGround));
                // Lamp glints only on wet ground, and never brighter than lamp-lit surfaces get.
                float topW = _AGY_LampBase.w > 0.01 ? _AGY_LampBase.w : 0.4;
                outCol += min(lampSpec, 1.2) * (wet * gloss * flatGround * topW * 0.85 * saturate(_AGY_GlowParams.y * 1.5));
                outCol += ringLight * (splashRing * 0.12);
                return outCol;
            }

            // 24-Step Real URP Shadow-Mapped Volumetric Light Shafts
            // (VolumetricLightShafts lives in AGY_RuntimeCommon.hlsl: the sea needs it too, for the sky it meets at the horizon)

            // 6-Layer 3D World-Space Anti-Aliased Fine Rain (outdoor only, zero dotted lines!)

            float3 RainGroundMist(float3 ro, float3 rd, float sceneDist, float t)
            {
#if !defined(AGY_WX)
    return 0; // no rain, snow, wet ground or fireworks: compiled out (the code below returns this too)
#endif
                if (_AGY_RuntimeFlags.x < 0.5) return 0;
                float rain = saturate(_AGY_AOTint.w * _AGY_RuntimeTune.y);
                if (rain <= 0.05 || sceneDist > 45.0) return 0;
                float3 p = ro + rd * sceneDist;
                float relY = p.y - _AGY_MistParams.y;
                float lowH = exp(-max(relY + 0.05, 0.0) * 2.2) * smoothstep(-0.3, 0.05, relY);
                if (lowH < 0.01) return 0;
                float wisp = 0.65 + 0.35 * AGY_Noise(p.xz * 0.22 + float2(0.03, 0.02) * t).b;
                float distW = smoothstep(2.5, 14.0, sceneDist);
                float3 mistCol = float3(0.06, 0.08, 0.13);
                int lOff, count;
                AGY_LampCell(p, lOff, count);
                for (int q = 0; q < count; q++)
                {
                    int i = AGY_LampAt(lOff, q);
                    float3 dl = _AGY_GlowPos[i].xyz - p;
                    float d2 = dot(dl, dl);
                    float lr = _AGY_GlowPos[i].w * 0.9;
                    if (d2 < lr * lr)
                    {
                        float w = 1.0 - d2 / (lr * lr);
                        mistCol += _AGY_GlowCol[i].rgb * (w * w * 0.10);
                    }
                }
                return mistCol * (lowH * wisp * distW * rain * 0.28);
            }

            float RainVeil(float3 rd, float t)
            {
                float az = atan2(rd.x, rd.z);
                float a = AGY_Noise(float2(az * 6.5 + rd.y * 0.45, rd.y * 0.12 + t * 0.24)).g;
                float b = AGY_Noise(float2(az * 12.0 - rd.y * 0.75 + 0.37, rd.y * 0.18 + t * 0.38)).b;
                return saturate(a * 0.58 + b * 0.52 - 0.34);
            }

            float3 AirMotes(float3 ro, float3 rd, float sceneDist, float t)
            {
                if (_AGY_RuntimeFlags.x < 0.5 || _AGY_AOTint.w > 0.25) return 0;
                float3 sum = 0;
                const float depths[2] = { 5.2, 10.5 };
                for (int k = 0; k < 2; k++)
                {
                    float dl = depths[k];
                    if (sceneDist < dl) continue;
                    float3 pos = ro + rd * dl;
                    if (pos.y < 0.3 || pos.y > 4.2) continue;

                    float3 cell = floor(pos * 1.15);
                    float h = AGY_Hash13(cell + k * 23.1);
                    if (h < 0.935) continue;

                    float3 offset = float3(
                        0.25 + 0.50 * sin(t * 0.45 + h * 40.0),
                        0.25 + 0.50 * cos(t * 0.38 + h * 61.0),
                        0.25 + 0.50 * sin(t * 0.51 + h * 83.0));
                    float3 motePos = (cell + offset) / 1.15;
                    float3 toM = motePos - ro;
                    float proj = dot(toM, rd);
                    if (proj < 1.5 || proj > sceneDist - 0.3) continue;
                    float3 diff = ro + rd * proj - motePos;
                    float d2 = dot(diff, diff);
                    float glow = exp(-d2 / 0.00055);
                    if (glow < 0.01) continue;

                    float pulse = 0.55 + 0.45 * sin(t * (1.8 + h * 2.5) + h * 90.0);
                    float isNight = _AGY_CelestialDir.w;
                    float3 mCol = isNight > 0.5
                        ? float3(1.15, 0.90, 0.42) * 0.48
                        : _AGY_CelestialCol.rgb * (0.28 * AGY_SunVisibility(motePos));
                    sum += mCol * (glow * pulse);
                }
                return sum;
            }

            // Snow lying on what is open to the sky and faces up: ground, roofs, tabletops, leaves. It takes the light the
            // place already has (so shadows still lie across it): a few times brighter than what it lies on, nearly white.
            float3 SnowCover(float3 col, float3 p, float3 n, float open, float keep, float flat, inout float allow)
            {
#if !defined(AGY_WX)
    return col; // no rain, snow, wet ground or fireworks: compiled out (the code below returns this too)
#endif
                float snow = saturate(AGY_Wx().x);
                if (snow <= 0.01 || _AGY_RuntimeFlags.x < 0.5) return col;
                // (snow drifts in further than rain falls: under the edge of a tree or an awning there is still some)
                float amt = snow * smoothstep(0.25, 0.70, open) * (1.0 - keep);
                if (amt > 0.01 && _AGY_CoverP0.w > 1.5)
                {
                    float2 cuvW = (p.xz - _AGY_CoverP0.xy) * _AGY_CoverP0.z + 0.5;
                    amt *= smoothstep(0.30, 0.75, AGY_CoverOpen(cuvW, 2.0, _AGY_CoverP1.x - (p.y + 0.3)));
                }
                // none where the sea washes (a beach lies only a hand above the water: the line is drawn just under its level sand)
                amt *= smoothstep(0.030, 0.060, p.y - AGY_Wx().w);
                if (amt <= 0.01) return col;
                // Level ground lies under a full cover. Leaves, cloth and rails carry it only where they face up, in patches.
                float patch = AGY_Noise(p.xz * 0.11).r * 0.6 + AGY_Noise(p.xz * 0.47 + 0.3).g * 0.4;
                float k = amt * smoothstep(lerp(0.66, 0.42, flat), lerp(0.92, 0.78, flat), n.y + (patch - 0.5) * lerp(0.44, 0.24, flat));
                if (k <= 0.005) return col;
                // Snow is white: it shows the light of the place, not the colour of what lies under it. That light is the game's
                // own: its sky light everywhere, and its sun or moon where they reach. (A level taken from the sky's white, or
                // from the ground under the snow, gave grey snow by day: no lighter than the sand it lay on.)
                float sun = AGY_SunVisibility(p + n * 0.05);
                float3 shadeW = max(_AGY_AmbCol.rgb, 0.004);
                float3 sc = 0.92 * (shadeW + _MainLightColor.rgb * (0.75 * sun));
                // (never duller than what it lies on, and never glaring)
                float mC = max(col.r, max(col.g, col.b)), sM = max(sc.r, max(sc.g, sc.b));
                sc *= clamp(sM, mC * 1.20, max(mC * 2.2, AGY_TopLevel())) / max(sM, 1e-4);
                sc *= 0.93 + 0.12 * AGY_Noise(p.xz * 1.9).b;                       // small drifts and hollows
                allow = max(allow, max(sc.r, max(sc.g, sc.b)) * k);
                return lerp(col, sc, k);
            }

            // x: 1 while the mod's sea is drawn, yz: its centre (xz), w: the largest height its waves reach either way.
            float4 _AGY_SeaSkip;

            float4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 texel = 1.0 / _ScaledScreenParams.xy;
                float4 src = _BlitTexture.SampleLevel(sampler_PointClamp, uv, 0);
                float raw = RawDepth(uv);

                float3 ro = _WorldSpaceCameraPos;
                bool isSky = raw <= 1e-6;
                float3 p = AGY_WorldFromDepth(uv, isSky ? 1e-4 : raw);
                float3 rv = p - ro;
                float dist = length(rv);
                float3 rd = rv / max(dist, 1e-4);
                float3 V = -rd;
                float3 col = src.rgb;
                float skyVis = 1.0, lampAllow = 0.0;
                float3 lampBody = float3(0.0, 0.0, 0.0);

                // Open sea. The sea surface is drawn after this pass and, over open water, it replaces the pixel entirely
                // (it returns alpha 0 with Blend One SrcAlpha, and its refraction and reflections read the picture copied
                // before this pass). Whatever this pass computes there is never seen, so it is skipped -- only where it is
                // certain the sea will take its open-water path: the bed (or the empty sky) lies far below the lowest the
                // water can stand, the ray meets the surface inside the sea mesh, and that meeting point is off the top-down
                // room map (so the sea cannot pick its shore/wet-sand path there).
                if (_AGY_SeaSkip.x > 0.5 && rd.y < -0.004)
                {
                    float A = _AGY_SeaSkip.w;
                    float meshMid = _AGY_WaterDir.w + _AGY_WaterOptics.w * 1.32;
                    float maxHigh = _AGY_WaterDir.w + _AGY_WaterOptics.w * 1.24;
                    float deepY = min(maxHigh - _AGY_WaterOptics.w * 8.2 * 1.6, meshMid - A) - 1.0;
                    if (ro.y > meshMid + A + 0.05 && (isSky || p.y < deepY))
                    {
                        float3 h0 = ro + rd * ((meshMid + A - ro.y) / rd.y);
                        float3 h1 = ro + rd * ((meshMid - A - ro.y) / rd.y);
                        float rMax = 400.0 - A * 0.3 - 2.0;
                        bool inSea = length(h0.xz - _AGY_SeaSkip.yz) < rMax && length(h1.xz - _AGY_SeaSkip.yz) < rMax;
                        bool offMap = _AGY_CoverP0.w < 0.5;
                        if (!offMap && _AGY_CoverP0.z > 1e-5)
                        {
                            float halfE = 0.498 / _AGY_CoverP0.z;
                            float2 rc = abs(ro.xz - _AGY_CoverP0.xy);
                            float2 hc = abs(h0.xz - _AGY_CoverP0.xy);
                            // camera inside the map and the ray already outside it where it enters the surface band:
                            // from there on it never comes back over the map
                            offMap = max(rc.x, rc.y) < halfE && max(hc.x, hc.y) > halfE + A * 0.3 + 1.5;
                        }
                        if (inSea && offMap) return src;
                    }
                }
                float3 dbgE = 0, dbgN = 0, dbgO = 0;
                float dbgAvatar = 0.0;

                if (!isSky)
                {
                    float isSmoothFlat, edgeClean;
                    float3 n = SceneNormal(uv, texel, p, raw, isSmoothFlat, edgeClean);
                    float eyeD = AGY_LinearEyeDepth(raw);

                    // Characters: scene depth only gives flat facets for them, so they take light without direction
                    // and are left alone by AO, contact shadows and wetness (their form is the game's own toon shading).
                    bool isAvatar = false;
                    if (_AGY_AvatarP.x > 0.5)
                    {
                        float tol = 0.02 + eyeD * 0.012;
                        float2 at = _AGY_AvatarP.zw;
                        isAvatar = AvatarAt(uv, eyeD, tol) || AvatarAt(uv + float2(at.x, 0), eyeD, tol) || AvatarAt(uv - float2(at.x, 0), eyeD, tol)
                                || AvatarAt(uv + float2(0, at.y), eyeD, tol) || AvatarAt(uv - float2(0, at.y), eyeD, tol);
                    }
                    dbgAvatar = isAvatar ? 1.0 : 0.0;

                    // Protect self-lit lamps, lanterns, monitors, TVs, and neon strips from AO / contact-shadow darkening
                    float maxC = max(col.r, max(col.g, col.b));
                    float emitProtect = smoothstep(0.72, 1.45, maxC);
                    float aoProtect = isAvatar ? 1.0 : max(emitProtect, 1.0 - edgeClean);

                    col = ApplyDualScaleGTAO(col, uv, i.pos.xy, p, n, eyeD, aoProtect);

                    if (_AGY_AtmoParams.x > 0.001)
                    {
                        // Sun contact shadows belong to what the sun reaches: not to beams and walls under a roof.
                        float sunOpen = AGY_SkyVis(p, isAvatar ? float3(0, 1, 0) : n);
                        float cKeep = max(aoProtect, 1.0 - smoothstep(0.15, 0.60, sunOpen));
                        float cSh = 1.0;
                        [branch] if (cKeep < 0.985 && _AGY_CelestialDir.w < 0.5)
                        {
                            // Only where the sun itself falls: on a wall the sun does not reach there is no sun shadow to refine
                            // (it drew dotted grey shapes on the walls of a room, also behind the character).
                            float sunHere = AGY_SunVisibility(p + n * 0.04);
                            if (sunHere > 0.02) cSh = lerp(1.0, lerp(ContactShadow(p, n, eyeD, i.pos.xy), 1.0, cKeep), sunHere);
                        }
                        col *= lerp(_AGY_AOTint.rgb * 0.35 + 0.06, float3(1, 1, 1), cSh);
                    }
                    float occ = saturate(AGY_Luma(col) / max(AGY_Luma(src.rgb), 1e-4));
                    dbgN = n * 0.5 + 0.5; dbgO = float3(occ, edgeClean, emitProtect);

                    if (!isAvatar && emitProtect < 0.5)
                    {
                        // only where the key light falls (no second shadow inside a tree's), and soft under a rain sky
                        float sunK = AGY_SunVisibility(p + n * 0.04) * (1.0 - _AGY_SkyZenith.w * 0.80);
                        // the same step a tree's shadow makes here: the key light gone, the place's own light left
                        float3 keyC = _MainLightColor.rgb * saturate(dot(n, AGY_KeyDir()));
                        // (where no key light falls the character's shadow changes nothing: its march is not run there)
                        [branch] if (sunK > 0.0 && max(keyC.r, max(keyC.g, keyC.b)) > 0.0)
                        {
                            float aSh = AvatarCastShadow(p, n, eyeD, i.pos.xy);
                            if (aSh > 0.01)
                            {
                                aSh *= sunK;
                                float3 ambC = max(_AGY_AmbCol.rgb, 0.004);
                                col *= lerp(float3(1, 1, 1), ambC / (ambC + keyC), aSh * 0.78);
                            }
                        }
                    }

                    // ---- What is under a roof gets less sky light, and what is left of it is cooler.
                    skyVis = AGY_SkyVis(p, isAvatar ? float3(0, 1, 0) : n);
                    // A character standing in a roofed place belongs to that place's light, also in a gap between roofs.
                    if (isAvatar && _AGY_CoverP0.w > 1.5)
                    {
                        float2 cuv = (p.xz - _AGY_CoverP0.xy) * _AGY_CoverP0.z + 0.5;
                        float wide = AGY_CoverOpen(cuv, 4.6, _AGY_CoverP1.x - (p.y + 0.3));
                        skyVis = min(skyVis, lerp(0.30, 1.0, smoothstep(0.30, 0.85, wide)));
                    }
                    float under = (1.0 - skyVis) * (1.0 - emitProtect);
                    // (the game's own colours under a roof are kept as the game drew them: greying and darkening them here
                    //  took away the room's violet night tone and every object's own colour)

                    // ---- Lamp light: each lamp lights what is around it.
                    float lampOpen = _AGY_LampDay.x * smoothstep(0.80, 0.95, skyVis);
                    // (snow is laid before the lamps are worked out, so that a lamp lights the snow)
                    if (!isAvatar) col = SnowCover(col, p, n, skyVis, smoothstep(1.6, 2.6, maxC / AGY_TopLevel()) * _AGY_CelestialDir.w, isSmoothFlat, lampAllow);
                    // The show's light falls on whatever is under the open sky.
                    col += col * AGY_FireworksFlash(_AGY_AmbCol.w) * (0.38 * skyVis);
                    if (_AGY_GlowParams.y > 0.001 && lampOpen < 0.995)
                    {
                        float3 E, domE, domDir; float domDist;
                        // A room full of lamps settles lower than a single lantern outside: lit, but still night.
                        float roomK = 1.0 - smoothstep(0.20, 0.80, skyVis);
                        // (a character at the open edge of a room is lit at nearly the room's level, not at that of a lantern in the open:
                        //  it stood out brighter than everything around it)
                        float lampIn = lerp(1.0, _AGY_LampDay.y, isAvatar ? max(roomK, 0.70) : roomK);
                        AGY_LampLight(p, isAvatar ? float3(0, 0, 0) : n, lampIn, E, domE, domDir, domDist);
                        E *= 1.0 - lampOpen; domE *= 1.0 - lampOpen;
                        if (isAvatar) E *= 1.25;
                        dbgE = E;
                        // A lamp's own body (shade, glass, bulb) glows in the lamp's colour. Its outside faces away from the light
                        // inside it, so it got none of that light: a dull white or grey thing that lit everything but itself.
                        if (!isAvatar) lampBody = g_AGY_LampBody * (1.0 - lampOpen);
                        float eM = max(E.r, max(E.g, E.b));
                        if (eM > 0.002)
                        {
                            float domM = max(domE.r, max(domE.g, domE.b));
                            // (a surface turned away from the lamp, dot <= 0.06, gets none of this: its march is not run)
                            if (!isAvatar && domM > 0.008 && dot(n, domDir) > 0.06)
                                E -= domE * ((1.0 - LampShadow(p, n, domDir, domDist, eyeD, i.pos.xy)) * 0.85 * smoothstep(0.008, 0.035, domM) * smoothstep(0.06, 0.32, dot(n, domDir)));
                            eM = max(max(E.r, max(E.g, E.b)), 1e-5);
                            float3 ec = E / eM;
                            // A lamp is measured against the light its place already has: beside it things are a few times
                            // brighter than the room, and that falls away with distance. (Adding a fixed amount of light to a guessed
                            // surface colour lifted every surface to one level: a room that was only brighter, and flat.)
                            const float GMAX = 5.0;
                            float G = GMAX * (1.0 - exp(-eM * (20.0 / GMAX)));
                            float topD = _AGY_LampBase.w > 0.01 ? _AGY_LampBase.w : 0.35;
                            // Things that glow by themselves are sources, not receivers.
                            float recv = (1.0 - smoothstep(topD * 1.05, topD * 1.7, maxC)) * (1.0 - emitProtect);
                            G *= recv * lerp(1.0, occ, 0.40);
                            // Characters have the game's own light and keep it: lamp light only tints them a little.
                            if (isAvatar) G *= 0.25;
                            else
                            {
                                // In the moon's shadow a place has only its ambient light, so the same lamp counts for far more
                                // there than on moonlit ground: that is what makes a pool of lamp light in the dark. Only where
                                // the picture really is dark: a room lit by the game's own lamps is not boosted.
                                float ambL = max(AGY_Luma(_AGY_AmbCol.rgb), 0.004);
                                float keyL = AGY_Luma(_MainLightColor.rgb) * 0.6;
                                float boost = clamp((ambL + keyL) / ambL, 1.0, 6.0);
                                float vis = 0.25 * (AGY_SunVisibility(p + float3(0.05, 0.02, 0.0)) + AGY_SunVisibility(p + float3(-0.05, 0.02, 0.0))
                                                  + AGY_SunVisibility(p + float3(0.0, 0.02, 0.05)) + AGY_SunVisibility(p + float3(0.0, 0.02, -0.05)));
                                float darkK = 1.0 - smoothstep(topD * 0.06, topD * 0.25, maxC);
                                G *= 1.0 + (boost - 1.0) * (1.0 - vis) * darkK * _AGY_CelestialDir.w;
                            }
                            // The lamp's colour as seen against the colour of the place's own light (violet at night).
                            float3 ah = clamp(_AGY_LampBase.rgb / max(AGY_Luma(_AGY_LampBase.rgb), 1e-4), 0.55, 2.4);
                            float3 tint = ec / ah;
                            tint /= max(AGY_Luma(tint), 1e-3);
                            // The place's own light and the lamp's are combined the way the shader packs do it (root of the sum of
                            // squares, per colour): nothing the game drew is taken away, the lamp only adds, and it adds most in
                            // the colours the place's own light is weak in. Beside the lamp its warm colour takes over; a little
                            // further out the room's own colour is back.
                            float m0 = max(col.r, max(col.g, col.b));
                            // A lamp adds the same light to everything near it, so on what is already bright (a pale wall in a
                            // room the game lights itself) it changes little, and on what is dark it changes a lot. Without this a
                            // lit room's walls and ceiling went orange over half their width.
                            // (a lamp's own shade or glass is not a wall beside it: it keeps its full glow)
                            float bodyK = saturate(max(lampBody.r, max(lampBody.g, lampBody.b)) * 3.0);
                            // (under a roof, that is: there the game's own room lights already carry the lamps' light.
                            //  A lantern on open ground is the only warm light its place has, and keeps its whole pool.)
                            G /= 1.0 + m0 / (0.12 * topD) * (1.0 - bodyK) * roomK;
                            float3 gt = G * tint;
                            float3 lit = col * sqrt(1.0 + gt * gt);
                            // Roll off towards the top instead of clipping. What the game drew brighter than that stays as it is.
                            float m = max(lit.r, max(lit.g, lit.b));
                            float cap = max(topD * (isAvatar ? 0.92 : 1.0), m0);
                            float knee = cap * 0.55;
                            if (m > knee && m > 1e-4)
                            {
                                float mm = knee + (cap - knee) * (1.0 - exp(-(m - knee) / max(cap - knee, 1e-4)));
                                mm = max(mm, min(m, m0));
                                lit *= mm / m;
                                // Right beside the lamp the light is warm white, not a flat saturated orange.
                                float hot = smoothstep(knee, cap, mm) * saturate((m - m0) / max(m, 1e-4));
                                lit = lerp(lit, mm * float3(1.0, 0.86, 0.68), hot * 0.45 * (1.0 - bodyK));
                            }
                            col = lit;
                            lampAllow = max(col.r, max(col.g, col.b));
                        }
                    }

                    if (!isAvatar) col = WetSurfaces(col, p, n, V, dist, i.pos.xy, _AGY_AmbCol.w, isSmoothFlat, skyVis);

                    // Surfaces that are only lit stay under the level where the game's bloom starts: only real
                    // light sources glow. (A large white wall under the moon must not flare.)

                    // Surface diffuse lighting is handled strictly by Real Unity Lights (which respect RoomLightMask & cast soft shadows),
                    // never by screen-space deferred lampDiff (which ignores avatar layers & stacks across lights!).
                    if (skyVis > 0.02) col += RainGroundMist(ro, rd, dist, _AGY_AmbCol.w) * skyVis;

                    float4 fog = AGY_AtmosphereFog(ro, rd, dist);
                    // Rain at dusk: over land the mist is grey rain haze. (In the warm horizon colour, far grass and hills turned
                    // sand-brown, like a dust storm. The sea keeps its own warm haze: it is drawn by the water.)
                    if (_AGY_AOTint.w > 0.05 && _AGY_Dusk > 0.5)
                    {
                        fog.rgb = lerp(fog.rgb, AGY_Luma(fog.rgb) * float3(0.70, 0.72, 0.80), 0.85);
                        fog.a *= 0.80;
                    }
                    // (far land stays readable: at a clear sunset the haze toward the sun flattened hills and trees into one pale
                    //  band, and in daytime rain it wiped out everything past some 40 m)
                    else if (_AGY_Dusk > 0.5) fog.a *= 0.88;
                    else if (_AGY_AOTint.w > 0.05 && _AGY_CelestialDir.w < 0.5) fog.a *= 0.76;
                    float preFogLum = AGY_Luma(col);
                    col = lerp(col, fog.rgb, fog.a);

                    // Night non-brightening guard: aerial fog/atmosphere may darken or cool-tint distant scenery,
                    // but can NEVER brighten distant hills, walls, or avatars above their pre-fog luminance!
                    if (_AGY_CelestialDir.w > 0.5)
                    {
                        float postFogLum = AGY_Luma(col);
                        if (postFogLum > preFogLum && postFogLum > 1e-4)
                            col *= preFogLum / postFogLum;
                    }
                }
#if defined(AGY_WX)
                else if (_AGY_RuntimeFlags.x > 0.5 && _AGY_MistParams.w > 0.005)
                {
                    float rvAmt = RainVeil(rd, _AGY_AmbCol.w) * _AGY_MistParams.w * 0.42 * saturate(1.0 - rd.y * 2.6);
                    // Rain falling in the distance: soft, slightly darker shafts under the cloud, not bright curtains.
                    col *= 1.0 - 0.22 * rvAmt;
                }
#endif

                float effDist = isSky ? 32.0 : dist;
                float brightGuard = 1.0 - smoothstep(0.50, 0.80, max(col.r, max(col.g, col.b)));
                col += VolumetricLightShafts(ro, rd, effDist, i.pos.xy, isSky) * lerp(0.35, 1.0, brightGuard);
                col += AGY_GlowInAir(ro, rd, isSky ? 300.0 : dist) * brightGuard;
                // By day a streak is a fixed step lighter than whatever is behind it, so rain reads the same against any sky.
                {
                    // (what lies under the sea surface is covered by the sea, which draws its own rain)
                    float3 rs = 0;
                    if (isSky || AGY_WorldFromDepth(uv, raw).y > _AGY_MistParams.y - 0.06) rs = WorldRainStreaks(ro, rd, isSky ? 300.0 : dist, _AGY_AmbCol.w) * (isSky ? 1.0 : lerp(lerp(0.03, 1.0, smoothstep(0.25, 0.85, skyVis)), 1.0, smoothstep(10.0, 26.0, dist)));
                    {
                        float bodyM = max(lampBody.r, max(lampBody.g, lampBody.b));
                        if (bodyM > 0.02)
                        {
                            // only what is light-coloured in the game's own picture (glass, shade, bulb), not a dark frame or a leaf
                            float sM = max(src.r, max(src.g, src.b));
                            float bk = saturate(bodyM * 1.5) * smoothstep(0.20, 0.55, sM);
                            float tgt = max(max(col.r, max(col.g, col.b)), min(_AGY_Guard.x * 1.12, pow(max(_AGY_Guard.x, 0.05), 2.2) * 2.8));
                            float3 bc = lampBody / bodyM;
                            col = lerp(col, bc * tgt, bk * 0.92);
                            lampAllow = max(lampAllow, max(col.r, max(col.g, col.b)));
                        }
                    }
                    col = AGY_RainOver(col, rs, isSky);
                    if (isSky || AGY_WorldFromDepth(uv, raw).y > _AGY_MistParams.y - 0.06)
                    {
                        float4 sn = WorldSnow(ro, rd, isSky ? 300.0 : dist, _AGY_AmbCol.w);
                        col = col * (1.0 - sn.a) + sn.rgb;
                    }
                }
                col += AirMotes(ro, rd, isSky ? 300.0 : dist, _AGY_AmbCol.w);

                {
                    // Whatever was added above (fog, shafts, halos, reflections) may not push a pixel past the game's
                    // bloom threshold unless the game itself already drew it that bright.
                    float srcMax = max(src.r, max(src.g, src.b));
                    float lim = max(max(srcMax, lampAllow), min((_AGY_Guard.w > 0.01 ? _AGY_Guard.w : 0.6) * 1.30, pow(max(_AGY_Guard.x, 0.05), 2.2) * 2.2));
                    float cm = max(col.r, max(col.g, col.b));
                    if (cm > lim) col *= lim / cm;
                }
                if (_AGY_CoverP1.w > 0.5 && !isSky)
                {
                    if (_AGY_CoverP1.w < 1.5) col = skyVis * 0.35;
                    else if (_AGY_CoverP1.w < 2.5) col = dbgE;
                    else if (_AGY_CoverP1.w < 3.5) col = saturate((AGY_CoverHeight(p.xz) - p.y) * 0.25) * float3(0.4, 0.1, 0.0) + 0.05;
                    else if (_AGY_CoverP1.w < 4.5) col = lerp(src.rgb * 0.5, float3(0.5, 0.05, 0.05), dbgAvatar);
                    else if (_AGY_CoverP1.w < 5.5) col = src.rgb / max(_AGY_LampBase.rgb, 0.003) * 0.25;
                    else if (_AGY_CoverP1.w < 6.5) col = dbgN;
                    else if (_AGY_CoverP1.w < 7.5) col = dbgO;
                    else col = dbgE;
                }
                return float4(max(col, 0.0), src.a);
            }
            ENDHLSL
        }

        // Turns the top-down cover map into blurred depth moments (see AGY_SkyVis).
        Pass
        {
            Name "AGYCoverMoments"
            HLSLPROGRAM
            #pragma vertex vertM
            #pragma fragment fragM
            #pragma only_renderers d3d11
            #pragma target 4.5
            #include "AGY_RuntimeCommon.hlsl"

            struct v2fm
            {
                float4 pos : SV_Position;
                float2 uv  : TEXCOORD0;
            };

            v2fm vertM(uint id : SV_VertexID)
            {
                v2fm o;
                float2 p = float2((id << 1) & 2, id & 2);
                o.pos = float4(p * 2.0 - 1.0, 1.0, 1.0);
                o.uv = float2(p.x, 1.0 - p.y);
                return o;
            }

            float4 fragM(v2fm i) : SV_Target
            {
                float2 t = 0.5 / 1024.0;
                float m1 = 0.0, m2 = 0.0;
                for (int k = 0; k < 4; k++)
                {
                    float2 o = float2((k & 1) ? t.x : -t.x, (k & 2) ? t.y : -t.y);
                    float d = max((1.0 - _AGY_CoverTex.SampleLevel(sampler_PointClamp, i.uv + o, 0).r) * _AGY_CoverP1.y, _AGY_CoverP2.x);
                    m1 += d; m2 += d * d;
                }
                return float4(m1 * 0.25, m2 * 0.25, 0.0, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
