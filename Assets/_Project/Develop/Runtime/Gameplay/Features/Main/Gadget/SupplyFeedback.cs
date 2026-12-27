using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using _Project.Develop.Runtime.Configs.Meta.Gadget.GadgetsConfigs;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Gadget
{
    // One driver for transient item visuals. Only active during the corresponding effect.
    public sealed class SupplyFeedback : MonoBehaviour
    {
        private enum Mode { Chamber, Wave, Screen }
        private Mode _mode;
        private Transform _anchor;
        private Renderer _charge;
        private Transform _visual;
        private Renderer _surface;
        private MaterialPropertyBlock _block;
        private RawImage _overlay;
        private Light _flash;
        private float _age, _radius;
        private bool _stim;

        public static AudioSource Sound(GameObject host, AudioClip clip, float gain, bool spatial = false, bool loop = false)
        {
            if (!clip) return null;
            var s = host.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.clip = clip;
            s.spatialBlend = spatial ? 1f : 0f;
            s.minDistance = 4;
            s.maxDistance = 36;
            s.dopplerLevel = 0;
            s.volume = gain;
            s.loop = loop;
            s.Play();
            return s;
        }

        public static void Chamber(GameObject host, MissionSuppliesConfig config, Transform camera)
        {
            MeshRenderer charge = null;
            foreach (var r in host.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.name == "Charge") charge = r;
                if (r.name.StartsWith("FX • Arc")) r.enabled = false;
            }
            if (!charge || !config.EmpCore) return;
            var fx = host.AddComponent<SupplyFeedback>();
            fx._anchor = camera;
            fx._charge = charge;
            // Keep the animated mesh as a position and visibility driver for the luminous core.
            charge.forceRenderingOff = true;
            fx.Surface(PrimitiveType.Quad, config.EmpCore);
            fx._visual.localScale = Vector3.one * (.069f / Mathf.Abs(host.transform.lossyScale.x));
            fx.LateUpdate();
        }

        private void Surface(PrimitiveType type, Material material)
        {
            var surface = GameObject.CreatePrimitive(type);
            var col = surface.GetComponent<Collider>();
            col.enabled = false;
            Destroy(col);
            surface.name = material.name;
            surface.layer = gameObject.layer;
            _visual = surface.transform;
            _visual.SetParent(transform, false);
            _surface = surface.GetComponent<MeshRenderer>();
            _surface.sharedMaterial = material;
            _surface.shadowCastingMode = ShadowCastingMode.Off;
            _surface.receiveShadows = false;
        }

        public static void Discharge(Vector3 point, MissionSuppliesConfig config)
        {
            var host = new GameObject("EMP pressure front");
            host.transform.position = point;
            Sound(host, config.EmpBlast, .93f, true);
            Destroy(host, 2.5f);
            if (!config.EmpWave) return;
            var fx = host.AddComponent<SupplyFeedback>();
            fx._mode = Mode.Wave;
            fx._radius = config.EmpRadius;
            fx.Surface(PrimitiveType.Sphere, config.EmpWave);
            fx._visual.localScale = Vector3.one * .1f;
            fx._block = new MaterialPropertyBlock();
            fx._flash = host.AddComponent<Light>();
            fx._flash.range = config.EmpRadius;
            fx._flash.color = new Color(.15f,.64f,1);
            fx._flash.shadows = LightShadows.None;
        }

        public static void Recovery(bool stim, MissionSuppliesConfig config)
        {
            var mat = stim ? config.StimScreen : config.MedScreen;
            if (!mat) return;
            var host = new GameObject("Supply pulse", typeof(Canvas));
            var canvas = host.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -1;
            var fx = host.AddComponent<SupplyFeedback>();
            fx._mode = Mode.Screen;
            fx._stim = stim;
            var screen = new GameObject("Edge light", typeof(RectTransform), typeof(RawImage));
            screen.transform.SetParent(host.transform,false);
            var image = fx._overlay = screen.GetComponent<RawImage>();
            image.raycastTarget = false;
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.sizeDelta = Vector2.zero;
            image.material = mat;
            image.color = Color.clear;
            Destroy(host, 1.65f);
        }

        private void LateUpdate()
        {
            _age += Time.deltaTime;
            if (_mode == Mode.Chamber)
            {
                if (!_charge || !_anchor || !_charge.enabled)
                {
                    _surface.enabled = false;
                    enabled = false;
                    return;
                }
                _visual.SetPositionAndRotation(_charge.bounds.center, _anchor.rotation);
            }
            else if (_mode == Mode.Wave)
            {
                float t = Mathf.Clamp01(_age / .55f);
                _visual.localScale = Vector3.one * (2 * _radius * (1 - (1-t)*(1-t)));
                _block.SetFloat("_Fade", 1 - Mathf.SmoothStep(0,1,(t-.55f)/.45f));
                _surface.SetPropertyBlock(_block);
                _flash.intensity = 5 * Mathf.Exp(-_age*13);
                if (t >= 1) _surface.enabled = _flash.enabled = enabled = false;
            }
            else
            {
                float t = _age / (_stim ? 1.45f : 1.15f);
                Color tint = _stim ? new Color(1,.48f,.08f) : new Color(.09f,1,.69f);
                tint.a = Mathf.SmoothStep(0,1,t*10) * (1-Mathf.SmoothStep(0,1,t));
                _overlay.color = tint;
            }
        }
    }
}