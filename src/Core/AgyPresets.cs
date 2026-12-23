using UnityEngine;

namespace GoghShaders.Core
{
    public struct AgyMood
    {
        public string Name;
        public float IsNight;
        public float Rain;

        public Vector3 FallbackSunDir;
        public Color CelestialCol;
        public float CoronaGlow;

        public Color DirLightCol;
        public float DirLightInt;
        public float ShadowStr;

        public Color AmbSky;
        public Color AmbEq;
        public Color AmbGnd;

        public Color SkyZenith;
        public Color SkyMid;
        public Color SkyHorizon;
        public Color SkyGlow;
        public float Overcast;
        public float Stars;
        public float MilkyWay;
        public float GlowSpread;

        public Color CloudLit;
        public Color CloudShade;
        public Color CloudRim;
        public float CloudCover;
        public float CloudDensity;
        public float Cirrus;

        public float FogDensity;
        public float FogStart;
        public float FogFalloff;
        public float FogMax;
        public float SeaMist;
        public float FwdScatter;
        public float RainVeil;

        public float AoStr;
        public float AoRad;
        public float ShaftStr;
        public float WetGround;
        public Color AoTint;

        public Color WaterDeep;
        public Color WaterShallow;
        public Color WaterAbsorb;
        public Color WaterSssCol;
        public float WaterSssStr;
        public float ShoreGlow;
        public float WaveAmp;
        public float WaveBump;
        public float WaveSpeed;
        public float FoamStr;
        public float ReflStr;
        public float GlitterStr;
        public float CausticStr;
        public float TideAmp;
        public float WetSandGlaze;

        public float PointLightMul;
        public float BounceStr;
        public float AirHaloStr;
        public float WaterStreakStr;
        public float BulbEmitMul;

        // URP Post-Processing (Neutral tonemapping + bloom + 3-way balance)
        public float PostExposure;
        public float Contrast;       // URP ColorAdjustments (-100..100)
        public float Saturation;     // URP ColorAdjustments (-100..100)
        public float BloomInt;
        public float BloomThr;
        public float Vignette;
        public Vector4 SmhShadows;
        public Vector4 SmhMidtones;
        public Vector4 SmhHighlights;

