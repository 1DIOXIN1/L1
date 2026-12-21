using System.Collections.Generic;
using _Project.Develop.Runtime.Utilities.InputManagement;
using _Project.Develop.Runtime.Configs.Meta.Weapon;
using _Project.Develop.Runtime.Gameplay.Features.Main.Gadget;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.PlayerCharacter;
using _Project.Develop.Runtime.Gameplay.Features.Main.Interactables;
using _Project.Develop.Runtime.UI.Core;
using _Project.Develop.Runtime.UI.Gameplay.Arsenal;
using _Project.Develop.Runtime.UI.Gameplay.Detection;
using _Project.Develop.Runtime.UI.Gameplay.Interaction;
using _Project.Develop.Runtime.UI.Gameplay.Phone;

namespace _Project.Develop.Runtime.UI.Gameplay
{
    public class GameplayScreenPresenter : IPresenter
    {
        private const string SupplyCountsFormat = "1  Аптечка ×{0}     2  Энергетик ×{1}     3  ЭМИ ×{2}";

        private readonly GameplayScreenView _view;
        private readonly IInputService _input;
        private readonly GameplayPresentersFactory _presentersFactory;
        private readonly List<IPresenter> _childPresenters = new();

        private PlayerVitalsPresenter _vitalsPresenter;
        private WeaponHudPresenter _weaponHudPresenter;
        private EnemyDetectionIconsPresenter _detectionIconsPresenter;
        private InteractionHintPresenter _interactionHintPresenter;
        private PhonePresenter _phonePresenter;
        private WeaponArsenalPresenter _weaponArsenalPresenter;

        public GameplayScreenPresenter(
            GameplayScreenView view,
            GameplayPresentersFactory presentersFactory,
            IInputService input)
        {
            _view = view;
            _input = input;
            _presentersFactory = presentersFactory;
        }

        public void Initialize()
        {
            _view.SetCrosshairVisible(false);
            _vitalsPresenter = _presentersFactory.CreatePlayerVitalsPresenter(_view);
            _weaponHudPresenter = _presentersFactory.CreateWeaponHudPresenter(_view);
            _detectionIconsPresenter = _presentersFactory.CreateEnemyDetectionIconsPresenter();
            _phonePresenter = _presentersFactory.CreatePhonePresenter(_view.PhoneView);
            _weaponArsenalPresenter = _presentersFactory.CreateWeaponArsenalPresenter(_view);

            _childPresenters.Add(_vitalsPresenter);
            _childPresenters.Add(_weaponHudPresenter);
            _childPresenters.Add(_detectionIconsPresenter);
            _childPresenters.Add(_phonePresenter);
            _childPresenters.Add(_weaponArsenalPresenter);

            foreach (IPresenter childPresenter in _childPresenters)
                childPresenter.Initialize();
        }

        public void AttachPlayer(Player player, PlayerCamera playerCamera, InteractionService interactionService)
        {
            _vitalsPresenter.AttachPlayer(player);
            _weaponHudPresenter.AttachPlayer(player);
            _view.BindReticle(player, playerCamera);
            _detectionIconsPresenter.SetCamera(playerCamera.LookCamera);
            _weaponArsenalPresenter.AttachInventory(player.Combat.Weapons);

            if (_interactionHintPresenter != null)
                return;

            _interactionHintPresenter = _presentersFactory.CreateInteractionHintPresenter(playerCamera, interactionService);
            _interactionHintPresenter.Initialize();
            _childPresenters.Add(_interactionHintPresenter);
        }

        public void Tick()
        {
            _view.SetCrosshairVisible(_input.CurrentContext == InputContext.Gameplay);
            _vitalsPresenter?.Tick();
            _detectionIconsPresenter?.Tick();
            _weaponArsenalPresenter?.Tick();
        }

        public void ShowSupplyCounts(MissionSupplies supplies) =>
            _view.SetSupplyCounts(string.Format(SupplyCountsFormat,
                supplies.Count(SupplyType.Medkit),
                supplies.Count(SupplyType.EnergyDrink),
                supplies.Count(SupplyType.EmpGrenade)));

        public void TickInteraction()
        {
            _interactionHintPresenter?.Tick();
        }

        public void SetDetectionIconsVisible(bool visible)
        {
            _detectionIconsPresenter?.SetVisible(visible);
        }

        public void Dispose()
        {
            foreach (IPresenter childPresenter in _childPresenters)
                childPresenter.Dispose();

            _childPresenters.Clear();
            _vitalsPresenter = null;
            _weaponHudPresenter = null;
            _detectionIconsPresenter = null;
            _interactionHintPresenter = null;
            _phonePresenter = null;
            _weaponArsenalPresenter = null;
        }
    }
}
