using _Project.Develop.Runtime.Configs.Meta.Weapon;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.PlayerCharacter;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponsType;
using _Project.Develop.Runtime.Meta.Features.Player;
using _Project.Develop.Runtime.UI.Core;
using _Project.Develop.Runtime.Utilities.ConfigsManagement;

namespace _Project.Develop.Runtime.UI.Gameplay
{
    public class WeaponHudPresenter : IPresenter
    {
        private readonly GameplayScreenView _view;
        private readonly PlayerStateService _playerStateService;
        private readonly ConfigsProviderService _configsProviderService;

        private WeaponInventory _inventory;
        private IWeapon _subscribedWeapon;

        public WeaponHudPresenter(
            GameplayScreenView view,
            PlayerStateService playerStateService,
            ConfigsProviderService configsProviderService)
        {
            _view = view;
            _playerStateService = playerStateService;
            _configsProviderService = configsProviderService;
        }

        public void Initialize()
        {
            WeaponType selected = _playerStateService.SelectedWeaponType;
            WeaponConfig config = _configsProviderService.GetConfig<WeaponsCatalogConfig>().GetWeapon(selected);
            int ammo = _playerStateService.GetAmmo(selected);
            int reserve = _playerStateService.GetReserveAmmo(selected);
            _view.SetAmmo(ammo, reserve);
            _view.SetWeaponName(DisplayName(selected));
            _view.SetWeaponIcon(config.HudIconActive);
        }

        public void AttachPlayer(Player player)
        {
            DetachPlayer();

            if (player?.Combat?.Weapons == null)
                return;

            _inventory = player.Combat.Weapons;
            _inventory.WeaponChanged += OnWeaponChanged;
            OnWeaponChanged(_inventory.CurrentWeapon);
        }

        public void Dispose()
        {
            DetachPlayer();
        }

        private void DetachPlayer()
        {
            UnsubscribeAmmo();

            if (_inventory != null)
            {
                _inventory.WeaponChanged -= OnWeaponChanged;
                _inventory = null;
            }
        }

        private void OnWeaponChanged(IWeapon weapon)
        {
            UnsubscribeAmmo();
            _subscribedWeapon = weapon;

            if (_subscribedWeapon != null)
            {
                _subscribedWeapon.AmmoChanged += OnAmmoChanged;
                _subscribedWeapon.Fired += OnShot;
            }

            UpdateWeaponView(_subscribedWeapon);
        }

        private void OnShot()
        {
            if (_subscribedWeapon is Weapon gun)
                _view.ShowImpact(gun.LastHit);
        }

        private void OnAmmoChanged()
        {
            UpdateWeaponView(_subscribedWeapon);
        }

        private void UnsubscribeAmmo()
        {
            if (_subscribedWeapon == null)
                return;

            _subscribedWeapon.AmmoChanged -= OnAmmoChanged;
            _subscribedWeapon.Fired -= OnShot;
            _subscribedWeapon = null;
        }

        private static string DisplayName(WeaponType type) => type switch
        {
            WeaponType.Shotgun => "Дробовик",
            WeaponType.Ak74 => "АК-74",
            WeaponType.Usp => "USP",
            WeaponType.StunGun => "Шокер",
            _ => type.ToString()
        };

        private void UpdateWeaponView(IWeapon weapon)
        {
            if (weapon == null)
            {
                _view.SetAmmo(0, 0);
                _view.SetWeaponName(string.Empty);
                _view.SetWeaponIcon(null);
                return;
            }

            _view.SetAmmo(weapon.Ammo, weapon.ReserveAmmo);
            _view.SetWeaponName(DisplayName(weapon.Type));
            _view.SetWeaponIcon(weapon.HudIconActive);
        }
    }
}
