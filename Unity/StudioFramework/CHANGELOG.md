# Changelog

All notable changes to this package. Format: [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Versioning: [SemVer](https://semver.org/).

## [0.3.0] - 2026-12-15
### Added
- **Accessibility:** `AccessibilityService` merging player preferences with OS font scale, bold text, closed captions and screen-reader state; announcements to TalkBack/VoiceOver; caption bus; `FlashGuard` (≤3 flashes/s, or none); colour-vision simulation.
- **Handedness:** profiles with right/left/two-hand layouts, mirroring with exceptions, layout validation, persisted mode (studio-wide key) and validated custom layouts.
- **VoiceControl:** command sets and registry, English language pack, parser, decision engine (confidence, ambiguity, context, confirmation, never-by-voice, duplicates, cooldowns, chained commands), dispatcher into the input router, `VoiceService` (permission, push-to-talk, consented continuous listening with battery timeout, feedback, history, spoken confirmation, help), command library, text provider, Android `SpeechRecognizer` provider with an Android library plugin.
- **UI:** screen-reader bridge, accessible elements and reading order, theme switcher, text scaler, caption presenter, handedness layout applier and editor, voice UI commands and indicator, standard accessibility and voice settings screen with generated voice commands.
- **Animation:** reduced-motion policy, tweens, motion runner with flash guard.
- **Input:** `SubmitActionVector`, `HasAction`, `TypeOf` on `IInputService`.
- 53 new EditMode and 3 new PlayMode tests (133 + 6 total); DemoProject Android APK build check.

### Changed (breaking for 0.2 consumers)
- Minimum Unity raised to **6000.3** (the accessibility node `invoked` event is named `selected` before 6.3).
- `CaptionEvent`, `CueImportance`, `ICaptionBus` and `CaptionBus` moved from `Studio.Audio` to `Studio.Accessibility`.
- Package depends on `com.unity.modules.accessibility`; UI may reference VoiceControl and TextMeshPro; Animation may reference UGUI.

## [0.2.0] - 2026-12-15
### Added
- **Platform:** `StudioBootstrap` composition root, `IAppLifecycle`, `IPermissionService` (Android/iOS/Editor), `IFileStore` with atomic writes and backups, `SafeAreaFitter`, `IHaptics`, `UnityLogSink`.
- **Input:** `InputProfile`, `InputRouter` (holds, toggles, auto-repeat, dead zone, sensitivity, conflict groups, contexts, multi-holder), remapping with conflict detection and a touch-control guarantee, persisted `InputSettings`, `InputProfileValidator`, swipe classifier.
- **InputDevices** (new module): Unity Input System bridge and touch gesture source.
- **SaveSystem:** `SaveSlot<T>` with checksums, backup recovery, quarantine, migrations and newer-data protection; `FileSettingsStore`.
- **Audio:** `AudioService` with channel levels, mute, mono and persistence; `SoundCue` with captions; caption bus.
- **UI:** `ScreenNavigator`/`UIScreen` with modal stack, back handling and focus management; `UITheme` colour roles; contrast and touch-target checks; on-screen button and joystick.
- **Core:** `ISettingsStore` and `InMemorySettingsStore`.
- **Editor:** Studio ▸ Validate menu (input profiles, sound cues, touch targets).
- 80 EditMode and 3 PlayMode tests; Android player-script compile check in DemoProject.

### Changed
- Package depends on `com.unity.inputsystem`, `com.unity.ugui` and `com.unity.modules.androidjni`.
- Animation module moved from phase 2 to phase 3 (it depends on accessibility motion settings).
- Core tests moved to `Tests/EditMode/Core`.

## [0.1.0] - 2026-12-15
### Added
- Package skeleton with 22 runtime assemblies whose references are enforced by `Configuration/module-graph.json`.
- `Studio.Core`: `ServiceRegistry` with dependency-ordered async start-up and reverse-order shutdown, `SemanticVersion`, `FrameworkInfo`, `Result`, `StudioLog`.
- EditMode tests for the Core module.
