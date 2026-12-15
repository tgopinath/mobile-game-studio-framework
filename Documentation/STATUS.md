# Status

Updated 2026-12-15. Framework version 0.3.0.

## Phase 1 — Repository and architecture: done

| Item | State |
|---|---|
| Local Git repo, `main` branch, Git LFS configured | done |
| Folder structure from the brief | done (placeholders say "not started" and their phase) |
| Package boundaries: 22 runtime assemblies, allowed references in `Configuration/module-graph.json` | done, CI-enforced |
| Core module: `ServiceRegistry`, `SemanticVersion`, `FrameworkInfo`, `Result`, `StudioLog` | done, 25 EditMode tests passing in Unity 6000.6.12f1 |
| DemoProject consuming the package from disk | done |
| `Automation/validate.mjs` (boundaries, versions, JSON, secrets) | done, passing |
| GitHub Actions: validate, Unity tests (skips until licence secrets exist), tag release | written; Unity job not yet run in CI |
| Docs: architecture, decisions, dependencies, risks, voice and accessibility strategy | done |

## Phase 2 — Core framework: done

| Module | Delivered | Verified by |
|---|---|---|
| Platform | Bootstrap, lifecycle, permissions, file store, safe area, haptics, log sink | EditMode + PlayMode tests; Android player compile |
| Input | Profile, router, toggles, holds, auto-repeat, dead zone, sensitivity, conflicts, contexts, remapping, settings, validator, swipes | 30+ EditMode tests |
| InputDevices | Input System bridge, gesture source | Compiles (editor + Android); **no automated device tests yet** |
| SaveSystem | Checksummed, migrating, backup-recovering saves; settings store | EditMode tests incl. real disk |
| Audio | Channels, mute, mono, persistence, cues, captions | EditMode tests (mono switch not auto-tested) |
| UI | Screen stack, back, focus, theme, contrast/target checks, on-screen button and joystick | EditMode + PlayMode tests |
| Editor | Studio ▸ Validate menu | Compiles; not auto-tested |

Test totals: 80 EditMode + 3 PlayMode passing in Unity 6000.6.12f1.

### Phase 2 gaps carried forward
- iOS code paths are uncompiled until iOS Build Support is installed.
- Input System device bridge and gesture source need device-level tests (Input System test fixture) — Phase 9.
- Haptics are a single buzz; rich patterns need a native provider.
- Not run on a physical phone yet.

## Phase 3 — Voice and accessibility foundation: done (Android-first)

| Module | Delivered | Verified by |
|---|---|---|
| Accessibility | Preferences + OS settings, announcements, captions, flash guard, colour-vision checks | EditMode tests |
| Handedness | Layout profiles, mirroring, validation, persisted modes and custom layouts | EditMode tests |
| VoiceControl | Commands, language pack, parser, engine with safety rules, dispatcher, service, library, text provider | 30+ EditMode tests incl. end-to-end voice → input router |
| VoiceControl (Android) | `SpeechRecognizer` provider + Android library plugin | APK builds; dex contains the bridge; manifest has RECORD_AUDIO and speech `<queries>`. **Not run on a phone yet** |
| UI | Screen-reader bridge, themes, text scaling, captions, layout applier/editor, voice UI, settings screen + voice commands | EditMode + PlayMode tests |
| Animation | Reduced-motion policy, tweens, flash-guarded flashes | EditMode tests |

Test totals: 133 EditMode + 6 PlayMode passing in Unity 6000.6.12f1; Android player scripts compile; development APK builds.

### Phase 3 gaps carried forward
- **iOS speech provider not written** (needs iOS Build Support to compile and test).
- Voice recognition and TalkBack behaviour not yet tried on a physical device; accent and background-noise testing needs real devices and people (Phase 9 checklist).
- Only an English language pack; other languages need native-speaker phrase lists.
- High-contrast and colour-vision theme variants are supported but each game must author them.
- Screen-reader support covers UGUI screens; gameplay objects need per-game semantic overlays.

## Not done (by design)

- Phase 4+ modules (Gameplay, PlayerProfile, Economy, Multiplayer and later) are boundaries only: an asmdef and a README, no code.
- No game templates, no backend code, no dashboard, no provider packages.
- No games.

## Open decisions for the owner

1. Package ID `com.baniantreee.studio.framework`: keep, or use another studio domain?
2. Studio code licence: currently proprietary all-rights-reserved.
3. Unity version to standardise on (6000.6.12f1 is what is installed; confirm it is the LTS stream you want).
4. Add Unity licence secrets to GitHub so CI runs the tests.

## Next: Phase 4 — Reusable assets and templates

1. `game-studio-assets` repository with the asset registry (source, author, licence, commercial use, attribution, modification, date, games using it) and a validator that blocks NC/ND or unknown licences.
2. `GameVisualProfile` (theme, palettes, typography, animation/sound/VFX profiles) so each game has its own identity on shared components.
3. `Gameplay` module: game state machine, pause, game speed (wired to accessibility), difficulty hooks.
4. Six templates (one-touch, puzzle grid, physics, runner, multiplayer party, simulation), each wiring input, voice, handedness, accessibility, saves and audio.
5. DemoProject scene that boots the full framework with a sample game screen.
