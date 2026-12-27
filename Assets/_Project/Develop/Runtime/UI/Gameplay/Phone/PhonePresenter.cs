using _Project.Develop.Runtime.UI.Core;
using _Project.Develop.Runtime.Utilities.InputManagement;
using UnityEngine;

namespace _Project.Develop.Runtime.UI.Gameplay.Phone
{
    public class PhonePresenter : IPresenter
    {
        private readonly PhoneView _view;
        private readonly IInputService _input;
        private readonly SettingsPresenter _settingsPresenter;
        private readonly MapPresenter _mapPresenter;
        private readonly QuestsPresenter _questsPresenter;

        private bool _isOpen;
        private PhoneModelView _model;

        public PhonePresenter(
            PhoneView view,
            IInputService input,
            SettingsPresenter settingsPresenter,
            MapPresenter mapPresenter,
            QuestsPresenter questsPresenter)
        {
            _view = view;
            _input = input;
            _settingsPresenter = settingsPresenter;
            _mapPresenter = mapPresenter;
            _questsPresenter = questsPresenter;
        }

        public void Initialize()
        {
            _view.SetVisible(false);
            _view.ShowTab(PhoneTab.None);

            _settingsPresenter.Initialize();
            _mapPresenter.Initialize();
            _questsPresenter.Initialize();

            _input.PhonePressed += OnPhonePressed;
            _view.SettingsClicked += OnSettingsClicked;
            _view.MapClicked += OnMapClicked;
            _view.QuestsClicked += OnQuestsClicked;
            _view.MessageClicked += OnMessageClicked;
        }

        public void Dispose()
        {
            _input.PhonePressed -= OnPhonePressed;
            _view.SettingsClicked -= OnSettingsClicked;
            _view.MapClicked -= OnMapClicked;
            _view.QuestsClicked -= OnQuestsClicked;
            _view.MessageClicked -= OnMessageClicked;

            _settingsPresenter.Dispose();
            _mapPresenter.Dispose();
            _questsPresenter.Dispose();

            if (_isOpen) Close();
            if (_model != null)
            {
                _view.UnmountMenu();
                _model.ResetPresentation();
                Object.Destroy(_model.gameObject);
            }
        }

        private void OnPhonePressed()
        {
            if (_isOpen)
                Close();
            else
                Open();
        }

        private void Open()
        {
            if (_model != null && _model.IsClosing) return;
            if (_model == null)
            {
                var player = Object.FindObjectOfType<_Project.Develop.Runtime.Gameplay.Features.Main.Characters.PlayerCharacter.PlayerCamera>();
                var prefab = _view.ModelPrefab;
                if (player != null && player.LookCamera != null && prefab != null)
                {
                    _model = Object.Instantiate(prefab, player.LookCamera.transform, false);
                    _model.Bind(player, _view);
                }
            }

            _isOpen = true;
            _view.SetVisible(true);
            _input.SetContext(InputContext.Phone);
            if (_view.IsLandscape) OnMapClicked();
            if (_model != null) _model.Open();

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }

        private void Close()
        {
            _isOpen = false;
            _settingsPresenter.FlushSave();
            _view.ShowTab(PhoneTab.None);
            _view.SetVisible(false);
            _input.SetContext(InputContext.Gameplay);
            if (_model != null) _model.Close();

            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.Locked;
        }

        private void OnSettingsClicked()
        {
            _view.ShowTab(PhoneTab.Settings);
            _settingsPresenter.Show();
        }

        private void OnMapClicked()
        {
            _view.ShowTab(PhoneTab.Map);
            _mapPresenter.Show();
            _view.RefreshMapStyle();
        }

        private void OnQuestsClicked()
        {
            _view.ShowTab(PhoneTab.Quests);
            _questsPresenter.Show();
            _view.RefreshQuestStyle();
        }

        private void OnMessageClicked()
        {
            _view.ShowTab(PhoneTab.Message);
        }
    }
}

