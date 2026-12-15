# Editor

`Studio ▸ Validate` menu:

- **Input Profiles** — runs `InputProfileValidator` on every `InputProfile` asset.
- **Sound Cues** — every `SoundCue` has a clip; critical cues have captions.
- **Touch Targets In Open Scenes** — interactive controls smaller than the theme minimum (uses the Game view size).

The same checks are public static methods returning an error count (`ValidationMenu.ValidateInputProfiles()` etc.) for game CI via `-executeMethod`.

Planned later: voice command editor (Phase 3), custom inspectors.