        public static AgyMood Lerp(in AgyMood a, in AgyMood b, float t)
        {
            return new AgyMood
            {
                Name = t < 0.5f ? a.Name : b.Name,
                IsNight = Mathf.Lerp(a.IsNight, b.IsNight, t),
                Rain = Mathf.Lerp(a.Rain, b.Rain, t),

                FallbackSunDir = Vector3.Slerp(a.FallbackSunDir, b.FallbackSunDir, t).normalized,
                CelestialCol = Color.Lerp(a.CelestialCol, b.CelestialCol, t),
                CoronaGlow = Mathf.Lerp(a.CoronaGlow, b.CoronaGlow, t),

                DirLightCol = Color.Lerp(a.DirLightCol, b.DirLightCol, t),
                DirLightInt = Mathf.Lerp(a.DirLightInt, b.DirLightInt, t),
                ShadowStr = Mathf.Lerp(a.ShadowStr, b.ShadowStr, t),

                AmbSky = Color.Lerp(a.AmbSky, b.AmbSky, t),
                AmbEq = Color.Lerp(a.AmbEq, b.AmbEq, t),
                AmbGnd = Color.Lerp(a.AmbGnd, b.AmbGnd, t),

                SkyZenith = Color.Lerp(a.SkyZenith, b.SkyZenith, t),
                SkyMid = Color.Lerp(a.SkyMid, b.SkyMid, t),
                SkyHorizon = Color.Lerp(a.SkyHorizon, b.SkyHorizon, t),
                SkyGlow = Color.Lerp(a.SkyGlow, b.SkyGlow, t),
                Overcast = Mathf.Lerp(a.Overcast, b.Overcast, t),
                Stars = Mathf.Lerp(a.Stars, b.Stars, t),
                MilkyWay = Mathf.Lerp(a.MilkyWay, b.MilkyWay, t),
                GlowSpread = Mathf.Lerp(a.GlowSpread, b.GlowSpread, t),

                CloudLit = Color.Lerp(a.CloudLit, b.CloudLit, t),
                CloudShade = Color.Lerp(a.CloudShade, b.CloudShade, t),
                CloudRim = Color.Lerp(a.CloudRim, b.CloudRim, t),
                CloudCover = Mathf.Lerp(a.CloudCover, b.CloudCover, t),
                CloudDensity = Mathf.Lerp(a.CloudDensity, b.CloudDensity, t),
                Cirrus = Mathf.Lerp(a.Cirrus, b.Cirrus, t),

                FogDensity = Mathf.Lerp(a.FogDensity, b.FogDensity, t),
                FogStart = Mathf.Lerp(a.FogStart, b.FogStart, t),
                FogFalloff = Mathf.Lerp(a.FogFalloff, b.FogFalloff, t),
                FogMax = Mathf.Lerp(a.FogMax, b.FogMax, t),
                SeaMist = Mathf.Lerp(a.SeaMist, b.SeaMist, t),
                FwdScatter = Mathf.Lerp(a.FwdScatter, b.FwdScatter, t),
                RainVeil = Mathf.Lerp(a.RainVeil, b.RainVeil, t),

                AoStr = Mathf.Lerp(a.AoStr, b.AoStr, t),
                AoRad = Mathf.Lerp(a.AoRad, b.AoRad, t),
                ShaftStr = Mathf.Lerp(a.ShaftStr, b.ShaftStr, t),
                WetGround = Mathf.Lerp(a.WetGround, b.WetGround, t),
                AoTint = Color.Lerp(a.AoTint, b.AoTint, t),

                WaterDeep = Color.Lerp(a.WaterDeep, b.WaterDeep, t),
                WaterShallow = Color.Lerp(a.WaterShallow, b.WaterShallow, t),
                WaterAbsorb = Color.Lerp(a.WaterAbsorb, b.WaterAbsorb, t),
                WaterSssCol = Color.Lerp(a.WaterSssCol, b.WaterSssCol, t),
                WaterSssStr = Mathf.Lerp(a.WaterSssStr, b.WaterSssStr, t),
                ShoreGlow = Mathf.Lerp(a.ShoreGlow, b.ShoreGlow, t),
                WaveAmp = Mathf.Lerp(a.WaveAmp, b.WaveAmp, t),
                WaveBump = Mathf.Lerp(a.WaveBump, b.WaveBump, t),
                WaveSpeed = Mathf.Lerp(a.WaveSpeed, b.WaveSpeed, t),
                FoamStr = Mathf.Lerp(a.FoamStr, b.FoamStr, t),
                ReflStr = Mathf.Lerp(a.ReflStr, b.ReflStr, t),
                GlitterStr = Mathf.Lerp(a.GlitterStr, b.GlitterStr, t),
                CausticStr = Mathf.Lerp(a.CausticStr, b.CausticStr, t),
                TideAmp = Mathf.Lerp(a.TideAmp, b.TideAmp, t),
                WetSandGlaze = Mathf.Lerp(a.WetSandGlaze, b.WetSandGlaze, t),

                PointLightMul = Mathf.Lerp(a.PointLightMul, b.PointLightMul, t),
                BounceStr = Mathf.Lerp(a.BounceStr, b.BounceStr, t),
                AirHaloStr = Mathf.Lerp(a.AirHaloStr, b.AirHaloStr, t),
                WaterStreakStr = Mathf.Lerp(a.WaterStreakStr, b.WaterStreakStr, t),
                BulbEmitMul = Mathf.Lerp(a.BulbEmitMul, b.BulbEmitMul, t),

                PostExposure = Mathf.Lerp(a.PostExposure, b.PostExposure, t),
                Contrast = Mathf.Lerp(a.Contrast, b.Contrast, t),
                Saturation = Mathf.Lerp(a.Saturation, b.Saturation, t),
                BloomInt = Mathf.Lerp(a.BloomInt, b.BloomInt, t),
                BloomThr = Mathf.Lerp(a.BloomThr, b.BloomThr, t),
                Vignette = Mathf.Lerp(a.Vignette, b.Vignette, t),
                SmhShadows = Vector4.Lerp(a.SmhShadows, b.SmhShadows, t),
                SmhMidtones = Vector4.Lerp(a.SmhMidtones, b.SmhMidtones, t),
                SmhHighlights = Vector4.Lerp(a.SmhHighlights, b.SmhHighlights, t),
            };
        }
    }

