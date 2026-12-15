# Architecture

Status: Phase 3 complete (voice and accessibility foundation). Last updated 2026-12-15.

## 1. Goal and shape

One shared, versioned foundation; up to 100 independent games built on it. Each game is its own Unity project, its own repository, its own bundle ID, its own store listing, art, mechanics and sound. The framework provides **systems**, not a look.

```
                ┌──────────────────────────────────────────────────────────┐
                │ game-<name> repos (×N)  — own Unity project, art, rules  │
                │   Packages/manifest.json pins framework vX.Y.Z by tag    │
                └───────────────┬───────────────────────────┬──────────────┘
                                │ UPM (git URL + tag)       │ UPM / LFS
        ┌───────────────────────▼──────────┐   ┌────────────▼───────────────┐
        │ game-studio-framework (this repo)│   │ game-studio-assets         │
        │  Unity/StudioFramework  (package)│   │  licensed raw art + audio  │
        │  provider packages (later)       │   │  asset registry            │
        │  Backend/  (services, later)     │   └────────────────────────────┘
        └───────────────────────┬──────────┘
                                │ HTTPS, client tokens only
        ┌───────────────────────▼──────────┐   ┌────────────────────────────┐
        │ Backend (game API)               │◄──│ game-studio-dashboard      │
        │  authoritative economy, IAP      │   │  Next.js, admin API only,  │
        │  validation, rooms, leaderboards │   │  WCAG 2.2 AA               │
        └──────────────────────────────────┘   └────────────────────────────┘
```

## 2. Repositories

| Repo | Holds | Status |
|---|---|---|
| `game-studio-framework` | Unity runtime package, templates, demo/test project, backend service code, automation, docs | created (this repo) |
| `game-studio-assets` | Licensed raw art/audio/fonts + asset registry. Git LFS heavy. | not created (Phase 4) |
| `game-studio-dashboard` | Next.js admin and analytics dashboard | not created (Phase 8); `Dashboard/` here holds its specs until then |
| `game-<name>` | One game | not created; no games until the foundation is ready |

The `Dashboard/` and `Backend/` folders exist here so the plan is visible in one place. When Phase 8 starts, the dashboard moves to its own repo so its release cycle (web deploys) is independent of the Unity package.

## 3. The Unity package

- Name: `com.baniantreee.studio.framework` (reverse-domain of a domain the studio owns; rename before 1.0 if that changes).
- Location: `Unity/StudioFramework/`.
- Minimum Unity: `6000.0`. Developed and tested on `6000.6.12f1`.
- Games consume it by git URL with a pinned tag:

```json
"com.baniantreee.studio.framework": "https://github.com/tgopinath/mobile-game-studio-framework.git?path=/Unity/StudioFramework#v0.3.0"
```

### 3.1 Package boundaries

One package, 23 runtime assemblies. Each `Runtime/<Module>` folder is its own `.asmdef`, so the compiler, not discipline, enforces who may depend on whom. The allowed edges live in `Configuration/module-graph.json`; `Automation/validate.mjs` fails CI if an `.asmdef` strays or the graph gains a cycle.

```
Core ─┬─ Platform ── SaveSystem ── PlayerProfile ─┬─ Economy ─┬─ Inventory
      │                                           │           ├─ Rewards ── Ads
      │                                           │           └─ Purchases ── Subscriptions
      │                                           ├─ Multiplayer ─┐
      │                                           └─ Friends ─────┴─ Invitations
      ├─ Input ─┬─ Handedness ─┐
      │         ├─ InputDevices│ (+ Unity Input System)
      │         ├─ Gameplay    │
      ├─ Accessibility ─┬──────┴─ UI
      │                 ├─ VoiceControl (also Input)
      │                 ├─ Audio
      │                 └─ Animation
      └─ Analytics
```

Rules:

1. **Core has no dependencies and no UnityEngine reference.** It is pure C#, so it is unit-testable in milliseconds and could be shared with a .NET backend.
2. **Voice control never depends on Handedness** (and vice versa). Voice is a parallel input path into the same action map, so it works in every hand mode.
3. **Accessibility is low in the graph** so UI, Audio, Animation and Voice can all honour its settings. It does not depend on UI.
4. **No vendor SDK in a runtime module.** First-party Unity packages are allowed only where `module-graph.json` lists them (D-010). Firebase, AdMob, Unity IAP, Vosk, platform speech plugins etc. live in separate *provider packages* (`com.baniantreee.studio.provider.<name>`) that implement framework interfaces. A game installs only the providers it uses. Swapping vendors touches the provider and the bootstrap, not gameplay.
5. **Money and scores are server-side.** Economy, Purchases, Subscriptions, Rewards and leaderboard submission expose *requests*; the backend decides outcomes.

Why one package with many assemblies instead of 22 packages: one version number to pin, one changelog, one compatibility promise, while the asmdef graph still gives compile-time boundaries. If a module later needs an independent release cadence (e.g. a large optional voice model), it can split out into its own package without changing namespaces.

### 3.2 Composition and lifecycle

Each game has one bootstrap that builds a `ServiceRegistry`, registers framework services and provider implementations against their interfaces with declared dependencies, and calls `StartAsync`. Services initialise in dependency order; if any fails, the ones already started are shut down in reverse and the game gets a `Result` with a stable error code to show a recoverable error screen. No reflection-based DI container: explicit wiring is easier to debug on device and strips cleanly with IL2CPP.

### 3.3 Configuration

Per-game configuration is ScriptableObject assets (`InputProfile`, `HandednessProfile`, `VoiceCommandSet`, `GameVisualProfile`, `AccessibilityDefaults`). Framework code defines the types; each game owns the assets. Remote configuration (Phase 8) can override a safe subset at runtime.

## 4. Input architecture (built in Phase 2; voice joins in Phase 3)

Everything a player can do is an **action** declared in the game's `InputProfile`. Touch, on-screen joystick/buttons, swipes, keyboard, gamepad and voice are all **sources** that produce the same actions. Gameplay code listens to actions only, so it never knows or cares which source fired.

```
Touch ─┐
Stick ─┤
Keys  ─┼─► Input sources ─► Action map (InputProfile + player overrides) ─► Gameplay / UI
Pad   ─┤                         ▲ conflict resolution, dead zones,
Voice ─┘ (VoiceActionDispatcher) │ sensitivity, toggle-vs-hold, repeat helpers
```

Built on Unity's Input System package for device handling; the framework layer adds the action registry, per-player persistence, handedness layouts and voice injection.

## 5. Backend direction

Decided now: interfaces in the client, server authority for anything of value, separate admin API, one dedicated cloud project per environment (dev / staging / prod), never a project shared with unrelated apps.

Deferred to the start of Phase 5 (with an entry in DECISIONS.md): the concrete provider. Current lean: Firebase (Auth, Firestore, Cloud Functions for validation) for accounts/profile/economy, plus a real-time session service (Unity Lobby/Relay or Photon) for live multiplayer, behind the `Multiplayer` adapter. PlayFab remains the alternative if we want economy/catalog/leaderboards as managed features rather than code.

## 6. Testing layers

| Layer | Tool | Runs where |
|---|---|---|
| Repo rules (boundaries, versions, secrets) | `Automation/validate.mjs` | every push, no Unity needed |
| Pure logic | NUnit EditMode tests | locally + CI with Unity licence secrets |
| Engine integration | PlayMode tests in DemoProject | from Phase 2 |
| Device | Android/iOS dev builds, TalkBack/VoiceOver manual passes | from Phase 3; checklist in Phase 9 |
