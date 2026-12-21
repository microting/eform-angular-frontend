#!/usr/bin/env node
/**
 * Collects plugin-declared anonymous routes into
 * src/app/plugins/public-plugins.routing.ts.
 *
 * A plugin that wants public pages (served under /p/, no auth guard) ships
 * `public.routes.ts` at the root of its module folder:
 *
 *   src/app/plugins/modules/<name>/public.routes.ts
 *     export const PUBLIC_ROUTES: Routes = [
 *       { path: '<name>/signup', loadChildren: () => import('./public/signup.module').then(m => m.SignupModule) },
 *     ];
 *
 * This script finds every such file (sorted by folder name) and rewrites ONLY
 * the two delimited blocks in the routing file:
 *
 *   // BEGIN GENERATED PUBLIC ROUTE IMPORTS ... // END GENERATED PUBLIC ROUTE IMPORTS
 *   // BEGIN GENERATED PUBLIC ROUTES ... // END GENERATED PUBLIC ROUTES
 *
 * Everything else, including the `// INSERT PUBLIC ROUTES HERE` marker and any
 * entries plugin install scripts inserted there, is left untouched. The output
 * is deterministic, so running it twice yields the same bytes, and with no
 * public.routes.ts present the file equals the committed version.
 *
 * Usage:  node scripts/collect-public-routes.mjs [clientRoot]
 * Default clientRoot: the eform-client folder this script lives in.
 */

import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

export const ROUTING_FILE = 'src/app/plugins/public-plugins.routing.ts';
export const MODULES_DIR = 'src/app/plugins/modules';
const ROUTES_FILE_NAME = 'public.routes.ts';

const IMPORTS_BEGIN = '// BEGIN GENERATED PUBLIC ROUTE IMPORTS';
const IMPORTS_END = '// END GENERATED PUBLIC ROUTE IMPORTS';
const ROUTES_BEGIN = '// BEGIN GENERATED PUBLIC ROUTES';
const ROUTES_END = '// END GENERATED PUBLIC ROUTES';

/** `backend-configuration-pn` -> `BackendConfigurationPnPublicRoutes`. */
export function identifierFor(folderName) {
  const pascal = folderName
    .split(/[^A-Za-z0-9]+/)
    .filter(Boolean)
    .map((part) => part[0].toUpperCase() + part.slice(1))
    .join('');
  if (!pascal) {
    throw new Error(`Cannot derive an identifier from plugin folder "${folderName}"`);
  }
  return `${/^[0-9]/.test(pascal) ? '_' : ''}${pascal}PublicRoutes`;
}

/** Folder names under the modules dir that contain a public.routes.ts, sorted. */
function findPublicRoutePlugins(clientRoot) {
  const modulesDir = path.join(clientRoot, MODULES_DIR);
  if (!fs.existsSync(modulesDir)) {
    return [];
  }
  return fs
    .readdirSync(modulesDir, { withFileTypes: true })
    .filter((entry) => entry.isDirectory())
    .map((entry) => entry.name)
    .filter((name) =>
      fs.statSync(path.join(modulesDir, name, ROUTES_FILE_NAME), { throwIfNoEntry: false })?.isFile(),
    )
    .sort();
}

/** Replaces the lines strictly between the begin and end marker lines, keeping the file's line ending. */
function replaceBlock(source, begin, end, bodyLines) {
  const eol = source.includes('\r\n') ? '\r\n' : '\n';
  const lines = source.split(eol);
  const beginIdx = lines.findIndex((line) => line.trim() === begin);
  const endIdx = lines.findIndex((line) => line.trim() === end);
  if (beginIdx === -1 || endIdx === -1 || endIdx < beginIdx) {
    throw new Error(`${ROUTING_FILE}: missing or misordered "${begin}" / "${end}" markers`);
  }
  return [...lines.slice(0, beginIdx + 1), ...bodyLines, ...lines.slice(endIdx)].join(eol);
}

/** Returns the routing file contents for the given plugin folder names. */
function render(source, plugins) {
  const ids = plugins.map(identifierFor);
  const seen = new Map();
  ids.forEach((id, i) => {
    if (seen.has(id)) {
      throw new Error(
        `Plugin folders "${seen.get(id)}" and "${plugins[i]}" map to the same identifier ${id}`,
      );
    }
    seen.set(id, plugins[i]);
  });

  const importLines = plugins.map(
    (name, i) => `import { PUBLIC_ROUTES as ${ids[i]} } from './modules/${name}/public.routes';`,
  );
  const routeLines = ids.map((id) => `  ...${id},`);

  const out = replaceBlock(source, IMPORTS_BEGIN, IMPORTS_END, importLines);
  return replaceBlock(out, ROUTES_BEGIN, ROUTES_END, routeLines);
}

/** Regenerates the routing file under clientRoot. Returns the plugin folders found. */
export function collectPublicRoutes(clientRoot) {
  const routingPath = path.join(clientRoot, ROUTING_FILE);
  const source = fs.readFileSync(routingPath, 'utf8');
  const plugins = findPublicRoutePlugins(clientRoot);
  const out = render(source, plugins);
  if (out !== source) {
    fs.writeFileSync(routingPath, out);
  }
  return plugins;
}

const scriptPath = fileURLToPath(import.meta.url);
if (process.argv[1] && path.resolve(process.argv[1]) === scriptPath) {
  const clientRoot = path.resolve(process.argv[2] ?? path.join(path.dirname(scriptPath), '..'));
  try {
    const plugins = collectPublicRoutes(clientRoot);
    console.log(
      `collect-public-routes: ${plugins.length} plugin(s) with public routes` +
        (plugins.length ? `: ${plugins.join(', ')}` : ''),
    );
  } catch (err) {
    console.error(`collect-public-routes: ${err.message}`);
    process.exit(1);
  }
}
