using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace _Project.Develop.Runtime.Rendering
{
    public sealed class RemnantGraphicStyleFeature : ScriptableRendererFeature
    {
        [Serializable]
        public sealed class StyleSettings
        {
            public Shader shader;
            public Shader forgeSurface;
            [Range(0,1)] public float forgeFog = .34f;
            [Range(0,1)] public float forgeDepth = .65f;
            [Range(0,1)] public float forgeEdge = .55f;
            [Range(0,1)] public float forgeAdapt = .55f;
            public enum ForgeQuality { Performance, Balanced, Ultra, MaxFPS }
            [Range(0,1)] public float forgeWater = .78f;
            [Range(0,1)] public float forgeMotes = .65f;
            [Range(0,1)] public float forgeLens = .5f;
            [Range(0,1)] public float forgeMetal = .68f;
            public bool forgeTAA = true;
            public ForgeQuality forgeQuality = ForgeQuality.Balanced;
            [Range(0,1)] public float forgeReflections = .38f;
            [Range(0,1)] public float forgeShafts = .48f;
            [Range(0,1)] public float forgeWear = .58f;
            [Range(0,1)] public float forgeCloseDetail = .65f;
            [Range(0, 2)] public float grainDetail = .8f;
            [Range(0, 2)] public float grazingLight = 1f;
            [Range(0, 1)] public float haze = .46f;
            [Range(0, 1)] public float localContrast = .45f;
            [Range(0, 1)] public float contactShade = .55f;
            [Range(-2, 2)] public float exposure;
            [Range(0f, 1f)] public float strength = 0.72f;
            [Range(0f, 1f)] public float tonalBands = 0.34f;
            [Range(3f, 12f)] public float bandCount = 5f;
            [Range(0f, 1f)] public float outlineStrength = 0.34f;
            [Range(0.5f, 2f)] public float outlinePixels = 0.85f;
            [Range(0.05f, 0.8f)] public float normalThreshold = 0.28f;
            [Range(0.01f, 0.2f)] public float depthThreshold = 0.035f;
            [Min(1f)] public float outlineFadeDistance = 32f;
            public bool showInSceneView = true;
            public bool livingShadows = true;
            [Range(0f,1f)] public float materialStyle = 1f;
            [Range(0f,1f)] public float textureDetail = 0.18f;
            [Range(0f,1f)] public float normalDetail = 0.16f;
            [Range(0.05f,1f)] public float shadowThreshold = 0.20f;
            [Range(0.3f,2f)] public float keyThreshold = 0.78f;
            public bool painterly;
            [Range(0f,1f)] public float painterlyShadowLift = .34f;
            [Range(0f,1f)] public float painterlyDesaturation = .39f;
            public Texture2D brushTexture;
            [Range(0f,1f)] public float brushStrength = 0.65f;
            [Range(0.1f,3f)] public float brushScale = 0.65f;
            [Range(0f,1f)] public float paintedHighlights = 0.55f;
            [NonSerialized] public float previewTime = -1f;
        }

        public StyleSettings settings = new();
        private Material _material;
        private StylePass _pass;

        // URP temporal history only applies to standalone gameplay cameras.
        private void ConfigureAA(ScriptableRenderContext context, Camera cam)
        {
            if (!Application.isPlaying || !isActive || !settings.forgeSurface ||
                cam.cameraType != CameraType.Game || cam.targetTexture || cam.orthographic ||
                cam.gameObject.scene.name == "MainMenu" ||
                !cam.TryGetComponent<UniversalAdditionalCameraData>(out var data) ||
                !data.renderPostProcessing || data.renderType != CameraRenderType.Base) return;
            bool temporal = settings.forgeTAA && !IsMaxFPS && settings.forgeQuality != StyleSettings.ForgeQuality.Performance &&
                !cam.allowDynamicResolution && data.cameraStack.Count == 0 &&
                (!cam.allowMSAA || UniversalRenderPipeline.asset.msaaSampleCount == 1) &&
                SystemInfo.supportsMotionVectors;
            data.antialiasing = temporal ? AntialiasingMode.TemporalAntiAliasing :
                AntialiasingMode.FastApproximateAntialiasing;
        }

        public override void Create()
        {
            _pass?.Dispose();
            CoreUtils.Destroy(_material);
            Shader shader = settings.shader != null ? settings.shader : Shader.Find("Hidden/REMNANT/Industrial Graphic");
            if (shader == null) return;
            _material = CoreUtils.CreateEngineMaterial(shader);
            _pass = new StylePass(_material, settings);
            RenderPipelineManager.beginCameraRendering -= ConfigureAA;
            RenderPipelineManager.beginCameraRendering += ConfigureAA;
        }

        private bool SupportsCamera(in CameraData camera)
        {
            if (_pass == null || settings.strength <= 0f || camera.renderType == CameraRenderType.Overlay)
                return false;
            return camera.cameraType == CameraType.Game ||
                   (settings.showInSceneView && camera.cameraType == CameraType.SceneView);
        }

        // Baked lightmaps lack a view-dependent specular term. Cache the scene
        // lights, then select a small nearby set without per-frame allocations.
        private readonly Vector4[] lampPositions = new Vector4[10];
        private readonly Vector4[] lampColors = new Vector4[10];
        private readonly Vector4[] lampAxes = new Vector4[10];
        private readonly float[] distances = new float[10];
        private Light[] lights;
        private int sceneHandle;
        private double nextRefresh;

        private bool IsMaxFPS => settings.forgeSurface != null && settings.forgeQuality == StyleSettings.ForgeQuality.MaxFPS;
        private Vector3 previousEye, previousForward;
        private double nextLampSort;
        private int cachedCount = -1;
        private void BindForgeLamps(Camera camera)
        {
            int scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            double now = Time.realtimeSinceStartupAsDouble;
            if (lights == null || scene != sceneHandle || now >= nextRefresh)
            {
                lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
                sceneHandle = scene;
                cachedCount = -1;
                nextRefresh = now + (Application.isPlaying ? 15 : 3);
            }
            int count = 0;
            Vector3 eye = camera.transform.position;
            Vector3 forward = camera.transform.forward;
            int limit = 4+3*(int)settings.forgeQuality;
            if (cachedCount >= 0 && now < nextLampSort && (eye-previousEye).sqrMagnitude < .01f &&
                Vector3.Dot(previousForward,forward)>.999f)
            {
                Shader.SetGlobalInt("_ForgeLampCount", Mathf.Min(cachedCount,limit));
                return;
            }
            previousEye = eye;
            previousForward = forward;
            nextLampSort = now+.2;
            foreach (Light lamp in lights)
            {
                if (!lamp || !lamp.isActiveAndEnabled || lamp.type != LightType.Spot ||
                    lamp.lightmapBakeType != LightmapBakeType.Baked || lamp.intensity <= 0) continue;
                Vector3 p = lamp.transform.position;
                float d = (p-eye).sqrMagnitude;
                if (d > 900) continue;
                float behind = Mathf.Max(0, -Vector3.Dot(p-eye,forward));
                d += 8f*behind*behind;
                int i = count;
                while (i > 0 && distances[i-1] > d)
                {
                    if (i < distances.Length)
                    {
                        distances[i] = distances[i-1];
                        lampPositions[i] = lampPositions[i-1];
                        lampColors[i] = lampColors[i-1];
                        lampAxes[i] = lampAxes[i-1];
                    }
                    i--;
                }
                if (i >= distances.Length) continue;
                count = Mathf.Min(count+1, distances.Length);
                distances[i] = d;
                Vector3 axis = lamp.transform.forward;
                lampPositions[i] = new Vector4(p.x,p.y,p.z,1f/Mathf.Max(.01f,lamp.range*lamp.range));
                lampAxes[i] = new Vector4(axis.x,axis.y,axis.z,Mathf.Cos(lamp.spotAngle*Mathf.Deg2Rad*.5f));
                Color tint = lamp.color;
                if (QualitySettings.activeColorSpace == ColorSpace.Linear) tint = tint.linear;
                lampColors[i] = new Vector4(tint.r,tint.g,tint.b,Mathf.Min(lamp.intensity,4f));
            }
            cachedCount = count;
            Shader.SetGlobalInt("_ForgeLampCount", Mathf.Min(count,limit));
            Shader.SetGlobalVectorArray("_ForgeLampPos", lampPositions);
            Shader.SetGlobalVectorArray("_ForgeLampTint", lampColors);
            Shader.SetGlobalVectorArray("_ForgeLampAxis", lampAxes);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (IsMaxFPS)
            {
                // Keep baked GI, local probes and material maps. No additional frame buffers.
                Shader.SetGlobalVector("_ForgeDetail",new Vector4(0,0,0,1));
                Shader.SetGlobalVector("_ForgeSurface",new Vector4(settings.strength,Mathf.Pow(2,settings.exposure),0,0));
                Shader.SetGlobalInt("_ForgeLampCount",0);
                return;
            }
            Shader.SetGlobalVector("_RemnantGraphicSurface", new Vector4(settings.materialStyle,settings.textureDetail,settings.normalDetail,0.025f));
            Shader.SetGlobalVector("_RemnantGraphicLighting", new Vector4(settings.shadowThreshold,settings.keyThreshold,0.46f,0.13f));
            Shader.SetGlobalVector("_RemnantPainterlySurface", new Vector4(settings.brushStrength, settings.brushScale, settings.paintedHighlights, settings.textureDetail));
            if (settings.brushTexture != null) Shader.SetGlobalTexture("_RemnantBrushMap", settings.brushTexture);
            if (settings.forgeSurface != null)
            {
                BindForgeLamps(renderingData.cameraData.camera);
                bool fast = settings.forgeQuality == StyleSettings.ForgeQuality.Performance;
                bool metro = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "NewMetro";
                Shader.SetGlobalVector("_ForgeV2",new Vector4(metro ? settings.forgeWater : 0,
                    settings.forgeMotes,settings.forgeLens,settings.forgeMetal));
                Shader.SetGlobalVector("_ForgeDetail",new Vector4(fast ? 0 : settings.forgeDepth,settings.forgeEdge,settings.forgeFog,0));
                Shader.SetGlobalVector("_ForgeSurface", new Vector4(settings.grainDetail, settings.grazingLight, settings.forgeWear, settings.forgeCloseDetail));
                Shader.SetGlobalVector("_ForgeEffects", new Vector4(fast ? 0 : settings.forgeReflections, settings.forgeShafts, (int)settings.forgeQuality, 0));
            }
            RemnantPaintedReflection.Apply(renderingData.cameraData.camera, settings.painterly);
            if (!SupportsCamera(renderingData.cameraData)) return;
            bool skipNormals = settings.forgeSurface && (settings.forgeQuality != StyleSettings.ForgeQuality.Ultra || settings.forgeReflections <= 0);
            _pass.ConfigureInput(skipNormals ? ScriptableRenderPassInput.Depth : ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
            renderer.EnqueuePass(_pass);
        }

        public override void SetupRenderPasses(ScriptableRenderer renderer, in RenderingData renderingData)
        {
            if (!IsMaxFPS && SupportsCamera(renderingData.cameraData)) _pass.SetSource(renderer.cameraColorTargetHandle);
        }

        protected override void Dispose(bool disposing)
        {
            _pass?.Dispose();
            RenderPipelineManager.beginCameraRendering -= ConfigureAA;
            _pass = null;
            CoreUtils.Destroy(_material);
        }

        private sealed class StylePass : ScriptableRenderPass
        {
            private const int MaxZones = 4;
            private readonly Material _material;
            private readonly StyleSettings _settings;
            private readonly ProfilingSampler _profiling = new("REMNANT Industrial Graphic");
            private readonly Matrix4x4[] _zoneMatrices = new Matrix4x4[MaxZones];
            private readonly Vector4[] _zoneExtents = new Vector4[MaxZones];
            private readonly Vector4[] _zoneMotion = new Vector4[MaxZones];
            private readonly Vector4[] _paintPositions = new Vector4[3];
            private readonly Vector4[] _paintDirections = new Vector4[3];
            private readonly Vector4[] _paintColors = new Vector4[3];
            private RTHandle _source;
            private RTHandle _temporary;
            private RTHandle previousEV, nextEV;
            private Camera lastCamera;
            private int lastFrame = -10;

            private void UpdateExposure(CommandBuffer cmd, CameraData data)
            {
                var cam = data.camera;
                bool active = _settings.forgeAdapt > 0 && data.cameraType == CameraType.Game &&
                    data.renderType == CameraRenderType.Base && !cam.orthographic &&
                    cam.gameObject.scene.name != "MainMenu" && (cam.targetTexture == null || cam.CompareTag("MainCamera"));
                if (!active)
                {
                    cmd.SetGlobalTexture("_ForgeExposure", Texture2D.whiteTexture);
                    return;
                }
                bool reset = previousEV == null || nextEV == null;
                previousEV ??= RTHandles.Alloc(1,1,colorFormat:UnityEngine.Experimental.Rendering.GraphicsFormat.R16G16B16A16_SFloat,name:"Forge EV A");
                nextEV ??= RTHandles.Alloc(1,1,colorFormat:UnityEngine.Experimental.Rendering.GraphicsFormat.R16G16B16A16_SFloat,name:"Forge EV B");
                reset |= cam != lastCamera || Time.frameCount - lastFrame > 2;
                lastCamera = cam;
                lastFrame = Time.frameCount;
                cmd.SetGlobalTexture("_ForgeHistory",reset ? Texture2D.whiteTexture : (Texture)previousEV.rt);
                cmd.SetGlobalVector("_ForgeMeter",new Vector4(_settings.forgeAdapt,
                    Mathf.Clamp(Time.unscaledDeltaTime, .001f, .1f),0,0));
                Blitter.BlitCameraTexture(cmd,_source,nextEV,_material,1);
                cmd.SetGlobalTexture("_ForgeExposure",nextEV.nameID);
                (previousEV,nextEV) = (nextEV,previousEV);
            }

            public StylePass(Material material, StyleSettings settings)
            {
                _material = material;
                _settings = settings;
                // Opaque scene only: particles, world-space UI and overlay UI retain their own materials.
                renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            }
            public void SetSource(RTHandle source) => _source = source;

            public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
            {
                var descriptor = renderingData.cameraData.cameraTargetDescriptor;
                descriptor.depthBufferBits = 0;
                descriptor.msaaSamples = 1;
                RenderingUtils.ReAllocateIfNeeded(ref _temporary, descriptor, FilterMode.Bilinear,
                    TextureWrapMode.Clamp, name: "_RemnantGraphicTemporary");
            }

            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
            {
                if (_source == null || _temporary == null || _material == null) return;
                _material.SetVector("_Style", new Vector4(_settings.strength, _settings.tonalBands,
                    _settings.bandCount, _settings.outlineStrength));
                _material.SetVector("_Edges", new Vector4(_settings.outlinePixels, _settings.normalThreshold,
                    _settings.depthThreshold, _settings.outlineFadeDistance));
                if (_settings.forgeSurface != null)
                {
                    var grade = VolumeManager.instance.stack.GetComponent<ForgeHalation>();
                    _material.SetFloat("_ForgeHalation", grade?.strength.value ?? 0f);
                    _material.SetFloat("_ForgeCinema", grade?.cinematicDepth.value ?? 0f);
                }
                if (_settings.forgeSurface != null)
                    _material.SetVector("_ForgeGrade", new Vector4(_settings.haze, _settings.localContrast,
                        _settings.contactShade, Mathf.Pow(2, _settings.exposure)));
                int count = 0;
                if (_settings.livingShadows && !_settings.forgeSurface)
                {
                    var camera = renderingData.cameraData.camera;
                    // Nearest zones are stable and avoid allocating/sorting during rendering.
                    for (int slot = 0; slot < MaxZones; slot++)
                    {
                        RemnantShadowZone nearest = null;
                        float nearestDistance = float.PositiveInfinity;
                        foreach (var zone in RemnantShadowZone.ActiveZones)
                        {
                            if (zone == null || !zone.isActiveAndEnabled || zone.intensity <= 0f) continue;
                            float distance = (zone.transform.position - camera.transform.position).sqrMagnitude;
                            bool selected = false;
                            for (int previous = 0; previous < count; previous++)
                                if (_zoneMatrices[previous] == zone.transform.worldToLocalMatrix) selected = true;
                            if (!selected && distance < nearestDistance) { nearest = zone; nearestDistance = distance; }
                        }
                        if (nearest == null) break;
                        _zoneMatrices[count] = nearest.transform.worldToLocalMatrix;
                        Vector3 half = nearest.size * 0.5f;
                        _zoneExtents[count] = new Vector4(half.x, half.y, half.z, nearest.edgeFeather);
                        _zoneMotion[count] = new Vector4(nearest.intensity, nearest.motionSpeed, nearest.distortionPixels, 0f);
                        count++;
                    }
                }
                _material.SetFloat("_ShadowTime", _settings.previewTime >= 0f ? _settings.previewTime : Application.isPlaying ? Time.time : Time.realtimeSinceStartup);
                _material.SetInt("_ZoneCount", count);
                if (count > 0)
                {
                    _material.EnableKeyword("REMNANT_LIVING_SHADOWS");
                    _material.SetMatrixArray("_ZoneWorldToLocal", _zoneMatrices);
                    _material.SetVectorArray("_ZoneHalfSize", _zoneExtents);
                    _material.SetVectorArray("_ZoneMotion", _zoneMotion);
                }
                else _material.DisableKeyword("REMNANT_LIVING_SHADOWS");
                if (_settings.painterly)
                {
                    _material.SetVector("_RemnantPainterlyGrade", new Vector4(_settings.painterlyShadowLift,
                        _settings.painterlyDesaturation, 0f, 0f));
                    RemnantWetPlatform.Apply(_material);
                    int beams = 0;
                    foreach (var beam in RemnantPaintedLightBeam.Active)
                    {
                        if (beam == null || !beam.isActiveAndEnabled || beam.gameObject.scene != renderingData.cameraData.camera.gameObject.scene &&
                            beam.gameObject.scene != UnityEngine.SceneManagement.SceneManager.GetActiveScene()) continue;
                        var position = beam.transform.position;
                        var direction = beam.transform.forward;
                        Color color = beam.tint.linear;
                        _paintPositions[beams] = new Vector4(position.x, position.y, position.z, beam.length);
                        _paintDirections[beams] = new Vector4(direction.x, direction.y, direction.z, beam.width);
                        _paintColors[beams] = new Vector4(color.r, color.g, color.b, beam.density);
                        if (++beams == _paintPositions.Length) break;
                    }
                    _material.SetInt("_PaintBeamCount", beams);
                    if (beams != 0)
                    {
                        _material.SetVectorArray("_PaintBeamPosition", _paintPositions);
                        _material.SetVectorArray("_PaintBeamDirection", _paintDirections);
                        _material.SetVectorArray("_PaintBeamColor", _paintColors);
                    }
                }
                CommandBuffer cmd = CommandBufferPool.Get();
                using (new ProfilingScope(cmd, _profiling))
                {
                    if (_settings.forgeSurface != null) UpdateExposure(cmd,renderingData.cameraData);
                    Blitter.BlitCameraTexture(cmd, _source, _temporary, _material, 0);
                    Blitter.BlitCameraTexture(cmd, _temporary, _source);
                }
                context.ExecuteCommandBuffer(cmd);
                CommandBufferPool.Release(cmd);
            }
            public void Dispose() { _temporary?.Release(); previousEV?.Release(); nextEV?.Release(); }
        }
    }
}
