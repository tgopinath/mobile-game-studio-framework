# Audio

| Type | What it does |
|---|---|
| `SoundCue` (ScriptableObject) | Clips + channel + importance + caption. Gameplay plays cues, not clips. `Validate()`: critical cues must have a caption. |
| `AudioService` (`IAudioService`) | Pooled AudioSources; per-channel volume (music, effects, voice, interface), master, mute, mono; persisted as `audio.settings`. Drives an AudioMixer (exposed params `MasterVolume`, `MusicVolume`, `EffectsVolume`, `VoiceVolume`, `InterfaceVolume`) if given one. |
| `ICaptionBus` / `CaptionEvent` | Every captioned cue raises a caption with importance and left/right direction — **even when muted**. The caption presenter UI (Phase 3) decides whether to show it from accessibility settings. |
| `VolumeMath` | Linear ↔ dB. |

Mono switches the audio output configuration, which briefly interrupts sound; music is restarted automatically.
