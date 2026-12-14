import { test, expect } from '@playwright/test';
import { ticketSubscription } from '../../../src/app/realtime/ticketSubscription.js';
import { gate } from '../../support/async.js';

function setup(firstJoin: () => Promise<void> = async () => {}) {
  const events: string[] = [];
  const subscription = ticketSubscription({
    join: async id => {
      events.push('join ' + id);
      if (events.length === 1) await firstJoin();
    },
    leave: async id => { events.push('leave ' + id); },
    onJoined: id => events.push('refresh ' + id),
  });
  return { events, subscription };
}

test('late join leaves before selecting only the newest conversation', async () => {
  const hold = gate();
  const started = gate();
  const { events, subscription } = setup(() => { started.release(); return hold.promise; });
  subscription.select(1);
  const pending = subscription.connected();
  await started.promise;
  subscription.select(2);
  subscription.select(3);
  hold.release();
  await pending;
  await subscription.select(3);
  await subscription.select(null);
  expect(events).toEqual(['join 1', 'leave 1', 'join 3', 'refresh 3', 'leave 3']);
});

test('reconnect rejoins without waiting for a lost operation, logout stops refreshes', async () => {
  const hold = gate();
  const started = gate();
  const { events, subscription } = setup(() => { started.release(); return hold.promise; });
  subscription.select(7);
  const stale = subscription.connected();
  await started.promise;
  subscription.disconnected();
  await subscription.connected();
  expect(events).toEqual(['join 7', 'join 7', 'refresh 7']);
  subscription.disconnected();
  hold.release();
  await stale;
  await subscription.select(9);
  expect(events).toEqual(['join 7', 'join 7', 'refresh 7']);
});

test('a rejected join waits for another selection before trying again', async () => {
  const { events, subscription } = setup(async () => { throw new Error('Rejected'); });
  await subscription.connected();
  await subscription.select(1);
  expect(events).toEqual(['join 1']);
  await subscription.select(2);
  expect(events).toEqual(['join 1', 'join 2', 'refresh 2']);
});
