import { TicketStatus } from '../../../src/shared/contracts/ticketStatus.js';
import { expect, test } from '@playwright/test';
import { applyTicketChanges, reconcileTicketDetail } from '../../../src/features/tickets/reconciliation.js';
import type { Ticket } from '../../../src/features/tickets/types.js';

const open: Ticket = {
  id: 1, title: 'A support request', description: 'Fictional details', category: 'General',
  priority: 'Low', statusId: TicketStatus.Open, createdAt: '2026-11-13T10:00:00Z',
  createdById: 10, createdByName: 'Demo Client', assignedToId: null, assignedToName: null,
};
const claimed: Ticket = { ...open, statusId: TicketStatus.InProgress, assignedToId: 20, assignedToName: 'Demo Agent' };

test('a winning claim replays removal then update without duplicating the ticket', () => {
  const snapshot = [open];
  const reconciled = applyTicketChanges(snapshot, [
    { type: 'remove', id: open.id },
    { type: 'update', value: claimed },
    { type: 'update', value: claimed },
  ]);
  expect(reconciled).toEqual([claimed]);
  expect(snapshot).toEqual([open]);
  expect(open.statusId).toBe(TicketStatus.Open);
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
