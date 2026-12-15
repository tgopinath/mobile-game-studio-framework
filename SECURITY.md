# Security

- Report suspected vulnerabilities privately to the repository owner, not in public issues.
- Secrets live in GitHub Actions secrets or the backend's secret manager, never in the repo.
- The game client is untrusted: currency balances, purchases, entitlements, match results and leaderboard scores are decided by the backend. The client only displays them.
- Admin APIs are a separate deployment with separate credentials and are never callable with a game-client token.
