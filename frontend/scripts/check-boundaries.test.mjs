import assert from 'node:assert/strict';
import { mkdtempSync, mkdirSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import path from 'node:path';
import test from 'node:test';
import { checkBoundaries } from './boundaries.mjs';

// Resolve real TypeScript imports in an isolated source tree.
function check(files) {
  const root = mkdtempSync(path.join(tmpdir(), 'servicedesk-boundaries-'));
  try {
    for (const [file, contents] of Object.entries(files)) {
      const target = path.join(root, file);
      mkdirSync(path.dirname(target), { recursive: true });
      writeFileSync(target, contents);
    }
    return checkBoundaries(root).errors;
  } finally {
    rmSync(root, { recursive: true, force: true });
  }
}

const tickets = {
  'features/tickets/index.ts': "export { load } from './api/load';\nexport type { Ticket } from './types';",
  'features/tickets/api/load.ts': 'export const load = () => 1;',
  'features/tickets/types.ts': 'export type Ticket = { id: number };',
};

const chat = {
  'features/chat/index.ts': 'export type { Message } from "./types";',
  'features/chat/types.ts': 'export type Message = { id: number };',
};

test('app consumes public values and types, features share only type contracts', () => {
  assert.deepEqual(check({
    ...tickets,
    ...chat,
    'app/page.tsx': "import { load, type Ticket } from '../features/tickets';",
    'features/chat/model/access.ts': "import type { Ticket } from '../../tickets/types.js';",
    'features/chat/components/view.tsx': "import { type Ticket } from '../../tickets/types';",
  }), []);
});

test('app cannot reach private files through imports, exports or dynamic imports', () => {
  const errors = check({
    ...tickets,
    'app/page.tsx': [
      "import { load } from '../features/tickets/api/load';",
      "import type { Ticket } from '../features/tickets/types';",
      "export * from '../features/tickets/api/load';",
      "const lazy = import('../features/tickets/api/load');",
    ].join('\n'),
  });
  assert.equal(errors.length, 4);
  for (const error of errors) assert.match(error, /use features\/tickets\/index\.ts/);
});

test('cross-feature values and private types are rejected even through a public entry point', () => {
  const errors = check({
    ...tickets,
    ...chat,
    'features/chat/index.ts': [
      "export { load } from '../tickets';",
      "export type { Ticket } from '../tickets';",
      "export type Load = typeof import('../tickets/api/load').load;",
    ].join('\n'),
  });
  assert.equal(errors.length, 3);
  for (const error of errors) assert.match(error, /type-only contract from types\.ts/);
});

test('a value import from a type contract is still a runtime dependency', () => {
  const errors = check({
    ...chat,
    ...tickets,
    'features/tickets/types.ts': 'export type Id = number; export const empty = 0;',
    'features/chat/model/access.ts': "import { type Id, empty } from '../../tickets/types';",
  });
  assert.equal(errors.length, 1);
  assert.match(errors[0], /type-only contract from types\.ts/);
});

test('public APIs keep the dependency direction from app to features to shared', () => {
  const errors = check({
    ...tickets,
    ...chat,
    'app/routes.ts': 'export const requests = "/requests";',
    'features/chat/index.ts': "export { requests } from '../../app/routes';",
    'shared/helpers.ts': "export { load } from '../features/tickets';",
  });
  assert.equal(errors.length, 2);
  assert.ok(errors.some(error => error.includes('feature cannot import app/routes.ts')));
  assert.ok(errors.some(error => error.includes('shared cannot import features/tickets/index.ts')));
});

test('a feature importing its own public API reports the cycle', () => {
  const errors = check({
    ...tickets,
    'features/tickets/api/load.ts': "import type { Ticket } from '../index';\nexport const load = (): Ticket => ({ id: 1 });",
  });
  assert.equal(errors.length, 2);
  assert.ok(errors.some(error => error.includes('import the internal module directly')));
  assert.ok(errors.some(error => error.includes('Circular dependency:') && error.includes('features/tickets/index.ts')));
});

test('a feature needs its entry files but only the folders it uses', () => {
  assert.deepEqual(check(tickets), []);
  const errors = check({ 'features/search/model/filter.ts': 'export const limit = 20;' });
  assert.equal(errors.length, 2);
  for (const entry of ['index.ts', 'types.ts']) {
    assert.ok(errors.some(error => error.includes(`features/search/${entry}: missing`)));
  }
});

test('flat modules, unknown folders and misplaced UI report the offending file', () => {
  const misplaced = ['useChat.ts', 'helpers/format.ts', 'model/View.tsx', 'api/View.module.css'];
  const errors = check({
    ...chat,
    ...Object.fromEntries(misplaced.map(file => [`features/chat/${file}`, ''])),
  });
  assert.equal(errors.length, misplaced.length);
  for (const file of misplaced) assert.ok(errors.some(error => error.includes(`features/chat/${file}:`)));
});

test('pages reach HTTP through state and model stays independent of React', () => {
  const files = {
    ...tickets,
    'shared/api/http.ts': 'export const request = () => 1;',
    'features/tickets/api/load.ts': "export { request as load } from '../../../shared/api/http';",
    'features/tickets/model/count.ts': 'export const count = 1;',
    'features/tickets/state/useList.ts': "import { load } from '../api/load'; import { count } from '../model/count';",
    'features/tickets/components/List.tsx': "import '../state/useList';",
    'features/tickets/pages/ListPage.tsx': "import '../components/List';",
  };
  assert.deepEqual(check(files), []);
  const errors = check({
    ...files,
    'features/tickets/pages/ListPage.tsx': "import '../api/load'; import '../../../shared/api/http';",
    'features/tickets/model/format.ts': "import 'react'; import '../state/useList';",
    'features/tickets/api/save.ts': "import '../components/List';",
    'features/tickets/state/useDetails.ts': "import '../pages/ListPage';",
  });
  assert.equal(errors.length, 6);
  for (const reason of ['pages cannot import', 'HTTP client inside api', 'model cannot depend on react',
    'model cannot import', 'api cannot import', 'state cannot import']) {
    assert.ok(errors.some(error => error.includes(reason)), reason);
  }
});

test('feature types may reference only local DTO types from the API layer', () => {
  const files = {
    ...tickets,
    'features/tickets/api/contracts/ticketDto.ts': 'export type TicketDto = { id: number };',
    'features/tickets/types.ts': "export type { TicketDto as Ticket } from './api/contracts/ticketDto.js';",
  };
  assert.deepEqual(check(files), []);
  const errors = check({
    ...files,
    'features/tickets/types.ts': [
      "import './api/contracts/ticketDto';",
      "import type { load } from './api/load';",
    ].join('\n'),
  });
  assert.equal(errors.length, 2);
  for (const error of errors) assert.match(error, /types\.ts cannot import/);
});
