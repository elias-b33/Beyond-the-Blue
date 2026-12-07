using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BeyondTheBlue.UI
{
    /// <summary>
    /// Hover relay that respects Button.interactable and automatically clears hover state on disable!
    /// </summary>
    public class UiHoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public event Action OnHoverEnter;
        public event Action OnHoverExit;

        private Button _button;
        private bool _isHovered;

        private void Awake()
        {
            _button = GetComponent<Button>();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_button != null && !_button.interactable) return;
            _isHovered = true;
            OnHoverEnter?.Invoke();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!_isHovered) return;
            _isHovered = false;
            OnHoverExit?.Invoke();
        }

        private void OnDisable()
        {
            if (_isHovered)
            {
                _isHovered = false;
                OnHoverExit?.Invoke();
            }
        }
    }
}