    public static class AgyTuning
    {
        public static bool UseSky = true;
        public static bool UseWater = true;
        public static bool UseAtmo = true;
        public static bool UseAo = true;             // Edge-safe GTAO & Contact Shadows (grounds furniture, stones & corners cleanly)
        public static bool UseLights = true;
        public static bool UseRealLights = false;     // Reuse disabled prefab/VolumetricLight Unity Lights + budgeted pooled lights (layer-masked)
        public static bool UseBulbs = true;
        public static bool UseShadows = true;
        public static bool UsePost = true;
        public static bool UseHeroSunAngle = true;   // Outdoor: align sun/moon to cinematic vista angle (toggle off to keep game angle)
        public static bool ForceOutdoor = false;     // Force outdoor rain/fog even inside rooms with ceilings

        // -1 = Follow Game, 0=Day, 1=Sunset, 2=Night, 3=Rain Day, 4=Rain Sunset, 5=Rain Night
        public static int ProfileOverride = -1;

        public static float LightingBlend = 0.55f;   // How strongly scene sun/ambient tints toward AGY mood colors
        public static float RoomFillScale = 1.0f;    // Scales night/sunset ambient & Room_Light fill (lower = darker & moodier)
        public static float ExposureOffset = 0.0f;
        public static float FogScale = 1.0f;
        public static float RainScale = 1.0f;
        public static float AoScale = 1.00f;
        public static float ShaftScale = 1.0f;
        public static float CloudCoverOffset = 0.0f;
        public static float BulbScale = 1.0f;
        public static float SkyOrigBlend = 0.0f;     // 0 = full AGY v5 sky, 1 = blend original skybox texture
        public static int CloudSteps = 40;           // 32..72 (56 balances silky edges & high FPS)
        public static float LampGain = 1.0f;
        public static float LampBaseMul = 1.0f;
        public static float LampTop = 0.66f;
        public static bool UseAvatarMask = true;     // characters take lamp light without direction, no AO / wetness
        public static int AvatarMaskRenderer = -2;   // -1: the game's avatar-only renderer (no room features), -2: default renderer. (-1 hung the GPU on the depth target.)
        public static bool AvatarMaskCmd = true;     // character mask drawn without a second camera (AgyAvatarMask.RenderCmd); false = the mask camera
        public static bool AvatarMaskStdProj = true; // command mask uses the projection the mask camera had (fov/aspect/clip planes)
        public static int AvatarMaskCullOverride = -1; // measurement: -1 normal, else the mask culling mask
        public static bool UseSeaSkip = false;       // (off: measured no gain, and MSAA edge pixels in front of the sea came out 1 px different)
        public static int SkyQueue = 2455;           // sky dome drawn after the opaque scene (early depth test skips covered pixels), before promoted blends (2460+)
        public static bool UseWaterLampGrid = true;  // sea lamp reflections only look at the lamps whose reach touches the spot (same picture)
        public static float FreezeTime = -1f;        // test only: >= 0 holds the shaders' clock at this value (identical frames for A/B pictures)
        public static bool PromoteCutouts = true;    // cut-out furniture/floors the game draws late are drawn with the solid scene, so they take light too
        public static bool UseCover = true;          // top-down cover map: roofs keep sky light, rain and shafts out
        public static float IndoorKeepNight = 0.42f;
        public static float IndoorKeepDay = 0.84f;
        public static float DebugView = 0f;
        public static float LampIndoor = 0.85f;   // night: lamp level under a roof, relative to a lamp in the open
        public static float LampIndoorTop = 0.88f;
        public static float ShadowSoft = 3f;   // 3 = high, 2 = medium, 1 = low
        public static float ShadowRes = 4096f;
        public static int LampShadows = 2;
        public static float LevelMatch = 1.0f;
        public static bool UseRoomPalette = true;    // Sky & cloud colours follow the room's own painted sky
        public static float SkyLitGain = 1.30f;

