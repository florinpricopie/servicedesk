import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import ts from 'typescript';
import { checkFeatureImport, checkFeatureLayout } from './feature-boundaries.mjs';

const frontend = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const config = ts.readConfigFile(path.join(frontend, 'tsconfig.json'), ts.sys.readFile);
if (config.error) throw new Error(ts.flattenDiagnosticMessageText(config.error.messageText, '\n'));
const { options } = ts.parseJsonConfigFileContent(config.config, ts.sys, frontend);

function filesIn(directory) {
  return fs.readdirSync(directory, { withFileTypes: true }).flatMap((entry) => {
    const file = path.join(directory, entry.name);
    return entry.isDirectory() ? filesIn(file) : [file];
  });
}

export function checkBoundaries(sourceRoot) {
  const relative = (file) => path.relative(sourceRoot, file).split(path.sep).join('/');

  const files = filesIn(sourceRoot);
  const graph = new Map();
  const errors = checkFeatureLayout(files.map(relative));

  function checkImport(file, specifier, typeOnly) {
    const from = relative(file);
    if ((specifier === '@microsoft/signalr' || specifier.startsWith('@microsoft/signalr/')) && !from.startsWith('app/realtime/')) {
      errors.push(`${from}: SignalR transport belongs in app/realtime.`);
    }
    if (/^features\/[^/]+\/model\//.test(from) && /^(react|react-dom|react-redux|@reduxjs\/toolkit|@tanstack\/react-query)(\/|$)/.test(specifier)) {
      errors.push(`${from}: model cannot depend on ${specifier}.`);
    }
    let target = ts.resolveModuleName(specifier, file, options, ts.sys).resolvedModule?.resolvedFileName;
    if (!target && specifier.startsWith('.')) {
      const candidate = path.resolve(path.dirname(file), specifier);
      if (fs.existsSync(candidate) && fs.statSync(candidate).isFile()) target = candidate;
    }
    if (!target || !fs.existsSync(target)) {
      if (specifier.startsWith('.') || specifier.startsWith('/')) errors.push(`${from}: unresolved local import ${specifier}.`);
      return;
    }
    const to = relative(target);
    if (to.startsWith('../')) {
      if (!target.split(path.sep).includes('node_modules')) errors.push(`${from}: source import escapes src: ${specifier}.`);
      return;
    }
    graph.get(file).push(target);
    if (from.startsWith('shared/') && !to.startsWith('shared/')) errors.push(`${from}: shared cannot import ${to}.`);
    if (from.startsWith('app/') && to.startsWith('features/') && !/^features\/[^/]+\/index\.ts$/.test(to)) {
      errors.push(`${from}: private feature import ${to}, use features/${to.split('/')[1]}/index.ts.`);
    }
    if (from.startsWith('features/')) {
      const error = checkFeatureImport(from, to, typeOnly);
      if (error) errors.push(`${from}: ${error}.`);
    }
    if (to.endsWith('.css') && !to.endsWith('.module.css') && !(from === 'app/main.tsx' && to === 'shared/styles/global.css')) {
      errors.push(`${from}: only app/main.tsx may load shared/styles/global.css; component styles use CSS Modules.`);
    }
  }

  for (const file of files.filter((item) => /\.tsx?$/.test(item))) {
    graph.set(file, []);
    const ast = ts.createSourceFile(file, fs.readFileSync(file, 'utf8'), ts.ScriptTarget.Latest, true);
    function visit(node) {
      if ((ts.isImportDeclaration(node) || ts.isExportDeclaration(node)) && node.moduleSpecifier && ts.isStringLiteral(node.moduleSpecifier)) {
        const bindings = ts.isImportDeclaration(node) ? node.importClause?.namedBindings : node.exportClause;
        const typeOnly = node.isTypeOnly || (ts.isImportDeclaration(node) && node.importClause?.isTypeOnly)
          || (bindings && 'elements' in bindings && bindings.elements.length > 0 && bindings.elements.every((item) => item.isTypeOnly)
            && !(ts.isImportDeclaration(node) && node.importClause?.name));
        checkImport(file, node.moduleSpecifier.text, !!typeOnly);
      } else if (ts.isImportEqualsDeclaration(node) && ts.isExternalModuleReference(node.moduleReference) && node.moduleReference.expression && ts.isStringLiteral(node.moduleReference.expression)) {
        checkImport(file, node.moduleReference.expression.text, node.isTypeOnly);
      } else if (ts.isImportTypeNode(node) && ts.isLiteralTypeNode(node.argument) && ts.isStringLiteral(node.argument.literal)) {
        checkImport(file, node.argument.literal.text, true);
      } else if (ts.isCallExpression(node) && (node.expression.kind === ts.SyntaxKind.ImportKeyword || (ts.isIdentifier(node.expression) && node.expression.text === 'require'))) {
        if (node.arguments.length === 1 && ts.isStringLiteral(node.arguments[0])) checkImport(file, node.arguments[0].text, false);
        else errors.push(`${relative(file)}: module loading must use a static string so dependencies can be checked.`);
      }
      ts.forEachChild(node, visit);
    }
    visit(ast);
  }

  for (const file of files.filter((item) => item.endsWith('.css'))) {
    const name = relative(file);
    if (!file.endsWith('.module.css') && name !== 'shared/styles/global.css') errors.push(`${name}: unscoped styles belong only in shared/styles/global.css.`);
    if (file.endsWith('.module.css') && /:global\b/.test(fs.readFileSync(file, 'utf8'))) errors.push(`${name}: CSS Modules must not escape their local scope.`);
  }

  const visited = new Set();
  const visiting = new Set();
  function visitDependencies(file, trail = []) {
    if (visiting.has(file)) {
      errors.push(`Circular dependency: ${[...trail.slice(trail.indexOf(file)), file].map(relative).join(' → ')}`);
      return;
    }
    if (visited.has(file)) return;
    visiting.add(file);
    for (const target of graph.get(file) ?? []) visitDependencies(target, [...trail, file]);
    visiting.delete(file);
    visited.add(file);
  }
  for (const file of graph.keys()) visitDependencies(file);
  return { errors, fileCount: graph.size };
}
