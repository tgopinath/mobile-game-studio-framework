# Input

Every way of playing feeds one action router. Gameplay reads **actions**, never devices.

```
<Keyboard>/space ─┐
<OnScreen>/jump  ─┼─► InputRouter ──► "jump" Started / Performed / Canceled
<Gesture>/tap    ─┤     holders → hold time / toggle → dead zone & sensitivity
voice "jump"     ─┘     → conflict groups → context gate
```

| Type | What it does |
|---|---|
| `InputProfile` (ScriptableObject) | A game's actions, default bindings, contexts, conflict groups, default tuning. |
| `InputProfileValidator` | Design-time checks. **Error if an action has no touch binding**, plus id, composite, hold and conflict-group checks. |
| `InputRouter` (`IInputService`) | Runtime state and events. Deterministic: time only advances through `Tick`. |
| `InputSettings` | Player preferences: sensitivity, dead zone, movement speed, hold-duration scale, toggle and auto-repeat choices, binding overrides. Saved through `ISettingsStore` under `input.<profileId>`. |
| `AxisProcessing`, `SwipeClassifier`, `BindingPath` | Pure helpers. |

Binding syntax: Unity Input System control paths (`<Gamepad>/leftStick`), `<OnScreen>/name`, `<Gesture>/tap|swipe-left|swipe-right|swipe-up|swipe-down`, `<Voice>/name`, and keyboard composites `composite:<Keyboard>/w,<Keyboard>/s,<Keyboard>/a,<Keyboard>/d` (2D: up, down, left, right) or `composite:<Keyboard>/a,<Keyboard>/d` (1D).

Motor-accessibility features: toggle instead of hold (`allowToggle`), adjustable hold duration, auto-repeat instead of repeated tapping (`allowAutoRepeat`), several simultaneous holders per action, and remapping that refuses to remove the last touch control.

Conflict policies: `LastWins` (newest wins, older resumes on release), `FirstWins`, `Neutral` (both cancel).

Gestures are instantaneous pulses (Started then Canceled in one call): subscribe to events for them rather than polling `IsActive`.
