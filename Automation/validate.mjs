#!/usr/bin/env node
// Repository checks that run without a Unity licence (locally and in CI).
//   1. Package boundaries: every runtime .asmdef references only modules allowed by
//      Configuration/module-graph.json, and the allowed graph itself is acyclic.
//   2. Every runtime module has an .asmdef and a README.
//   3. package.json version is valid SemVer and equals FrameworkInfo.VersionString.
//   4. Every asmdef/package.json/manifest parses as JSON.
//   5. No obvious secrets or signing material are tracked.
// Exit code 1 on any failure. Usage: node Automation/validate.mjs
import { readFileSync, readdirSync, statSync, existsSync } from "node:fs";
import { join, dirname, relative, basename } from "node:path";
import { fileURLToPath } from "node:url";
import { execSync } from "node:child_process";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const errors = [];
const fail = (msg) => errors.push(msg);
const rel = (p) => relative(root, p);

function walk(dir, out = []) {
  for (const name of readdirSync(dir)) {
    if ([".git", "node_modules", "Library", "Temp", "Logs", "obj", "UserSettings"].includes(name)) continue;
    const p = join(dir, name);
    if (statSync(p).isDirectory()) walk(p, out);
    else out.push(p);
  }
  return out;
}

function readJson(path) {
  try { return JSON.parse(readFileSync(path, "utf8")); }
  catch (e) { fail(`${rel(path)}: invalid JSON (${e.message})`); return null; }
}

// ---- 1 & 2: boundaries -----------------------------------------------------------
const graph = readJson(join(root, "Configuration/module-graph.json"));
const prefix = graph.assemblyPrefix + ".";
const modules = graph.modules;

const externalPackages = graph.externalPackages ?? {};
for (const [name, mod] of Object.entries(modules)) {
  for (const dep of mod.allowed) if (!modules[dep]) fail(`module-graph: ${name} allows unknown module ${dep}`);
  for (const ext of mod.external ?? []) if (!externalPackages[ext]) fail(`module-graph: ${name} external ${ext} has no entry in externalPackages`);
}
// cycle check (DFS)
const state = {};
function visit(n, stack) {
  if (state[n] === 2) return;
  if (state[n] === 1) { fail(`module-graph: cycle ${[...stack, n].join(" -> ")}`); return; }
  state[n] = 1;
  for (const d of modules[n]?.allowed ?? []) visit(d, [...stack, n]);
  state[n] = 2;
}
Object.keys(modules).forEach((n) => visit(n, []));

const runtimeDir = join(root, "Unity/StudioFramework/Runtime");
for (const name of Object.keys(modules)) {
  const dir = join(runtimeDir, name);
  if (!existsSync(join(dir, `${prefix}${name}.asmdef`))) fail(`Runtime/${name}: missing ${prefix}${name}.asmdef`);
  if (!existsSync(join(dir, "README.md"))) fail(`Runtime/${name}: missing README.md`);
}
for (const entry of readdirSync(runtimeDir)) {
  if (statSync(join(runtimeDir, entry)).isDirectory() && !modules[entry])
    fail(`Runtime/${entry}: folder is not declared in Configuration/module-graph.json`);
}

const files = walk(root);
for (const f of files.filter((f) => f.endsWith(".asmdef"))) {
  const asm = readJson(f);
  if (!asm) continue;
  if (!f.startsWith(runtimeDir)) continue; // tests/editor may reference test runners etc.
  const self = asm.name?.startsWith(prefix) ? asm.name.slice(prefix.length) : null;
  if (!self || !modules[self]) { fail(`${rel(f)}: assembly name ${asm.name} is not a declared module`); continue; }
  for (const ref of asm.references ?? []) {
    if (!ref.startsWith(prefix)) {
      if (!(modules[self].external ?? []).includes(ref))
        fail(`${rel(f)}: ${self} references external assembly ${ref} not listed in its 'external' set; vendor SDKs belong in a provider package`);
      continue;
    }
    const dep = ref.slice(prefix.length);
    if (!modules[self].allowed.includes(dep)) fail(`${rel(f)}: ${self} may not reference ${dep} (see module-graph.json)`);
  }
  if (self === "Core" && asm.noEngineReferences !== true) fail(`${rel(f)}: Core must set noEngineReferences: true`);
}

