# Licensing and platform-policy risks

Ranked by how likely they are to block a release. Each has an owner action and the phase where it bites.

## High

### R1. Repetitive-app / spam rejection (Apple 4.3, Google Play spam policy)
100 games from one framework and six templates is exactly the pattern both stores look for. Apple rejects "many apps that are substantially similar"; Google Play's spam policy covers repetitive content and many near-identical apps from one developer, and can escalate to account action.
- **Mitigation:** each game needs its own core mechanic, art direction, UI identity, sound and progression (brief §9). Add a "distinctness review" to the release checklist: a reviewer who did not build the game compares screenshots, first-minute gameplay and store copy with every earlier title. Release slowly; do not batch-submit similar games.
- **Phase:** every release.

### R2. Third-party asset licences
Free asset sites mix CC0, CC-BY (attribution), CC-BY-NC (no commercial use) and custom licences, sometimes within one pack. Unity Asset Store assets cannot be redistributed outside a Unity project.
- **Mitigation:** asset registry with per-asset licence (LICENSES/README.md); no NC/ND; attribution screen generated from the registry; Asset Store packs only in private repos and never as raw shared files.
- **Phase:** 4.

### R3. Ads, consent and children
Rewarded/interstitial ads require GDPR consent (UMP), iOS App Tracking Transparency, and Data Safety / privacy-label disclosures. If any game is directed at children, Google Play Families policy and COPPA restrict ad networks and data collection, and Apple's Kids category forbids third-party ads and analytics in most cases.
- **Mitigation:** decide target age per game at concept stage; the Ads module must support "non-personalised only" and "no ads" modes; privacy disclosures generated per game from the providers it actually includes.
- **Phase:** 7.

### R4. Purchases and subscriptions
Digital goods must use App Store / Play billing. Subscriptions must give ongoing value (Apple 3.1.2) and show price, period and terms before purchase. Randomised paid items need published odds on both stores. Client-only entitlement checks will be exploited.
- **Mitigation:** server-side receipt validation and store server notifications (App Store Server Notifications v2, Play RTDN); restore-purchases button; no basic functionality behind a subscription (brief §13).
- **Phase:** 7.

## Medium

### R5. Voice data and microphone privacy
iOS needs `NSMicrophoneUsageDescription` and `NSSpeechRecognitionUsageDescription`. Apple speech recognition may send audio to Apple unless on-device recognition is required; Android may use Google services. Both must be disclosed in privacy labels / Data Safety. Continuous listening drains battery and alarms users.
- **Mitigation:** prefer on-device recognition (Android 12+ on-device recogniser implemented; `SendsAudioOffDevice` tells the settings screen when the fallback recogniser may send audio); push-to-talk default; explicit consent for continuous mode; never store audio; store only command text + confidence, aggregated, for metrics; disclose per provider.
- **Phase:** 3.

### R6. Accessibility claims
Automated scans do not prove WCAG conformance, and native games are not "WCAG compliant" in a formal sense. Over-claiming in store copy is a reputational and legal risk.
- **Mitigation:** claim specific features ("full voice control", "left-hand layout"), not compliance, for games. Dashboard: WCAG 2.2 AA target with automated checks plus documented manual review.
- **Phase:** 3, 8.

### R7. Vendor lock-in and pricing changes
Unity plan terms, backend pricing and ad mediation terms change.
- **Mitigation:** provider packages behind interfaces (D-004); keep data exportable; annual terms review.

### R8. Git LFS and private-package access
A private framework repo pulled by git URL needs credentials on every dev machine and CI runner; LFS has bandwidth quotas.
- **Mitigation:** keep LFS out of the framework package path (D-009); use a deploy key or fine-grained token as a CI secret for game repos.

## Low (track)

- **Store account identity:** seller name is public; organisation accounts need D-U-N-S.
- **Export compliance:** HTTPS-only apps usually qualify for the encryption exemption; answer the App Store export question correctly.
- **Trademark:** check each game name against store search and trademark databases before art and marketing work starts.
