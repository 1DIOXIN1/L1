using System;
using System.Collections.Generic;
using _Project.Develop.Runtime.Configs.Meta.Weapon;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponsType;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace _Project.Develop.Runtime.UI.Gameplay.Workbench
{
    // An isolated presentation copy of the actual first-person asset. No weapon, inventory or gameplay state is mutated.
    public sealed class WorkbenchModelPreview : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        private const int PreviewLayer = 31;
        private sealed class Part
        {
            public Renderer Renderer;
            public Material[] Original;
            public Material[] Projection;
            public WeaponAttachments Show, Replace;
            public bool Visible;
        }
        private readonly List<Part> _parts = new();
        private RawImage _image;
        private GameObject _stage, _model;
        private Transform _pivot;
        private Camera _camera;
        private RenderTexture _texture;
        private Material _ghost, _composite;
        private WeaponType? _type;
        private WeaponAttachments _installed, _hover;
        private float _yaw = -12f, _pitch = 6f, _zoom = 1f, _fit;
        private bool _ready;
        public bool Ready => _ready;

        public void SetWeapon(WeaponType type, WeaponAttachments installed)
        {
            if (_image == null) _image = GetComponent<RawImage>();
            if (_type != type || !_model) Build(type);
            _installed = installed;
            _hover = WeaponAttachments.None;
            if (!_ready) return;
            gameObject.SetActive(true);
            _camera.enabled = true;
            ApplyParts();
        }

        public void SetHover(WeaponAttachments slot)
        {
            if (!_ready || _hover == slot) return;
            _hover = slot;
            ApplyParts();
        }

        private void Build(WeaponType type)
        {
            _ready = false;
            _type = type;
            if (_model) { _model.SetActive(false); Destroy(_model); _model = null; }
            _parts.Clear();
            string resource = type == WeaponType.Usp ? "Iskra" : type == WeaponType.Ak74 ? "Rezon" : type == WeaponType.Shotgun ? "Prolom" : null;
            if (resource == null) return;
            GameObject prefab = Resources.Load<GameObject>("EXO404/WorkbenchModels/" + resource);
            if (!prefab) return;
            EnsureStage();
            _pivot.localRotation = Quaternion.identity;
            _model = Instantiate(prefab, _pivot, false);
            _model.name = "Workbench display " + resource;
            _model.transform.localScale *= 8f;
            foreach (Transform t in _model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PreviewLayer;
            foreach (Animator a in _model.GetComponentsInChildren<Animator>(true)) a.enabled = false;
            foreach (Collider c in _model.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            bool found = false;
            Bounds all = default;
            foreach (Renderer r in _model.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                if (r is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = true;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                bool visible = !n.Contains("Arms") && !n.EndsWith("_Round", StringComparison.Ordinal) &&
                    !n.Contains("_Shell");
                WeaponAttachments show = WeaponAttachments.None, replace = WeaponAttachments.None;
                if (n.Contains("_Att_Mag")) show = WeaponAttachments.Magazine;
                else if (n.Contains("_Att_Suppressor")) show = WeaponAttachments.Suppressor;
                else if (n.Contains("_Att_RedDot") || n.Contains("_Att_Sight")) show = WeaponAttachments.Sight;
                else if (n.Contains("_Att_Foregrip") || n.Contains("_Att_PumpGrip")) show = WeaponAttachments.Grip;
                else if (n.Contains("_Att_Recoil")) show = WeaponAttachments.Stock;
                else if (n.Contains("_Att_")) visible = false;
                if (n == "R404_PST_Magazine" || n == "R404_AR_Magazine") replace = WeaponAttachments.Magazine;
                if (n == "R404_AR_IronSights") replace = WeaponAttachments.Sight;
                if (n == "R404_SG_Stock") replace = WeaponAttachments.Stock;
                Material[] original = r.sharedMaterials;
                Material[] projected = new Material[original.Length];
                for (int i = 0; i < projected.Length; i++) projected[i] = _ghost;
                _parts.Add(new Part { Renderer = r, Original = original, Projection = projected, Show = show, Replace = replace, Visible = visible });
                if (visible)
                {
                    if (!found) { all = r.bounds; found = true; }
                    else all.Encapsulate(r.bounds);
                }
            }
            if (!found) return;
            _model.transform.position += _pivot.position - all.center;
            // Fit to the widest attachment combination, so hovering does not shift or rescale the model.
            _fit = Mathf.Max(all.size.y * .68f, all.size.x * .58f / _camera.aspect, all.size.x * .26f);
            _camera.orthographicSize = _fit;
            _yaw = -12f; _pitch = 6f; _zoom = 1f;
            Rotate();
            _ready = true;
        }

        private void EnsureStage()
        {
            if (_stage) return;
            _stage = new GameObject("Workbench preview stage");
            _stage.transform.position = new Vector3(0f, -250f, 0f);
            _pivot = new GameObject("Weapon rotation").transform;
            _pivot.SetParent(_stage.transform, false);
            var cameraObject = new GameObject("Workbench preview camera");
            cameraObject.transform.SetParent(_stage.transform, false);
            cameraObject.transform.localPosition = new Vector3(0, 0, -8f);
            cameraObject.transform.localRotation = Quaternion.identity;
            _camera = cameraObject.AddComponent<Camera>();
            _camera.enabled = false;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.magenta;
            _camera.orthographic = true;
            _camera.nearClipPlane = .05f;
            _camera.farClipPlane = 20f;
            _camera.cullingMask = 1 << PreviewLayer;
            _camera.allowHDR = false;
            _camera.allowMSAA = false;
            _camera.useOcclusionCulling = false;
            var extra = _camera.GetUniversalAdditionalCameraData();
            extra.renderPostProcessing = false;
            extra.renderShadows = false;
            extra.requiresColorOption = CameraOverrideOption.Off;
            extra.requiresDepthOption = CameraOverrideOption.Off;
            _texture = new RenderTexture(768, 640, 24, RenderTextureFormat.ARGB32) { name = "Workbench model buffer", antiAliasing = 1 };
            _texture.Create();
            _camera.targetTexture = _texture;
            _camera.aspect = (float)_texture.width / _texture.height;
            _image.texture = _texture;
            _image.color = Color.white;
            Shader composite=Resources.Load<Shader>("EXO404/WorkbenchComposite");
            if(composite) { _composite=new Material(composite); _image.material=_composite; }
            LightAt("Workbench key", new Vector3(-3,4,-5), 47f, new Color(.95f,.97f,1f));
            LightAt("Workbench rim", new Vector3(3,3,4), 32f, new Color(.93f,.97f,1f));
            LightAt("Workbench fill", new Vector3(1,-2,-4), 22f, new Color(.86f,.91f,1f));
            Shader shader = Resources.Load<Shader>("EXO404/WorkbenchProjection");
            if (shader) _ghost = new Material(shader) {name="Workbench attachment projection"};
        }

        private void LightAt(string label, Vector3 pos, float intensity, Color color)
        {
            var obj = new GameObject(label);
            obj.transform.SetParent(_stage.transform, false);
            obj.transform.localPosition = pos;
            var light = obj.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 18f;
            light.intensity = intensity;
            light.color = color;
            light.cullingMask = 1 << PreviewLayer;
            light.shadows = LightShadows.None;
        }

        private void ApplyParts()
        {
            var shown = _installed | _hover;
            foreach (Part part in _parts)
            {
                var r = part.Renderer;
                if (!r) continue;
                bool visible = part.Visible && (part.Show == WeaponAttachments.None || (shown & part.Show) != 0) &&
                    (part.Replace == WeaponAttachments.None || (shown & part.Replace) == 0);
                if (visible && !r.gameObject.activeSelf) r.gameObject.SetActive(true);
                r.enabled = visible;
                bool projected = visible && _ghost && part.Show != WeaponAttachments.None && (_hover & part.Show) != 0;
                r.sharedMaterials = projected ? part.Projection : part.Original;
            }
        }

        private void Rotate() => _pivot.localRotation = Quaternion.Euler(_pitch, _yaw, 0);
        public void OnBeginDrag(PointerEventData e) { }
        public void OnDrag(PointerEventData e)
        {
            if (!_ready || e.button != PointerEventData.InputButton.Left) return;
            _yaw -= e.delta.x * .45f;
            _pitch = Mathf.Clamp(_pitch + e.delta.y * .28f, -30f, 30f);
            Rotate();
        }
        public void OnEndDrag(PointerEventData e) { }
        public void OnScroll(PointerEventData e)
        {
            if (!_ready) return;
            _zoom = Mathf.Clamp(_zoom - e.scrollDelta.y * .07f, .8f, 1.3f);
            _camera.orthographicSize = _fit * _zoom;
        }
        private void OnEnable() { if (_ready && _camera) _camera.enabled = true; }
        private void OnDisable()
        {
            if (_camera) _camera.enabled = false;
            if (_ready) { _hover = WeaponAttachments.None; ApplyParts(); }
        }
        private void OnDestroy()
        {
            if (_stage) Destroy(_stage);
            if (_ghost) Destroy(_ghost); if (_composite) Destroy(_composite);
            if (_texture) { _texture.Release(); Destroy(_texture); }
        }
    }

    public sealed class WorkbenchOfferHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Action<bool> Changed;
        public void OnPointerEnter(PointerEventData e) => Changed?.Invoke(true);
        public void OnPointerExit(PointerEventData e) => Changed?.Invoke(false);
        private void OnDisable() => Changed?.Invoke(false);
    }
}
