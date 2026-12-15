# Contributing

## Ground rules
- Work on a branch; open a PR into `main`. CI must be green before merge.
- One module per PR where possible. A PR that changes `Configuration/module-graph.json` needs an entry in `Documentation/DECISIONS.md`.
- Runtime modules reference only what `module-graph.json` allows. Vendor SDKs (Firebase, AdMob, Unity IAP, speech engines) go in separate provider packages, never in the core runtime assemblies.
- `Studio.Framework.Core` stays engine-free (`noEngineReferences: true`).
- Every public type has XML docs; every module has a README and tests before it is called done.
- Never commit secrets, signing keys, `google-services.json`, `GoogleService-Info.plist`, `.env` or licence files. `node Automation/validate.mjs` blocks the common ones; it is not a substitute for care.

## Before you push
```bash
node Automation/validate.mjs
```
Then run the Unity EditMode tests (see `Unity/DemoProject/README.md`).

## Versioning and releases
SemVer. While the framework is `0.x`, a minor bump may break; after `1.0.0`, only a major bump may.
To release: update `package.json` version, `FrameworkInfo.VersionString` and `CHANGELOG.md` together, merge, then tag `vX.Y.Z` on `main`. The release workflow checks the tag matches the package.

## Commit messages
Imperative mood, scoped: `core: add service start-up rollback`.
