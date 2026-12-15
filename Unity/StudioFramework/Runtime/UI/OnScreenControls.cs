using System.Collections.Generic;
using Studio.Input;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Studio.UI
{
    /// <summary>
    /// Parent of a game's on-screen controls. Binding it to the input service binds every control
    /// beneath it. Handedness (Phase 3) repositions controls under this root.
    /// </summary>
    public sealed class OnScreenControlsRoot : MonoBehaviour
    {
        public IInputService Input { get; private set; }

        public void Bind(IInputService input)
        {
            Input = input;
            foreach (var c in GetComponentsInChildren<OnScreenControl>(true)) c.Bind(input);
        }
    }

    /// <summary>Base for controls that submit "&lt;OnScreen&gt;/name" bindings. Supports multi-touch through pointer ids.</summary>
    public abstract class OnScreenControl : MonoBehaviour
    {
        [Tooltip("Binding name: this control submits '<OnScreen>/<controlName>'.")]
        [SerializeField] private string controlName = "";

        protected IInputService Input { get; private set; }
        public string ControlName => string.IsNullOrEmpty(controlName) ? name : controlName;
        public string Path => BindingPath.OnScreenPrefix + ControlName;

        public void Bind(IInputService input)
        {
            ReleaseAll();
            Input = input;
        }

        protected virtual void Awake()
        {
            if (Input == null)
            {
                var root = GetComponentInParent<OnScreenControlsRoot>();
                if (root != null && root.Input != null) Input = root.Input;
            }
        }

        /// <summary>Controls must never leave an action stuck on when hidden, disabled or rebound.</summary>
        protected virtual void OnDisable() => ReleaseAll();

        protected abstract void ReleaseAll();

        /// <summary>Unity's mouse pointer id is negative; use a stable positive id so it never collides with "no pointer" (0).</summary>
        protected static int PointerKey(PointerEventData e) => e.pointerId < 0 ? 1000 - e.pointerId : e.pointerId + 1;
    }

    /// <summary>On-screen button. Pressed while any finger holds it; sliding off keeps it held until release.</summary>
    public sealed class OnScreenButton : OnScreenControl, IPointerDownHandler, IPointerUpHandler
    {
        private readonly HashSet<int> _pointers = new HashSet<int>();

        public bool IsHeld => _pointers.Count > 0;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (Input == null) return;
            int key = PointerKey(eventData);
            if (_pointers.Add(key)) Input.SubmitButton(Path, true, key);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            int key = PointerKey(eventData);
            if (_pointers.Remove(key)) Input?.SubmitButton(Path, false, key);
        }

        protected override void ReleaseAll()
        {
            foreach (var key in _pointers) Input?.SubmitButton(Path, false, key);
            _pointers.Clear();
        }
    }

    /// <summary>
    /// On-screen stick. Outputs a raw vector (magnitude 0..1); the router applies the player's dead zone and
    /// sensitivity, so tuning is the same for touch and gamepads. Floating mode re-centres under the finger.
    /// </summary>
    public sealed class OnScreenJoystick : OnScreenControl, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [Tooltip("Visual base; its rect radius is the full-deflection distance.")]
        [SerializeField] private RectTransform stickBase;
        [SerializeField] private RectTransform knob;
        [Tooltip("Base jumps to where the finger lands (inside this control's rect).")]
        [SerializeField] private bool floating = true;

        private int _pointer = -1;
        private Vector2 _baseHome;

        public Vector2 Value { get; private set; }

        protected override void Awake()
        {
            base.Awake();
            if (stickBase != null) _baseHome = stickBase.anchoredPosition;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (Input == null || _pointer != -1) return;
            _pointer = PointerKey(e);
            if (floating && stickBase != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    (RectTransform)stickBase.parent, e.position, e.pressEventCamera, out var local))
                stickBase.anchoredPosition = local;
            OnDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (PointerKey(e) != _pointer || stickBase == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(stickBase, e.position, e.pressEventCamera, out var local)) return;
            float radius = Mathf.Max(1f, Mathf.Min(stickBase.rect.width, stickBase.rect.height) * 0.5f);
            var v = Vector2.ClampMagnitude(local / radius, 1f);
            SetValue(v);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (PointerKey(e) != _pointer) return;
            ReleaseAll();
        }

        protected override void ReleaseAll()
        {
            if (_pointer != -1) Input?.SubmitVector(Path, Vector2.zero, _pointer);
            _pointer = -1;
            Value = Vector2.zero;
            if (knob != null) knob.anchoredPosition = Vector2.zero;
            if (floating && stickBase != null) stickBase.anchoredPosition = _baseHome;
        }

        private void SetValue(Vector2 v)
        {
            Value = v;
            if (knob != null && stickBase != null)
                knob.anchoredPosition = v * Mathf.Min(stickBase.rect.width, stickBase.rect.height) * 0.5f;
            Input?.SubmitVector(Path, v, _pointer);
        }
    }
}
