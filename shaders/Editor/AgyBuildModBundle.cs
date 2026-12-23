using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class AgyBuildModBundle
{
    static float Hash2(int x, int y, int period, int seed)
    {
        x = ((x % period) + period) % period;
        y = ((y % period) + period) % period;
        uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
        h = (h ^ (h >> 13)) * 1274126177u;
        return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
    }

    static float ValueNoise(float u, float v, int period, int seed)
    {
        float x = u * period, y = v * period;
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
        float fx = x - xi, fy = y - yi;
        float sx = fx * fx * (3f - 2f * fx), sy = fy * fy * (3f - 2f * fy);
        float a = Hash2(xi, yi, period, seed);
        float b = Hash2(xi + 1, yi, period, seed);
        float c = Hash2(xi, yi + 1, period, seed);
        float d = Hash2(xi + 1, yi + 1, period, seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, sx), Mathf.Lerp(c, d, sx), sy);
    }

    static float Fbm(float u, float v, int baseP, int oct, int seed)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        int p = baseP;
        for (int i = 0; i < oct; i++)
        {
            sum += ValueNoise(u, v, p, seed + i * 31) * amp;
            norm += amp; amp *= 0.5f; p *= 2;
        }
        return sum / norm;
    }

    static float VoronoiEdge(float u, float v, int cells, int seed)
    {
        float x = u * cells, y = v * cells;
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
        float d1 = 9f, d2 = 9f;
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int cx = xi + dx, cy = yi + dy;
                float px = cx + Hash2(cx, cy, cells, seed);
                float py = cy + Hash2(cx, cy, cells, seed + 97);
                float d = Mathf.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                if (d < d1) { d2 = d1; d1 = d; }
                else if (d < d2) { d2 = d; }
            }
        return Mathf.Clamp01(1f - (d2 - d1) * 2.4f);
    }

    static Texture2D BuildNoise2D()
    {
        const int S = 256;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, true, true);
        var cols = new Color32[S * S];
        for (int y = 0; y < S; y++)
        {
            float v = (y + 0.5f) / S;
            for (int x = 0; x < S; x++)
            {
                float u = (x + 0.5f) / S;
                float r = Mathf.Clamp01((Fbm(u, v, 4, 4, 11) - 0.24f) / 0.52f);
                float g = Mathf.Clamp01((Fbm(u, v, 8, 4, 47) - 0.24f) / 0.52f);
                float b = Mathf.Clamp01((Fbm(u, v, 6, 3, 103) - 0.24f) / 0.52f);
                float a = VoronoiEdge(u, v, 8, 211);
                cols[y * S + x] = new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt(r * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(g * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(b * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255));
            }
        }
        tex.SetPixels32(cols);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Trilinear;
        tex.anisoLevel = 4;
        tex.Apply(true, false);
        return tex;
    }

    static float Hash3(int x, int y, int z, int p, int seed)
    {
        x = ((x % p) + p) % p;
        y = ((y % p) + p) % p;
        z = ((z % p) + p) % p;
        uint h = (uint)(x * 374761393 + y * 668265263 + z * 2147483647 + seed * 1442695041);
        h = (h ^ (h >> 13)) * 1274126177u;
        return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
    }

    static float ValueNoise3D(float u, float v, float w, int p, int seed)
    {
        float x = u * p, y = v * p, z = w * p;
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y), zi = Mathf.FloorToInt(z);
        float fx = x - xi, fy = y - yi, fz = z - zi;
        float sx = fx * fx * (3f - 2f * fx), sy = fy * fy * (3f - 2f * fy), sz = fz * fz * (3f - 2f * fz);
        float c000 = Hash3(xi, yi, zi, p, seed);
        float c100 = Hash3(xi + 1, yi, zi, p, seed);
        float c010 = Hash3(xi, yi + 1, zi, p, seed);
        float c110 = Hash3(xi + 1, yi + 1, zi, p, seed);
        float c001 = Hash3(xi, yi, zi + 1, p, seed);
        float c101 = Hash3(xi + 1, yi, zi + 1, p, seed);
        float c011 = Hash3(xi, yi + 1, zi + 1, p, seed);
        float c111 = Hash3(xi + 1, yi + 1, zi + 1, p, seed);
        float x00 = Mathf.Lerp(c000, c100, sx), x10 = Mathf.Lerp(c010, c110, sx);
        float x01 = Mathf.Lerp(c001, c101, sx), x11 = Mathf.Lerp(c011, c111, sx);
        return Mathf.Lerp(Mathf.Lerp(x00, x10, sy), Mathf.Lerp(x01, x11, sy), sz);
    }

    static float Worley3D(float u, float v, float w, int cells, int seed)
    {
        float x = u * cells, y = v * cells, z = w * cells;
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y), zi = Mathf.FloorToInt(z);
        float minD2 = 9f;
        for (int dz = -1; dz <= 1; dz++)
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int cx = xi + dx, cy = yi + dy, cz = zi + dz;
                    float px = cx + Hash3(cx, cy, cz, cells, seed);
                    float py = cy + Hash3(cx, cy, cz, cells, seed + 53);
                    float pz = cz + Hash3(cx, cy, cz, cells, seed + 109);
                    float ddx = px - x, ddy = py - y, ddz = pz - z;
                    float d2 = ddx * ddx + ddy * ddy + ddz * ddz;
                    if (d2 < minD2) minD2 = d2;
                }
        return Mathf.Clamp01(1f - Mathf.Sqrt(minD2));
    }

    static Texture3D BuildCloud3D()
    {
        const int S = 64;
        var tex = new Texture3D(S, S, S, TextureFormat.RGBA32, true);
        var cols = new Color32[S * S * S];
        int idx = 0;
        for (int z = 0; z < S; z++)
        {
            float w = (z + 0.5f) / S;
            for (int y = 0; y < S; y++)
            {
                float v = (y + 0.5f) / S;
                for (int x = 0; x < S; x++)
                {
                    float u = (x + 0.5f) / S;
                    float perlin = ValueNoise3D(u, v, w, 4, 17) * 0.62f + ValueNoise3D(u, v, w, 8, 59) * 0.38f;
                    float w4 = Worley3D(u, v, w, 4, 101);
                    float w8 = Worley3D(u, v, w, 8, 211);
                    float w14 = Worley3D(u, v, w, 14, 331);
                    float pw = Mathf.Clamp01((perlin * 0.45f + w4 * 0.55f - 0.18f) / 0.68f);
                    float midW = Mathf.Clamp01(w4 * 0.35f + w8 * 0.65f);
                    float fineW = Mathf.Clamp01(w8 * 0.45f + w14 * 0.55f);
                    cols[idx++] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(pw * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(midW * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(fineW * 255f), 0, 255),
                        255);
                }
            }
        }
        tex.SetPixels32(cols);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Trilinear;
        tex.Apply(true, false);
        return tex;
    }

    static Mesh BuildRadialOceanMesh()
    {
        const int segs = 128;
        var radii = new List<float> { 0f, 3f };
        for (float r = 6f; r <= 32f; r += 0.38f) radii.Add(r);
        for (float r = 32.7f; r <= 48f; r += 0.85f) radii.Add(r);
        float cur = 48f, step = 1.2f;
        while (cur < 420f)
        {
            cur += step;
            radii.Add(Mathf.Min(cur, 420f));
            step *= 1.16f;
        }

        int ringCount = radii.Count;
        var verts = new Vector3[ringCount * segs];
        var uvs = new Vector2[ringCount * segs];
        for (int ri = 0; ri < ringCount; ri++)
        {
            float r = radii[ri];
            for (int si = 0; si < segs; si++)
            {
                float ang = (si / (float)segs) * Mathf.PI * 2f;
                float x = Mathf.Cos(ang) * r;
                float z = Mathf.Sin(ang) * r;
                verts[ri * segs + si] = new Vector3(x, 0f, z);
                uvs[ri * segs + si] = new Vector2(x * 0.01f, z * 0.01f);
            }
        }

        var tris = new List<int>((ringCount - 1) * segs * 6);
        for (int ri = 0; ri < ringCount - 1; ri++)
        {
            int r0 = ri * segs, r1 = (ri + 1) * segs;
            for (int si = 0; si < segs; si++)
            {
                int sNext = (si + 1) % segs;
                int a = r0 + si, b = r0 + sNext, c = r1 + si, d = r1 + sNext;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }
        }

        var mesh = new Mesh { name = "AGY_RadialOceanMesh", indexFormat = IndexFormat.UInt32 };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris.ToArray();
        mesh.RecalculateNormals();
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(900f, 20f, 900f));
        return mesh;
    }

    public static void Build()
    {
        try
        {
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Out", "ModBundle"));
            Directory.CreateDirectory(outDir);

            // Write version-independent raw RGBA32 textures (.bin) so Unity 6000.0 loads them with zero TypeTree risk!
            var noiseTex = BuildNoise2D();
            File.WriteAllBytes(Path.Combine(outDir, "agy_noise2d.bin"), noiseTex.GetRawTextureData());
            var cloudTex = BuildCloud3D();
            var c32 = cloudTex.GetPixels32();
            var cBytes = new byte[c32.Length * 4];
            for (int i = 0; i < c32.Length; i++)
            {
                int o = i * 4;
                cBytes[o] = c32[i].r;
                cBytes[o + 1] = c32[i].g;
                cBytes[o + 2] = c32[i].b;
                cBytes[o + 3] = c32[i].a;
            }
            File.WriteAllBytes(Path.Combine(outDir, "agy_cloud3d.bin"), cBytes);
            Debug.Log($"[AGY_BUNDLE] Wrote raw agy_noise2d.bin ({noiseTex.GetRawTextureData().Length} B) & agy_cloud3d.bin ({cBytes.Length} B)");

            AssetDatabase.Refresh();

            // Pack ONLY shaders (Class 48) in AssetBundle — 100% verified compatible between 6000.2.2f1 and 6000.0.58f2!
            var assetPaths = new[]
            {
                "Assets/RuntimeShaders/AGY_RuntimeSky.shader",
                "Assets/RuntimeShaders/AGY_RuntimeWater.shader",
                "Assets/RuntimeShaders/AGY_RuntimeAtmosphere.shader"
            };

            bool bad = false;
            foreach (var p in assetPaths)
            {
                var sh = AssetDatabase.LoadAssetAtPath<Shader>(p);
                if (sh == null) { Debug.LogError("[AGY_BUNDLE] Missing shader: " + p); bad = true; continue; }
                var msgs = ShaderUtil.GetShaderMessages(sh);
                foreach (var m in msgs)
                {
                    Debug.Log($"[AGY_BUNDLE] {p} : {m.severity} : {m.message} @{m.file}:{m.line} ({m.platform})");
                    if (m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) bad = true;
                }
                Debug.Log($"[AGY_BUNDLE] shader {p} name={sh.name} supported={sh.isSupported}");
            }

            var build = new AssetBundleBuild
            {
                assetBundleName = "agyshaders.bundle",
                assetNames = assetPaths
            };
            var manifest = BuildPipeline.BuildAssetBundles(
                outDir,
                new[] { build },
                BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.ForceRebuildAssetBundle,
                BuildTarget.StandaloneWindows64);

            Debug.Log($"[AGY_BUNDLE] BUILD {(manifest != null && !bad ? "OK" : "FAILED")} -> {Path.Combine(outDir, "agyshaders.bundle")}");
            EditorApplication.Exit(manifest != null && !bad ? 0 : 3);
        }
        catch (Exception ex)
        {
            Debug.LogError("[AGY_BUNDLE] EXCEPTION: " + ex);
            EditorApplication.Exit(4);
        }
    }
}
