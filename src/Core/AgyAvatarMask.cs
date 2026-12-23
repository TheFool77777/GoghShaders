using System;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Il2CppInterop.Runtime;
using UnityEngine.Rendering;
using Il2CppCommon.Behaviours.PostProcessing.Outline;

namespace GoghShaders.Core
{
    // Depth of the characters only, from the main camera's point of view. The lighting pass uses it to know which
    // pixels are a character: those take lamp light without direction (their shape comes from the game's own toon
    // shading) and are left alone by ambient occlusion, contact shadows and rain wetness.
    internal static class AgyAvatarMask
    {
        private const int AvatarLayers = 0x144400;

        private static GameObject _go;
        private static Camera _cam;
        private static int _camId;
        private static RenderTexture _rt;
        private static UniversalAdditionalCameraData _ud;
        private static int _rendererSet = int.MinValue;

        // The mask camera only draws the characters. On the main renderer it also ran every room feature (volumetric
        // lights, room outlines, transparent stencils) for nothing. The game ships a renderer made for drawing a character
        // alone (its avatar thumbnails): the same character passes (toon shading, outline, submesh stencil), nothing else.
        private static void SyncRenderer()
        {
            if (_ud == null) return;
            int want = AgyTuning.AvatarMaskRenderer;
            if (want == -1) want = FindAvatarRenderer();
            if (want < -1) want = -1;
            if (want == _rendererSet) return;
            _rendererSet = want;
            try { _ud.SetRenderer(want); MelonLogger.Msg("[AgyAvatarMask] renderer index " + want); } catch (Exception ex) { MelonLogger.Warning("[AgyAvatarMask] SetRenderer: " + ex.Message); }
        }

        private static int FindAvatarRenderer()
        {
            try
            {
                var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline?.TryCast<UniversalRenderPipelineAsset>();
                var list = urp != null ? urp.m_RendererDataList : null;
                for (int i = 0; list != null && i < list.Length; i++)
                    if (list[i] != null && list[i].name.IndexOf("AvatarThumbnail", StringComparison.OrdinalIgnoreCase) >= 0) return i;
            }
            catch { }
            return -1;
        }
        private static bool _failed, _on;
        public static bool Active => _on;

