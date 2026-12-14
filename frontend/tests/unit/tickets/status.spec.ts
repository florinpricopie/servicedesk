import { expect, test } from '@playwright/test';
import { TicketStatus, isTicketStatus, ticketStatuses, ticketStatusDescriptors } from '../../../src/shared/contracts/ticketStatus.js';

test('status IDs are stable and descriptors cover the supported domain', () => {
  expect(ticketStatuses).toEqual([
    { id: TicketStatus.Open, code: 'Open', name: 'Open' },
    { id: TicketStatus.InProgress, code: 'InProgress', name: 'In progress' },
    { id: TicketStatus.Resolved, code: 'Resolved', name: 'Resolved' },
    { id: TicketStatus.Cancelled, code: 'Cancelled', name: 'Cancelled' },
  ]);
  expect(ticketStatuses.map(status => status.id)).toEqual([1, 2, 3, 4]);
  for (const status of ticketStatuses) {
    expect(isTicketStatus(status.id)).toBe(true);
    expect(ticketStatusDescriptors[status.id]).toEqual(status);
  }
});

test('unknown IDs and text aliases cannot enter the numeric frontend model', () => {
  for (const value of [0, -1, 5, 999, 1.5, NaN, '1', 'Open', null, undefined]) expect(isTicketStatus(value)).toBe(false);
});
