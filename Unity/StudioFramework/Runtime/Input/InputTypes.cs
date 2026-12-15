using System;
using UnityEngine;

namespace Studio.Input
{
    public enum InputActionType { Button, Axis1D, Axis2D }

    /// <summary>Where an input came from. Drives button-prompt icons and analytics, never gameplay rules.</summary>
    public enum InputSourceKind { None, Touch, OnScreen, Gesture, Keyboard, Mouse, Gamepad, Voice, Other }

    public enum InputPhase
    {
        /// <summary>The action became active (button pressed, stick left its dead zone, toggle switched on).</summary>
        Started,
        /// <summary>Value changed while active, or an auto-repeat fired.</summary>
        Performed,
        /// <summary>The action became inactive.</summary>
        Canceled,
    }

    /// <summary>How a conflict group resolves several of its actions being active at once.</summary>
    public enum ConflictPolicy
    {
        /// <summary>The most recently activated action wins; earlier ones resume when it is released (e.g. left vs right).</summary>
        LastWins,
        /// <summary>The first active action wins until it is released.</summary>
        FirstWins,
        /// <summary>If more than one is active, none is (neutral).</summary>
        Neutral,
    }

    public readonly struct InputActionEvent
    {
        public readonly string ActionId;
        public readonly InputPhase Phase;
        public readonly float Value;
        public readonly Vector2 Vector;
        public readonly InputSourceKind Source;

        public InputActionEvent(string actionId, InputPhase phase, float value, Vector2 vector, InputSourceKind source)
        {
            ActionId = actionId; Phase = phase; Value = value; Vector = vector; Source = source;
        }

        public override string ToString() => $"{ActionId} {Phase} {Value:0.###} {Vector} via {Source}";
    }

    /// <summary>
    /// Binding paths use Unity Input System control-path syntax for devices ("&lt;Keyboard&gt;/space",
    /// "&lt;Gamepad&gt;/leftStick") plus framework prefixes "&lt;OnScreen&gt;/name", "&lt;Gesture&gt;/swipe-left"
    /// and "&lt;Voice&gt;/name". Keyboard axes use composites:
    /// "composite:&lt;Keyboard&gt;/a,&lt;Keyboard&gt;/d" (1D: negative, positive) or
    /// "composite:&lt;Keyboard&gt;/w,&lt;Keyboard&gt;/s,&lt;Keyboard&gt;/a,&lt;Keyboard&gt;/d" (2D: up, down, left, right).
    /// </summary>
    public static class BindingPath
    {
        public const string CompositePrefix = "composite:";
        public const string OnScreenPrefix = "<OnScreen>/";
        public const string GesturePrefix = "<Gesture>/";
        public const string VoicePrefix = "<Voice>/";

        public static bool IsComposite(string path) => path != null && path.StartsWith(CompositePrefix, StringComparison.Ordinal);

        public static string[] CompositeParts(string path) =>
            IsComposite(path) ? path.Substring(CompositePrefix.Length).Split(',') : Array.Empty<string>();

        /// <summary>The device layout name, e.g. "Keyboard" for "&lt;Keyboard&gt;/space"; for composites, the first part's.</summary>
        public static string Layout(string path)
        {
            if (string.IsNullOrEmpty(path)) return string.Empty;
            if (IsComposite(path)) { var parts = CompositeParts(path); return parts.Length > 0 ? Layout(parts[0]) : string.Empty; }
            if (path[0] != '<') return string.Empty;
            int end = path.IndexOf('>');
            return end > 1 ? path.Substring(1, end - 1) : string.Empty;
        }

        public static bool IsWellFormed(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            if (IsComposite(path))
            {
                var parts = CompositeParts(path);
                if (parts.Length != 2 && parts.Length != 4) return false;
                foreach (var p in parts) if (IsComposite(p) || !IsWellFormed(p)) return false;
                return true;
            }
            int end = path.IndexOf('>');
            return path[0] == '<' && end > 1 && end + 2 < path.Length && path[end + 1] == '/';
        }

        public static InputSourceKind KindOf(string path)
        {
            var layout = Layout(path);
            switch (layout)
            {
                case "OnScreen": return InputSourceKind.OnScreen;
                case "Gesture": return InputSourceKind.Gesture;
                case "Voice": return InputSourceKind.Voice;
                case "Keyboard": return InputSourceKind.Keyboard;
                case "Mouse": case "Pointer": return InputSourceKind.Mouse;
                case "Touchscreen": return InputSourceKind.Touch;
                case "": return InputSourceKind.None;
                default:
                    return layout.IndexOf("Gamepad", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           layout.IndexOf("Joystick", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           layout.IndexOf("Controller", StringComparison.OrdinalIgnoreCase) >= 0
                        ? InputSourceKind.Gamepad
                        : InputSourceKind.Other;
            }
        }

        /// <summary>True for bindings a player can operate on a phone without accessories.</summary>
        public static bool IsTouchCapable(string path)
        {
            var k = KindOf(path);
            return k == InputSourceKind.OnScreen || k == InputSourceKind.Gesture || k == InputSourceKind.Touch;
        }
    }
}
