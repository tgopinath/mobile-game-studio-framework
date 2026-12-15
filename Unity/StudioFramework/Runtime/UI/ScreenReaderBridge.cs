using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Accessibility;
using UnityEngine.UI;

namespace Studio.UI
{
    /// <summary>
    /// Exposes the interactive screen of a <see cref="ScreenNavigator"/> to TalkBack and VoiceOver through
    /// Unity's accessibility hierarchy. Only the top screen (or the open modal) is exposed, so the screen reader
    /// can't wander into covered UI. Rebuilds when screens change; announces screen changes.
    /// </summary>
    [RequireComponent(typeof(ScreenNavigator))]
    public sealed class ScreenReaderBridge : MonoBehaviour
    {
        private ScreenNavigator _navigator;
        private readonly Dictionary<AccessibilityNode, AccessibleElement> _nodes = new Dictionary<AccessibilityNode, AccessibleElement>();

        public AccessibilityHierarchy Hierarchy { get; private set; }
        public IReadOnlyDictionary<AccessibilityNode, AccessibleElement> Nodes => _nodes;
        /// <summary>Elements in reading order from the last rebuild.</summary>
        public List<AccessibleElement> Ordered { get; } = new List<AccessibleElement>();

        private void OnEnable()
        {
            _navigator = GetComponent<ScreenNavigator>();
            _navigator.ScreenChanged += OnScreenChanged;
            AssistiveSupport.screenReaderStatusChanged += OnScreenReaderStatus;
            Rebuild();
        }

        private void OnDisable()
        {
            if (_navigator != null) _navigator.ScreenChanged -= OnScreenChanged;
            AssistiveSupport.screenReaderStatusChanged -= OnScreenReaderStatus;
            if (AssistiveSupport.activeHierarchy == Hierarchy) AssistiveSupport.activeHierarchy = null;
        }

        private void OnScreenReaderStatus(bool on) => Activate(on);
        private void OnScreenChanged(string _) => Rebuild();

        /// <summary>Call after adding/removing controls on the current screen at runtime.</summary>
        public void Rebuild()
        {
            Hierarchy = new AccessibilityHierarchy();
            _nodes.Clear();
            Ordered.Clear();
            var screen = _navigator != null ? _navigator.CurrentScreen : null;
            if (screen != null)
            {
                var elements = Collect(screen.transform);
                var frames = new List<Rect>();
                var orders = new List<int>();
                foreach (var e in elements) { frames.Add(ReadingOrder.TopLeftScreenRect((RectTransform)e.transform)); orders.Add(e.Order); }
                foreach (var i in ReadingOrder.Sort(frames, orders)) Ordered.Add(elements[i]);
                foreach (var e in Ordered) AddNode(e);
            }
            Activate(AssistiveSupport.isScreenReaderEnabled);
        }

        /// <summary>Refreshes values and states (e.g. after a toggle changed) without rebuilding.</summary>
        public void RefreshValues()
        {
            foreach (var kv in _nodes) Apply(kv.Key, kv.Value);
        }

        private void Activate(bool screenReaderOn)
        {
            if (!screenReaderOn) return;
            AssistiveSupport.activeHierarchy = Hierarchy;
            AccessibilityNode first = null;
            foreach (var kv in _nodes) { first = kv.Key; break; }
            AssistiveSupport.notificationDispatcher.SendScreenChanged(first);
        }

        private static List<AccessibleElement> Collect(Transform root)
        {
            foreach (var s in root.GetComponentsInChildren<Selectable>(false))
                if (!s.GetComponent<AccessibleElement>()) s.gameObject.AddComponent<AccessibleElement>();
            var list = new List<AccessibleElement>();
            foreach (var e in root.GetComponentsInChildren<AccessibleElement>(false))
                if (!e.Hidden && e.isActiveAndEnabled) list.Add(e);
            return list;
        }

        private void AddNode(AccessibleElement e)
        {
            var node = Hierarchy.AddNode(e.Label, null);
            var rt = (RectTransform)e.transform;
            node.frameGetter = () => rt ? ReadingOrder.TopLeftScreenRect(rt) : Rect.zero;
            node.invoked += () => { bool ok = e && e.Activate(); RefreshValues(); return ok; };
            if (e.Role == AccessibleRole.Slider)
            {
                node.incremented += () => { e.Increment(); RefreshValues(); };
                node.decremented += () => { e.Decrement(); RefreshValues(); };
            }
            Apply(node, e);
            _nodes[node] = e;
        }

        private static void Apply(AccessibilityNode node, AccessibleElement e)
        {
            if (!e) { node.isActive = false; return; }
            node.label = e.Label;
            node.hint = e.Hint;
            node.value = e.Value;
            node.role = Map(e.Role);
            var state = AccessibilityState.None;
            if (!e.Interactable) state |= AccessibilityState.Disabled;
            if (e.Role == AccessibleRole.Toggle && e.IsOn) state |= AccessibilityState.Selected;
            node.state = state;
        }

        public static AccessibilityRole Map(AccessibleRole r)
        {
            switch (r)
            {
                case AccessibleRole.Button: return AccessibilityRole.Button;
                case AccessibleRole.Toggle: return AccessibilityRole.Toggle;
                case AccessibleRole.Slider: return AccessibilityRole.Slider;
                case AccessibleRole.Header: return AccessibilityRole.Header;
                case AccessibleRole.Image: return AccessibilityRole.Image;
                case AccessibleRole.TextField: return AccessibilityRole.TextField;
                case AccessibleRole.Dropdown: return AccessibilityRole.Dropdown;
                default: return AccessibilityRole.StaticText;
            }
        }
    }
}
