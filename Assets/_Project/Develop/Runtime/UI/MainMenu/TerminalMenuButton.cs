using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace _Project.Develop.Runtime.UI.MainMenu
{
    [RequireComponent(typeof(Button))]
    public sealed class TerminalMenuButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        ISelectHandler, IDeselectHandler, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private RawImage hover;
        private RawImage _normal;
        private bool _pointer;
        private bool _keyboard;

        private void OnEnable()
        {
            _normal = GetComponent<RawImage>();
            _normal.canvasRenderer.SetAlpha(1f);
            hover.color = Color.white;
            hover.canvasRenderer.SetAlpha(0f);
        }

        private void OnDisable()
        {
            _pointer = _keyboard = false;
            hover.CrossFadeAlpha(0f, 0f, true);
            _normal.CrossFadeAlpha(1f, 0f, true);
            transform.localScale = Vector3.one;
        }

        public void OnPointerEnter(PointerEventData data)
        {
            _pointer = true;
            if (EventSystem.current.currentSelectedGameObject != null)
                EventSystem.current.SetSelectedGameObject(null);
            Refresh();
        }

        public void OnPointerExit(PointerEventData data)
        {
            _pointer = false;
            Refresh();
        }

        public void OnSelect(BaseEventData data)
        {
            _keyboard = !(data is PointerEventData);
            Refresh();
        }

        public void OnDeselect(BaseEventData data)
        {
            _keyboard = false;
            Refresh();
        }

        private void Refresh()
        {
            bool focused = _pointer || _keyboard;
            _normal.CrossFadeAlpha(focused ? 0f : 1f, .16f, true);
            hover.CrossFadeAlpha(focused ? 1f : 0f, .16f, true);
        }

        public void OnPointerDown(PointerEventData data) => transform.localScale = Vector3.one * .98f;
        public void OnPointerUp(PointerEventData data) => transform.localScale = Vector3.one;
    }
}
