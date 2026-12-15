# Platform

Unity-facing services every game needs before anything else.

| Type | What it does |
|---|---|
| `StudioBootstrap` | Abstract composition root. Subclass it, override `RegisterServices`, put it in the first scene. Checks framework compatibility, survives scene loads, starts services in dependency order, shuts them down on quit/destroy. Registers itself as `IAppLifecycle`. |
| `IAppLifecycle` | `Paused` / `Resumed` / `FocusChanged` / `Quitting`. **Save on `Paused`**: mobile OSes kill background apps without a quit event. |
| `IPermissionService` / `UnityPermissionService` | `NotDetermined`, `Granted`, `Denied`, `Blocked`, `Unsupported`. Never assumes a grant. `OpenAppSettings()` for the blocked case. In the Editor, `EditorSimulatedStatus` lets you test denial flows. |
| `IFileStore` / `PersistentFileStore` / `InMemoryFileStore` | Sandboxed files under `persistentDataPath`, atomic writes with optional backup, path-traversal protection. |
| `SafeAreaFitter`, `SafeAreaMath` | Keeps UI clear of notches and the home bar. |
| `IHaptics` / `BasicHaptics` | On/off haptics. Only a single fixed buzz for now; rich patterns need a native provider package. |
| `UnityLogSink` | Routes `StudioLog` to the Unity console (attached by the bootstrap). |

Known limits:
- iOS microphone status before the first request can't be told apart from "denied" with Unity's API; the service records whether it has asked.
- iOS branches have not been compiled yet (iOS Build Support is not installed on the dev machine). Android player scripts compile.
