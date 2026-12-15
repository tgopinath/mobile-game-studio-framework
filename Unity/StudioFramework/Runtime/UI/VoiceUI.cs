using System;
using System.Collections.Generic;
using Studio.VoiceControl;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Studio.UI
{
    /// <summary>
    /// Carries out voice UI commands: back/close through the navigator, focus next/previous/select through the
    /// EventSystem, scrolling on the current screen. Anything else ("open.settings", "volume.up") goes to
    /// handlers the game registers, so voice and touch call the same game code.
    /// </summary>
    public sealed class VoiceUiCommands : MonoBehaviour
    {
        [SerializeField] private ScreenNavigator navigator;
        private readonly Dictionary<string, Action> _handlers = new Dictionary<string, Action>();
        private IVoiceService _voice;

        public event Action<string> Unhandled;

        public void Bind(IVoiceService voice)
        {
            if (_voice != null) _voice.UiCommandRequested -= Execute;
            _voice = voice;
            if (_voice != null) _voice.UiCommandRequested += Execute;
        }

        private void OnDestroy() => Bind(null);

        public void Register(string uiCommand, Action handler) => _handlers[uiCommand] = handler;

        public void Execute(string uiCommand)
        {
            if (_handlers.TryGetValue(uiCommand, out var h)) { h(); return; }
            switch (uiCommand)
            {
                case "back":
                case "close":
                    if (navigator) navigator.Back();
                    return;
                case "focus.next": MoveFocus(MoveDirection.Down); return;
                case "focus.previous": MoveFocus(MoveDirection.Up); return;
                case "select": Submit(); return;
                case "scroll.down": Scroll(-0.25f); return;
                case "scroll.up": Scroll(0.25f); return;
            }
            Unhandled?.Invoke(uiCommand);
        }

        private static void MoveFocus(MoveDirection dir)
        {
            var es = EventSystem.current;
            if (es == null) return;
            var current = es.currentSelectedGameObject ? es.currentSelectedGameObject.GetComponent<Selectable>() : null;
            if (current == null) { var any = Selectable.allSelectablesArray; if (any.Length > 0) es.SetSelectedGameObject(any[0].gameObject); return; }
            var next = dir == MoveDirection.Down ? current.FindSelectableOnDown() ?? current.FindSelectableOnRight()
                                                 : current.FindSelectableOnUp() ?? current.FindSelectableOnLeft();
            if (next != null) es.SetSelectedGameObject(next.gameObject);
        }

        private static void Submit()
        {
            var es = EventSystem.current;
            if (es == null || es.currentSelectedGameObject == null) return;
            ExecuteEvents.Execute(es.currentSelectedGameObject, new BaseEventData(es), ExecuteEvents.submitHandler);
        }

        private void Scroll(float delta)
        {
            var screen = navigator ? navigator.CurrentScreen : null;
            var scroll = screen ? screen.GetComponentInChildren<ScrollRect>() : null;
            if (scroll) scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + delta);
        }
    }

    /// <summary>
    /// Microphone button and listening indicator. Hold to talk, or (for players who can't hold) tap to start
    /// and tap again to stop. Shows what was heard as text, so feedback never depends on sound.
    /// </summary>
    public sealed class VoiceIndicator : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private Text stateLabel;
        [SerializeField] private Text heardLabel;
        [SerializeField] private Graphic listeningRing;
        [Tooltip("Tap to start/stop instead of holding.")]
        [SerializeField] private bool tapToToggle;
        [SerializeField] private float feedbackSeconds = 3f;

        private IVoiceService _voice;
        private float _clearAt;

        public bool TapToToggle { get => tapToToggle; set => tapToToggle = value; }

        public void Bind(IVoiceService voice)
        {
            if (_voice != null) { _voice.StateChanged -= OnState; _voice.Feedback -= OnFeedback; }
            _voice = voice;
            if (_voice != null) { _voice.StateChanged += OnState; _voice.Feedback += OnFeedback; OnState(_voice.State); }
        }

        private void OnDestroy() => Bind(null);

        public static string Describe(VoiceState s)
        {
            switch (s)
            {
                case VoiceState.Listening: return "Listening…";
                case VoiceState.Idle: return "Voice ready";
                case VoiceState.NeedsPermission: return "Microphone permission needed";
                case VoiceState.Unavailable: return "Voice not available";
                case VoiceState.Paused: return "Voice paused";
                default: return "Voice off";
            }
        }

        private void OnState(VoiceState s)
        {
            if (stateLabel) stateLabel.text = Describe(s);
            if (listeningRing) listeningRing.enabled = s == VoiceState.Listening;
            var element = GetComponent<AccessibleElement>();
            if (element) element.ValueProvider = () => Describe(_voice != null ? _voice.State : VoiceState.Off);
        }

        private void OnFeedback(VoiceFeedback f)
        {
            if (!heardLabel || (_voice != null && !_voice.Settings.showRecognizedText)) return;
            heardLabel.text = string.IsNullOrEmpty(f.Heard) ? f.Message : $"\"{f.Heard}\" — {f.Message}";
            _clearAt = Time.unscaledTime + feedbackSeconds;
        }

        private void Update()
        {
            if (heardLabel && _clearAt > 0 && Time.unscaledTime >= _clearAt) { heardLabel.text = ""; _clearAt = 0; }
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (_voice == null) return;
            if (tapToToggle && _voice.State == VoiceState.Listening) { _voice.EndPushToTalk(); return; }
            var r = _voice.BeginPushToTalk();
            if (!r.IsSuccess && heardLabel) { heardLabel.text = r.Error.Message; _clearAt = Time.unscaledTime + feedbackSeconds; }
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (_voice != null && !tapToToggle) _voice.EndPushToTalk();
        }
    }
}
