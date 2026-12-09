using System.Collections;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.PlayerCharacter;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon;
using UnityEngine;

namespace _Project.Develop.Runtime.UI.Gameplay.Phone
{
    public sealed class PhoneModelView : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private Canvas display;
        private static readonly int DrawState = Animator.StringToHash("Base Layer.Draw");
        private static readonly int HolsterState = Animator.StringToHash("Base Layer.Holster");
        private static readonly int IdleState = Animator.StringToHash("Base Layer.Idle");
        private PlayerFirstPersonWeapons weapons;
        private PhoneView view;
        private Coroutine pendingDraw;

        public bool IsClosing { get; private set; }

        public void Bind(PlayerCamera player, PhoneView phone)
        {
            view = phone;
            weapons = player.Player != null
                ? player.Player.GetComponentInChildren<PlayerFirstPersonWeapons>(true)
                : null;
            display.worldCamera = player.LookCamera;
            view.MountMenu((RectTransform)display.transform);
        }

        public void Open()
        {
            gameObject.SetActive(true);
            view.SetDisplayInteractive(false);
            float delay = weapons != null ? weapons.BeginPhoneHolster() : 0f;
            if (delay <= 0f)
            {
                PlayDraw();
                return;
            }

            animator.gameObject.SetActive(false);
            pendingDraw = StartCoroutine(DrawAfterHolster(delay));
        }

        private IEnumerator DrawAfterHolster(float delay)
        {
            yield return new WaitForSeconds(delay);
            pendingDraw = null;
            PlayDraw();
        }

        private void PlayDraw()
        {
            weapons?.SetPhonePresented(true);
            animator.gameObject.SetActive(true);
            animator.Play(DrawState, 0, 0f);
            animator.Update(0f);
        }

        public void Close()
        {
            if (!gameObject.activeInHierarchy) return;
            if (pendingDraw != null)
            {
                ResetPresentation();
                gameObject.SetActive(false);
                return;
            }
            var state = animator.GetCurrentAnimatorStateInfo(0);
            float start = state.fullPathHash == DrawState ? 1f-Mathf.Clamp01(state.normalizedTime) : 0f;
            IsClosing = true;
            view.SetDisplayInteractive(false);
            animator.Play(HolsterState, 0, start);
        }

        public void ResetPresentation()
        {
            if (pendingDraw != null)
            {
                StopCoroutine(pendingDraw);
                pendingDraw = null;
            }
            IsClosing = false;
            if (weapons != null) weapons.SetPhonePresented(false);
        }

        private void LateUpdate()
        {
            if (pendingDraw != null) return;
            var state = animator.GetCurrentAnimatorStateInfo(0);
            if (IsClosing)
            {
                if (state.fullPathHash != HolsterState || state.normalizedTime < .98f) return;
                ResetPresentation();
                gameObject.SetActive(false);
                return;
            }

            view.SetDisplayInteractive(state.fullPathHash == IdleState ||
                state.fullPathHash == DrawState && state.normalizedTime > .92f);
        }
    }
}
