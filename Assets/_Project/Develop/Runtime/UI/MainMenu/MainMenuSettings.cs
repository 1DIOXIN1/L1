using _Project.Develop.Runtime.Meta.Features.Settings;
using UnityEngine;
using UnityEngine.UI;

namespace _Project.Develop.Runtime.UI.MainMenu
{
    public sealed class MainMenuSettings : MonoBehaviour
    {
        [SerializeField] private Button open;
        [SerializeField] private Button back;
        [SerializeField] private GameObject panel;
        [SerializeField] private Slider volume;
        [SerializeField] private Slider sensitivity;
        private SettingsService _settings;

        public void Initialize(SettingsService settings)
        {
            _settings = settings;
            open.onClick.AddListener(Show);
            back.onClick.AddListener(Close);
            volume.onValueChanged.AddListener(settings.SetMasterVolume);
            sensitivity.onValueChanged.AddListener(settings.SetMouseSensitivity);
        }

        private void Show()
        {
            volume.SetValueWithoutNotify(_settings.MasterVolume);
            sensitivity.SetValueWithoutNotify(_settings.MouseSensitivity);
            panel.SetActive(true);
            volume.Select();
        }

        private void Update()
        {
            if (panel.activeSelf && Input.GetKeyDown(KeyCode.Escape))
                Close();
        }

        private void Close()
        {
            panel.SetActive(false);
            _settings.SaveIfDirty();
            open.Select();
        }
    }
}
