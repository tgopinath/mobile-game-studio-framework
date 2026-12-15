using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Studio.VoiceControl
{
    /// <summary>
    /// Android speech recognition through <c>android.speech.SpeechRecognizer</c> (StudioVoice.androidlib).
    /// Uses the on-device recogniser on Android 12+ when the language pack is installed; otherwise the
    /// system recogniser, which may send audio to the recognition service — <see cref="SendsAudioOffDevice"/>
    /// reports that so the settings screen can tell the player. Unavailable on other platforms.
    /// </summary>
    public sealed class AndroidSpeechProvider : ISpeechRecognitionProvider
    {
        private const string AskedKey = "studio.voice.permission.asked";
        private readonly SynchronizationContext _main;
#if UNITY_ANDROID && !UNITY_EDITOR
        private AndroidJavaObject _bridge;
        private AndroidJavaObject _activity;
#endif

        public event Action<IReadOnlyList<SpeechHypothesis>, bool> Hypotheses;
        public event Action<SpeechErrorKind, string> Error;
        public event Action<bool> ListeningChanged;

        /// <summary>Create on Unity's main thread.</summary>
        public AndroidSpeechProvider()
        {
            _main = SynchronizationContext.Current;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    _activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using (var cls = new AndroidJavaClass("com.baniantreee.studio.voice.SpeechBridge"))
                {
                    IsAvailable = cls.CallStatic<bool>("isAvailable", _activity);
                    SupportsOnDevice = cls.CallStatic<bool>("isOnDeviceAvailable", _activity);
                }
                _bridge = new AndroidJavaObject("com.baniantreee.studio.voice.SpeechBridge", _activity, new Callbacks(this));
            }
            catch (Exception ex)
            {
                IsAvailable = false;
                Studio.Core.StudioLog.Error("Voice", "Android speech bridge unavailable.", ex);
            }
#endif
        }

        public string Id => "android";
        public bool IsAvailable { get; private set; }
        public bool SupportsOnDevice { get; private set; }
        public bool SendsAudioOffDevice => !SupportsOnDevice;
        public bool IsListening { get; private set; }

        public VoicePermission Permission
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                const string mic = UnityEngine.Android.Permission.Microphone;
                if (UnityEngine.Android.Permission.HasUserAuthorizedPermission(mic)) return VoicePermission.Granted;
                if (PlayerPrefs.GetInt(AskedKey, 0) == 0) return VoicePermission.NotDetermined;
                return UnityEngine.Android.Permission.ShouldShowRequestPermissionRationale(mic) ? VoicePermission.Denied : VoicePermission.Blocked;
#else
                return VoicePermission.Unsupported;
#endif
            }
        }

        public Task<VoicePermission> RequestPermissionAsync()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            var current = Permission;
            if (current == VoicePermission.Granted || current == VoicePermission.Blocked) return Task.FromResult(current);
            var tcs = new TaskCompletionSource<VoicePermission>();
            var callbacks = new UnityEngine.Android.PermissionCallbacks();
            callbacks.PermissionGranted += _ => tcs.TrySetResult(VoicePermission.Granted);
            callbacks.PermissionDenied += _ => tcs.TrySetResult(Permission);
            PlayerPrefs.SetInt(AskedKey, 1);
            PlayerPrefs.Save();
            UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone, callbacks);
            return tcs.Task;
#else
            return Task.FromResult(VoicePermission.Unsupported);
#endif
        }

        public void StartListening(SpeechRequest request)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_bridge == null || !IsAvailable) { Error?.Invoke(SpeechErrorKind.Unavailable, ""); return; }
            _bridge.Call("start", request.Language ?? "en", request.PreferOnDevice, request.Continuous);
#else
            Error?.Invoke(SpeechErrorKind.Unavailable, "Android speech recognition is only available on Android devices.");
#endif
        }

        public void StopListening()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            _bridge?.Call("stop");
#endif
        }

        /// <summary>Maps android.speech.SpeechRecognizer error codes.</summary>
        public static SpeechErrorKind MapError(int code)
        {
            switch (code)
            {
                case 1: case 2: return SpeechErrorKind.Network;          // NETWORK_TIMEOUT, NETWORK
                case 6: return SpeechErrorKind.Timeout;                   // SPEECH_TIMEOUT
                case 7: return SpeechErrorKind.NoMatch;                   // NO_MATCH
                case 8: return SpeechErrorKind.Busy;                      // RECOGNIZER_BUSY
                case 9: return SpeechErrorKind.PermissionDenied;          // INSUFFICIENT_PERMISSIONS
                case 12: case 13: return SpeechErrorKind.LanguageUnsupported; // LANGUAGE_NOT_SUPPORTED / UNAVAILABLE
                default: return SpeechErrorKind.Other;
            }
        }

        private void Post(Action a)
        {
            if (_main != null) _main.Post(_ => a(), null); else a();
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private sealed class Callbacks : AndroidJavaProxy
        {
            private readonly AndroidSpeechProvider _owner;
            public Callbacks(AndroidSpeechProvider owner) : base("com.baniantreee.studio.voice.SpeechBridge$Listener") { _owner = owner; }

            // Called on the Android UI thread.
            public void onResults(string[] texts, float[] confidences, bool isFinal)
            {
                var list = new List<SpeechHypothesis>(texts.Length);
                for (int i = 0; i < texts.Length; i++) list.Add(new SpeechHypothesis(texts[i], i < confidences.Length ? confidences[i] : 0.8f));
                _owner.Post(() => _owner.Hypotheses?.Invoke(list, isFinal));
            }

            public void onError(int code)
            {
                var kind = MapError(code);
                if (kind == SpeechErrorKind.Other && code == 5) return; // ERROR_CLIENT after stop(): expected
                _owner.Post(() => _owner.Error?.Invoke(kind, "android error " + code));
            }

            public void onListening(bool listening)
            {
                _owner.Post(() =>
                {
                    if (_owner.IsListening == listening) return;
                    _owner.IsListening = listening;
                    _owner.ListeningChanged?.Invoke(listening);
                });
            }
        }
#endif
    }
}
