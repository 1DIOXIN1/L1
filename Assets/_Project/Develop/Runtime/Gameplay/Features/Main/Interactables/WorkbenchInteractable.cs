using System;
using _Project.Develop.Runtime.UI.Gameplay.Workbench;
using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Interactables
{
    public sealed class WorkbenchInteractable : Interactable
    {
        [SerializeField] private WorkbenchView monitorView;
        [SerializeField] private Transform monitorCameraPose;
        [SerializeField] private Animator fabricator;

        [Header("Craft Sound")]
        [SerializeField] private AudioSource craftAudio;
        [SerializeField] private AudioClip craftSound;
        [SerializeField, Range(0f, 1f)] private float craftVolume = .65f;

        private static readonly int CraftState = Animator.StringToHash("Craft");
        private bool _craftAudioStarted;
        private float _lastCraftTime;

        public WorkbenchView MonitorView => monitorView;
        public Transform MonitorCameraPose => monitorCameraPose;

        public event Action OpenRequested;

        public void PlayFabrication()
        {
            if (fabricator != null)
                fabricator.SetTrigger("Craft");
        }

        private void LateUpdate()
        {
            if (fabricator == null || craftAudio == null || craftSound == null)
                return;
            AnimatorStateInfo state = fabricator.GetCurrentAnimatorStateInfo(0);
            if (state.shortNameHash != CraftState)
            {
                if (_craftAudioStarted)
                    craftAudio.Stop();
                _craftAudioStarted = false;
                return;
            }
            if (!_craftAudioStarted || state.normalizedTime + .001f < _lastCraftTime)
            {
                craftAudio.Stop();
                craftAudio.clip = craftSound;
                craftAudio.volume = craftVolume;
                craftAudio.pitch = Mathf.Clamp(fabricator.speed * state.speed * state.speedMultiplier, .01f, 3f);
                craftAudio.time = Mathf.Clamp(state.normalizedTime * craftSound.length, 0f, craftSound.length - .001f);
                craftAudio.Play();
                _craftAudioStarted = true;
            }
            _lastCraftTime = state.normalizedTime;
        }

        private void OnDisable()
        {
            if (craftAudio != null)
                craftAudio.Stop();
            _craftAudioStarted = false;
        }

        public override bool CanInteract() => OpenRequested != null;

        public override void Interact() => OpenRequested?.Invoke();
    }
}
