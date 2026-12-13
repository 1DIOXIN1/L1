using System;
using _Project.Develop.Runtime.Rendering;
using _Project.Develop.Runtime.Configs.Core.Gameplay.Atmosphere;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Atmosphere
{
    public sealed class LevelAtmosphere : MonoBehaviour
    {
        private const string PostProcessingLayerName = "PostProcessing";

        [SerializeField] private LevelAtmosphereConfig config;
        [SerializeField] private ParticleSystem dustParticles;
        [SerializeField] private RemnantGraphicStyleFeature visualStyle;
        [SerializeField] private RemnantVisualStylePreset forgePreset;

        private Transform _dustFollow;
        private VolumeProfile _runtimeProfile;
        private int _postProcessingLayer;

        private void Awake()
        {
            if (config == null)
                throw new MissingReferenceException($"{nameof(LevelAtmosphere)} requires a {nameof(LevelAtmosphereConfig)}.");

            _postProcessingLayer = LayerMask.NameToLayer(PostProcessingLayerName);
            if (_postProcessingLayer < 0)
                _postProcessingLayer = 0;

            ApplyLightingAndFog();
            SetupPostProcessingVolume();
            ApplyDustSettings();
            TryBindCameras();
        }

        private void LateUpdate()
        {
            if (dustParticles == null || config.DustEnabled == false)
                return;

            if (_dustFollow == null)
                TryBindCameras();

            if (_dustFollow == null)
                return;

            dustParticles.transform.position = _dustFollow.position;
        }

        private void OnDestroy()
        {
            if (_runtimeProfile != null)
                Destroy(_runtimeProfile);
        }

        private void ApplyLightingAndFog()
        {
            RenderSettings.fog = config.FogEnabled;
            RenderSettings.fogMode = config.FogMode;
            RenderSettings.fogColor = config.FogColor;
            RenderSettings.fogDensity = config.FogDensity;
            RenderSettings.fogStartDistance = config.FogStartDistance;
            RenderSettings.fogEndDistance = config.FogEndDistance;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = config.AmbientSkyColor;
            RenderSettings.ambientEquatorColor = config.AmbientEquatorColor;
            RenderSettings.ambientGroundColor = config.AmbientGroundColor;
            RenderSettings.ambientIntensity = config.AmbientIntensity;
        }

        private void SetupPostProcessingVolume()
        {
            if (!config.PostProcessEnabled)
                return;

            gameObject.layer = _postProcessingLayer;
            Volume volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            // Keep the shared asset outside the lifetime of the generated fallback.
            if (visualStyle && visualStyle.isActive && visualStyle.settings.forgeSurface &&
                forgePreset && forgePreset.colorProfile && gameObject.scene.name != "MainMenu")
            {
                volume.sharedProfile = forgePreset.colorProfile;
                return;
            }

            _runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            _runtimeProfile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);

            ColorAdjustments color = _runtimeProfile.Add<ColorAdjustments>();
            color.saturation.Override(config.Saturation);
            color.contrast.Override(config.Contrast);
            color.postExposure.Override(config.PostExposure);
            color.colorFilter.Override(config.ColorFilter);

            Vignette vignette = _runtimeProfile.Add<Vignette>();
            vignette.intensity.Override(config.VignetteIntensity);
            vignette.smoothness.Override(0.55f);
            vignette.rounded.Override(true);

            FilmGrain grain = _runtimeProfile.Add<FilmGrain>();
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(config.GrainIntensity);

            Bloom bloom = _runtimeProfile.Add<Bloom>();
            bloom.intensity.Override(config.BloomIntensity);
            bloom.threshold.Override(config.BloomThreshold);

            volume.sharedProfile = _runtimeProfile;
        }

        private void TryBindCameras()
        {
            Camera[] cameras = FindObjectsOfType<Camera>();
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera camera = cameras[i];
                if (camera.enabled == false)
                    continue;

                if (config.PostProcessEnabled)
                    EnsurePostProcessLayer(camera);

                if (_dustFollow == null && camera.GetComponent<AudioListener>() != null)
                    _dustFollow = camera.transform;
            }
        }

        private void EnsurePostProcessLayer(Camera camera)
        {
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.volumeTrigger = camera.transform;
            data.volumeLayerMask = 1 << _postProcessingLayer;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        }

        private void ApplyDustSettings()
        {
            if (config.DustEnabled == false)
            {
                if (dustParticles != null)
                    dustParticles.gameObject.SetActive(false);
                return;
            }

            if (dustParticles == null)
                throw new MissingReferenceException(
                    $"{nameof(LevelAtmosphere)} requires dustParticles assigned on the prefab when dust is enabled.");

            dustParticles.gameObject.SetActive(true);

            ParticleSystem.MainModule main = dustParticles.main;
            main.startSize = config.DustSize;
            main.startColor = config.DustColor;

            ParticleSystem.EmissionModule emission = dustParticles.emission;
            emission.rateOverTime = config.DustEmissionRate;

            ParticleSystem.ShapeModule shape = dustParticles.shape;
            shape.scale = Vector3.one * config.DustBoxSize;

            if (dustParticles.isPlaying == false)
                dustParticles.Play(true);
        }
    }
}
