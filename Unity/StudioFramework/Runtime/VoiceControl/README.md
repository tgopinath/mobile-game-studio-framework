# VoiceControl

Voice control for menus and gameplay, built as one more input source. Off by default and never required.

```
mic ─► ISpeechRecognitionProvider ─► n-best text ─► VoiceCommandEngine ─► VoiceActionDispatcher ─► InputRouter (same actions as touch)
        Android / Text (Editor, tests,   normalise · match · context ·        press / hold / move / stop
        typed fallback) / iOS later      confidence · ambiguity · safety       UI and system commands → events
```

| Type | What it does |
|---|---|
| `VoiceCommandSet` / `VoiceCommandDefinition` | Commands as assets: kind (Press, Hold, Move, Ui, System), target action or UI command, direction in the game's own space, contexts, safety class, phrases per language (regional falls back to base). |
| `VoiceCommandRegistry` | All active commands from several sources; sources can come and go (e.g. the settings screen). |
| `LanguagePack` | Fillers, synonyms, modifiers (slightly / fast / slowly) and chain words ("then"). English built in; others as assets. |
| `VoiceCommandParser` | Normalises speech and phrases the same way; edit-distance similarity. |
| `VoiceCommandEngine` | Decides: Execute, NeedsConfirmation, Confirmed, Cancelled, Ambiguous, LowConfidence, NoMatch, NotAvailableHere, SensitiveBlocked, Duplicate, CoolingDown. |
| `VoiceActionDispatcher` | Executes through `IInputService`; presses release next tick, holds after their time, moves until "stop" or their duration; "slightly" = small and short. |
| `VoiceService` (`IVoiceService`) | Settings, permission, push-to-talk, consented continuous listening with battery timeout, pause/resume, feedback, history (text only, in memory), spoken confirmation through the accessibility announcer, help. |
| `VoiceCommandLibrary` | System commands, UI navigation, movement helper (the game supplies what "forward" means), action helper. |
| `TextSpeechProvider` | Typed text instead of audio: Editor, tests, and an accessible typed-command fallback. |
| `AndroidSpeechProvider` + `Plugins/Android/StudioVoice.androidlib` | `android.speech.SpeechRecognizer`, on-device on Android 12+ when available; reports `SendsAudioOffDevice` otherwise. Adds `RECORD_AUDIO` and the speech-service `<queries>` entry to the manifest. |

Safety rules:
- Confidence = recogniser × phrase match; below the player's threshold → "didn't catch that".
- Two different commands whose phrase matches are within 0.08 → ask "did you mean…?", never guess.
- Confirm-required (leave room, restart, invite) → "confirm"/"cancel", expires after 10 s.
- Never-by-voice-alone (purchases, deletion, permanent changes) → `SensitiveActionRequested`; the game opens its touch confirmation. "Confirm" cannot complete these.
- System commands ("stop", "help", "voice off") work in every context.

Status: Android provider compiles into an APK (verified) but has **not yet been tried on a physical phone**. iOS provider (`SFSpeechRecognizer`) not written yet: iOS Build Support isn't installed, so it couldn't be compiled.
