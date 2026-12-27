using _Project.Develop.Runtime.Configs.Meta.Weapon;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.PlayerCharacter;
using _Project.Develop.Runtime.Gameplay.Features.Main.Interactables;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon;
using _Project.Develop.Runtime.UI.Core;
using _Project.Develop.Runtime.Utilities.CoroutinesManagement;
using _Project.Develop.Runtime.Utilities.DataManagement.DataProviders;
using _Project.Develop.Runtime.Utilities.InputManagement;
using UnityEngine;

namespace _Project.Develop.Runtime.UI.Gameplay.Workbench
{
    public sealed class WorkbenchPresenter : IPresenter
    {
        private readonly WorkbenchInteractable _bench;
        private readonly WorkbenchView _view;
        private readonly GameObject _hud;
        private readonly WorkbenchConfig _config;
        private readonly WorkbenchService _shop;
        private readonly Player _player;
        private readonly IInputService _input;
        private readonly PlayerDataProvider _data;
        private readonly CoroutinesPerformer _coroutines;

        private readonly AudioSource _craftAudio;
        private static readonly int CraftState = Animator.StringToHash("Craft");
        private bool _craftAudioStarted;
        private float _lastCraftTime;
        private readonly WorkbenchCameraFocus _focus;
        private bool _closing;
        private bool _supplies;
        private int _selected;
        private readonly System.Collections.Generic.List<WorkbenchAction> _actions = new(6);

        public WorkbenchPresenter(WorkbenchInteractable bench, WorkbenchView view, GameObject hud, WorkbenchConfig config,
            WorkbenchService shop, Player player, Camera camera, IInputService input, PlayerDataProvider data, CoroutinesPerformer coroutines)
        {
            _bench = bench;
            _craftAudio = bench.Fabricator != null ? bench.Fabricator.GetComponent<AudioSource>() : null;
            _view = view;
            _hud = hud;
            _config = config;
            _shop = shop;
            _player = player;
            _input = input;
            _data = data;
            _coroutines = coroutines;
            if (bench.MonitorCameraPose != null)
                _focus = new WorkbenchCameraFocus(camera, bench.MonitorCameraPose);
        }

        public void Initialize()
        {
            _view.SetVisible(false);
            _view.SetInteractive(false);

            _bench.OpenRequested += Open;

            _view.TabSelected += SelectTab;
            _view.ItemSelected += SelectItem;
            _view.ActionClicked += Buy;
            _view.ActionHovered += HoverAction;
            _view.Closed += Close;

            _input.WorkbenchClosePressed += Close;
        }

        public void Dispose()
        {
            if (_craftAudio != null)
                _craftAudio.Stop();
            _bench.OpenRequested -= Open;

            _view.TabSelected -= SelectTab;
            _view.ItemSelected -= SelectItem;
            _view.ActionClicked -= Buy;
            _view.ActionHovered -= HoverAction;
            _view.Closed -= Close;

            _input.WorkbenchClosePressed -= Close;
            _focus?.Restore();
        }

        public void Tick(float deltaTime)
        {
            TickCraftAudio();
            if (_focus == null || _input.CurrentContext != InputContext.Workbench)
                return;

            if (_focus.Tick(deltaTime, !_closing) == false)
                return;

            if (_closing)
                FinishClose();
            else
                _view.SetInteractive(true);
        }

        private void TickCraftAudio()
        {
            if (_craftAudio == null || _craftAudio.clip == null || _bench.Fabricator == null)
                return;
            Animator animator = _bench.Fabricator;
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            if (!animator.isActiveAndEnabled || state.shortNameHash != CraftState)
            {
                if (_craftAudioStarted)
                    _craftAudio.Stop();
                _craftAudioStarted = false;
                return;
            }
            if (!_craftAudioStarted || state.normalizedTime + .001f < _lastCraftTime)
            {
                _craftAudio.Stop();
                _craftAudio.pitch = Mathf.Clamp(animator.speed * state.speed * state.speedMultiplier, .01f, 3f);
                _craftAudio.time = Mathf.Clamp(state.normalizedTime * _craftAudio.clip.length, 0f, _craftAudio.clip.length - .001f);
                _craftAudio.Play();
                _craftAudioStarted = true;
            }
            _lastCraftTime = state.normalizedTime;
        }

