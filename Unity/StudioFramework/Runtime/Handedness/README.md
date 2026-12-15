# Handedness

Right-hand, left-hand, two-hand and custom control layouts.

| Type | What it does |
|---|---|
| `HandednessProfile` (ScriptableObject) | A game's default layouts. Left-hand mirrors the right-hand layout unless an explicit left layout is set; `doNotMirror` keeps e.g. a pause button in its corner. Mirroring moves controls only — never the screen or gameplay direction. |
| `ControlLayout` / `ControlPlacement` | Per control: centre anchor in the safe area, size in dp, opacity, visibility. |
| `LayoutValidator` | Too small (default 48 dp), overlapping (with spacing), off-screen, missing required controls, duplicates. |
| `HandednessService` (`IHandednessService`) | Current mode and layout. Custom layouts are validated before saving (an unusable layout can't be saved). Mode is stored studio-wide (`handedness.mode`) to follow the player across games once accounts sync (Phase 5); custom layouts per game. With an `InputProfile`, every `<OnScreen>` control it binds is required. |

The UI module's `HandednessLayoutApplier` and `LayoutEditor` put this on screen. Voice control does not depend on this module.