// Core must stay engine-free at source level too.
for (const f of files.filter((f) => f.startsWith(join(runtimeDir, "Core")) && f.endsWith(".cs"))) {
  if (/^\s*using\s+Unity(Engine|Editor)\b/m.test(readFileSync(f, "utf8"))) fail(`${rel(f)}: Core may not use UnityEngine/UnityEditor`);
}

// ---- 3: version ------------------------------------------------------------------
const semver = /^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?$/;
const pkg = readJson(join(root, "Unity/StudioFramework/package.json"));
if (pkg) {
  if (pkg.name !== graph.package) fail(`package.json name ${pkg.name} != module-graph package ${graph.package}`);
  if (!semver.test(pkg.version)) fail(`package.json version ${pkg.version} is not SemVer`);
  const usedPackages = new Set(Object.values(modules).flatMap((m) => (m.external ?? []).map((e) => externalPackages[e])));
  for (const pk of usedPackages) if (!pkg.dependencies?.[pk]) fail(`package.json must declare dependency ${pk} (used by a module's 'external' set)`);
  for (const pk of Object.keys(pkg.dependencies ?? {})) if (!pk.startsWith("com.unity.")) fail(`package.json dependency ${pk} is not a first-party Unity package; vendor SDKs belong in provider packages`);
  const info = readFileSync(join(runtimeDir, "Core/FrameworkInfo.cs"), "utf8").match(/VersionString\s*=\s*"([^"]+)"/);
  if (!info) fail("FrameworkInfo.cs: VersionString not found");
  else if (info[1] !== pkg.version) fail(`FrameworkInfo.VersionString ${info[1]} != package.json ${pkg.version}`);
  const changelog = readFileSync(join(root, "Unity/StudioFramework/CHANGELOG.md"), "utf8");
  if (!changelog.includes(`## [${pkg.version}]`)) fail(`CHANGELOG.md has no entry for ${pkg.version}`);
}

// ---- 4: JSON ---------------------------------------------------------------------
for (const f of files.filter((f) => basename(f) === "package.json" || basename(f) === "manifest.json")) readJson(f);

// ---- 5: secrets ------------------------------------------------------------------
let tracked;
try {
  tracked = execSync("git ls-files -co --exclude-standard", { cwd: root, encoding: "utf8" }).split("\n").filter(Boolean);
} catch { tracked = files.map(rel); }
const forbiddenNames = /(\.keystore|\.jks|\.p12|\.p8|\.mobileprovision|\.pem|google-services\.json|GoogleService-Info\.plist|\.env(\..+)?|Unity_lic\.ulf|\.ulf)$/i;
const secretPatterns = [
  [/AKIA[0-9A-Z]{16}/, "AWS access key"],
  [/AIza[0-9A-Za-z_\-]{35}/, "Google API key"],
  [/gh[pousr]_[0-9A-Za-z]{36}/, "GitHub token"],
  [/-----BEGIN (RSA |EC |OPENSSH |)PRIVATE KEY-----/, "private key"],
  [/"private_key"\s*:\s*"-----BEGIN/, "service-account key"],
  [/sk_live_[0-9a-zA-Z]{20,}/, "Stripe live key"],
  [/xox[baprs]-[0-9A-Za-z-]{10,}/, "Slack token"],
];
for (const f of tracked) {
  if (forbiddenNames.test(f) && !f.endsWith(".env.example")) fail(`${f}: credential/signing file must not be committed`);
  const p = join(root, f);
  if (!existsSync(p) || statSync(p).size > 2_000_000) continue;
  const text = readFileSync(p, "utf8");
  if (text.includes("\u0000")) continue; // binary
  for (const [re, label] of secretPatterns) if (re.test(text)) fail(`${f}: looks like it contains a ${label}`);
}

// ---- report ----------------------------------------------------------------------
if (errors.length) {
  console.error(`validate: ${errors.length} problem(s)`);
  for (const e of errors) console.error("  - " + e);
  process.exit(1);
}
console.log(`validate: OK (${Object.keys(modules).length} modules, ${files.filter((f) => f.endsWith(".asmdef")).length} asmdefs, ${tracked.length} files scanned)`);
