// Generated from Domain/Enums/TicketStatus.cs and Persistence/StaticData/DescriptorData.cs. Run npm run generate:statuses.
export enum TicketStatus {
  Open = 1,
  InProgress = 2,
  Resolved = 3,
  Cancelled = 4,
}

export const ticketStatusDescriptors = {
  [TicketStatus.Open]: { id: TicketStatus.Open, code: "Open", name: "Open" },
  [TicketStatus.InProgress]: { id: TicketStatus.InProgress, code: "InProgress", name: "In progress" },
  [TicketStatus.Resolved]: { id: TicketStatus.Resolved, code: "Resolved", name: "Resolved" },
  [TicketStatus.Cancelled]: { id: TicketStatus.Cancelled, code: "Cancelled", name: "Cancelled" },
} as const;

export const ticketStatuses = Object.values(ticketStatusDescriptors);

export function isTicketStatus(value: unknown): value is TicketStatus {
  return typeof value === 'number' && Number.isInteger(value) && Object.hasOwn(ticketStatusDescriptors, value);
}