        private void Open()
        {
            if (_input.CurrentContext != InputContext.Gameplay || _player.IsControlLocked)
                return;

            _input.SetContext(InputContext.Workbench);
            _player.SetControlMode(PlayerControlMode.Locked);

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            _closing = false;
            _hud.SetActive(false);
            _focus?.Begin();
            _view.SetVisible(true);
            _view.SetInteractive(_focus == null);

            ShowEquippedWeapon();
        }

        private void ShowEquippedWeapon()
        {
            _supplies = false;
            _selected = 0;

            for (int i = 0; i < _config.Weapons.Count; i++)
                if (_config.Weapons[i].Type == _player.Combat.Weapons.SelectedWeaponType)
                    _selected = i;

            Refresh();
        }

        private void Close()
        {
            if (_input.CurrentContext != InputContext.Workbench || _closing)
                return;

            _closing = true;
            _view.SetInteractive(false);
            if (_focus != null)
            {
                Cursor.visible = false;
                return;
            }

            FinishClose();
        }

        private void FinishClose()
        {
            _focus?.Restore();
            _view.SetVisible(false);

            _hud.SetActive(true);
            _player.SetControlMode(PlayerControlMode.Free);
            _input.SetContext(InputContext.Gameplay);
        }

        private void SelectTab(bool supplies)
        {
            _supplies = supplies;
            SelectItem(0);
        }

        private void SelectItem(int index)
        {
            _selected = index;

            Refresh();
        }

        private void HoverAction(int index)
        {
            WeaponAttachments slot = WeaponAttachments.None;
            if (!_supplies && index >= 0 && index < _actions.Count)
            {
                slot = _actions[index] switch
                {
                    WorkbenchAction.Magazine => WeaponAttachments.Magazine,
                    WorkbenchAction.Suppressor => WeaponAttachments.Suppressor,
                    WorkbenchAction.Sight => WeaponAttachments.Sight,
                    WorkbenchAction.Grip => WeaponAttachments.Grip,
                    WorkbenchAction.Stock => WeaponAttachments.Stock,
                    _ => WeaponAttachments.None
                };
            }
            _view.SetAttachmentHover(slot);
        }

        private void Buy(int index)
        {
            if (_input.CurrentContext != InputContext.Workbench)
                return;

            if (index < 0 || (_supplies ? index != 0 : index >= _actions.Count))
                return;
            bool bought = _supplies
                ? _shop.TryBuy(_config.Supplies[_selected])
                : _shop.TryBuy(_config.Weapons[_selected], _actions[index]);

            if (bought)
            {
                _bench.PlayFabrication();
                _shop.CapturePlayerState();
                _coroutines.StartPerform(_data.Save());
            }

            Refresh();
        }

        private void Refresh()
        {
            if (_supplies)
                ShowSupplies();
            else
                ShowWeapons();
        }

        private void ShowSupplies()
        {
            _view.SetCatalog(true, _config.Supplies.Count, _shop.Metal);

            for (int i = 0; i < _config.Supplies.Count; i++)
            {
                WorkbenchSupply item = _config.Supplies[i];
                _view.SetItem(i, item.title, string.Format(WorkbenchText.Stock, _shop.SupplyCount(item)), _view.GetSupplyIcon(item), i == _selected);
            }

            WorkbenchSupply selected = _config.Supplies[_selected];
            _view.SetDetail(WorkbenchText.Supplies, selected.title, _view.GetSupplyIcon(selected), string.Format(WorkbenchText.StockDetail, _shop.SupplyCount(selected)), false);

            _view.SetActionHeading("СНАБЖЕНИЕ");
            ShowOffer(0, WorkbenchText.BuyOne, "Пополнить запас", _shop.Quote(selected));
            _view.SetActionCount(1);
        }

