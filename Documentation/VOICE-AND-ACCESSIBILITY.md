# Voice control and accessibility strategy

Implemented in Phase 3 (framework 0.3.0), except the iOS speech provider and Vosk evaluation. Module READMEs describe the shipped API; this document keeps the reasoning.

## 1. Voice recognition approach

### 1.1 Recognise commands, not dictation
Games need a few hundred phrases with fast turnaround, not open dictation. So recognition is **constrained by the active command set**: the registry tells the recogniser which phrases are possible right now (menu vs gameplay vs multiplayer lobby), which improves accuracy and latency and makes "I didn't catch that" honest.

### 1.2 Providers (all behind `SpeechRecognitionProvider`)

| Provider | Platforms | Offline | Notes |
|---|---|---|---|
| Android `SpeechRecognizer` (`createOnDeviceSpeechRecognizer`, API 31+; `EXTRA_PREFER_OFFLINE` before that) | Android | yes on 12+ with language pack | Default on Android. Needs `RECORD_AUDIO` runtime permission. Native Kotlin bridge. |
| Apple `SFSpeechRecognizer` with `requiresOnDeviceRecognition` | iOS | yes where `supportsOnDeviceRecognition` | Default on iOS. Needs both microphone and speech-recognition permissions. Native Swift bridge. |
| Vosk (Apache-2.0) | both | yes | Fallback/uniform option: grammar-restricted recognition, ~40–50 MB model per language, downloadable per language pack. Evaluate latency and size in Phase 3. |
| Editor/desktop stub (typed text) | Editor | — | For development and automated tests: feed text, skip audio. |

Cloud speech APIs are not a default. If a game ever needs one, the player is told audio leaves the device before it is enabled (brief §5.4).

### 1.3 Pipeline

```
Mic (push-to-talk or consented continuous)
  └► SpeechRecognitionProvider ──► n-best hypotheses + confidence
        └► VoiceCommandParser      normalise text, language pack synonyms, slots ("slightly", "fast", numbers)
              └► VoiceContextResolver   which command set is active? which meaning in this game? (e.g. "back" = menu back vs move backward)
                    └► validation       confidence threshold, ambiguity check, duplicate/cooldown, sensitivity class
                          └► VoiceActionDispatcher ──► same action map touch uses
                                └► VoiceFeedbackManager   on-screen chip of what was heard; optional spoken confirmation
```

Supporting pieces: `VoiceInputManager` (mic state, permission, listening indicator, battery policy), `VoiceCommandRegistry` (games register `VoiceCommandSet` ScriptableObjects: action id, phrases per language, synonyms, slot schema, context tags, sensitivity class), `VoiceSettings`, `VoiceCommandHistory` (in-memory text only, never audio), `VoiceAccessibilityController` (ties into announcements and focus).

### 1.4 Safety classes
Every command has a sensitivity class:

- **Gameplay / navigation:** executes when confidence ≥ threshold and unambiguous.
- **Confirm-required:** leave room, restart, quit match — shows a confirmation the player can answer by voice or touch.
- **Never-by-voice-alone:** purchase, account deletion, permanent account changes. Voice may *open* the screen; completion goes through the platform purchase sheet or an explicit touch/assistive confirmation.

Ambiguity (two commands within a small confidence margin) → ask, don't guess. Multiplayer separates local gameplay commands from social commands (invite, kick, report), which are always confirm-required.

### 1.5 Spatial semantics are per game
"Front", "back", "behind", "beneath" mean different things in a side-scroller, a top-down game and a board game. The framework supplies the vocabulary and slot parsing; each game's `VoiceCommandSet` maps phrases to its own actions. No global "back = move down" assumption.

### 1.6 Metrics (Phase 9)
Recognition success/failure, ambiguity rate, voice-to-action latency, adoption — all as counts and timings. No audio, no raw transcripts leave the device by default.

## 2. Handedness

`HandednessManager` + `HandednessProfile` (per game defaults) + player overrides (persisted to the studio account, overridable per game). Modes: right, left, two-hand, custom.

- Left mode **mirrors control placement**, not the screen: joystick and buttons move; text, icons, gameplay direction and navigation order stay as they are.
- Two-hand mode assigns independent control groups to each side with a minimum target size and spacing check, so buttons never overlap or shrink below the floor (48 dp on Android / 44 pt on iOS as the minimum).
- Custom layouts: move, resize, spacing, opacity, joystick position/sensitivity; save; restore defaults; preview screen before play.
- Voice has no dependency on handedness (enforced by the module graph).

## 3. Accessibility integration

### 3.1 Settings model first
One `AccessibilitySettings` model read by every module: text scale, high contrast, colour-blind mode, reduced motion, flash limiting, captions/subtitles, mono audio, haptics, hold-vs-toggle, hold duration, game speed, simplified controls, screen-reader mode. Defaults come from the OS where it exposes them (font scale, reduce motion, bold text, screen reader running).

### 3.2 Screen readers (TalkBack / VoiceOver)
Unity 6 provides `UnityEngine.Accessibility` (an accessibility hierarchy that TalkBack and VoiceOver read on Android and iOS). The UI module will build that hierarchy from its components: each control gets a label, role, state and value, focus order follows reading order, modals trap focus and restore it on close, and important state changes are announced. For custom-rendered gameplay, a semantic overlay exposes the game's meaningful objects and status, or the game offers an equivalent non-visual path. Exact API usage will be checked against the pinned Unity version in Phase 3.

### 3.3 Visual, hearing, motor, cognitive
- Colour is never the only signal: palettes ship with shape/pattern pairs; colour-blind modes are palette swaps checked by simulation.
- Every gameplay-relevant sound has a visual cue and an optional caption (Audio module owns the caption event bus).
- No critical action depends only on rapid tapping or precise gestures: repeat helpers, toggle instead of hold, adjustable timings.
- Reduced motion and flash limits are enforced in the Animation module, not left to each game.
- Pause anywhere; no timers in menus; confirm or undo for destructive actions.

### 3.4 Dashboard (web)
Target WCAG 2.2 AA. Automated: axe-core in CI and Playwright keyboard tests. Manual: screen reader pass (VoiceOver + NVDA), 400% zoom reflow, target size, focus visibility, chart data-table alternatives. A passing scan is recorded as "automated checks pass", never as "compliant".

### 3.5 Per-game accessibility review
A checklist every game passes before release (drafted in Phase 3, finalised in Phase 9): TalkBack and VoiceOver walkthrough of every screen, every gameplay action reachable by touch-alternative and by voice, left/right/two-hand layouts, text at max scale, high contrast, colour-blind simulation, reduced motion, captions, no colour-only or sound-only information.
