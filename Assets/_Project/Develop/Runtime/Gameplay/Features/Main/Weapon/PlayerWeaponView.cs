using System;
using _Project.Develop.Runtime.Configs.Meta.Characters.Player;
using _Project.Develop.Runtime.Utilities.AssetsManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Weapon
{
    public sealed class PlayerWeaponView
    {
        private const string MuzzleVfxPrefabPath = "Prefabs/Weapons/Muzzle/WeaponMuzzleVfx";

        private readonly Transform _socket;
        private readonly PlayerWeaponVisualFollow _visualFollow;
        private readonly Action _onFired;
        private readonly PlayerFirstPersonWeapons _firstPerson;
        private readonly Transform _viewCamera;
        private readonly WeaponMuzzleVfx _muzzleVfx;
        private readonly UnityEngine.VFX.VisualEffect _rifleFlash;
        private readonly UnityEngine.VFX.VisualEffect _pistolFlash;
        private GameObject _currentView;
        private IWeapon _currentWeapon;

        public PlayerWeaponView(
            Transform socket,
            PlayerWeaponVisualFollow visualFollow,
            PlayerConfig config,
            ResourcesAssetsLoader assetsLoader,
            Action onFired = null,
            PlayerFirstPersonWeapons firstPerson = null,
            Transform viewCamera = null)
        {
            _socket = socket;
            _visualFollow = visualFollow;
            _onFired = onFired;
            _firstPerson = firstPerson;
            _viewCamera = viewCamera;

            GameObject muzzleInstance = Object.Instantiate(
                assetsLoader.Load<GameObject>(MuzzleVfxPrefabPath),
                _socket,
                false);
            muzzleInstance.name = "WeaponMuzzleVfx";
            _muzzleVfx = muzzleInstance.GetComponent<WeaponMuzzleVfx>();
            _muzzleVfx.FlashPulse.Configure(config.MuzzleFlashLightIntensity, config.MuzzleFlashLightDuration);
            var rifleFlashPrefab = assetsLoader.Load<GameObject>("Prefabs/VFX/RifleMuzzle");
            _rifleFlash = Object.Instantiate(rifleFlashPrefab, muzzleInstance.transform, false)
                .GetComponent<UnityEngine.VFX.VisualEffect>();
            var pistolFlashPrefab = assetsLoader.Load<GameObject>("Prefabs/VFX/PistolMuzzle");
            _pistolFlash = Object.Instantiate(pistolFlashPrefab, muzzleInstance.transform, false)
                .GetComponent<UnityEngine.VFX.VisualEffect>();
        }

        public void Show(IWeapon weapon)
        {
            _muzzleVfx.transform.SetParent(_socket, true);
            UnsubscribeWeapon();
            ClearView();

            _currentWeapon = weapon;
            if (_currentWeapon != null)
                _currentWeapon.Fired += OnWeaponFired;

            bool hasFirstPerson = _firstPerson != null && weapon != null && _firstPerson.Supports(weapon.Type);
            if (weapon?.ViewPrefab != null && !hasFirstPerson)
            {
                _currentView = Object.Instantiate(weapon.ViewPrefab, _socket, false);
                Transform viewTransform = _currentView.transform;
                viewTransform.localPosition = weapon.ViewLocalPosition;
                viewTransform.localRotation *= Quaternion.Euler(weapon.ViewLocalEulerAngles);
                viewTransform.localScale = weapon.ViewLocalScale;
            }

            if (_firstPerson != null)
            {
                _firstPerson.Show(weapon, _currentView);
                if (hasFirstPerson && weapon is Weapon gameplayWeapon)
                {
                    gameplayWeapon.SetVisualMuzzle(_firstPerson.GetMuzzleForShot);
                    if (weapon.Type == WeaponsType.WeaponType.StunGun)
                        gameplayWeapon.SetShotScheduler(_firstPerson.ScheduleShockerShot);
                }
            }
        }

        public void Clear()
        {
            _muzzleVfx.transform.SetParent(_socket, true);
            UnsubscribeWeapon();
            ClearView();
            if (_firstPerson != null)
                _firstPerson.Clear();
        }

        public static Transform CreateSocket(Transform firePoint, out Transform pivot)
        {
            Transform mountParent = firePoint.parent != null && firePoint.parent.parent != null
                ? firePoint.parent.parent
                : firePoint.parent != null ? firePoint.parent : firePoint;

            pivot = mountParent.Find("WeaponVisualPivot");
            if (pivot == null)
            {
                GameObject pivotObject = new GameObject("WeaponVisualPivot");
                pivot = pivotObject.transform;
                pivot.SetParent(mountParent, false);
                pivot.position = firePoint.position;
                pivot.rotation = firePoint.rotation;
                pivot.localScale = Vector3.one;
            }

            Transform socket = pivot.Find("WeaponSocket");
            if (socket == null)
            {
                GameObject socketObject = new GameObject("WeaponSocket");
                socket = socketObject.transform;
                socket.SetParent(pivot, false);
                socket.localPosition = Vector3.zero;
                socket.localRotation = Quaternion.identity;
                socket.localScale = Vector3.one;
            }

            return socket;
        }

        private void OnWeaponFired()
        {
            _visualFollow.AddRecoil();
            _onFired?.Invoke();
            _firstPerson?.PlayShotSound(_currentWeapon.Type);
            if (_currentWeapon.Type == WeaponsType.WeaponType.StunGun)
                return;

            if (_firstPerson != null)
                _firstPerson.Fire();

            Transform muzzle = _firstPerson != null ? _firstPerson.GetMuzzleForShot() : null;
            Transform fx = _muzzleVfx.transform;
            Transform effectParent = _currentWeapon.Type == WeaponsType.WeaponType.Usp && muzzle != null ? muzzle : _socket;
            fx.SetParent(effectParent, false);
            fx.position = muzzle != null ? muzzle.position : _socket.position;
            fx.rotation = _viewCamera != null ? _viewCamera.rotation : _socket.rotation;
            Vector3 inheritedScale = effectParent.lossyScale;
            fx.localScale = new Vector3(
                1f / Mathf.Max(Mathf.Abs(inheritedScale.x), 0.0001f),
                1f / Mathf.Max(Mathf.Abs(inheritedScale.y), 0.0001f),
                1f / Mathf.Max(Mathf.Abs(inheritedScale.z), 0.0001f));

            var flash = _currentWeapon.Type == WeaponsType.WeaponType.Usp ? _pistolFlash : _rifleFlash;
            flash.transform.localRotation = Quaternion.AngleAxis(UnityEngine.Random.Range(0f, 360f), Vector3.forward);
            flash.Play();
            PlayParticle(_muzzleVfx.MuzzleSmoke);
            PlayParticle(_muzzleVfx.CasingEject);
        }

        private void UnsubscribeWeapon()
        {
            if (_currentWeapon == null)
                return;

            _currentWeapon.Fired -= OnWeaponFired;
            if (_firstPerson != null && _currentWeapon is Weapon gameplayWeapon)
            {
                gameplayWeapon.SetVisualMuzzle(null);
                gameplayWeapon.SetShotScheduler(null);
            }
            _currentWeapon = null;
        }

        private void ClearView()
        {
            if (_currentView == null)
                return;

            _currentView.SetActive(false);
            Object.Destroy(_currentView);
            _currentView = null;
        }

        private static void PlayParticle(ParticleSystem particles)
        {
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            particles.Play(true);
        }
    }
}
