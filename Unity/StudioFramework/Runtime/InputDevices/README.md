# InputDevices

Bridges Unity's Input System (`com.unity.inputsystem`) into the `Input` router. Kept separate so the router stays free of device code and fully unit-testable.

| Type | What it does |
|---|---|
| `InputSystemBridge` | Creates one Input System action per device binding in use (keyboard, mouse, gamepad, raw touchscreen controls, composites), forwards values per device, rebuilds after remapping, and calls `router.Tick` every frame. Add one to the bootstrap object and call `Attach(router)`. |
| `TouchGestureSource` | Free-touch taps and swipes → `<Gesture>/...` pulses. Thresholds in dp. Set `IsBlocked` so touches on UI aren't treated as gestures. Mouse simulates touch in the Editor. |

Not yet covered by automated tests (needs device-level PlayMode tests with the Input System test fixture, planned for Phase 9).
