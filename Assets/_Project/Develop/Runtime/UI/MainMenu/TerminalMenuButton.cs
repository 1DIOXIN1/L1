using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace _Project.Develop.Runtime.UI.MainMenu
{
    public sealed class TerminalMenuButton : MonoBehaviour, IPointerEnterHandler, ISelectHandler
    {
        [SerializeField] private Text label;
        [SerializeField] private Image highlight;
        [SerializeField] private Image cursor;
        [SerializeField] private bool selectedInitially;
        private bool _focused;
        private float _selectedAt;

        private void OnEnable() => SetFocused(selectedInitially);

        private void Start()
        {
            if (selectedInitially && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(gameObject);
            Focus();
        }

        public void OnSelect(BaseEventData eventData) => Focus();

        private void Focus()
        {
            foreach (TerminalMenuButton button in transform.parent.GetComponentsInChildren<TerminalMenuButton>())
                button.SetFocused(button == this);
        }

        private void SetFocused(bool focused)
        {
            _focused = focused;
            _selectedAt = Time.unscaledTime;
            highlight.enabled = true;
            highlight.color = focused ? new Color(0.57f, 0.96f, 0.66f) : new Color(0.57f, 0.96f, 0.66f, 0.001f);
            cursor.enabled = focused;
            label.color = focused ? new Color(0.025f, 0.095f, 0.045f) : new Color(0.55f, 0.94f, 0.65f);
        }

        private void Update()
        {
            if (_focused)
                cursor.enabled = (Time.unscaledTime - _selectedAt) % 1.1f < 0.72f;
        }
    }
}

