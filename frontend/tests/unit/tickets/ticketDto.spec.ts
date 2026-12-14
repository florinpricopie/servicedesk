import { expect, test } from '@playwright/test';
import { TicketDtoSchema } from '../../../src/features/tickets/api/contracts/ticketDto.js';
import { TicketStatus, ticketStatusDescriptors } from '../../../src/shared/contracts/ticketStatus.js';
import { ticketPayload } from '../../support/tickets.js';

const fields = {
  id: 8, title: 'Printer', description: 'Paper jam', category: 'Hardware', priority: 'High',
  createdAt: '2026-01-02T03:04:05Z',
};
const createdBy = { id: 11, name: 'Alex' };
const assignedTo = { id: 23, name: 'Sam' };
const status = ticketStatusDescriptors[TicketStatus.InProgress];
const ticket = { ...fields, status, createdBy, assignedTo };
const payload = ticketPayload({ ...ticket, priority: 'High' });

test('ticket responses map .NET fields to participants and the generated descriptor', () => {
  expect(TicketDtoSchema.parse(payload)).toStrictEqual(ticket);
});

test('open tickets preserve an explicit null assignee', () => {
  const open = { ...ticket, priority: 'High', status: ticketStatusDescriptors[TicketStatus.Open], assignedTo: null } as const;
  expect(TicketDtoSchema.parse(ticketPayload(open))).toStrictEqual(open);
});

test('unknown or malformed status IDs cannot enter the ticket model', () => {
  for (const invalid of [5, 99, 'InProgress', null, undefined]) {
    expect(() => TicketDtoSchema.parse({ ...payload, statusId: invalid })).toThrow(/statusId/);
  }
});

test('incomplete participants are rejected before reaching the ticket UI', () => {
  expect(() => TicketDtoSchema.parse({ ...payload, createdByName: null })).toThrow(/createdByName/);
  expect(() => TicketDtoSchema.parse({ ...payload, assignedToName: null })).toThrow(/assignedToId/);
  expect(() => TicketDtoSchema.parse({ ...payload, assignedToId: null })).toThrow(/assignedToId/);
});
