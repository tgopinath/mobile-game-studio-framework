using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Studio.Accessibility;
using Studio.Core;
using UnityEngine;
using UnityEngine.Audio;

namespace Studio.Audio
{
    public interface IAudioService
    {
        AudioLevels Levels { get; }
        ICaptionBus Captions { get; }
        void SetLevel(AudioChannel channel, float linear);
        void SetMaster(float linear);
        void SetMuted(bool muted);
        /// <summary>Switches the whole mix to mono. Restarts the audio system, so it briefly interrupts sound.</summary>
        void SetMono(bool mono);
        /// <summary>Plays a cue and raises its caption. <paramref name="direction"/>: -1 left … 1 right.</summary>
        void Play(SoundCue cue, float direction = 0f);
        void PlayMusic(SoundCue cue);
        void StopMusic();
        void SaveLevels();
    }

    /// <summary>
    /// Default audio service: a pooled set of AudioSources on a persistent GameObject. With an AudioMixer
    /// whose exposed parameters are named "MasterVolume", "MusicVolume", "EffectsVolume", "VoiceVolume" and
    /// "InterfaceVolume" it drives the mixer in dB; without one it scales source volumes directly.
    /// Captions are raised even when audio is muted: a player who cannot hear still needs the information.
    /// </summary>
    public sealed class AudioService : IAudioService, IStudioService
    {
        private const string SettingsKey = "audio.settings";
        private const int PoolSize = 12;

        private readonly ISettingsStore _store;
        private readonly AudioMixer _mixer;
        private readonly Dictionary<AudioChannel, AudioMixerGroup> _groups;
        private readonly List<AudioSource> _pool = new List<AudioSource>();
        private GameObject _host;
        private AudioSource _music;
        private SoundCue _musicCue;
        private int _next;

        public AudioLevels Levels { get; private set; }
        public ICaptionBus Captions { get; }

        public AudioService(ISettingsStore store = null, AudioMixer mixer = null,
            Dictionary<AudioChannel, AudioMixerGroup> groups = null, ICaptionBus captions = null)
        {
            _store = store;
            _mixer = mixer;
            _groups = groups ?? new Dictionary<AudioChannel, AudioMixerGroup>();
            Captions = captions ?? new CaptionBus();
            Levels = Load();
        }

        public Task InitializeAsync(CancellationToken cancellationToken)
        {
            EnsureHost();
            ApplyLevels();
            if (Levels.mono) ApplyMono(true);
            AudioSettings.OnAudioConfigurationChanged += OnAudioConfigurationChanged;
            return Task.CompletedTask;
        }

        public Task ShutdownAsync()
        {
            AudioSettings.OnAudioConfigurationChanged -= OnAudioConfigurationChanged;
            SaveLevels();
            if (_host != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(_host); else UnityEngine.Object.DestroyImmediate(_host);
            }
            _host = null;
            _pool.Clear();
            return Task.CompletedTask;
        }

        public void SetLevel(AudioChannel channel, float linear) { Levels.Set(channel, linear); ApplyLevels(); }
        public void SetMaster(float linear) { Levels.master = Mathf.Clamp01(linear); ApplyLevels(); }
        public void SetMuted(bool muted) { Levels.muted = muted; ApplyLevels(); }

        public void SetMono(bool mono)
        {
            if (Levels.mono == mono) return;
            Levels.mono = mono;
            ApplyMono(mono);
        }

        public void Play(SoundCue cue, float direction = 0f)
        {
            if (cue == null) return;
            RaiseCaption(cue, direction);
            var clip = cue.PickClip();
            if (clip == null) return;
            EnsureHost();
            var source = _pool[_next];
            _next = (_next + 1) % _pool.Count;
            Configure(source, cue, clip);
            source.panStereo = Levels.mono ? 0f : Mathf.Clamp(direction, -1f, 1f);
            source.Play();
        }

