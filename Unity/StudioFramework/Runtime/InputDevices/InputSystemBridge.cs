using System.Collections.Generic;
using Studio.Core;
using Studio.Input;
using UnityEngine;
using UnityEngine.InputSystem; // AddCompositeBinding extension
using UIS = UnityEngine.InputSystem;

namespace Studio.InputDevices
{
    /// <summary>
    /// Feeds Unity Input System devices (keyboard, mouse, gamepads, raw touchscreen controls) into an
    /// <see cref="IInputService"/>, and advances its clock every frame. One per game, usually on the bootstrap object.
    /// On-screen controls, gestures and voice submit to the router directly and are ignored here.
    /// </summary>
    [DefaultExecutionOrder(-9000)]
    public sealed class InputSystemBridge : MonoBehaviour
    {
        private readonly List<UIS.InputAction> _actions = new List<UIS.InputAction>();
        private IInputService _router;

        public IInputService Router => _router;

        public void Attach(IInputService router)
        {
            Detach();
            _router = router;
            if (_router == null) return;
            _router.BindingsChanged += Rebuild;
            Rebuild();
        }

        public void Detach()
        {
            if (_router != null) _router.BindingsChanged -= Rebuild;
            DisposeActions();
            _router = null;
        }

        private void Update() => _router?.Tick(Time.unscaledTimeAsDouble);

        private void OnDestroy() => Detach();

        private void Rebuild()
        {
            DisposeActions();
            foreach (var path in _router.AllBindingPaths())
            {
                var kind = BindingPath.KindOf(path);
                if (kind == InputSourceKind.OnScreen || kind == InputSourceKind.Gesture || kind == InputSourceKind.Voice || kind == InputSourceKind.None)
                    continue;
                var action = Create(path);
                if (action == null) continue;
                var captured = path;
                action.performed += ctx => Forward(captured, ctx);
                action.canceled += ctx => Release(captured, ctx);
                action.Enable();
                _actions.Add(action);
            }
        }

        private static UIS.InputAction Create(string path)
        {
            try
            {
                if (!BindingPath.IsComposite(path))
                    return new UIS.InputAction(path, UIS.InputActionType.PassThrough, path);

                var parts = BindingPath.CompositeParts(path);
                var action = new UIS.InputAction(path, UIS.InputActionType.PassThrough);
                if (parts.Length == 2)
                    action.AddCompositeBinding("1DAxis").With("Negative", parts[0]).With("Positive", parts[1]);
                else
                    action.AddCompositeBinding("2DVector").With("Up", parts[0]).With("Down", parts[1]).With("Left", parts[2]).With("Right", parts[3]);
                return action;
            }
            catch (System.Exception ex)
            {
                StudioLog.Error("InputDevices", $"Could not create device binding '{path}'.", ex);
                return null;
            }
        }

        private void Forward(string path, UIS.InputAction.CallbackContext ctx)
        {
            int device = ctx.control?.device?.deviceId ?? 0;
            if (ctx.valueType == typeof(Vector2)) _router.SubmitVector(path, ctx.ReadValue<Vector2>(), device);
            else if (ctx.valueType == typeof(float)) _router.SubmitAxis(path, ctx.ReadValue<float>(), device);
            else _router.SubmitButton(path, ctx.ReadValueAsButton(), device);
        }

        private void Release(string path, UIS.InputAction.CallbackContext ctx)
        {
            int device = ctx.control?.device?.deviceId ?? 0;
            _router.SubmitVector(path, Vector2.zero, device);
        }

        private void DisposeActions()
        {
            foreach (var a in _actions) { a.Disable(); a.Dispose(); }
            _actions.Clear();
        }
    }
}
