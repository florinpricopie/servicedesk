import { expect, test } from '@playwright/test';
import { availableTicketActions } from '../../../src/features/tickets/model/ticketPermissions.js';
import { cancelled, claimed, open, resolved } from '../../support/tickets.js';

const agent = { id: claimed.assignedTo.id, role: 'Agent' } as const;
const client = { id: open.createdBy.id, role: 'Client' } as const;

test('only agents can claim an open ticket', () => {
  expect(availableTicketActions(agent, open)).toEqual(['assign']);
  expect(availableTicketActions(client, open)).toEqual([]);
});

test('only the assigned agent can resolve a ticket in progress', () => {
  expect(availableTicketActions(agent, claimed)).toEqual(['resolve']);
  expect(availableTicketActions({ ...agent, id: 99 }, claimed)).toEqual([]);
});

test('only the creator can cancel an assigned request in progress', () => {
  expect(availableTicketActions(client, claimed)).toEqual(['cancel']);
  expect(availableTicketActions({ ...client, id: 99 }, claimed)).toEqual([]);
  expect(availableTicketActions(client, { ...claimed, assignedTo: null })).toEqual([]);
  expect(availableTicketActions(client, resolved)).toEqual([]);
});

test('only the assigned agent can reopen a resolved ticket', () => {
  expect(availableTicketActions(agent, null)).toEqual([]);
  expect(availableTicketActions(agent, resolved)).toEqual(['reopen']);
  expect(availableTicketActions({ ...agent, id: 99 }, resolved)).toEqual([]);
  expect(availableTicketActions(client, resolved)).toEqual([]);
});

test('cancellation ends the workflow for both participants', () => {
  expect(availableTicketActions(client, cancelled)).toEqual([]);
  expect(availableTicketActions(agent, cancelled)).toEqual([]);
});
