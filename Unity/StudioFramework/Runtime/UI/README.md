# UI

Runtime UI on UGUI (`com.unity.ugui`). See DECISIONS D-011 for why UGUI over UI Toolkit.

| Type | What it does |
|---|---|
| `ScreenNavigator` + `UIScreen` | Screen stack with modals. Covered screens can't receive input or focus (CanvasGroup). One back action (`ui.back`) covers Android back, Escape, gamepad, on-screen back and later voice. Back at the root raises `BackAtRoot` — the game asks before quitting. |
| Focus | First control focused on open, last focused control restored on return, modal focus trapping. |
| `UITheme`, `ThemeContext`, `ThemedGraphic` | Colour roles, not raw colours, so Phase 3 high-contrast is a theme swap. The default theme is tested against WCAG contrast (4.5:1 text, 3:1 UI). |
| `ContrastMath`, `TouchTargets` | Contrast ratio; minimum touch-target check in dp (48 by default). |
| `OnScreenControlsRoot`, `OnScreenButton`, `OnScreenJoystick` | Multi-touch on-screen controls submitting `<OnScreen>/name`. Release on disable so nothing gets stuck. Joystick output is raw; the router applies the player's dead zone and sensitivity. |

## Phase 3 additions

| Type | What it does |
|---|---|
| `AccessibleElement` | Label, hint, role, value, reading order for a UGUI element; auto-added to selectables. Image-only buttons must set a label. |
| `ScreenReaderBridge` | Builds Unity's `AccessibilityHierarchy` from the top screen only (covered screens are hidden), in reading order; activate, increment and decrement work; announces screen changes. Frames are converted to the top-left origin the screen reader expects. |
| `ThemeSwitcher`, `ThemeSelection` | High-contrast and colour-vision theme variants follow accessibility preferences. |
| `TextScaler` | Text size from the player setting or the device font scale; bold text from the OS. |
| `CaptionPresenter` | Shows captions; critical cues always, others per setting, speech per subtitles; direction as arrows. |
| `HandednessLayoutApplier`, `LayoutEditor` | Place on-screen controls from the handedness layout; edit by drag **or** nudge/resize/opacity steps; controls inert while editing; save validates first. |
| `VoiceUiCommands`, `VoiceIndicator` | Voice UI commands → navigator, focus, scroll, or game handlers; mic button with hold-to-talk or tap-to-toggle, listening state and "what was heard" as text. |
| `StandardSettings`, `SettingsPage`, `SettingsScreenView`, `SettingsVoiceCommands` | The shared accessibility and voice settings screen: model, procedural UGUI view (56-unit rows, text states, steppers instead of drag-only sliders), and generated voice commands so every setting works by voice. |

