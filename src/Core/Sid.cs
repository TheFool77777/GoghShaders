using UnityEngine;

namespace GoghShaders.Core
{
    // Shader property ids, resolved once (each string-named setter call costs a string marshal + hash lookup per frame).
    internal static class Sid
    {
        public static readonly int PAGY_SeaSkip = Shader.PropertyToID("_AGY_SeaSkip");
        public static readonly int PAGY_AOTint = Shader.PropertyToID("_AGY_AOTint");
        public static readonly int PAGY_AmbCol = Shader.PropertyToID("_AGY_AmbCol");
        public static readonly int PAGY_AtmoParams = Shader.PropertyToID("_AGY_AtmoParams");
        public static readonly int PAGY_AvatarDepth = Shader.PropertyToID("_AGY_AvatarDepth");
        public static readonly int PAGY_AvatarP = Shader.PropertyToID("_AGY_AvatarP");
        public static readonly int PAGY_CelestialCol = Shader.PropertyToID("_AGY_CelestialCol");
        public static readonly int PAGY_CelestialDir = Shader.PropertyToID("_AGY_CelestialDir");
        public static readonly int PAGY_Cloud3D = Shader.PropertyToID("_AGY_Cloud3D");
        public static readonly int PAGY_CloudLit = Shader.PropertyToID("_AGY_CloudLit");
        public static readonly int PAGY_CloudRim = Shader.PropertyToID("_AGY_CloudRim");
        public static readonly int PAGY_CloudShade = Shader.PropertyToID("_AGY_CloudShade");
        public static readonly int PAGY_CoverMom = Shader.PropertyToID("_AGY_CoverMom");
        public static readonly int PAGY_CoverP0 = Shader.PropertyToID("_AGY_CoverP0");
        public static readonly int PAGY_CoverP1 = Shader.PropertyToID("_AGY_CoverP1");
        public static readonly int PAGY_CoverP2 = Shader.PropertyToID("_AGY_CoverP2");
        public static readonly int PAGY_CoverTex = Shader.PropertyToID("_AGY_CoverTex");
        public static readonly int PAGY_CoverTint = Shader.PropertyToID("_AGY_CoverTint");
        public static readonly int PAGY_Dusk = Shader.PropertyToID("_AGY_Dusk");
        public static readonly int PAGY_ExpComp = Shader.PropertyToID("_AGY_ExpComp");
        public static readonly int PAGY_FogParams = Shader.PropertyToID("_AGY_FogParams");
        public static readonly int PAGY_GlowAux = Shader.PropertyToID("_AGY_GlowAux");
        public static readonly int PAGY_GlowCol = Shader.PropertyToID("_AGY_GlowCol");
        public static readonly int PAGY_GlowDir = Shader.PropertyToID("_AGY_GlowDir");
        public static readonly int PAGY_GlowLit = Shader.PropertyToID("_AGY_GlowLit");
        public static readonly int PAGY_GlowParams = Shader.PropertyToID("_AGY_GlowParams");
        public static readonly int PAGY_GlowPos = Shader.PropertyToID("_AGY_GlowPos");
        public static readonly int PAGY_Guard = Shader.PropertyToID("_AGY_Guard");
        public static readonly int PAGY_HaloFwd = Shader.PropertyToID("_AGY_HaloFwd");
        public static readonly int PAGY_HaloIdx = Shader.PropertyToID("_AGY_HaloIdx");
        public static readonly int PAGY_HaloRight = Shader.PropertyToID("_AGY_HaloRight");
        public static readonly int PAGY_HaloTile = Shader.PropertyToID("_AGY_HaloTile");
        public static readonly int PAGY_HaloUp = Shader.PropertyToID("_AGY_HaloUp");
        public static readonly int PAGY_LampBase = Shader.PropertyToID("_AGY_LampBase");
        public static readonly int PAGY_LampDay = Shader.PropertyToID("_AGY_LampDay");
        public static readonly int PAGY_LampGrid = Shader.PropertyToID("_AGY_LampGrid");
        public static readonly int PAGY_LampGridP = Shader.PropertyToID("_AGY_LampGridP");
        public static readonly int PAGY_LampList = Shader.PropertyToID("_AGY_LampList");
        public static readonly int PAGY_WLampGrid = Shader.PropertyToID("_AGY_WLampGrid");
        public static readonly int PAGY_WLampGridP = Shader.PropertyToID("_AGY_WLampGridP");
        public static readonly int PAGY_WLampList = Shader.PropertyToID("_AGY_WLampList");
        public static readonly int PAGY_MistParams = Shader.PropertyToID("_AGY_MistParams");
        public static readonly int PAGY_NoiseTex = Shader.PropertyToID("_AGY_NoiseTex");
        public static readonly int PAGY_RuntimeFlags = Shader.PropertyToID("_AGY_RuntimeFlags");
        public static readonly int PAGY_RuntimeTune = Shader.PropertyToID("_AGY_RuntimeTune");
        public static readonly int PAGY_SkyCube = Shader.PropertyToID("_AGY_SkyCube");
        public static readonly int PAGY_SkyCubeTint = Shader.PropertyToID("_AGY_SkyCubeTint");
        public static readonly int PAGY_SkyFx = Shader.PropertyToID("_AGY_SkyFx");
        public static readonly int PAGY_SkyGlow = Shader.PropertyToID("_AGY_SkyGlow");
        public static readonly int PAGY_SkyHorizon = Shader.PropertyToID("_AGY_SkyHorizon");
        public static readonly int PAGY_SkyMid = Shader.PropertyToID("_AGY_SkyMid");
        public static readonly int PAGY_SkyPal = Shader.PropertyToID("_AGY_SkyPal");
        public static readonly int PAGY_SkyRot0 = Shader.PropertyToID("_AGY_SkyRot0");
        public static readonly int PAGY_SkyRot1 = Shader.PropertyToID("_AGY_SkyRot1");
        public static readonly int PAGY_SkyRot2 = Shader.PropertyToID("_AGY_SkyRot2");
        public static readonly int PAGY_SkyZenith = Shader.PropertyToID("_AGY_SkyZenith");
        public static readonly int PAGY_WaterAbsorb = Shader.PropertyToID("_AGY_WaterAbsorb");
        public static readonly int PAGY_WaterDeep = Shader.PropertyToID("_AGY_WaterDeep");
        public static readonly int PAGY_WaterDir = Shader.PropertyToID("_AGY_WaterDir");
        public static readonly int PAGY_WaterOptics = Shader.PropertyToID("_AGY_WaterOptics");
        public static readonly int PAGY_WaterSSS = Shader.PropertyToID("_AGY_WaterSSS");
        public static readonly int PAGY_WaterShallow = Shader.PropertyToID("_AGY_WaterShallow");
        public static readonly int PAGY_WaterWave = Shader.PropertyToID("_AGY_WaterWave");
        public static readonly int PEmissionColor = Shader.PropertyToID("_EmissionColor");
        public static readonly int PMainColor = Shader.PropertyToID("_MainColor");
        public static readonly int PZWrite = Shader.PropertyToID("_ZWrite");
    }
}
