using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.FireModes;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponsType;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.PlayerCharacter;
using _Project.Develop.Runtime.UI.Core;
using _Project.Develop.Runtime.UI.Gameplay.Phone;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace _Project.Develop.Runtime.UI.Gameplay
{
    [DefaultExecutionOrder(320)]
    public class GameplayScreenView : MonoBehaviour, IView
    {
        [SerializeField] private Text supplyCounts;
        [SerializeField] private Slider healthSlider;
        [SerializeField] private Slider staminaSlider;
        [SerializeField] private TMP_Text currentAmmoText;
        [SerializeField] private TMP_Text maxAmmoText;
        [SerializeField] private TMP_Text weaponNameText;
        [SerializeField] private Image weaponIconImage;
        [SerializeField] private GameObject sequenceViewRoot;
        [SerializeField] private PhoneView phoneView;
        [SerializeField] private GameObject crosshair;
        [SerializeField] private bool useExo404 = true;
        private Exo404Hud _exo;

        public PhoneView PhoneView => phoneView;

        private void Awake()
        {
            if (sequenceViewRoot != null)
                sequenceViewRoot.SetActive(false);

            if (phoneView != null)
                phoneView.SetVisible(false);
            if (useExo404)
            {
                _exo = Exo404Hud.Create(transform);
                foreach (string legacy in new[] {"HealthGroup","AmmoGroup","ConsumablesGroup","MissionSupplyCounts"})
                {
                    var item = transform.Find(legacy);
                    if (item != null) item.gameObject.SetActive(false);
                }
            }
        }

        public void SetArsenalVisible(bool visible) => _exo?.SetArsenal(visible);

        private PlayerCamera _view;
        private PlayerFirstPersonWeapons _hands;
        private Image[] _strokes;
        private Vector2[] _baseOffsets;
        private readonly Image[] _ticks = new Image[4];
        private RawImage _sightDot;
        private Texture2D _sightMap;
        private Canvas _canvas;
        private float _gap;
        private float _impactDuration;
        private float _impactRemaining;
        private Color _impactColor;
        private bool _kill;

        public void BindReticle(Player player, PlayerCamera camera)
        {
            _view = camera;
            _hands = player ? player.GetComponent<PlayerFirstPersonWeapons>() : null;
            if (!crosshair || _sightDot) return;
            _canvas = crosshair.GetComponentInParent<Canvas>(true);
            _strokes = crosshair.GetComponentsInChildren<Image>(true);
            _baseOffsets = new Vector2[_strokes.Length];
            for (int i = 0; i < _strokes.Length; ++i)
                _baseOffsets[i] = _strokes[i].rectTransform.anchoredPosition;

            for (int i = 0; i < 4; ++i)
            {
                var tick = new GameObject("Contact", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                tick.rectTransform.SetParent(crosshair.transform, false);
                tick.rectTransform.localRotation = Quaternion.Euler(0, 0, 45f + 90f * i);
                tick.raycastTarget = tick.enabled = false;
                _ticks[i] = tick;
            }

            // Dark rim stays legible against bright walls. The peripheral glow is below one pixel in ADS.
            const int size = 96;
            _sightMap = new Texture2D(size, size, TextureFormat.RGBA32, true)
                { name = "Collimator", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            for (int y = 0; y < size; ++y)
            for (int x = 0; x < size; ++x)
            {
                float r = new Vector2(x + .5f - size * .5f, y + .5f - size * .5f).magnitude / (size * .5f);
                Color core = Color.Lerp(new Color(1f, 1f, .8f), new Color(1f, .115f, .025f), Mathf.InverseLerp(.05f, .18f, r));
                Color rim = Color.Lerp(new Color(.2f, .018f, .006f, .82f), new Color(1f, .07f, .01f, .24f), Mathf.InverseLerp(.31f, .41f, r));
                rim.a *= 1f - Mathf.InverseLerp(.4f, .96f, r);
                _sightMap.SetPixel(x, y, Color.Lerp(core, rim, Mathf.InverseLerp(.225f, .29f, r)));
            }
            _sightMap.Apply(true, true);
            _sightDot = new GameObject("Collimator", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            _sightDot.rectTransform.SetParent(crosshair.transform, false);
            _sightDot.raycastTarget = _sightDot.enabled = false;
            _sightDot.texture = _sightMap;
        }

        public void SetCrosshairVisible(bool visible)
        {
            if (crosshair && crosshair.activeSelf != visible) crosshair.SetActive(visible);
            if (!visible) _impactRemaining = 0f;
        }

        public void ShowImpact(ShotFeedback contact)
        {
            if (contact == ShotFeedback.None || !_sightDot) return;
            _kill = contact == ShotFeedback.Destroyed;
            _impactColor = contact switch
            {
                ShotFeedback.Destroyed => new Color(1f, .22f, .105f),
                ShotFeedback.Sensor => new Color(1f, .73f, .185f),
                ShotFeedback.Stun => new Color(.24f, .9f, 1f),
                _ => new Color(.95f, .98f, 1f)
            };
            _impactRemaining = _impactDuration = _kill ? .29f : .155f;
        }

        private void LateUpdate()
        {
            IWeapon exoWeapon = _view ? _view.Player?.Combat?.Weapons?.CurrentWeapon : null;
            _exo?.SetTablet(phoneView != null && phoneView.IsVisible);
            _exo?.Tick(_view ? _view.LookCamera : null, exoWeapon != null && exoWeapon.IsReloading);
            if (!_sightDot || !_view || !crosshair.activeInHierarchy) return;
            Camera cam = _view.LookCamera;
            if (!cam) return;
            var weapon = _view.Player?.Combat?.Weapons?.CurrentWeapon as Weapon;
            bool ready = weapon != null && (!_hands || _hands.CanDisplayReticle);
            float scale = _canvas ? Mathf.Max(.1f, _canvas.scaleFactor) : 1f;
            float unit = Mathf.Max(1f, cam.pixelHeight / 1080f) / scale;
            float spread = ready && weapon.Type != WeaponType.StunGun ? weapon.CurrentSpread * Mathf.Deg2Rad : 0f;
            float radius = Mathf.Tan(spread) * .5f * cam.pixelHeight / (Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) * scale);
            _gap = Mathf.Lerp(_gap, Mathf.Clamp(radius - 6f, 0f, 62f * unit), 1f - Mathf.Exp(-Time.deltaTime * (radius > _gap ? 25f : 12f)));
            for (int i = 0; i < _strokes.Length; ++i)
            {
                _strokes[i].enabled = ready && (!_view.IsAiming || weapon.Type == WeaponType.StunGun) && !_view.Player.IsSprinting;
                _strokes[i].rectTransform.anchoredPosition = _baseOffsets[i] + _baseOffsets[i].normalized * _gap;
            }
            float alpha = ready && _hands ? _hands.OpticVisibility(cam) : 0f;
            _sightDot.enabled = alpha > .015f;
            if (_sightDot.enabled)
            {
                _sightDot.rectTransform.sizeDelta = Vector2.one * (18f * unit);
                _sightDot.color = new Color(1, 1, 1, alpha);
            }

            float t = _impactRemaining > 0 ? 1f - _impactRemaining / _impactDuration : 1f;
            for (int i = 0; i < 4; ++i)
            {
                Image tick = _ticks[i];
                tick.enabled = t < 1f;
                if (!tick.enabled) continue;
                float distance = (_kill ? 12 : 9) + 6f * Mathf.Pow(1f - t, 3f) + t * 1.6f;
                tick.rectTransform.sizeDelta = new Vector2(_kill ? 9f : 6f, _kill ? 2.45f : 1.85f) * unit;
                tick.rectTransform.anchoredPosition = tick.rectTransform.localRotation * Vector3.right * (distance * unit);
                tick.color = new Color(_impactColor.r, _impactColor.g, _impactColor.b, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.3f, 1f, t)));
            }
            _impactRemaining = Mathf.Max(0, _impactRemaining - Time.deltaTime);
        }

        private void OnDestroy()
        {
            if (_sightMap) Destroy(_sightMap);
        }

        public void SetSupplyCounts(int med, int stim, int emp)
        {
            _exo?.SetSupplies(med, stim, emp);
            if (supplyCounts != null)
            {
                supplyCounts.text = $"1 Инъектор x{med}     2 Стимулятор x{stim}     3 ЭМИ x{emp}";
                supplyCounts.gameObject.SetActive(_exo == null);
            }
        }

        private Image _healthFill;
        private Color _healthColor;
        private float _hitTime;

        public void PulseHealth()
        {
            _exo?.PulseHealth();
            if (!healthSlider || !healthSlider.fillRect) return;
            if (!_healthFill) _healthFill = healthSlider.fillRect.GetComponent<Image>();
            if (!_healthFill) return;
            if (_hitTime <= 0f) _healthColor = _healthFill.color;
            _hitTime = .21f;
        }

        public void TickHealthPulse()
        {
            if (_hitTime <= 0f || !_healthFill) return;
            _hitTime = Mathf.Max(0, _hitTime - Time.unscaledDeltaTime);
            _healthFill.color = Color.Lerp(_healthColor, new Color(1f, .8f, .57f, _healthColor.a), _hitTime / .21f);
        }

        public void SetHealth(float normalized)
        {
            _exo?.SetHealth(normalized);
            if (healthSlider != null)
                healthSlider.value = Mathf.Clamp01(normalized);
        }

        public void SetStamina(float normalized)
        {
            _exo?.SetStamina(normalized);
            if (staminaSlider != null)
                staminaSlider.value = Mathf.Clamp01(normalized);
        }

        public void SetAmmo(int currentMagazine, int reserveAmmo, int magazineCapacity = 0)
        {
            _exo?.SetAmmo(currentMagazine, reserveAmmo, magazineCapacity);
            if (currentAmmoText != null)
                currentAmmoText.text = currentMagazine.ToString();

            if (maxAmmoText != null)
                maxAmmoText.text = reserveAmmo.ToString();
        }

        public void SetWeaponName(string weaponName)
        {
            _exo?.SetWeaponName(weaponName);
            if (weaponNameText != null)
                weaponNameText.text = weaponName;
        }

        public void SetWeaponIcon(Sprite icon)
        {
            if (weaponIconImage == null)
                return;

            weaponIconImage.sprite = icon;
            weaponIconImage.enabled = icon != null;
        }
    }
}

