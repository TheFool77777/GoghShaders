using System;
using UnityEngine;

namespace GoghShaders.Core
{
    // Unity's Mathf and vector math written out in managed code with the same formulas (UnityCsReference), for loops that
    // run over every lamp or grid cell: from a mod, each Mathf / Vector3 / Vector4 call (and each `new Vector4(..)`) is an
    // interop call into IL2CPP (~0.2-0.4 us), which made a pass over 84 lamps cost ~2.5 ms. Same results, no crossing.
    internal static class FM
    {
        private const float kEpsilon = 0.00001F;
        public const float PI = (float)Math.PI;
        public const float Deg2Rad = PI * 2F / 360F;
        public static float Min(float a, float b) => a < b ? a : b;
        public static float Max(float a, float b) => a > b ? a : b;
        public static int Min(int a, int b) => a < b ? a : b;
        public static int Max(int a, int b) => a > b ? a : b;
        public static float Clamp(float value, float min, float max) { if (value < min) value = min; else if (value > max) value = max; return value; }
        public static float Clamp01(float value) { if (value < 0F) return 0F; else if (value > 1F) return 1F; else return value; }
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float SmoothStep(float from, float to, float t) { t = Clamp01(t); t = -2.0F * t * t * t + 3.0F * t * t; return to * t + from * (1F - t); }
        public static float Sqrt(float f) => (float)Math.Sqrt(f);
        public static float Pow(float f, float p) => (float)Math.Pow(f, p);
        public static float Tan(float f) => (float)Math.Tan(f);
        public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
        public static float Asin(float f) => (float)Math.Asin(f);
        public static int FloorToInt(float f) => (int)Math.Floor(f);
        public static int RoundToInt(float f) => (int)Math.Round(f);
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static float Dist2(Vector3 a, Vector3 b) { float dx = a.x - b.x, dy = a.y - b.y, dz = a.z - b.z; return dx * dx + dy * dy + dz * dz; }
        public static Vector3 V3(float x, float y, float z) { Vector3 v; v.x = x; v.y = y; v.z = z; return v; }
        public static Vector4 V4(float x, float y, float z, float w) { Vector4 v; v.x = x; v.y = y; v.z = z; v.w = w; return v; }
        public static Color Col(float r, float g, float b, float a) { Color c; c.r = r; c.g = g; c.b = b; c.a = a; return c; }
        // Vector3 == / Vector4 == as Unity defines them (squared difference under kEpsilon^2)
        public static bool Eq3(Vector3 a, Vector3 b) { float dx = a.x - b.x, dy = a.y - b.y, dz = a.z - b.z; return dx * dx + dy * dy + dz * dz < kEpsilon * kEpsilon; }
        public static bool Eq4(Vector4 a, Vector4 b) { float dx = a.x - b.x, dy = a.y - b.y, dz = a.z - b.z, dw = a.w - b.w; return dx * dx + dy * dy + dz * dz + dw * dw < kEpsilon * kEpsilon; }
        public static void Set(ref Vector4 v, int i, float f) { switch (i) { case 0: v.x = f; break; case 1: v.y = f; break; case 2: v.z = f; break; default: v.w = f; break; } }
        // Vector3.normalized as Unity defines it
        public static Vector3 Normalized(Vector3 v) { float m = (float)Math.Sqrt(v.x * v.x + v.y * v.y + v.z * v.z); return m > kEpsilon ? V3(v.x / m, v.y / m, v.z / m) : V3(0f, 0f, 0f); }
    }
}
