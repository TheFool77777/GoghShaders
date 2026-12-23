using System;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Il2CppInterop.Runtime;

namespace GoghShaders.Core
{
    // A top-down height map of the room ("what is above this spot?"). The shaders use it to tell what is under a
    // roof or a tree from what is open to the sky: sky light, rain and light shafts only reach the open parts.
    // If the capture cannot run, the map stays disabled and everything behaves as open sky.
    internal static class AgyCover
    {
        private const int Size = 1024;
        private const float HalfExtent = 44f;     // metres from the centre to the edge of the map
        private const float Above = 34f;          // camera height above the floor
        private const float Below = 6f;           // how far under the floor the map still records
        private const int ExcludeLayers = (1 << 4) | (1 << 5) | 0x144400;   // water, UI, characters, overlays

        private static GameObject _go;
        private static Camera _cam;
        private static RenderTexture _rt, _mom;
        private static bool _momOk, _momFailed;
        private static float _nextRender;
        private static int _framesOn;
        private static bool _valid, _failed;
        private static Vector2 _centre;
        private static float _topY;
        public static int Renders { get; private set; }
        public static bool Valid => _valid;

        public static void Invalidate() { _nextRender = 0f; _lastSig = -1; }

        // The map only has to be drawn again when what stands in the room changed (items placed, moved in or out,
        // the time of day swapping its object groups) or the viewer moved to another part of the map. It used to be a
        // whole-room render every 9 s whether anything had changed or not.
        private static int _lastSig = -1;
        private static float _lastFloorY = float.NaN;
        private static bool NeedsRender(Camera main, out Vector2 want)
        {
            Vector3 mp = main.transform.position;
            // The map is centred on the room, snapped so it does not creep with the viewer.
            want = new Vector2(Mathf.Round(mp.x / 16f) * 16f, Mathf.Round(mp.z / 16f) * 16f);
            if (Mathf.Abs(mp.x) < 30f && Mathf.Abs(mp.z) < 30f) want = Vector2.zero;
            int sig = -1;
            try { var all = UnityEngine.Object.FindObjectsByType(Il2CppInterop.Runtime.Il2CppType.Of<MeshRenderer>(), FindObjectsInactive.Exclude, FindObjectsSortMode.None); sig = all != null ? all.Length : 0; } catch { }
            bool need = Renders < 3 || !_valid || want != _centre || sig != _lastSig || sig < 0 || AgyRenderManager.FloorY != _lastFloorY;
            if (!need) _nextRender = Time.unscaledTime + 9f;
            else _lastSig = sig;
            return need;
        }

        public static void Tick(float now)
        {
            try
            {
                if (!AgyTuning.UseCover || _failed || !AgyEnvController.Active)
                {
                    Disable();
                    return;
                }
                var main = AgyEnvController.MainCamera;
                if (main == null) return;
                if (!Ensure()) return;

                if (_cam.enabled)
                {
                    // The capture camera is switched on for two frames, then off again.
                    if (++_framesOn >= 2)
                    {
                        _cam.enabled = false;
                        _valid = true;
                        Renders++;
                        BuildMoments();
                    }
                }
                else if (now >= _nextRender && NeedsRender(main, out Vector2 want))
                {
                    _nextRender = now + (Renders < 3 ? 2.5f : 9f);
                    float floorY = AgyRenderManager.FloorY;
                    _centre = want;
                    _lastFloorY = floorY;
                    _topY = floorY + Above;
                    _go.transform.SetPositionAndRotation(new Vector3(_centre.x, _topY, _centre.y), Quaternion.LookRotation(Vector3.down, Vector3.forward));
                    _cam.orthographic = true;
                    _cam.orthographicSize = HalfExtent;
                    _cam.aspect = 1f;
                    _cam.nearClipPlane = 0.5f;
                    _cam.farClipPlane = Above + Below;
                    _cam.cullingMask = main.cullingMask & ~ExcludeLayers;
                    _cam.targetTexture = _rt;
                    _framesOn = 0;
                    _cam.enabled = true;
                }

                if (_valid)
                {
                    Shader.SetGlobalTexture(Sid.PAGY_CoverTex, _rt);
                    Shader.SetGlobalVector(Sid.PAGY_CoverP0, new Vector4(_centre.x, _centre.y, 1f / (2f * HalfExtent), _momOk ? 2f : 1f));
                    if (_momOk) Shader.SetGlobalTexture(Sid.PAGY_CoverMom, _mom);
                }
                else Shader.SetGlobalVector(Sid.PAGY_CoverP0, Vector4.zero);
                // What stays of the base light under cover is also cooler and less violet than the open-air fill.
                {
                    float dk = Dusk();
                    Shader.SetGlobalVector(Sid.PAGY_CoverTint, Vector4.Lerp(new Vector4(1.01f, 1.00f, 0.98f, 0.12f), new Vector4(0.95f, 0.95f, 1.02f, 0.55f), dk));
                }
                // x: world height of the camera's near plane, y: depth range covered by the map
                Shader.SetGlobalVector(Sid.PAGY_CoverP1, new Vector4(_topY - 0.5f, Above + Below - 0.5f, IndoorKeep(), AgyTuning.DebugView));
            }
            catch (Exception ex)
            {
                _failed = true;
                MelonLogger.Warning("[AgyCover] disabled: " + ex.Message);
                Disable();
            }
        }

