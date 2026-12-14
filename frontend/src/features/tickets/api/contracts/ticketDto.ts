import { z } from 'zod';
import { isTicketStatus, ticketStatusDescriptors } from '../../../../shared/contracts/ticketStatus.js';

export const TicketIdSchema = z.int();

const StatusIdDtoSchema = z.int().transform((value, ctx) => {
  if (isTicketStatus(value)) return ticketStatusDescriptors[value];
  ctx.addIssue({ code: 'custom', message: 'The server returned an unknown ticket status.' });
  return z.NEVER;
});

export const NewTicketDtoSchema = z.object({
  title: z.string(),
  description: z.string(),
  category: z.string(),
  priority: z.enum(['Low', 'Medium', 'High']),
});

export const TicketDtoSchema = NewTicketDtoSchema.extend({
  id: TicketIdSchema,
  statusId: StatusIdDtoSchema,
  createdAt: z.string(),
  createdById: z.int(),
  createdByName: z.string(),
  assignedToId: z.int().nullable(),
  assignedToName: z.string().nullable(),
}).transform(({ statusId, createdById, createdByName, assignedToId, assignedToName, ...ticket }, ctx) => {
  const createdBy = { id: createdById, name: createdByName };
  if (assignedToId === null && assignedToName === null) {
    return { ...ticket, status: statusId, createdBy, assignedTo: null };
  }
  if (assignedToId !== null && assignedToName !== null) {
    return { ...ticket, status: statusId, createdBy, assignedTo: { id: assignedToId, name: assignedToName } };
  }
  ctx.addIssue({ code: 'custom', path: ['assignedToId'], message: 'The server returned an invalid response.' });
  return z.NEVER;
});

export type TicketDto = z.infer<typeof TicketDtoSchema>;
export type NewTicketDto = z.infer<typeof NewTicketDtoSchema>;
