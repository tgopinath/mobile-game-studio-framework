using System;
using System.Collections.Generic;
using Studio.Input;
using UnityEngine;
using EnhancedTouch = UnityEngine.InputSystem.EnhancedTouch;

namespace Studio.InputDevices
{
    /// <summary>
    /// Turns free touches (not on on-screen controls or UI) into "&lt;Gesture&gt;/tap" and
    /// "&lt;Gesture&gt;/swipe-*" pulses on the router. Thresholds are in density-independent points.
    /// </summary>
    public sealed class TouchGestureSource : MonoBehaviour
    {
        [SerializeField] private float minSwipeDp = 48f;
        [SerializeField] private float maxTapDp = 12f;
        [SerializeField] private float maxSwipeSeconds = 0.6f;
        [SerializeField] private float maxTapSeconds = 0.3f;
        [Tooltip("Lets the mouse act as a finger in the Editor.")]
        [SerializeField] private bool simulateTouchInEditor = true;

        private readonly Dictionary<int, (Vector2 pos, double time)> _starts = new Dictionary<int, (Vector2, double)>();
        private IInputService _router;

        /// <summary>Return true for screen positions that belong to UI or on-screen controls. Set by the UI layer.</summary>
        public Func<Vector2, bool> IsBlocked { get; set; }

        public void Attach(IInputService router) => _router = router;

        private void OnEnable()
        {
            EnhancedTouch.EnhancedTouchSupport.Enable();
#if UNITY_EDITOR
            if (simulateTouchInEditor) EnhancedTouch.TouchSimulation.Enable();
#endif
        }

        private void OnDisable()
        {
            _starts.Clear();
#if UNITY_EDITOR
            if (simulateTouchInEditor) EnhancedTouch.TouchSimulation.Disable();
#endif
            EnhancedTouch.EnhancedTouchSupport.Disable();
        }

        private void Update()
        {
            if (_router == null) return;
            foreach (var touch in EnhancedTouch.Touch.activeTouches)
            {
                switch (touch.phase)
                {
                    case UnityEngine.InputSystem.TouchPhase.Began:
                        if (IsBlocked == null || !IsBlocked(touch.screenPosition))
                            _starts[touch.touchId] = (touch.screenPosition, touch.startTime);
                        break;
                    case UnityEngine.InputSystem.TouchPhase.Ended:
                        if (_starts.TryGetValue(touch.touchId, out var start))
                        {
                            _starts.Remove(touch.touchId);
                            var kind = SwipeClassifier.Classify(start.pos, touch.screenPosition, (float)(touch.time - start.time), Screen.dpi,
                                out var dir, minSwipeDp, maxTapDp, maxSwipeSeconds, maxTapSeconds);
                            if (kind == GestureKind.Tap) Pulse(SwipeClassifier.TapBinding, touch.touchId);
                            else if (kind == GestureKind.Swipe) Pulse(SwipeClassifier.BindingFor(dir), touch.touchId);
                        }
                        break;
                    case UnityEngine.InputSystem.TouchPhase.Canceled:
                        _starts.Remove(touch.touchId);
                        break;
                }
            }
        }

        private void Pulse(string path, int pointer)
        {
            _router.SubmitButton(path, true, pointer);
            _router.SubmitButton(path, false, pointer);
        }
    }
}
