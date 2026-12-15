# Animation

| Type | What it does |
|---|---|
| `MotionPolicy` | Under reduced motion: fades are halved, movement jumps to its end, decorative motion (shake, parallax, bounce) is skipped. |
| `Tween`, `Ease` | Manually stepped tweens (testable, pause-friendly). |
| `MotionRunner` | Unscaled-time runner applying the player's motion preference automatically: `Fade`, `Move`, `Run`, and `Flash` — which asks the accessibility `FlashGuard` first and returns false when refused (show a static highlight instead). |
