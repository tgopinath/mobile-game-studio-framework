# Technical dependencies

What the studio needs, what this machine has (checked 2026-12-15), and when each becomes necessary.

## Local environment

| Tool | Found | Needed for | Gap |
|---|---|---|---|
| Unity Editor | 6000.6.12f1 (Hub), licence activates in batch mode | everything Unity | Confirm 6000.6 is the LTS stream you want to standardise on; pin it in every game |
| Unity Android Build Support | installed | Android builds | — |
| Unity iOS Build Support | **not installed** | iOS builds | Install via Unity Hub before Phase 10; also needs Xcode |
| Git | system git | — | — |
| Git LFS | 3.8.1 | assets | — |
| GitHub CLI | logged in as `tgopinath` | repo creation, releases | — |
| Node.js | 24.20 | `Automation/validate.mjs`, dashboard | — |
| .NET SDK | **not installed** | optional: compile/test Core outside Unity | Not required; Unity compiles and tests Core |

## Runtime packages (added in the phase that needs them)

| Package | Licence / terms | Phase | Notes |
|---|---|---|---|
| `com.unity.test-framework` 1.8.0 | Unity Companion | 1 | DemoProject only |
| `com.unity.inputsystem` (declared ≥1.11.2; 1.20.1 resolved on 6000.6) | Unity Companion | 2 ✅ | Used only by `InputDevices` |
| `com.unity.ugui` (declared ≥2.0.0; 2.6.0 resolved) | Unity Companion | 2 ✅ | Chosen over UI Toolkit (D-011) |
| `com.unity.modules.androidjni` | built in | 2 ✅ | Android runtime permissions |
| `com.unity.modules.accessibility` (`UnityEngine.Accessibility`) | built in | 3 ✅ | Screen-reader hierarchy, OS font scale/bold/captions; requires Unity 6000.3+ |
| Android `SpeechRecognizer` | OS API | 3 ✅ | Java Android library plugin inside the package |
| iOS `SFSpeechRecognizer` | OS API | 3 → pending | Needs iOS Build Support to compile |
| Vosk (offline speech) | Apache-2.0 | 3 (evaluate) | Grammar-restricted offline recognition; model size per language 40–50 MB |
| `com.unity.purchasing` (Unity IAP) | Unity Companion | 7 | Client side only; validation is server-side |
| Google Mobile Ads Unity plugin + UMP | Apache-2.0 + Google terms | 7 | Consent (GDPR/UMP) and iOS ATT prompts |
| Firebase Unity SDK / UGS / PlayFab | vendor terms | 5 | Choice recorded in DECISIONS.md at Phase 5 start |

## Accounts and services needed before release

- Apple Developer Program (individual or organisation — organisation needs a D-U-N-S number; decide early because seller name shows on the store).
- Google Play Console developer account (new personal accounts must run a closed test with testers before production access).
- Backend projects: one per environment, dedicated to the studio.
- GitHub Actions: macOS runners for iOS builds bill at a higher rate than Linux; budget for it or build iOS locally.
- Unity plan: check the current Unity Personal revenue/funding ceiling against studio revenue each year.
