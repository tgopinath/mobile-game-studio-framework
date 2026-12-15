# Accessibility

The accessibility state every other module reads.

| Type | What it does |
|---|---|
| `AccessibilityService` (`IAccessibilityService`) | Player preferences merged with OS settings: font scale, bold text, closed captions, screen reader. Persisted as `accessibility.settings`; games can supply their own defaults; `ResetToDefaults()` returns to them. |
| `AccessibilityPreferences` | Text scale (or follow device), UI scale, high contrast, colour-vision mode, reduced motion, remove flashing, reduced clutter, captions (follow device/on/off), subtitles, caption size, haptics, tap-instead-of-hold, hold duration, game speed, simplified controls, confirm destructive actions, hints. |
| `ISystemAccessibility` / `UnitySystemAccessibility` / `FakeSystemAccessibility` | OS adapter on Unity 6's `UnityEngine.Accessibility` (`AccessibilitySettings`, `AssistiveSupport`); fake for tests. |
| `Announce()` | Sends text to TalkBack/VoiceOver when running, and always raises `Announced` so a visual toast can show the same text. |
| `ICaptionBus` / `CaptionEvent` / `CueImportance` | Captions for sounds and subtitles for speech (moved here from Audio in 0.3.0). |
| `FlashGuard` | WCAG 2.3.1: at most three flashes in any second; none at all with "remove flashing". |
| `ColorVision` | Protanopia/deuteranopia/tritanopia/monochrome simulation and Lab distance, for palette checks in tests and the editor. |
| `AccessibilityContext.Service` | Where UI components find the service; set once by the bootstrap. |

Unity has no OS "reduce motion" API, so reduced motion is an in-game setting.
