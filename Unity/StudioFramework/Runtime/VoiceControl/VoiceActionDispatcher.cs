using System;
using System.Collections.Generic;
using Studio.Core;
using Studio.Input;
using UnityEngine;

namespace Studio.VoiceControl
{
    /// <summary>
    /// Executes decisions through the same input router as touch, so voice can do exactly what a finger can
    /// and nothing more. Presses are released on the next tick, holds after their duration, and moves continue
    /// until their duration ends or the player says "stop".
    /// </summary>
    public sealed class VoiceActionDispatcher
    {
        public const float SlightMagnitude = 0.35f;
        public const float SlowMagnitude = 0.5f;
        public const float SlightMoveSeconds = 0.35f;
        private const string MoveHolder = "voice:move";
        private const float PressSeconds = 0.1f;

        private readonly IInputService _input;
        private readonly Dictionary<(string action, string holder), double> _releases = new Dictionary<(string, string), double>();

        public event Action<string> UiCommandRequested;
        public event Action<SystemCommand> SystemCommandRequested;

        public VoiceActionDispatcher(IInputService input) => _input = input ?? throw new ArgumentNullException(nameof(input));

        public bool HasActiveVoiceInput => _releases.Count > 0;

        public void Execute(VoiceDecision decision, double now)
        {
            if (decision == null || !decision.Executes || decision.Command == null) return;
            var c = decision.Command;
            switch (c.kind)
            {
                case VoiceCommandKind.Press:
                    Press(c, PressSeconds, now);
                    break;
                case VoiceCommandKind.Hold:
                    Press(c, c.holdSeconds > 0 ? c.holdSeconds : float.PositiveInfinity, now);
                    break;
                case VoiceCommandKind.Move:
                    Move(c, decision.Modifier, now);
                    break;
                case VoiceCommandKind.Ui:
                    UiCommandRequested?.Invoke(c.uiCommand);
                    break;
                case VoiceCommandKind.System:
                    if (c.system == SystemCommand.Stop) ReleaseAll();
                    SystemCommandRequested?.Invoke(c.system);
                    break;
            }
        }

        public void Tick(double now)
        {
            if (_releases.Count == 0) return;
            List<(string, string)> due = null;
            foreach (var kv in _releases) if (now >= kv.Value) (due ??= new List<(string, string)>()).Add(kv.Key);
            if (due == null) return;
            foreach (var key in due) Release(key.Item1, key.Item2);
        }

        /// <summary>Releases every action voice is holding. Called on "stop", when voice turns off, and on pause.</summary>
        public void ReleaseAll()
        {
            foreach (var key in new List<(string, string)>(_releases.Keys)) Release(key.Item1, key.Item2);
        }

        private void Press(VoiceCommandDefinition c, float seconds, double now)
        {
            if (!Check(c)) return;
            var holder = "voice:" + c.id;
            _input.SubmitActionButton(c.actionId, true, InputSourceKind.Voice, holder);
            _releases[(c.actionId, holder)] = now + seconds;
        }

        private void Move(VoiceCommandDefinition c, VoiceModifier mod, double now)
        {
            if (!Check(c)) return;
            float magnitude = mod == VoiceModifier.Slightly ? SlightMagnitude : mod == VoiceModifier.Slow ? SlowMagnitude : 1f;
            float seconds = mod == VoiceModifier.Slightly ? SlightMoveSeconds : c.moveSeconds;
            var dir = c.direction.sqrMagnitude > 0 ? c.direction.normalized : Vector2.zero;
            var type = _input.TypeOf(c.actionId);

            if (type == InputActionType.Button)
            {
                Press(c, seconds > 0 ? seconds : float.PositiveInfinity, now);
                return;
            }
            // One move at a time: a new direction replaces the old one on the same action.
            foreach (var key in new List<(string, string)>(_releases.Keys))
                if (key.Item2 == MoveHolder && key.Item1 != c.actionId) Release(key.Item1, key.Item2);
            var value = type == InputActionType.Axis1D ? new Vector2(dir.x != 0 ? Mathf.Sign(dir.x) : 0, 0) * magnitude : dir * magnitude;
            _input.SubmitActionVector(c.actionId, value, InputSourceKind.Voice, MoveHolder);
            _releases[(c.actionId, MoveHolder)] = seconds > 0 ? now + seconds : double.PositiveInfinity;
        }

        private bool Check(VoiceCommandDefinition c)
        {
            if (_input.HasAction(c.actionId)) return true;
            StudioLog.Warning("Voice", $"Voice command '{c.id}' targets unknown action '{c.actionId}'.");
            return false;
        }

        private void Release(string action, string holder)
        {
            _releases.Remove((action, holder));
            if (!_input.HasAction(action)) return;
            if (_input.TypeOf(action) == InputActionType.Button) _input.SubmitActionButton(action, false, InputSourceKind.Voice, holder);
            else _input.SubmitActionVector(action, Vector2.zero, InputSourceKind.Voice, holder);
        }
    }
}
