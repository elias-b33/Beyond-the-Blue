using UnityEngine;
using UnityEngine.EventSystems;

namespace BeyondTheBlue.UI
{
    /// <summary>
    /// Track 4 AAA UI Micro-Motion Component: buttery smooth spring hover/press scale
    /// (unscaled time so buttons stay silky-responsive even during combat hitstop!).
    /// </summary>
    public class UiHoverPulse : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private float hoverScale = 1.035f;
        [SerializeField] private float pressScale = 0.965f;
        [SerializeField] private float smoothSpeed = 16f;

        private Vector3 _baseScale = Vector3.one;
        private float _targetMult = 1f;
        private bool _hovered;
        private bool _initialized;

        private void Awake()
        {
            _baseScale = transform.localScale;
            if (_baseScale.sqrMagnitude < 0.001f) _baseScale = Vector3.one;
            _initialized = true;
        }

        private void OnEnable()
        {
            if (_initialized)
            {
                _hovered = false;
                _targetMult = 1f;
                transform.localScale = _baseScale;
            }
        }

        private void Update()
        {
            if (!_initialized) return;
            Vector3 desired = _baseScale * _targetMult;
            if ((transform.localScale - desired).sqrMagnitude > 0.00001f)
            {
                float t = 1f - Mathf.Exp(-smoothSpeed * Time.unscaledDeltaTime);
                transform.localScale = Vector3.Lerp(transform.localScale, desired, t);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hovered = true;
            _targetMult = hoverScale;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hovered = false;
            _targetMult = 1f;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _targetMult = pressScale;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _targetMult = _hovered ? hoverScale : 1f;
        }
    }
}