        public void PlayMusic(SoundCue cue)
        {
            if (cue == null) return;
            EnsureHost();
            _musicCue = cue;
            var clip = cue.PickClip();
            if (clip == null) return;
            Configure(_music, cue, clip);
            _music.loop = true;
            _music.Play();
        }

        public void StopMusic()
        {
            _musicCue = null;
            if (_music != null) _music.Stop();
        }

        public void SaveLevels() => _store?.Write(SettingsKey, Levels.ToJson());

        private AudioLevels Load()
        {
            if (_store != null && _store.TryRead(SettingsKey, out var json))
            {
                var l = AudioLevels.FromJson(json);
                if (l != null) return l;
                StudioLog.Warning("Audio", "Saved audio settings were unreadable; using defaults.");
            }
            return new AudioLevels();
        }

        private void RaiseCaption(SoundCue cue, float direction)
        {
            if (string.IsNullOrWhiteSpace(cue.caption)) return;
            Captions.Raise(new CaptionEvent(cue.caption, cue.importance, cue.captionSeconds, Levels.mono ? 0f : direction));
        }

        private void Configure(AudioSource source, SoundCue cue, AudioClip clip)
        {
            source.clip = clip;
            source.loop = cue.loop;
            source.pitch = 1f + UnityEngine.Random.Range(-cue.pitchVariance, cue.pitchVariance);
            source.outputAudioMixerGroup = _groups.TryGetValue(cue.channel, out var g) ? g : null;
            // With a mixer, channel gain lives in the mixer; without one, apply it here.
            source.volume = cue.volume * (_mixer != null && source.outputAudioMixerGroup != null ? 1f : Levels.Effective(cue.channel));
            _sourceChannel[source] = cue.channel;
            _sourceCueVolume[source] = cue.volume;
        }

        private readonly Dictionary<AudioSource, AudioChannel> _sourceChannel = new Dictionary<AudioSource, AudioChannel>();
        private readonly Dictionary<AudioSource, float> _sourceCueVolume = new Dictionary<AudioSource, float>();

        private void ApplyLevels()
        {
            if (_mixer != null)
            {
                _mixer.SetFloat("MasterVolume", VolumeMath.LinearToDecibels(Levels.muted ? 0f : Levels.master));
                foreach (AudioChannel c in Enum.GetValues(typeof(AudioChannel)))
                    _mixer.SetFloat(c + "Volume", VolumeMath.LinearToDecibels(Levels.Get(c)));
            }
            foreach (var kv in _sourceChannel)
            {
                if (kv.Key == null) continue;
                bool viaMixer = _mixer != null && kv.Key.outputAudioMixerGroup != null;
                kv.Key.volume = _sourceCueVolume[kv.Key] * (viaMixer ? 1f : Levels.Effective(kv.Value));
            }
        }

        private static void ApplyMono(bool mono)
        {
            var config = AudioSettings.GetConfiguration();
            var wanted = mono ? AudioSpeakerMode.Mono : AudioSpeakerMode.Stereo;
            if (config.speakerMode == wanted) return;
            config.speakerMode = wanted;
            if (!AudioSettings.Reset(config)) StudioLog.Warning("Audio", $"Could not switch speaker mode to {wanted}.");
        }

        private void OnAudioConfigurationChanged(bool deviceWasChanged)
        {
            // Reset() stops every source; bring the music back.
            if (_musicCue != null && _music != null && !_music.isPlaying) PlayMusic(_musicCue);
        }

        private void EnsureHost()
        {
            if (_host != null) return;
            _host = new GameObject("[Studio Audio]");
            if (Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(_host);
            _host.hideFlags = HideFlags.DontSave;
            _pool.Clear();
            for (int i = 0; i < PoolSize; i++) _pool.Add(NewSource());
            _music = NewSource();
        }

        private AudioSource NewSource()
        {
            var s = _host.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f; // 2D games: stereo pan only
            return s;
        }
    }
}
