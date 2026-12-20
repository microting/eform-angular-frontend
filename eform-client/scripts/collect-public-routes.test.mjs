// Tests for collect-public-routes.mjs. Run: node --test scripts/collect-public-routes.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { ROUTING_FILE, MODULES_DIR, collectPublicRoutes, identifierFor } from './collect-public-routes.mjs';

const SCRIPT = fileURLToPath(new URL('./collect-public-routes.mjs', import.meta.url));
const CLIENT_ROOT = path.resolve(path.dirname(SCRIPT), '..');

// The routing file as committed: both generated blocks empty.
const EMPTY = `import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
// BEGIN GENERATED PUBLIC ROUTE IMPORTS
// END GENERATED PUBLIC ROUTE IMPORTS

// Anonymous plugin routes under /p/; GENERATED blocks are owned by scripts/collect-public-routes.mjs (see its header).
export const routes: Routes = [
  // BEGIN GENERATED PUBLIC ROUTES
  // END GENERATED PUBLIC ROUTES
// INSERT PUBLIC ROUTES HERE
];

@NgModule({
  imports: [RouterModule.forChild(routes)],
  exports: [RouterModule],
})
export class PublicPluginsRouting {}
`;

const BC_IMPORT =
  "import { PUBLIC_ROUTES as BackendConfigurationPnPublicRoutes } from './modules/backend-configuration-pn/public.routes';";
const BC_SPREAD = '  ...BackendConfigurationPnPublicRoutes,';

function makeClient(t, { plugins = [], source = EMPTY, withModulesDir = true } = {}) {
  const root = fs.mkdtempSync(path.join(os.tmpdir(), 'collect-public-routes-'));
  t.after(() => fs.rmSync(root, { recursive: true, force: true }));
  fs.mkdirSync(path.dirname(path.join(root, ROUTING_FILE)), { recursive: true });
  fs.writeFileSync(path.join(root, ROUTING_FILE), source);
  if (withModulesDir) {
    fs.mkdirSync(path.join(root, MODULES_DIR), { recursive: true });
  }
  plugins.forEach((name) => addRoutesFile(root, name));
  return root;
}

function addRoutesFile(root, relDir) {
  const dir = path.join(root, MODULES_DIR, relDir);
  fs.mkdirSync(dir, { recursive: true });
  fs.writeFileSync(path.join(dir, 'public.routes.ts'), 'export const PUBLIC_ROUTES = [];\n');
}

const read = (root) => fs.readFileSync(path.join(root, ROUTING_FILE), 'utf8');
const run = (root) => execFileSync(process.execPath, [SCRIPT, root], { encoding: 'utf8' });

test('the committed routing file is the empty-block fixture', () => {
  const committed = fs.readFileSync(path.join(CLIENT_ROOT, ROUTING_FILE), 'utf8');
  assert.doesNotMatch(committed, /PublicRoutes,|PUBLIC_ROUTES as/, 'working tree has generated lines; run in a clean checkout');
  assert.equal(committed, EMPTY);
});

test('no plugins: output equals the committed file', (t) => {
  for (const withModulesDir of [false, true]) {
    const root = makeClient(t, { withModulesDir });
    if (withModulesDir) {
      fs.mkdirSync(path.join(root, MODULES_DIR, 'shared')); // folder without public.routes.ts
    }
    run(root);
    assert.equal(read(root), EMPTY);
  }
});

test('one plugin: adds its import and spread', (t) => {
  const root = makeClient(t, { plugins: ['backend-configuration-pn'] });
  run(root);
  const out = read(root);
  assert.ok(out.includes(`// BEGIN GENERATED PUBLIC ROUTE IMPORTS\n${BC_IMPORT}\n// END GENERATED PUBLIC ROUTE IMPORTS\n`));
  assert.ok(out.includes(`  // BEGIN GENERATED PUBLIC ROUTES\n${BC_SPREAD}\n  // END GENERATED PUBLIC ROUTES\n`));
});

test('two plugins: stable order by folder name', (t) => {
  const root = makeClient(t, { plugins: ['kanban-pn', 'backend-configuration-pn'] });
  run(root);
  const out = read(root);
  const at = (s) => {
    const i = out.indexOf(s);
    assert.notEqual(i, -1, s);
    return i;
  };
  assert.ok(at('as BackendConfigurationPnPublicRoutes') < at('as KanbanPnPublicRoutes'), 'imports sorted');
  assert.ok(at('...BackendConfigurationPnPublicRoutes,') < at('...KanbanPnPublicRoutes,'), 'spreads sorted');
});

