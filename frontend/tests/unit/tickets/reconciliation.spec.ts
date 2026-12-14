import { TicketStatus } from '../../../src/shared/contracts/ticketStatus.js';
import { expect, test } from '@playwright/test';
import { applyTicketChanges, reconcileTicketDetail } from '../../../src/features/tickets/model/reconciliation.js';
import { claimed, open } from '../../support/tickets.js';

test('a winning claim replays removal then update without duplicating the ticket', () => {
  const snapshot = [open];
  const reconciled = applyTicketChanges(snapshot, [
    { type: 'remove', id: open.id },
    { type: 'update', value: claimed },
    { type: 'update', value: claimed },
  ]);
  expect(reconciled).toEqual([claimed]);
  expect(snapshot).toEqual([open]);
  expect(open.status.id).toBe(TicketStatus.Open);
});

test('stale lists retain a concurrent creation and remove tickets claimed elsewhere', () => {
  const created = { ...open, id: 2, title: 'New request' };
  expect(applyTicketChanges([open], [
    { type: 'update', value: created },
    { type: 'remove', id: open.id },
  ])).toEqual([created]);
});

test('detail snapshots replay only their own changes in event order', () => {
  const other = { ...claimed, id: 2 };
  expect(reconcileTicketDetail(open, [
    { type: 'update', value: other },
    { type: 'update', value: claimed },
  ])).toEqual(claimed);
  expect(reconcileTicketDetail(open, [{ type: 'remove', id: open.id }])).toBeNull();
  expect(reconcileTicketDetail(open, [
    { type: 'remove', id: open.id },
    { type: 'update', value: claimed },
    { type: 'remove', id: other.id },
  ])).toEqual(claimed);
});