        private void ShowWeapons()
        {
            _view.SetCatalog(false, _config.Weapons.Count, _shop.Metal);

            for (int i = 0; i < _config.Weapons.Count; i++)
            {
                WorkbenchWeapon item = _config.Weapons[i];
                string detail = _shop.Owns(item) ? WorkbenchText.Owned : string.Format(WorkbenchText.MetalPrice, item.weaponPrice);
                _view.SetItem(i, item.title, detail, WorkbenchView.WeaponIcon(item.weapon.Type,item.icon), i == _selected);
            }

            WorkbenchWeapon entry = _config.Weapons[_selected];
            WeaponAttachments installed = _shop.Attachments(entry);
            int capacity = entry.MagazineSize(installed);
            float spread = entry.weapon.MaxHipSpreadDegrees * entry.SpreadScale(installed);

            _view.SetDetail(entry.category, entry.title, WorkbenchView.WeaponIcon(entry.weapon.Type,entry.icon),
                string.Format(WorkbenchText.Reserve, _shop.Reserve(entry), entry.weapon.ReserveAmmo), true);

            _view.SetWeaponPreview(entry.Type, installed);
            _view.SetStat(0, capacity.ToString(), (float)capacity /
                Mathf.Max(1, entry.MagazineSize((WeaponAttachments)(-1))));
            _view.SetStat(1, string.Format(WorkbenchText.SpreadDegrees, spread), spread / entry.weapon.MaxHipSpreadDegrees);

            _actions.Clear();
            _view.SetActionHeading("ОБВЕСЫ   /   БОЕЗАПАС");
            if (!_shop.Owns(entry))
                AddOffer(entry, WorkbenchAction.Weapon, WorkbenchText.Assemble, "Добавить в арсенал");
            foreach (var part in entry.attachments)
            {
                if (part == null || part.slot == WeaponAttachments.None) continue;
                AddOffer(entry, WorkbenchService.ActionFor(part.slot), part.title, part.Effect);
            }

            int quantity = _shop.AmmoQuantity(entry);
            AddOffer(entry, WorkbenchAction.Ammo, WorkbenchText.Ammo,
                quantity > 0 ? $"+{quantity} в резерв" : "Пополнить резерв");
            _view.SetActionCount(_actions.Count);
        }

        private void AddOffer(WorkbenchWeapon entry, WorkbenchAction action, string label, string effect)
        {
            int index = _actions.Count;
            _actions.Add(action);
            ShowOffer(index, label, effect, _shop.Quote(entry, action), action switch
            {
                WorkbenchAction.Magazine => Insignia.Magazine,
                WorkbenchAction.Suppressor => Insignia.Suppressor,
                WorkbenchAction.Sight => Insignia.Sight,
                WorkbenchAction.Stock => Insignia.Stock,
                WorkbenchAction.Grip => Insignia.Grip,
                WorkbenchAction.Ammo => Insignia.Cartridges,
                _ => Insignia.Forge
            });
        }

        private void ShowOffer(int index, string label, string effect, WorkbenchOffer offer, Insignia symbol=Insignia.Box)
        {
            string status = offer.Mode switch
            {
                AttachmentOfferMode.Remove => "\u0421\u043d\u044f\u0442\u044c",
                AttachmentOfferMode.Equip => "\u0423\u0441\u0442\u0430\u043d\u043e\u0432\u0438\u0442\u044c",
                _ => offer.Status ?? string.Format(WorkbenchText.ShortPrice, offer.Price)
            };
            if (!offer.Available && offer.Price > 0)
                status = string.Format(WorkbenchText.ShortPrice, offer.Price) + "\nМало металла";
            if (offer.Status == WorkbenchText.WeaponRequired) status = "Нужно\nоружие";
            _view.SetAction(index, label, effect, status, offer.Available,
                offer.Mode == AttachmentOfferMode.Remove, symbol);
        }
    }
}