        public static void Reset()
        {
            UseSky = true;
            UseWater = true;
            UseAtmo = true;
            UseAo = true;
            UseLights = true;
            UseRealLights = false;
            LampGain = 1.0f;
            LampBaseMul = 1.0f;
            LampTop = 0.66f;
            UseCover = true;
            UseAvatarMask = true;
            IndoorKeepNight = 0.42f;
            PromoteCutouts = true;
            IndoorKeepDay = 0.84f;
            DebugView = 0f;
            LampIndoor = 0.85f;
            LampIndoorTop = 0.88f;
            ShadowSoft = 3f;
            ShadowRes = 4096f;
            LampShadows = 2;
            LevelMatch = 1.0f;
            UseBulbs = true;
            UseShadows = true;
            UsePost = true;
            UseHeroSunAngle = true;
            ForceOutdoor = false;
            ProfileOverride = -1;
            LightingBlend = 0.55f;
            RoomFillScale = 1.0f;
            ExposureOffset = 0.0f;
            FogScale = 1.0f;
            RainScale = 1.0f;
            AoScale = 1.00f;
            ShaftScale = 1.0f;
            CloudCoverOffset = 0.0f;
            BulbScale = 1.0f;
            SkyOrigBlend = 0.0f;
            CloudSteps = 40;
            UseRoomPalette = true;
            SkyLitGain = 1.30f;
        }
    }

    public static class AgyPresets
    {
        public static readonly string[] Labels = { "白天 (Day)", "夕陽 (Sunset)", "晴夜 (Night)", "雨天白天 (Rain Day)", "雨天夕陽 (Rain Sunset)", "雨夜 (Rain Night)" };

        public static readonly AgyMood[] All;
        // (what the rest of the mod reads is the mood with the mod's own weather laid over it)
        private static AgyMood _cur;
        public static AgyMood Current { get { return AgyWeather.Apply(_cur); } private set { _cur = value; } }
        public static int TargetIndex { get; private set; }

        private static AgyMood _from;
        private static float _blend = 1f;
        private const float TransitionSeconds = 1.4f;

