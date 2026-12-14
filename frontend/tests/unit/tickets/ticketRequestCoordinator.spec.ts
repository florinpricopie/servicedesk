import { expect, test } from '@playwright/test';
import { createTicketRequestCoordinator } from '../../../src/features/tickets/state/ticketRequestCoordinator.js';
import type { Ticket } from '../../../src/features/tickets/types.js';
import { gate } from '../../support/async.js';
import { claimed, open, resolved } from '../../support/tickets.js';

function setup() {
  const requests = createTicketRequestCoordinator();
  const lists: Ticket[][] = [];
  const errors: unknown[] = [];
  const finished: string[] = [];
  const handlers = (label: string) => ({
    onData: (items: Ticket[]) => lists.push(items),
    onError: (error: unknown) => errors.push(error),
    onFinish: () => finished.push(label),
  });
  return { requests, lists, errors, finished, handlers };
}

test('a background refresh supersedes a foreground snapshot without taking over its spinner', async () => {
  const { requests, handlers, lists, finished } = setup();
  const hold = gate();
  const older = requests.refresh(async () => { await hold.promise; return [open]; }, false, handlers('foreground'));
  const newer = requests.refresh(async () => [claimed], true, handlers('background'));
  expect(await newer).toEqual([claimed]);
  expect(finished).toEqual([]);
  hold.release();
  expect(await older).toEqual([claimed]);
  expect(lists).toEqual([[claimed]]);
  expect(finished).toEqual(['foreground']);
});

test('only the newest foreground request reports a failure and finishes loading', async () => {
  const { requests, handlers, errors, finished } = setup();
  const older = requests.refresh(async () => { throw new Error('obsolete'); }, false, handlers('first'));
  const failure = new Error('current');
  const newer = requests.refresh(async () => { throw failure; }, false, handlers('second'));
  const results = await Promise.allSettled([older, newer]);
  expect(results).toEqual(Array(2).fill({ status: 'rejected', reason: failure }));
  expect(errors).toEqual([failure]);
  expect(finished).toEqual(['second']);
});

test('returning to the same ticket ignores the earlier detail while a write survives navigation', async () => {
  const { requests, errors } = setup();
  const details: (Ticket | null)[] = [];
  const saved: Ticket[] = [];
  const hold = gate();
  const load = (request: () => Promise<Ticket>) => requests.loadDetail(request, item => details.push(item), e => errors.push(e));
  requests.select(open.id);
  const oldDetail = load(async () => { await hold.promise; return open; });
  const write = requests.save(async () => claimed, item => saved.push(item));
  requests.select(2);
  await write;
  requests.select(open.id);
  await load(async () => claimed);
  hold.release();
  await oldDetail;
  expect(details).toEqual([claimed]);
  expect(saved).toEqual([claimed]);
  expect(errors).toEqual([]);
});

test('the winning agent replays removal then update during a write and visibility check', async () => {
  const { requests, handlers, lists } = setup();
  requests.select(open.id);
  const saved: Ticket[] = [];
  const write = requests.save(async () => open, item => saved.push(item));
  requests.record({ type: 'remove', id: open.id });
  const removed = requests.confirmRemoval(
    () => requests.refresh(async () => [], true, handlers('visibility')),
    () => requests.select(null));
  requests.record({ type: 'update', value: claimed });
  expect(await removed).toBe(false);
  expect(await write).toEqual(claimed);
  expect(saved).toEqual([claimed]);
  expect(lists).toEqual([[claimed]]);
  expect(requests.selectedId).toBe(open.id);
});

test('a pending detail replays removal before the visibility check closes the selection', async () => {
  const { requests } = setup();
  const hold = gate();
  const details: (Ticket | null)[] = [];
  requests.select(open.id);
  const detail = requests.loadDetail(async () => open,
    item => details.push(item), error => { throw error; });
  requests.record({ type: 'remove', id: open.id });
  const removed = requests.confirmRemoval(async () => { await hold.promise; return []; },
    () => requests.select(null));
  await detail;
  expect(details).toEqual([null]);
  expect(requests.selectedId).toBe(open.id);
  hold.release();
  expect(await removed).toBe(true);
  expect(requests.selectedId).toBeNull();
});

test('a reset detaches old requests even if the same ticket is selected again', async () => {
  const { requests, handlers, lists, errors, finished } = setup();
  requests.select(open.id);
  const previous = requests.refresh(async () => [resolved], false, handlers('previous'));
  requests.record({ type: 'remove', id: open.id });
  const removed = requests.confirmRemoval(async () => [], () => requests.select(null));
  const detail = requests.loadDetail(async () => { throw new Error('stale'); }, () => {}, e => errors.push(e));
  requests.reset();
  requests.select(open.id);
  await requests.refresh(async () => [open], false, handlers('current'));
  await detail;
  expect(await previous).toBeNull();
  expect(await removed).toBe(false);
  expect(requests.selectedId).toBe(open.id);
  expect(lists).toEqual([[open]]);
  expect(errors).toEqual([]);
  expect(finished).toEqual(['current']);
});
