import assert from 'node:assert/strict';
import { readFileSync, readdirSync, statSync } from 'node:fs';
import { test } from 'node:test';

const index = new URL('../../docs/backend-operations.md', import.meta.url);
const document = readFileSync(index, 'utf8');
const application = '../backend/ServiceDesk.Application/Features/';
const tests = '../backend/Tests/ServiceDesk.';
const sources = readdirSync(new URL(application, index), { recursive: true })
  .map(path => path.replaceAll('\\', '/'));

function checkLinks(markdown) {
  const anchors = new Set([...markdown.matchAll(/^## (.+)$/gm)]
    .map(([, heading]) => '#' + heading.toLowerCase().replaceAll(' ', '-')));
  for (const [, target] of markdown.matchAll(/\[[^\]]+\]\(([^)]*)\)/g)) {
    if (target.startsWith('#')) {
      assert.ok(anchors.has(target), 'Missing section ' + target);
    } else {
      assert.ok(statSync(new URL(target, index), { throwIfNoEntry: false })?.isFile(),
        'Missing file ' + target);
    }
  }
}

function checkOperations(markdown) {
  const rows = new Map();
  for (const line of markdown.split('\n')) {
    if (!line.startsWith('| [')) continue;
    const cells = line.split('|').slice(1, -1).map(cell => cell.trim());
    assert.equal(cells.length, 6, line);
    const links = cells.map(cell => cell.match(/^\[[^\]]+\]\(([^)]+)\)$/)?.[1]);
    const [request, entry, handler, decision, unit, integration] = links;
    assert.ok(request?.startsWith(application), line);
    const operation = request.slice(application.length).replace(/(Command|Query)\.cs$/, '');
    assert.ok(!rows.has(operation), 'Duplicate operation ' + operation);
    rows.set(operation, handler);
    assert.equal(handler, application + operation + 'Handler.cs', operation);
    assert.ok(entry?.startsWith('../backend/ServiceDesk.Api/'), operation);
    assert.ok(decision || cells[3] === 'In handler', operation);
    assert.ok(unit?.startsWith(tests + 'UnitTests/') || cells[4] === '—', operation);
    assert.ok(integration?.startsWith(tests + 'IntegrationTests/'), operation);

    // Hub access and the shared account contract have no operation-specific suite.
    const suite = tests + 'IntegrationTests/Features/' + operation + 'Tests.cs';
    if (statSync(new URL(suite, index), { throwIfNoEntry: false })) {
      assert.equal(integration, suite, operation);
    }
    const folder = operation.slice(0, operation.lastIndexOf('/') + 1);
    for (const rules of sources.filter(path => path.startsWith(folder) && path.endsWith('Rules.cs'))) {
      assert.equal(decision, application + rules, operation);
      assert.equal(unit, tests + 'UnitTests/Features/' + rules.replace('.cs', 'Tests.cs'), operation);
    }
  }
  const handlers = sources.filter(path => path.endsWith('Handler.cs')).map(path => application + path);
  assert.ok(handlers.length, 'No application handlers found');
  assert.deepEqual([...rows.values()].sort(), handlers.sort(), 'Index must cover every handler once');
}

test('backend operation links resolve to files and sections', () => checkLinks(document));
test('each backend operation links its handler, local rules and tests', () => checkOperations(document));

test('broken links, duplicate rows and missing operations fail the index checks', () => {
  const row = document.split('\n').find(line => line.startsWith('| ['));
  assert.throws(() => checkLinks('[missing](missing-operation.cs)'), /Missing file/);
  assert.throws(() => checkLinks('[missing](#missing)'), /Missing section/);
  assert.throws(() => checkOperations(document + '\n' + row), /Duplicate operation/);
  assert.throws(() => checkOperations(document.replace(row, '')), /cover every handler/);
});
