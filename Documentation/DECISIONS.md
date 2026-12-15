# Architecture decisions

Short records of decisions that are expensive to reverse. Add new ones at the end; don't rewrite old ones, supersede them.

## D-001 One repo per game; framework consumed as a pinned UPM package
- **Decision:** No shared mutable Unity project. Each game is its own project and repo and pins a framework tag.
- **Why:** Independent publishing, independent build failures, a framework update never silently changes a shipped game.
- **Cost:** Updating 100 games is 100 small PRs. Mitigated later with automation that bumps the pin and runs each game's tests.

## D-002 One package, many assemblies, boundaries enforced by asmdef + CI
- **Decision:** `com.baniantreee.studio.framework` with one assembly per module; allowed references declared in `Configuration/module-graph.json`.
- **Why:** One version to reason about; compile-time boundaries without 22 changelogs.
- **Revisit when:** a module needs its own release cadence or is large and optional.

## D-003 Core is engine-free
- **Decision:** `Studio.Framework.Core` sets `noEngineReferences: true`; CI also rejects `using UnityEngine` in Core.
- **Why:** Fast tests, portable to backend .NET, forces Unity specifics into Platform.

## D-004 Vendor SDKs only in provider packages
- **Decision:** Runtime modules may not reference non-framework assemblies (CI-enforced). Providers implement framework interfaces.
- **Why:** Provider independence required by the brief; lets a game ship without SDKs it does not use (smaller binary, fewer privacy disclosures).

## D-005 Explicit service registry, no reflection DI
- **Decision:** `ServiceRegistry` with declared dependencies, ordered start, rollback on failure.
- **Why:** Predictable on IL2CPP/stripping, debuggable on device, no third-party dependency.

## D-006 Server authority for value
- **Decision:** Currency, purchases, subscriptions, rewards, competitive results and leaderboard scores are decided server-side; client APIs are requests.
- **Why:** Brief requirement and the only defensible anti-cheat baseline.

## D-007 Voice is an input source, push-to-talk by default
- **Decision:** Voice produces the same actions as touch, through the same action map; push-to-talk is the default; continuous listening is opt-in with explicit consent. Sensitive actions (purchase, deletion, account change) can be *opened* by voice but never *completed* by voice alone.
- **Why:** Voice can never be mandatory; must work in every hand mode; avoids battery drain and accidental purchases.

## D-008 Proprietary licence for studio code
- **Decision:** `LICENSE` is all-rights-reserved. Change it deliberately if the framework is ever open-sourced.

## D-009 Git LFS only for heavy source formats
- **Decision:** LFS for PSD, Blender, FBX, WAV, video etc. Small PNG/ogg stay in Git. Bulk art lives in `game-studio-assets`.
- **Why:** LFS bandwidth quotas and the need for LFS on every machine and CI runner that pulls the package by git URL.

## D-010 First-party Unity packages allowed per module, declared in the graph
- **Decision:** A runtime module may reference a Unity package assembly only if it is listed in that module's `external` set in `module-graph.json` and the package is a `com.unity.*` dependency in `package.json`. CI enforces both. Third-party SDKs stay in provider packages (D-004 unchanged).
- **Applied:** `InputDevices` → Input System; `UI` → UGUI; Android JNI module for Android permissions.
- **Why:** Input System and UGUI are core engine features, not vendor lock-in; wrapping them in providers would add indirection without benefit. Keeping the router (`Input`) free of Input System code keeps it deterministic and testable.

## D-011 UGUI for runtime UI (not UI Toolkit), for now
- **Decision:** Runtime screens and on-screen controls use UGUI.
- **Why:** Mature multi-touch pointer events per finger, world/screen-space canvases, safe areas, wide sample/asset support. Screen-reader support in Unity 6 comes from the separate `UnityEngine.Accessibility` hierarchy, which works with either UI system, so accessibility did not decide it.
- **Revisit when:** UI Toolkit's runtime accessibility and multi-touch story clearly overtakes UGUI; the `UIScreen`/`ScreenNavigator` model is UI-tech-neutral, so a swap is contained.

## D-012 Player preferences through Core's ISettingsStore
- **Decision:** `ISettingsStore` lives in Core; SaveSystem implements it on files. Input, Audio and later Accessibility/Handedness persist through it.
- **Why:** Modules can persist settings without depending on SaveSystem (which would break the boundary graph), and Phase 5 can wrap the store to sync preferences to the studio account across games.

## D-013 Animation moves to Phase 3
- **Decision:** The Animation module starts with Accessibility, which owns reduced-motion and flash settings.

## D-014 Captions belong to Accessibility
- **Decision:** The caption bus moved from Audio to Accessibility (0.3.0, breaking).
- **Why:** Captions are raised by audio, dialogue and gameplay alike, and presented by UI; UI may not depend on Audio, and caption display depends on accessibility preferences.

## D-015 Voice decisions: compare match quality, ask rather than guess
- **Decision:** Ranking uses recogniser confidence × phrase match; ambiguity uses the phrase-match difference (0.08) so the margin doesn't shrink when the recogniser is less sure; weak matches are rejected. Sensitive commands are classed in data (`VoiceSafety`), not code.
- **Why:** A wrong action is worse than "did you mean…?". Found in testing: with confidence-weighted margins "increase" vs "decrease" passed by only 0.086.

## D-016 Platform speech first, Android before iOS
- **Decision:** Android `SpeechRecognizer` (on-device on Android 12+) ships now as an Android library plugin inside the package; iOS `SFSpeechRecognizer` follows once iOS Build Support is installed so it can be compiled and tested. Vosk stays the offline fallback to evaluate.
- **Why:** No native code is shipped that hasn't at least been compiled. The Android plugin was verified by building an APK and inspecting its dex and manifest.

## D-017 Minimum Unity 6000.3
- **Decision:** The package requires Unity 6000.3+.
- **Why:** The screen-reader activate event is `invoked` from 6.3; supporting older names would mean conditional compilation for a version range we don't test.