test('script-inserted entry at the marker is preserved', (t) => {
  // What an install script's perl one-liners produce after the marker line.
  const inserted =
    "  {\n    path: 'kanban',\n    loadChildren: () => import('./modules/kanban-pn/public/kanban-public.module')\n" +
    '      .then(m => m.KanbanPublicModule)\n  },\n';
  const source = EMPTY.replace('// INSERT PUBLIC ROUTES HERE\n', `// INSERT PUBLIC ROUTES HERE\n${inserted}`);
  const root = makeClient(t, { source, plugins: ['backend-configuration-pn'] });
  run(root);
  const out = read(root);
  assert.ok(out.includes(`// INSERT PUBLIC ROUTES HERE\n${inserted}];`), 'script entry kept in place');
  assert.ok(out.includes(BC_SPREAD));

  // Removing the plugin again restores exactly the script-inserted source.
  fs.rmSync(path.join(root, MODULES_DIR, 'backend-configuration-pn'), { recursive: true });
  run(root);
  assert.equal(read(root), source);
});

test('idempotent: a second run gives the same bytes', (t) => {
  const root = makeClient(t, { plugins: ['kanban-pn', 'backend-configuration-pn'] });
  run(root);
  const first = read(root);
  run(root);
  assert.equal(read(root), first);
});

test('CRLF file: generated lines use CRLF too', (t) => {
  const crlf = EMPTY.replace(/\n/g, '\r\n');
  const root = makeClient(t, { source: crlf, plugins: ['backend-configuration-pn'] });
  run(root);
  const out = read(root);
  assert.ok(out.includes(`${BC_IMPORT}\r\n`) && out.includes(`${BC_SPREAD}\r\n`));
  assert.doesNotMatch(out, /[^\r]\n/, 'no bare LF');
  fs.rmSync(path.join(root, MODULES_DIR, 'backend-configuration-pn'), { recursive: true });
  run(root);
  assert.equal(read(root), crlf);
});

test('missing trailing newline is kept as is', (t) => {
  const source = EMPTY.trimEnd();
  const root = makeClient(t, { source, plugins: ['backend-configuration-pn'] });
  run(root);
  const out = read(root);
  assert.ok(out.includes(BC_SPREAD));
  assert.ok(out.endsWith('export class PublicPluginsRouting {}'));
  fs.rmSync(path.join(root, MODULES_DIR, 'backend-configuration-pn'), { recursive: true });
  run(root);
  assert.equal(read(root), source);
});

test('public.routes.ts deeper in a plugin folder is ignored', (t) => {
  const root = makeClient(t);
  addRoutesFile(root, 'kanban-pn/public');
  run(root);
  assert.equal(read(root), EMPTY);
});

test('a directory named public.routes.ts is ignored', (t) => {
  const root = makeClient(t);
  fs.mkdirSync(path.join(root, MODULES_DIR, 'kanban-pn', 'public.routes.ts'), { recursive: true });
  run(root);
  assert.equal(read(root), EMPTY);
});

test('folder name starting with a digit generates a valid identifier', (t) => {
  const root = makeClient(t, { plugins: ['3d-pn'] });
  run(root);
  const out = read(root);
  assert.ok(out.includes("import { PUBLIC_ROUTES as _3dPnPublicRoutes } from './modules/3d-pn/public.routes';"));
  assert.ok(out.includes('  ..._3dPnPublicRoutes,'));
});

test('identifier collision throws and leaves the file alone', (t) => {
  const root = makeClient(t, { plugins: ['a-b', 'a_b'] });
  assert.throws(() => collectPublicRoutes(root), /map to the same identifier ABPublicRoutes/);
  assert.equal(read(root), EMPTY);
});

test('folder name with no identifier characters throws', (t) => {
  const root = makeClient(t, { plugins: ['---'] });
  assert.throws(() => collectPublicRoutes(root), /Cannot derive an identifier from plugin folder "---"/);
  assert.equal(read(root), EMPTY);
});

test('missing markers fail loudly', (t) => {
  const root = makeClient(t, { source: 'export const routes = [\n// INSERT PUBLIC ROUTES HERE\n];\n' });
  assert.throws(() => collectPublicRoutes(root), /missing or misordered/);
});

test('identifierFor derives a valid identifier', () => {
  assert.equal(identifierFor('backend-configuration-pn'), 'BackendConfigurationPnPublicRoutes');
  assert.equal(identifierFor('kanban_pn'), 'KanbanPnPublicRoutes');
});
