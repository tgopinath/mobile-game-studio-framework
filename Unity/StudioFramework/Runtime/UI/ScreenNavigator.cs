using System;
using System.Collections.Generic;
using Studio.Core;
using Studio.Input;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Studio.UI
{
    /// <summary>
    /// Opens and closes <see cref="UIScreen"/>s, handles back (hardware back, Escape, gamepad B, on-screen
    /// back, voice "go back" — all through one input action), and manages focus: the first control is
    /// focused on open, the last focused control is restored on return, and modals trap focus.
    /// </summary>
    public sealed class ScreenNavigator : MonoBehaviour
    {
        [SerializeField] private string rootScreenId = "";
        [SerializeField] private string backActionId = "ui.back";

        private readonly Dictionary<string, UIScreen> _screens = new Dictionary<string, UIScreen>();
        private readonly ScreenStackModel _model = new ScreenStackModel();
        private IDisposable _backSubscription;
        private List<string> _visible = new List<string>();

        public string Current => _model.Top;
        /// <summary>The interactive screen (the top of the stack), or null.</summary>
        public UIScreen CurrentScreen => _model.Top != null ? _screens[_model.Top] : null;
        /// <summary>Back was pressed on the root screen. Show a confirmation; never quit without asking.</summary>
        public event Action BackAtRoot;
        public event Action<string> ScreenChanged;

        private void Awake()
        {
            foreach (var s in GetComponentsInChildren<UIScreen>(true)) Register(s);
            foreach (var s in _screens.Values) s.SetState(false, false);
            if (!string.IsNullOrEmpty(rootScreenId)) ResetTo(rootScreenId);
        }

        private void OnDestroy() => _backSubscription?.Dispose();

        public void Register(UIScreen screen)
        {
            if (_screens.TryGetValue(screen.ScreenId, out var existing) && existing != screen)
                throw new InvalidOperationException($"Two screens use id '{screen.ScreenId}'.");
            _screens[screen.ScreenId] = screen;
        }

        /// <summary>Routes the input profile's back action to this navigator.</summary>
        public void AttachInput(IInputService input)
        {
            _backSubscription?.Dispose();
            _backSubscription = input?.Subscribe(backActionId, e => { if (e.Phase == InputPhase.Started) Back(); });
        }

        public void Push(string id)
        {
            var screen = Get(id);
            RememberFocus();
            _model.Push(id, screen.IsModal);
            Apply();
        }

        public void Pop()
        {
            if (_model.Pop() != null) Apply();
        }

        public void ResetTo(string id)
        {
            Get(id);
            _model.ResetTo(id);
            Apply();
        }

        public BackOutcome Back()
        {
            RememberFocus();
            var outcome = _model.Back(id => _screens[id].OnBackRequested(), out _);
            if (outcome == BackOutcome.Popped) Apply();
            else if (outcome == BackOutcome.AtRoot) BackAtRoot?.Invoke();
            return outcome;
        }

        private UIScreen Get(string id)
        {
            if (id != null && _screens.TryGetValue(id, out var s)) return s;
            throw new ArgumentException($"No screen '{id}' under {name}.", nameof(id));
        }

        private void RememberFocus()
        {
            var top = _model.Top;
            var es = EventSystem.current;
            if (top == null || es == null) return;
            var selected = es.currentSelectedGameObject;
            if (selected != null && selected.transform.IsChildOf(_screens[top].transform)) _screens[top].LastFocused = selected;
        }

        private void Apply()
        {
            var visible = _model.Visible();
            var top = _model.Top;
            foreach (var kv in _screens)
            {
                bool isVisible = visible.Contains(kv.Key);
                bool wasVisible = _visible.Contains(kv.Key);
                kv.Value.SetState(isVisible, kv.Key == top);
                if (isVisible && !wasVisible) kv.Value.OnShown();
                if (!isVisible && wasVisible) kv.Value.OnHidden();
            }
            _visible = visible;
            if (top != null) Focus(_screens[top]);
            ScreenChanged?.Invoke(top);
        }

        private static void Focus(UIScreen screen)
        {
            var es = EventSystem.current;
            if (es == null) return;
            GameObject target = screen.LastFocused != null && screen.LastFocused.activeInHierarchy
                ? screen.LastFocused
                : screen.DefaultSelected != null ? screen.DefaultSelected.gameObject : null;
            if (target == null)
            {
                var first = screen.GetComponentInChildren<UnityEngine.UI.Selectable>();
                if (first != null) target = first.gameObject;
            }
            es.SetSelectedGameObject(target);
            if (target == null) StudioLog.Debug("UI", $"Screen '{screen.ScreenId}' has nothing focusable.");
        }
    }
}