        // How much of the base lighting stays under full cover. Sky light is the main fill outdoors at night, so the
        // drop is largest there; a fully indoor room is authored for indoor fill already and is barely touched.
        private static float Dusk()
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.10f, 1.0f, AgyPresets.Current.PointLightMul));
        }

        private static float IndoorKeep()
        {
            float dusk = Dusk();
            float open = AgyRenderManager.Outdoor ? 1f : 0.25f;
            float keep = Mathf.Lerp(AgyTuning.IndoorKeepDay, AgyTuning.IndoorKeepNight, dusk);
            return Mathf.Lerp(1f, keep, open);
        }

        // Blurred depth moments of the cover map: gives a smooth "how open is the sky here" without many samples.
        private static void BuildMoments()
        {
            if (_momFailed) return;
            try
            {
                var mat = AgyRenderManager.AtmoMaterial;
                if (mat == null || mat.passCount < 2) return;
                if (_mom == null)
                {
                    var fmt = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGFloat) ? RenderTextureFormat.RGFloat : RenderTextureFormat.ARGBFloat;
                    _mom = new RenderTexture(Size / 2, Size / 2, 0, fmt);
                    _mom.name = "AGY_CoverMom";
                    _mom.useMipMap = true;
                    _mom.autoGenerateMips = false;
                    _mom.filterMode = FilterMode.Trilinear;
                    _mom.wrapMode = TextureWrapMode.Clamp;
                    _mom.hideFlags = HideFlags.HideAndDontSave;
                    _mom.Create();
                }
                Shader.SetGlobalTexture(Sid.PAGY_CoverTex, _rt);
                Shader.SetGlobalVector(Sid.PAGY_CoverP1, new Vector4(_topY - 0.5f, Above + Below - 0.5f, IndoorKeep(), AgyTuning.DebugView));
                // Roofs, awnings and tree crowns all count as "something overhead": heights above 3.4 m are flattened.
                Shader.SetGlobalVector(Sid.PAGY_CoverP2, new Vector4(Above - 0.5f - 3.4f, 0f, 0f, 0f));
                var cb = new CommandBuffer();
                cb.SetRenderTarget(new RenderTargetIdentifier(_mom));
                cb.DrawProcedural(Matrix4x4.identity, mat, 1, MeshTopology.Triangles, 3, 1);
                cb.GenerateMips(_mom);
                Graphics.ExecuteCommandBuffer(cb);
                cb.Release();
                _momOk = true;
            }
            catch (Exception ex)
            {
                _momFailed = true; _momOk = false;
                MelonLogger.Warning("[AgyCover] moments disabled: " + ex.Message);
            }
        }

        private static bool Ensure()
        {
            if (_cam != null && _rt != null) return true;
            if (_rt == null)
            {
                _rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.Depth);
                _rt.name = "AGY_Cover";
                _rt.filterMode = FilterMode.Point;
                _rt.wrapMode = TextureWrapMode.Clamp;
                _rt.hideFlags = HideFlags.HideAndDontSave;
                _rt.Create();
            }
            if (_go == null)
            {
                _go = new GameObject("AGY_CoverCam");
                UnityEngine.Object.DontDestroyOnLoad(_go);
                _go.hideFlags = HideFlags.HideAndDontSave;
                var comp = _go.AddComponent(Il2CppType.Of<Camera>());
                _cam = comp != null ? comp.TryCast<Camera>() : null;
                if (_cam == null) { _failed = true; return false; }
                _cam.enabled = false;
                _cam.clearFlags = CameraClearFlags.SolidColor;
                _cam.backgroundColor = Color.black;
                _cam.depth = -100f;
                _cam.allowHDR = false;
                _cam.allowMSAA = false;
                _cam.useOcclusionCulling = false;
                try
                {
                    var data = _go.AddComponent(Il2CppType.Of<UniversalAdditionalCameraData>());
                    var ud = data != null ? data.TryCast<UniversalAdditionalCameraData>() : null;
                    if (ud != null)
                    {
                        ud.renderShadows = false;
                        ud.renderPostProcessing = false;
                        ud.requiresColorOption = CameraOverrideOption.Off;
                        ud.requiresDepthOption = CameraOverrideOption.Off;
                    }
                }
                catch { }
            }
            return _cam != null;
        }

        public static void Disable()
        {
            try
            {
                if (_cam != null && _cam.enabled) _cam.enabled = false;
                if (_valid) Shader.SetGlobalVector(Sid.PAGY_CoverP0, Vector4.zero);
            }
            catch { }
            _valid = false;
            _nextRender = 0f;
        }

        public static string Describe()
        {
            return $"Cover: valid={_valid} mom={_momOk}/{_momFailed} failed={_failed} renders={Renders} centre=({_centre.x:F0},{_centre.y:F0}) topY={_topY:F1} keep={IndoorKeep():F2}";
        }
    }
}
