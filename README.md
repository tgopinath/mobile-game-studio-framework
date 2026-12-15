# mobile-game-studio-framework

Shared foundation for a studio of original 2D mobile games on Android and iOS: lifecycle, input, voice control, left/right/two-hand controls, accessibility, accounts, multiplayer and monetisation contracts. Games are separate repositories that pin a released version of this framework.

**Status: Phase 3 of 10 complete.** Core, Platform, Input, SaveSystem, Audio, UI, Accessibility, Handedness, VoiceControl (Android recogniser; iOS pending) and Animation are implemented and tested. Templates, accounts, multiplayer, economy and later phases are declared boundaries with no implementation yet. See [Documentation/STATUS.md](Documentation/STATUS.md).

## Layout

| Path | What |
|---|---|
| `Unity/StudioFramework/` | The UPM package `com.baniantreee.studio.framework` (Runtime, Editor, Tests) |
| `Unity/DemoProject/` | Unity project that consumes the package and runs its tests |
| `Unity/GameTemplates/` | Six templates (Phase 4) |
| `Backend/` | Server services (Phases 5–9) |
| `Dashboard/` | Admin dashboard specs; moves to its own repo in Phase 8 |
| `Configuration/module-graph.json` | Allowed dependencies between runtime modules |
| `Automation/` | `validate.mjs` (CI checks), `scaffold-modules.mjs` |
| `Documentation/` | Architecture, decisions, dependencies, risks, voice and accessibility strategy |
| `LICENSES/` | Third-party licence policy and register |

## Use in a game

```json
"com.baniantreee.studio.framework": "https://github.com/tgopinath/mobile-game-studio-framework.git?path=/Unity/StudioFramework#v0.3.0"
```

## Develop

```bash
node Automation/validate.mjs
```

```bash
"/Applications/Unity/Hub/Editor/6000.6.12f1/Unity.app/Contents/MacOS/Unity" -batchmode -nographics -projectPath Unity/DemoProject -runTests -testPlatform EditMode -testResults /tmp/editmode.xml -logFile -
```

Read [CONTRIBUTING.md](CONTRIBUTING.md) before changing module boundaries.

## Licence

Proprietary. See [LICENSE](LICENSE) and [LICENSES/](LICENSES/).
