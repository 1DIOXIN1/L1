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

        public override void Create()
        {
            _pass?.Dispose();
            CoreUtils.Destroy(_material);
            Shader shader = settings.shader != null ? settings.shader : Shader.Find("Hidden/REMNANT/Industrial Graphic");
            if (shader == null) return;
            _material = CoreUtils.CreateEngineMaterial(shader);
            _pass = new StylePass(_material, settings);
        }

        private bool SupportsCamera(in CameraData camera)
        {
            if (_pass == null || settings.strength <= 0f || camera.renderType == CameraRenderType.Overlay)
                return false;
            return camera.cameraType == CameraType.Game ||
                   (settings.showInSceneView && camera.cameraType == CameraType.SceneView);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            Shader.SetGlobalVector("_RemnantGraphicSurface", new Vector4(settings.materialStyle,settings.textureDetail,settings.normalDetail,0.025f));
            Shader.SetGlobalVector("_RemnantGraphicLighting", new Vector4(settings.shadowThreshold,settings.keyThreshold,0.46f,0.13f));
            Shader.SetGlobalVector("_RemnantPainterlySurface", new Vector4(settings.brushStrength, settings.brushScale, settings.paintedHighlights, settings.textureDetail));
            if (settings.brushTexture != null) Shader.SetGlobalTexture("_RemnantBrushMap", settings.brushTexture);
            RemnantPaintedReflection.Apply(renderingData.cameraData.camera, settings.painterly);
            if (!SupportsCamera(renderingData.cameraData)) return;
            _pass.ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
            renderer.EnqueuePass(_pass);
        }

        public override void SetupRenderPasses(ScriptableRenderer renderer, in RenderingData renderingData)
        {
            if (SupportsCamera(renderingData.cameraData)) _pass.SetSource(renderer.cameraColorTargetHandle);
        }

        protected override void Dispose(bool disposing)
        {
            _pass?.Dispose();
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
                int count = 0;
                if (_settings.livingShadows)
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
                    Blitter.BlitCameraTexture(cmd, _source, _temporary, _material, 0);
                    Blitter.BlitCameraTexture(cmd, _temporary, _source);
                }
                context.ExecuteCommandBuffer(cmd);
                CommandBufferPool.Release(cmd);
            }
            public void Dispose() => _temporary?.Release();
        }
    }
}