        static AgyPresets()
        {
            // Profile order: 0=Day, 1=Sunset, 2=Night, 3=Rain Day, 4=Rain Sunset, 5=Rain Night
            var day = new AgyMood
            {
                Name = "Day", IsNight = 0f, Rain = 0f,
                FallbackSunDir = new Vector3(-0.76f, 0.42f, -0.49f).normalized,
                CelestialCol = new Color(1.12f, 1.04f, 0.88f), CoronaGlow = 0.42f,
                DirLightCol = new Color(1.00f, 0.94f, 0.83f), DirLightInt = 1.45f, ShadowStr = 0.84f,
                AmbSky = new Color(0.20f, 0.40f, 0.70f), AmbEq = new Color(0.40f, 0.52f, 0.66f), AmbGnd = new Color(0.28f, 0.25f, 0.20f),
                SkyZenith = new Color(0.042f, 0.220f, 0.590f), SkyMid = new Color(0.135f, 0.395f, 0.720f),
                SkyHorizon = new Color(0.420f, 0.630f, 0.770f), SkyGlow = new Color(0.12f, 0.105f, 0.065f),
                Overcast = 0.0f, Stars = 0.0f, MilkyWay = 0.0f, GlowSpread = 1.5f,
                CloudLit = new Color(1.10f, 1.07f, 0.99f), CloudShade = new Color(0.30f, 0.43f, 0.62f), CloudRim = new Color(0.10f, 0.095f, 0.07f),
                CloudCover = 0.42f, CloudDensity = 1.60f, Cirrus = 0.48f,
                FogDensity = 0.0030f, FogStart = 13.0f, FogFalloff = 0.065f, FogMax = 0.54f, SeaMist = 0.0024f, FwdScatter = 0.30f, RainVeil = 0.0f,
                AoStr = 0.36f, AoRad = 0.44f, ShaftStr = 0.22f, WetGround = 0.0f,
                AoTint = new Color(0.28f, 0.38f, 0.56f),
                WaterDeep = new Color(0.010f, 0.092f, 0.240f), WaterShallow = new Color(0.030f, 0.36f, 0.56f), WaterAbsorb = new Color(0.48f, 0.12f, 0.065f),
                WaterSssCol = new Color(0.06f, 0.50f, 0.62f), WaterSssStr = 0.68f,
                ShoreGlow = 0.0f, WaveAmp = 0.32f, WaveBump = 1.05f, WaveSpeed = 1.05f, FoamStr = 0.78f,
                ReflStr = 0.90f, GlitterStr = 0.92f, CausticStr = 0.55f, TideAmp = 0.070f, WetSandGlaze = 0.88f,
                PointLightMul = 0.10f, BounceStr = 0.00f, AirHaloStr = 0.08f, WaterStreakStr = 0.0f, BulbEmitMul = 0.25f,
                PostExposure = 0.03f, Contrast = 7f, Saturation = 5f, BloomInt = 0.26f, BloomThr = 1.05f, Vignette = 0.08f,
                SmhShadows = new Vector4(0.95f, 0.98f, 1.04f, 0f), SmhMidtones = new Vector4(1.01f, 1.00f, 0.99f, 0f), SmhHighlights = new Vector4(1.03f, 1.01f, 0.96f, 0f),
            };

            var sunset = new AgyMood
            {
                Name = "Sunset", IsNight = 0f, Rain = 0f,
                FallbackSunDir = new Vector3(-0.82f, 0.145f, -0.55f).normalized,
                CelestialCol = new Color(1.32f, 0.72f, 0.32f), CoronaGlow = 0.85f,
                DirLightCol = new Color(1.00f, 0.64f, 0.34f), DirLightInt = 1.50f, ShadowStr = 0.84f,
                AmbSky = new Color(0.22f, 0.28f, 0.52f), AmbEq = new Color(0.44f, 0.30f, 0.39f), AmbGnd = new Color(0.22f, 0.15f, 0.16f),
                SkyZenith = new Color(0.065f, 0.215f, 0.560f), SkyMid = new Color(0.320f, 0.195f, 0.480f),
                SkyHorizon = new Color(0.680f, 0.310f, 0.190f), SkyGlow = new Color(0.82f, 0.34f, 0.08f),
                Overcast = 0.0f, Stars = 0.12f, MilkyWay = 0.0f, GlowSpread = 2.0f,
                CloudLit = new Color(1.06f, 0.64f, 0.36f), CloudShade = new Color(0.14f, 0.12f, 0.29f), CloudRim = new Color(0.72f, 0.28f, 0.11f),
                CloudCover = 0.44f, CloudDensity = 1.50f, Cirrus = 0.55f,
                FogDensity = 0.0040f, FogStart = 11.5f, FogFalloff = 0.075f, FogMax = 0.58f, SeaMist = 0.0040f, FwdScatter = 0.42f, RainVeil = 0.0f,
                AoStr = 0.38f, AoRad = 0.44f, ShaftStr = 0.28f, WetGround = 0.0f,
                AoTint = new Color(0.26f, 0.22f, 0.40f),
                WaterDeep = new Color(0.016f, 0.030f, 0.110f), WaterShallow = new Color(0.15f, 0.21f, 0.28f), WaterAbsorb = new Color(0.46f, 0.19f, 0.11f),
                WaterSssCol = new Color(0.44f, 0.36f, 0.22f), WaterSssStr = 0.56f,
                ShoreGlow = 0.0f, WaveAmp = 0.32f, WaveBump = 1.10f, WaveSpeed = 1.05f, FoamStr = 0.78f,
                ReflStr = 1.00f, GlitterStr = 1.60f, CausticStr = 0.45f, TideAmp = 0.070f, WetSandGlaze = 0.92f,
                PointLightMul = 0.50f, BounceStr = 0.55f, AirHaloStr = 0.045f, WaterStreakStr = 0.68f, BulbEmitMul = 0.80f,
                PostExposure = 0.00f, Contrast = 4f, Saturation = 2f, BloomInt = 0.42f, BloomThr = 1.05f, Vignette = 0.10f,
                SmhShadows = new Vector4(0.94f, 0.94f, 1.05f, 0f), SmhMidtones = new Vector4(1.02f, 0.99f, 0.97f, 0f), SmhHighlights = new Vector4(1.05f, 1.00f, 0.92f, 0f),
            };

            var night = new AgyMood
            {
                Name = "Night", IsNight = 1f, Rain = 0f,
                FallbackSunDir = new Vector3(-0.78f, 0.32f, -0.54f).normalized,
                CelestialCol = new Color(0.76f, 0.80f, 0.98f), CoronaGlow = 0.24f,
                DirLightCol = new Color(0.52f, 0.58f, 0.94f), DirLightInt = 0.72f, ShadowStr = 0.88f,
                AmbSky = new Color(0.014f, 0.018f, 0.048f), AmbEq = new Color(0.018f, 0.020f, 0.046f), AmbGnd = new Color(0.008f, 0.008f, 0.020f),
                SkyZenith = new Color(0.004f, 0.006f, 0.030f), SkyMid = new Color(0.016f, 0.014f, 0.056f),
                SkyHorizon = new Color(0.034f, 0.019f, 0.056f), SkyGlow = new Color(0.062f, 0.022f, 0.052f),
                Overcast = 0.0f, Stars = 1.15f, MilkyWay = 0.78f, GlowSpread = 1.3f,
                CloudLit = new Color(0.060f, 0.042f, 0.104f), CloudShade = new Color(0.007f, 0.008f, 0.026f), CloudRim = new Color(0.072f, 0.028f, 0.064f),
                CloudCover = 0.62f, CloudDensity = 1.42f, Cirrus = 0.03f,
                FogDensity = 0.0024f, FogStart = 18.0f, FogFalloff = 0.080f, FogMax = 0.40f, SeaMist = 0.0022f, FwdScatter = 0.08f, RainVeil = 0.0f,
                AoStr = 0.58f, AoRad = 0.46f, ShaftStr = 0.30f, WetGround = 0.0f,
                AoTint = new Color(0.05f, 0.06f, 0.14f),
                WaterDeep = new Color(0.012f, 0.018f, 0.085f), WaterShallow = new Color(0.16f, 0.19f, 0.56f), WaterAbsorb = new Color(0.54f, 0.24f, 0.12f),
                WaterSssCol = new Color(0.16f, 0.20f, 0.52f), WaterSssStr = 0.36f,
                ShoreGlow = 0.70f, WaveAmp = 0.32f, WaveBump = 1.08f, WaveSpeed = 1.05f, FoamStr = 0.84f,
                ReflStr = 0.86f, GlitterStr = 0.42f, CausticStr = 0.12f, TideAmp = 0.070f, WetSandGlaze = 0.92f,
                PointLightMul = 0.76f, BounceStr = 1.40f, AirHaloStr = 0.075f, WaterStreakStr = 0.92f, BulbEmitMul = 1.15f,
                PostExposure = 0.00f, Contrast = 13f, Saturation = 0f, BloomInt = 0.62f, BloomThr = 1.05f, Vignette = 0.10f,
                SmhShadows = new Vector4(0.95f, 0.96f, 1.03f, 0f), SmhMidtones = new Vector4(1.00f, 1.00f, 1.00f, 0f), SmhHighlights = new Vector4(0.99f, 0.98f, 0.97f, 0f),
            };

            var rainDay = new AgyMood
            {
                Name = "Rain Day", IsNight = 0f, Rain = 1f,
                FallbackSunDir = new Vector3(-0.76f, 0.42f, -0.49f).normalized,
                CelestialCol = new Color(0.76f, 0.82f, 0.94f), CoronaGlow = 0.16f,
                DirLightCol = new Color(0.68f, 0.74f, 0.86f), DirLightInt = 0.68f, ShadowStr = 0.45f,
                AmbSky = new Color(0.26f, 0.32f, 0.42f), AmbEq = new Color(0.32f, 0.37f, 0.46f), AmbGnd = new Color(0.20f, 0.22f, 0.26f),
                SkyZenith = new Color(0.11f, 0.15f, 0.24f), SkyMid = new Color(0.18f, 0.23f, 0.32f),
                SkyHorizon = new Color(0.29f, 0.34f, 0.42f), SkyGlow = new Color(0.08f, 0.09f, 0.11f),
                Overcast = 0.84f, Stars = 0.0f, MilkyWay = 0.0f, GlowSpread = 1.0f,
                CloudLit = new Color(0.36f, 0.40f, 0.48f), CloudShade = new Color(0.13f, 0.16f, 0.23f), CloudRim = new Color(0.05f, 0.06f, 0.09f),
                CloudCover = 0.85f, CloudDensity = 1.55f, Cirrus = 0.0f,
                FogDensity = 0.0092f, FogStart = 8.5f, FogFalloff = 0.058f, FogMax = 0.60f, SeaMist = 0.0095f, FwdScatter = 0.16f, RainVeil = 0.45f,
                AoStr = 0.38f, AoRad = 0.44f, ShaftStr = 0.06f, WetGround = 0.90f,
                AoTint = new Color(0.22f, 0.26f, 0.36f),
                WaterDeep = new Color(0.025f, 0.058f, 0.105f), WaterShallow = new Color(0.09f, 0.18f, 0.25f), WaterAbsorb = new Color(0.50f, 0.18f, 0.10f),
                WaterSssCol = new Color(0.14f, 0.26f, 0.32f), WaterSssStr = 0.30f,
                ShoreGlow = 0.0f, WaveAmp = 0.34f, WaveBump = 1.24f, WaveSpeed = 1.24f, FoamStr = 0.84f,
                ReflStr = 1.00f, GlitterStr = 0.26f, CausticStr = 0.16f, TideAmp = 0.070f, WetSandGlaze = 0.96f,
                PointLightMul = 0.90f, BounceStr = 0.40f, AirHaloStr = 0.12f, WaterStreakStr = 0.45f, BulbEmitMul = 0.65f,
                PostExposure = 0.05f, Contrast = 9f, Saturation = 0f, BloomInt = 0.28f, BloomThr = 0.94f, Vignette = 0.10f,
                SmhShadows = new Vector4(0.94f, 0.97f, 1.04f, 0f), SmhMidtones = new Vector4(1.00f, 1.00f, 1.01f, 0f), SmhHighlights = new Vector4(1.01f, 1.01f, 0.99f, 0f),
            };

            var rainSunset = new AgyMood
            {
                Name = "Rain Sunset", IsNight = 0f, Rain = 1f,
                FallbackSunDir = new Vector3(-0.82f, 0.145f, -0.55f).normalized,
                CelestialCol = new Color(0.86f, 0.60f, 0.44f), CoronaGlow = 0.16f,
                DirLightCol = new Color(0.82f, 0.62f, 0.50f), DirLightInt = 0.58f, ShadowStr = 0.46f,
                AmbSky = new Color(0.20f, 0.21f, 0.33f), AmbEq = new Color(0.35f, 0.26f, 0.28f), AmbGnd = new Color(0.16f, 0.14f, 0.18f),
                SkyZenith = new Color(0.050f, 0.065f, 0.120f), SkyMid = new Color(0.135f, 0.110f, 0.150f),
                SkyHorizon = new Color(0.300f, 0.185f, 0.140f), SkyGlow = new Color(0.18f, 0.085f, 0.04f),
                Overcast = 0.80f, Stars = 0.0f, MilkyWay = 0.0f, GlowSpread = 1.4f,
                CloudLit = new Color(0.34f, 0.23f, 0.21f), CloudShade = new Color(0.07f, 0.08f, 0.13f), CloudRim = new Color(0.16f, 0.08f, 0.04f),
                CloudCover = 0.93f, CloudDensity = 1.55f, Cirrus = 0.0f,
                FogDensity = 0.0098f, FogStart = 8.2f, FogFalloff = 0.058f, FogMax = 0.62f, SeaMist = 0.0100f, FwdScatter = 0.22f, RainVeil = 0.48f,
                AoStr = 0.40f, AoRad = 0.45f, ShaftStr = 0.08f, WetGround = 0.92f,
                AoTint = new Color(0.22f, 0.20f, 0.32f),
                WaterDeep = new Color(0.018f, 0.024f, 0.068f), WaterShallow = new Color(0.11f, 0.13f, 0.20f), WaterAbsorb = new Color(0.50f, 0.22f, 0.12f),
                WaterSssCol = new Color(0.24f, 0.18f, 0.18f), WaterSssStr = 0.28f,
                ShoreGlow = 0.0f, WaveAmp = 0.34f, WaveBump = 1.24f, WaveSpeed = 1.24f, FoamStr = 0.84f,
                ReflStr = 1.02f, GlitterStr = 0.34f, CausticStr = 0.08f, TideAmp = 0.070f, WetSandGlaze = 0.96f,
                PointLightMul = 0.86f, BounceStr = 0.80f, AirHaloStr = 0.08f, WaterStreakStr = 0.86f, BulbEmitMul = 0.95f,
                PostExposure = 0.00f, Contrast = 8f, Saturation = 2f, BloomInt = 0.55f, BloomThr = 0.96f, Vignette = 0.11f,
                SmhShadows = new Vector4(0.94f, 0.95f, 1.04f, 0f), SmhMidtones = new Vector4(1.01f, 1.00f, 1.00f, 0f), SmhHighlights = new Vector4(1.01f, 1.00f, 0.99f, 0f),
            };

            var rainNight = new AgyMood
            {
                Name = "Rain Night", IsNight = 1f, Rain = 1f,
                FallbackSunDir = new Vector3(-0.76f, 0.38f, -0.52f).normalized,
                CelestialCol = new Color(0.52f, 0.60f, 0.84f), CoronaGlow = 0.16f,
                DirLightCol = new Color(0.42f, 0.48f, 0.72f), DirLightInt = 0.44f, ShadowStr = 0.48f,
                AmbSky = new Color(0.14f, 0.17f, 0.28f), AmbEq = new Color(0.18f, 0.20f, 0.31f), AmbGnd = new Color(0.11f, 0.12f, 0.18f),
                SkyZenith = new Color(0.006f, 0.010f, 0.024f), SkyMid = new Color(0.014f, 0.020f, 0.042f),
                SkyHorizon = new Color(0.028f, 0.034f, 0.056f), SkyGlow = new Color(0.012f, 0.014f, 0.028f),
                Overcast = 0.86f, Stars = 0.0f, MilkyWay = 0.0f, GlowSpread = 1.0f,
                CloudLit = new Color(0.042f, 0.050f, 0.078f), CloudShade = new Color(0.010f, 0.014f, 0.026f), CloudRim = new Color(0.010f, 0.014f, 0.024f),
                CloudCover = 0.90f, CloudDensity = 1.50f, Cirrus = 0.0f,
                FogDensity = 0.0055f, FogStart = 14.0f, FogFalloff = 0.062f, FogMax = 0.56f, SeaMist = 0.0052f, FwdScatter = 0.12f, RainVeil = 0.52f,
                AoStr = 0.58f, AoRad = 0.46f, ShaftStr = 0.00f, WetGround = 0.92f,
                AoTint = new Color(0.05f, 0.06f, 0.14f),
                WaterDeep = new Color(0.008f, 0.014f, 0.040f), WaterShallow = new Color(0.14f, 0.22f, 0.50f), WaterAbsorb = new Color(0.56f, 0.26f, 0.14f),
                WaterSssCol = new Color(0.10f, 0.18f, 0.34f), WaterSssStr = 0.28f,
                ShoreGlow = 0.70f, WaveAmp = 0.34f, WaveBump = 1.26f, WaveSpeed = 1.26f, FoamStr = 0.82f,
                ReflStr = 1.00f, GlitterStr = 0.18f, CausticStr = 0.04f, TideAmp = 0.070f, WetSandGlaze = 0.96f,
                PointLightMul = 0.80f, BounceStr = 1.40f, AirHaloStr = 0.075f, WaterStreakStr = 0.92f, BulbEmitMul = 1.15f,
                PostExposure = 0.00f, Contrast = 13f, Saturation = 0f, BloomInt = 0.62f, BloomThr = 1.04f, Vignette = 0.10f,
                SmhShadows = new Vector4(0.96f, 0.97f, 1.02f, 0f), SmhMidtones = new Vector4(1.00f, 1.00f, 1.00f, 0f), SmhHighlights = new Vector4(0.98f, 0.98f, 0.98f, 0f),
            };

            All = new[] { day, sunset, night, rainDay, rainSunset, rainNight };
            Current = day;
            _from = day;
        }

        public static void SetTarget(int idx, bool instant)
        {
            idx = Mathf.Clamp(idx, 0, All.Length - 1);
            if (idx == TargetIndex && !instant) return;
            TargetIndex = idx;
            _from = _cur;
            _blend = instant ? 1f : 0f;
            if (instant) Current = All[idx];
        }

        public static bool Tick(float dt)
        {
            if (_blend >= 1f) { Current = All[TargetIndex]; return false; }
            _blend = Mathf.Min(1f, _blend + dt / TransitionSeconds);
            float t = _blend * _blend * (3f - 2f * _blend);
            Current = AgyMood.Lerp(_from, All[TargetIndex], t);
            return true;
        }
    }
}

