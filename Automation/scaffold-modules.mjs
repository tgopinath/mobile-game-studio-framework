#!/usr/bin/env node
// Generates the folder skeleton from Configuration/module-graph.json:
//   - one .asmdef per runtime module (references = the module's allowed set)
//   - a README per module and per not-yet-started area, stating its phase honestly
// Idempotent: never overwrites a README that already exists. For existing .asmdef files only the
// "references" array is rewritten from the graph, so the graph stays the single source of truth.
// Usage: node Automation/scaffold-modules.mjs
import { readFileSync, writeFileSync, mkdirSync, existsSync } from "node:fs";
import { join, dirname } from "node:path";
import { fileURLToPath } from "node:url";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const graph = JSON.parse(readFileSync(join(root, "Configuration/module-graph.json"), "utf8"));
const runtime = join(root, "Unity/StudioFramework/Runtime");

let created = 0;
function writeOnce(path, text) {
  if (existsSync(path)) return;
  mkdirSync(dirname(path), { recursive: true });
  writeFileSync(path, text);
  created++;
}

let synced = 0;
for (const [name, mod] of Object.entries(graph.modules)) {
  const asm = `${graph.assemblyPrefix}.${name}`;
  const refs = [...mod.allowed.map((d) => `${graph.assemblyPrefix}.${d}`), ...(mod.external ?? [])];
  const asmPath = join(runtime, name, `${asm}.asmdef`);
  if (existsSync(asmPath)) {
    const current = JSON.parse(readFileSync(asmPath, "utf8"));
    if (JSON.stringify(current.references) !== JSON.stringify(refs)) {
      current.references = refs;
      writeFileSync(asmPath, JSON.stringify(current, null, 4) + "\n");
      synced++;
    }
  }
  writeOnce(
    asmPath,
    JSON.stringify(
      {
        name: asm,
        rootNamespace: `Studio.${name}`,
        references: refs,
        includePlatforms: [],
        excludePlatforms: [],
        allowUnsafeCode: false,
        overrideReferences: false,
        precompiledReferences: [],
        autoReferenced: true,
        defineConstraints: [],
        versionDefines: [],
        // Core stays engine-free so it is unit-testable and portable to server-side .NET.
        noEngineReferences: name === "Core",
      },
      null,
      4,
    ) + "\n",
  );
  writeOnce(
    join(runtime, name, "README.md"),
    `# ${name}\n\n${mod.summary}\n\n- Assembly: \`${asm}\`\n- May reference: ${
      mod.allowed.length ? mod.allowed.map((d) => `\`${d}\``).join(", ") : "nothing (root module)"
    }\n- Planned phase: ${mod.phase}\n- Status: ${mod.phase === 1 ? "started" : "boundary only — no implementation yet"}\n`,
  );
}

// Non-runtime areas: placeholders that say what they are and when they start.
const areas = {
  "Unity/StudioFramework/Editor": [2, "Editor tooling: voice command editor, InputProfile inspectors, validation menus."],
  "Unity/GameTemplates/Hypercasual": [4, "One-touch / hypercasual template."],
  "Unity/GameTemplates/Puzzle": [4, "Puzzle-grid template."],
  "Unity/GameTemplates/Physics": [4, "Physics template."],
  "Unity/GameTemplates/Arcade": [4, "Runner / arcade template."],
  "Unity/GameTemplates/Multiplayer": [4, "Multiplayer party template (networking lands in phase 6)."],
  "Unity/GameTemplates/Simulation": [4, "Simulation template."],
  "Unity/SharedAssets": [4, "Framework-owned accessibility symbols and UI primitives only. Game art lives in game-studio-assets."],
  "Unity/EditorTools": [2, "Stand-alone editor utilities shipped outside the runtime package."],
  "Backend/Authentication": [5, "Sign-in, account linking, token verification."],
  "Backend/PlayerProfiles": [5, "Profile storage and validation."],
  "Backend/Economy": [7, "Authoritative currency ledger."],
  "Backend/Inventory": [5, "Authoritative item ownership."],
  "Backend/Multiplayer": [6, "Room lifecycle, matchmaking, authoritative results."],
  "Backend/Friends": [5, "Friend graph, blocking, reports."],
  "Backend/Invitations": [6, "Invite links and room codes."],
  "Backend/Leaderboards": [6, "Validated score submission."],
  "Backend/Rewards": [7, "Server-granted rewards, ad reward callbacks (SSV)."],
  "Backend/Purchases": [7, "Store receipt validation (App Store Server API, Play Developer API)."],
  "Backend/Subscriptions": [7, "Subscription state from store server notifications."],
  "Backend/Analytics": [9, "Event ingestion and aggregation."],
  "Backend/AdminAPI": [8, "Private admin API. Never reachable from game clients."],
  "Dashboard/AdminDashboard": [8, "Next.js admin shell (moves to game-studio-dashboard repo)."],
  "Dashboard/AnalyticsDashboard": [9, "Metrics views with data-table alternatives for every chart."],
  "Dashboard/GameManagement": [8, "Games, versions, remote config."],
  "Dashboard/PlayerManagement": [8, "Players, reports, moderation."],
  "Dashboard/RevenueManagement": [8, "Products, purchases, subscriptions, ads."],
  "Dashboard/AccessibilityAudit": [8, "Per-game accessibility checklist status."],
};
for (const [dir, [phase, text]] of Object.entries(areas)) {
  writeOnce(join(root, dir, "README.md"), `# ${dir.split("/").pop()}\n\n${text}\n\n- Planned phase: ${phase}\n- Status: not started\n`);
}

console.log(`scaffold: ${created} file(s) created, ${synced} asmdef reference list(s) synced`);
