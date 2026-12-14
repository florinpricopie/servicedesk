import { expect, test } from '@playwright/test';
import { filterTickets } from '../../../src/features/tickets/model/filterTickets.js';
import { TicketStatus } from '../../../src/shared/contracts/ticketStatus.js';
import { claimed, open } from '../../support/tickets.js';

const second = { ...claimed, id: 2, title: 'New login' };
const items = [open, second];

test('search includes title, description, category and formatted ticket number ignoring case', () => {
  for (const query of ['pRinTer', 'PAPER JAM', 'hardware', 'sd-0001']) {
    expect(filterTickets([open], query, 'All')).toEqual([open]);
  }
  expect(filterTickets(items, 'SD-0002', 'All')).toEqual([second]);
});

test('status and text filters must both match and clearing filters preserves server order', () => {
  expect(filterTickets(items, 'printer', TicketStatus.InProgress)).toEqual([]);
  expect(filterTickets(items, 'paper', TicketStatus.InProgress)).toEqual([second]);
  expect(filterTickets(items, '', 'All')).toEqual([open, second]);
});

test('priority narrows search and status without reordering matches', () => {
  const high = { ...second, priority: 'High' as const };
  const tickets = [open, high];
  expect(filterTickets(tickets, 'login', TicketStatus.InProgress, 'High')).toEqual([high]);
  expect(filterTickets(tickets, 'login', TicketStatus.InProgress, 'Low')).toEqual([]);
  expect(filterTickets(tickets, '', TicketStatus.Open, 'High')).toEqual([]);
  expect(filterTickets(tickets, '', 'All', 'All')).toEqual(tickets);
});