        public static void Tick(bool wanted)
        {
            if (_failed) return;
            try
            {
                var main = AgyEnvController.MainCamera;
                if (!wanted || !AgyTuning.UseAvatarMask || main == null) { Disable(); return; }

                int w = Mathf.Max(16, main.pixelWidth), h = Mathf.Max(16, main.pixelHeight);
                if (_rt == null || _rt.width != w || _rt.height != h)
                {
                    if (_rt != null) { if (_cam != null) _cam.targetTexture = null; _rt.Release(); UnityEngine.Object.Destroy(_rt); }
                    _rt = new RenderTexture(w, h, 24, RenderTextureFormat.Depth);
                    _rt.name = "AGY_AvatarDepth";
                    _rt.filterMode = FilterMode.Point;
                    _rt.wrapMode = TextureWrapMode.Clamp;
                    _rt.hideFlags = HideFlags.HideAndDontSave;
                    _rt.Create();
                }
                if (_cam == null)
                {
                    _go = new GameObject("AGY_AvatarCam");
                    UnityEngine.Object.DontDestroyOnLoad(_go);
                    _go.hideFlags = HideFlags.HideAndDontSave;
                    var comp = _go.AddComponent(Il2CppType.Of<Camera>());
                    _cam = comp != null ? comp.TryCast<Camera>() : null;
                    if (_cam == null) { _failed = true; return; }
                    _camId = _cam.GetInstanceID();
                    _cam.clearFlags = CameraClearFlags.SolidColor;
                    _cam.backgroundColor = Color.black;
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
                            _ud = ud;
                        }
                    }
                    catch { }
                }
                if (AgyTuning.AvatarMaskCmd && !_cmdFailed)
                {
                    // drawn by RenderCmd at the start of the main camera, not by a camera of its own
                    if (_cam.enabled) _cam.enabled = false;
                    Shader.SetGlobalTexture(Sid.PAGY_AvatarDepth, _rt);
                    Shader.SetGlobalVector(Sid.PAGY_AvatarP, new Vector4(1f, 0f, 1f / w, 1f / h));
                    _on = true;
                    return;
                }
                _cam.targetTexture = _rt;
                SyncRenderer();
                _cam.cullingMask = AgyTuning.AvatarMaskCullOverride >= 0 ? AgyTuning.AvatarMaskCullOverride : (main.cullingMask & AvatarLayers);
                _cam.depth = main.depth - 20f;
                if (!_cam.enabled) _cam.enabled = true;
                Shader.SetGlobalTexture(Sid.PAGY_AvatarDepth, _rt);
                Shader.SetGlobalVector(Sid.PAGY_AvatarP, new Vector4(1f, 0f, 1f / w, 1f / h));
                _on = true;
            }
            catch (Exception ex)
            {
                _failed = true;
                MelonLogger.Warning("[AgyAvatarMask] disabled: " + ex.Message);
                Disable();
            }
        }

        // Called for every camera right before it renders: the mask camera takes the main camera's exact view.
        public static void OnBeginCamera(Camera cam)
        {
            if (!_on || cam == null || _cam == null) return;
            try
            {
                if (cam.GetInstanceID() != _camId) return;
                var main = AgyEnvController.MainCamera;
                if (main == null) return;
                var mt = main.transform;
                cam.transform.SetPositionAndRotation(mt.position, mt.rotation);
                cam.orthographic = main.orthographic;
                cam.orthographicSize = main.orthographicSize;
                cam.fieldOfView = main.fieldOfView;
                cam.nearClipPlane = main.nearClipPlane;
                cam.farClipPlane = main.farClipPlane;
                cam.aspect = main.aspect;
                AgyAuto.ApplyCamPose(cam);
            }
            catch { }
        }

        public static void Disable()
        {
            try
            {
                if (_cam != null && _cam.enabled) _cam.enabled = false;
                if (_on) Shader.SetGlobalVector(Sid.PAGY_AvatarP, Vector4.zero);
            }
            catch { }
            _on = false;
        }

        // ---- The same mask without a second camera. The mask camera ran URP's whole camera for ~230 character renderers
        // (11 players: main thread +1.7 ms, worker threads +5.7 ms a frame), most of it per-object lighting data a depth
        // mask never reads. Here the characters are culled once (no lighting, no shadows) and drawn with the passes the
        // camera drew into the mask (opaque, then transparent), with the same view, projection and camera constants.
        // Verified pixel-identical against the camera in a frozen frame (2026-12-12).
        private static bool _cmdFailed, _projLogged;
        private static CommandBuffer _mcmd;
        private static RenderTexture _dummyColor;
        private static Material _outlineMat;
        private static int _outlineLayers;
        private static SubmeshHideOutlineStencilFeature _hideFeat;
        private static bool _defStencil, _dynBatch;
        private static RenderStateBlock _defRsb;
        private static float _nextFeatFind;
        private static Il2CppSystem.Collections.Generic.List<Material> _mats;
        private static readonly ShaderTagId TagUnlit = new ShaderTagId("SRPDefaultUnlit");
        private static readonly ShaderTagId TagFwd = new ShaderTagId("UniversalForward");
        private static readonly ShaderTagId TagFwdOnly = new ShaderTagId("UniversalForwardOnly");
        private static readonly ShaderTagId TagDepthOnly = new ShaderTagId("DepthOnly");
        private static readonly int IdWsCamPos = Shader.PropertyToID("_WorldSpaceCameraPos");
        private static readonly int IdProjParams = Shader.PropertyToID("_ProjectionParams");
        private static readonly int IdScreenParams = Shader.PropertyToID("_ScreenParams");
        private static readonly int IdScaledScreen = Shader.PropertyToID("_ScaledScreenParams");
        private static readonly int IdZBufParams = Shader.PropertyToID("_ZBufferParams");
        private static readonly int IdOrthoParams = Shader.PropertyToID("unity_OrthoParams");
        private static readonly int IdMatV = Shader.PropertyToID("unity_MatrixV");
        private static readonly int IdMatInvV = Shader.PropertyToID("unity_MatrixInvV");
        private static readonly int IdMatP = Shader.PropertyToID("glstate_matrix_projection");
        private static readonly int IdMatInvP = Shader.PropertyToID("unity_MatrixInvP");
        private static readonly int IdMatVP = Shader.PropertyToID("unity_MatrixVP");
        private static readonly int IdMatInvVP = Shader.PropertyToID("unity_MatrixInvVP");
        public static int CmdDraws;

        private static void FindFeatures(float now)
        {
            if (now < _nextFeatFind && (_outlineMat != null || _hideFeat != null)) return;
            _nextFeatFind = now + 5f;
            try
            {
                var urp = GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.TryCast<UniversalRenderPipelineAsset>() : null;
                var list = urp != null ? urp.m_RendererDataList : null;
                var rd = list != null && list.Length > 0 ? list[0] : null;
                var feats = rd != null ? rd.rendererFeatures : null;
                _outlineMat = null; _hideFeat = null; _defStencil = false;
                _dynBatch = urp != null && urp.supportsDynamicBatching;
                MelonLogger.Msg("[AgyAvatarMask] dynamic batching " + _dynBatch + ", SRP batcher " + (urp != null && urp.useSRPBatcher));
                // the renderer's default stencil state: URP applies it to its opaque and transparent passes
                var urd = rd != null ? rd.TryCast<UniversalRendererData>() : null;
                if (urd != null)
                {
                    MelonLogger.Msg($"[AgyAvatarMask] renderer depth priming {urd.depthPrimingMode}, copy depth {urd.copyDepthMode}, rendering mode {urd.renderingMode}");
                    var sd = urd.defaultStencilState;
                    if (sd != null && sd.overrideStencilState)
                    {
                        var stS = StencilState.defaultValue;
                        stS.enabled = true;
                        stS.SetCompareFunction(sd.stencilCompareFunction);
                        stS.SetPassOperation(sd.passOperation);
                        stS.SetFailOperation(sd.failOperation);
                        stS.SetZFailOperation(sd.zFailOperation);
                        _defRsb = new RenderStateBlock(RenderStateMask.Stencil);
                        _defRsb.stencilReference = sd.stencilReference;
                        _defRsb.stencilState = stS;
                        _defStencil = true;
                        MelonLogger.Msg($"[AgyAvatarMask] renderer default stencil: ref {sd.stencilReference} {sd.stencilCompareFunction} pass {sd.passOperation}");
                    }
                }
                for (int i = 0; feats != null && i < feats.Count; i++)
                {
                    var f = feats[i]; if (f == null || !f.isActive) continue;
                    var ro = f.TryCast<RenderObjects>();
                    if (ro != null && f.name == "AvatarOutline")
                    {
                        var st = ro.settings;
                        if (st.overrideMaterial != null && st.filterSettings.RenderQueueType == RenderQueueType.Opaque)
                        {
                            _outlineMat = st.overrideMaterial;
                            _outlineLayers = st.filterSettings.LayerMask.value;
                        }
                        continue;
                    }
                    var hf = f.TryCast<SubmeshHideOutlineStencilFeature>();
                    if (hf != null) _hideFeat = hf;
                }
            }
            catch (Exception ex) { MelonLogger.Warning("[AgyAvatarMask] features: " + ex.Message); }
        }

        public static void RenderCmd(ScriptableRenderContext ctx, Camera cam)
        {
            if (!_on || !AgyTuning.AvatarMaskCmd || _cmdFailed || _rt == null || cam == null) return;
            try
            {
                float now = Time.unscaledTime;
                FindFeatures(now);
                if (!cam.TryGetCullingParameters(out ScriptableCullingParameters p)) return;
                int layers = AgyTuning.AvatarMaskCullOverride >= 0 ? AgyTuning.AvatarMaskCullOverride : (cam.cullingMask & AvatarLayers);
                p.cullingMask = (uint)layers;
                p.cullingOptions = CullingOptions.None;
                p.shadowDistance = 0f;
                var cr = ctx.Cull(ref p);

                int w = _rt.width, h = _rt.height;
                if (_dummyColor == null || _dummyColor.width != w || _dummyColor.height != h)
                {
                    if (_dummyColor != null) { _dummyColor.Release(); UnityEngine.Object.Destroy(_dummyColor); }
                    _dummyColor = new RenderTexture(w, h, 0, RenderTextureFormat.R8) { name = "AGY_AvatarMaskColor", hideFlags = HideFlags.HideAndDontSave };
                    _dummyColor.Create();
                }
                if (_mcmd == null) { _mcmd = new CommandBuffer(); _mcmd.name = "AGY_AvatarMask"; }
                var c = _mcmd;
                c.Clear();
                c.SetRenderTarget(new RenderTargetIdentifier(_dummyColor), new RenderTargetIdentifier(_rt));
                c.ClearRenderTarget(true, true, Color.black);
                // the camera constants URP sets for a camera drawing into a render texture
                Matrix4x4 view = cam.worldToCameraMatrix;
                // the mask camera built its projection from the main camera's fov, aspect and clip planes
                Matrix4x4 camProj = AgyTuning.AvatarMaskStdProj ? Matrix4x4.Perspective(cam.fieldOfView, cam.aspect, cam.nearClipPlane, cam.farClipPlane) : cam.projectionMatrix;
                if (!_projLogged)
                {
                    _projLogged = true;
                    Matrix4x4 a0 = cam.projectionMatrix, b0 = Matrix4x4.Perspective(cam.fieldOfView, cam.aspect, cam.nearClipPlane, cam.farClipPlane);
                    float md = 0f; for (int i = 0; i < 16; i++) md = Math.Max(md, Math.Abs(a0[i] - b0[i]));
                    MelonLogger.Msg($"[AgyAvatarMask] main projection vs fov/aspect projection: max diff {md:G4} (m02 {a0.m02:G4} m12 {a0.m12:G4}) physical={cam.usePhysicalProperties}");
                }
                Matrix4x4 proj = GL.GetGPUProjectionMatrix(camProj, true);
                Matrix4x4 vp = proj * view;
                c.SetViewProjectionMatrices(view, camProj);
                c.SetGlobalMatrix(IdMatV, view);
                c.SetGlobalMatrix(IdMatInvV, view.inverse);
                c.SetGlobalMatrix(IdMatP, proj);
                c.SetGlobalMatrix(IdMatInvP, proj.inverse);
                c.SetGlobalMatrix(IdMatVP, vp);
                c.SetGlobalMatrix(IdMatInvVP, vp.inverse);
                float n = cam.nearClipPlane, fa = cam.farClipPlane;
                Vector3 pos = cam.transform.position;
                c.SetGlobalVector(IdWsCamPos, new Vector4(pos.x, pos.y, pos.z, 0f));
                c.SetGlobalVector(IdProjParams, new Vector4(SystemInfo.graphicsUVStartsAtTop ? -1f : 1f, n, fa, 1f / fa));
                c.SetGlobalVector(IdScreenParams, new Vector4(w, h, 1f + 1f / w, 1f + 1f / h));
                c.SetGlobalVector(IdScaledScreen, new Vector4(w, h, 1f + 1f / w, 1f + 1f / h));
                float zx = 1f - fa / n, zy = fa / n;
                Vector4 zb = new Vector4(zx, zy, zx / fa, zy / fa);
                if (SystemInfo.usesReversedZBuffer) zb = new Vector4(-zb.x, zb.y + zb.x, -zb.z, zb.w + zb.z);
                c.SetGlobalVector(IdZBufParams, zb);
                float oh = cam.orthographicSize;
                c.SetGlobalVector(IdOrthoParams, new Vector4(oh * cam.aspect, oh, 0f, cam.orthographic ? 1f : 0f));
                ctx.ExecuteCommandBuffer(c);
                c.Clear();

                // opaque (URP DrawObjectsPass)
                var so = new SortingSettings(cam) { criteria = SortingCriteria.CommonOpaque };
                var ds = new DrawingSettings(TagUnlit, so);
                ds.SetShaderPassName(1, TagFwd); ds.SetShaderPassName(2, TagFwdOnly);
                ds.perObjectData = PerObjectData.None;
                ds.enableInstancing = true; ds.enableDynamicBatching = _dynBatch;
                var fs = new FilteringSettings(new Il2CppSystem.Nullable<RenderQueueRange>(RenderQueueRange.opaque), layers);
                if (_defStencil) { var rb = _defRsb; ctx.DrawRenderers(cr, ref ds, ref fs, ref rb); } else ctx.DrawRenderers(cr, ref ds, ref fs);

                // (no submesh-hide stencil and no avatar outline: on the mask camera the game's outline features were off or found
                //  no colour target, so its depth never had them)

                // transparent
                var st2 = new SortingSettings(cam) { criteria = SortingCriteria.CommonTransparent };
                var ds3 = new DrawingSettings(TagUnlit, st2);
                ds3.SetShaderPassName(1, TagFwd); ds3.SetShaderPassName(2, TagFwdOnly);
                ds3.perObjectData = PerObjectData.None;
                ds3.enableInstancing = true; ds3.enableDynamicBatching = _dynBatch;
                var fs3 = new FilteringSettings(new Il2CppSystem.Nullable<RenderQueueRange>(RenderQueueRange.transparent), layers);
                if (_defStencil) { var rb3 = _defRsb; ctx.DrawRenderers(cr, ref ds3, ref fs3, ref rb3); } else ctx.DrawRenderers(cr, ref ds3, ref fs3);
                CmdDraws++;
            }
            catch (Exception ex)
            {
                _cmdFailed = true;
                MelonLogger.Warning("[AgyAvatarMask] command mask disabled, back to the camera: " + ex);
            }
        }

        private static void DrawHideStencil(CommandBuffer c, Camera cam, int camMask)
        {
            int nAct = -1, nPass = 0, nDraw = 0;
            try {
            if (_hideFeat == null) return;
            var active = SubmeshOutlineTarget.Active;
            nAct = active != null ? active.Count : -2;
            if (active == null || active.Count == 0) return;
            var settings = _hideFeat.settings;
            if (settings == null || settings.stencilOverrideMaterial == null) return;
            int layerMask = settings.layerMask.value;
            uint rLayerMask = settings.renderingLayerMask.value;
            float threshold = settings.threshold;
            Material overrideMat = settings.stencilOverrideMaterial;
            int alphaId = SubmeshHideOutlineStencilFeature.Pass.alphaMaskId;
            // frustum planes from the camera matrices (GeometryUtility.CalculateFrustumPlanes is stripped in this build)
            Matrix4x4 m = cam.projectionMatrix * cam.worldToCameraMatrix;
            var pl = FrustumPlanes(m);
            if (_mats == null) _mats = new Il2CppSystem.Collections.Generic.List<Material>(8);
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var target = active[i];
                if (target == null) continue;
                var r = target.TargetRenderer;
                if (r == null || !r.enabled) continue;
                int layerBit = 1 << (r.gameObject.layer & 31);
                if ((layerMask & layerBit) == 0 || (camMask & layerBit) == 0) continue;
                if ((r.renderingLayerMask & rLayerMask) == 0) continue;
                if (!AabbMaybeVisible(pl, r.bounds)) continue;
                int subMeshCount = SubmeshHideOutlineStencilFeature.Pass.GetSubMeshCount(r);
                if (subMeshCount <= 0) continue;
                _mats.Clear();
                r.GetSharedMaterials(_mats);
                int matCount = _mats.Count;
                if (matCount == 0) continue;
                if (subMeshCount > matCount) subMeshCount = matCount;
                for (int s = 0; s < subMeshCount; s++)
                {
                    var mat = _mats[s];
                    if (mat == null || !mat.HasProperty(alphaId)) continue;
                    if (mat.GetFloat(alphaId) > threshold) continue;
                    c.DrawRenderer(r, overrideMat, s); nDraw++;
                }
                nPass++;
            }
            } finally { if (Time.unscaledTime >= _nextHideLog) { _nextHideLog = Time.unscaledTime + 10f; MelonLogger.Msg($"[AgyAvatarMask] hide stencil: feature={(_hideFeat != null)} active={nAct} passed={nPass} draws={nDraw} outlineMat={(_outlineMat != null ? _outlineMat.name : "none")} layers=0x{_outlineLayers:X}"); } }
        }
        private static float _nextHideLog;

        // Gribb-Hartmann planes (a, b, c, d with the normal pointing inwards), normalised.
        private static float[] _pl = new float[24];
        private static float[] FrustumPlanes(Matrix4x4 m)
        {
            float[] r0 = { m.m00, m.m01, m.m02, m.m03 }, r1 = { m.m10, m.m11, m.m12, m.m13 }, r2 = { m.m20, m.m21, m.m22, m.m23 }, r3 = { m.m30, m.m31, m.m32, m.m33 };
            for (int k = 0; k < 6; k++)
            {
                float sgn = (k & 1) == 0 ? 1f : -1f;
                float[] row = k < 2 ? r0 : k < 4 ? r1 : r2;
                float a = r3[0] + sgn * row[0], b = r3[1] + sgn * row[1], c = r3[2] + sgn * row[2], d = r3[3] + sgn * row[3];
                float len = (float)Math.Sqrt(a * a + b * b + c * c);
                if (len < 1e-8f) len = 1f;
                _pl[k * 4] = a / len; _pl[k * 4 + 1] = b / len; _pl[k * 4 + 2] = c / len; _pl[k * 4 + 3] = d / len;
            }
            return _pl;
        }
        // Conservative: false only when the box is clearly outside one plane (drawing a renderer that is off screen
        // changes nothing, so any doubt draws it).
        private static bool AabbMaybeVisible(float[] pl, Bounds bb)
        {
            Vector3 c = bb.center, e = bb.extents;
            for (int k = 0; k < 6; k++)
            {
                float a = pl[k * 4], b = pl[k * 4 + 1], cc = pl[k * 4 + 2], d = pl[k * 4 + 3];
                float dist = a * c.x + b * c.y + cc * c.z + d;
                float rad = Math.Abs(a) * e.x + Math.Abs(b) * e.y + Math.Abs(cc) * e.z;
                if (dist + rad < -0.01f) return false;
            }
            return true;
        }

        public static string Describe() { return $"AvatarMask: on={_on} failed={_failed} rt={(_rt != null ? _rt.width + "x" + _rt.height : "none")}"; }
    }
}
