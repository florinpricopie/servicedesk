import type { Ticket } from '../types.js';

export type TicketChange = { type: 'update'; value: Ticket } | { type: 'remove'; id: number };

export function applyTicketChanges(items: Ticket[], changes: TicketChange[]) {
  return changes.reduce((current, change) => {
    if (change.type === 'remove') return current.filter((item) => item.id !== change.id);
    return current.some((item) => item.id === change.value.id)
      ? current.map((item) => item.id === change.value.id ? change.value : item)
      : [change.value, ...current];
  }, items);
}

export function reconcileTicketDetail(snapshot: Ticket, changes: TicketChange[]) {
  return changes.reduce<Ticket | null>((current, change) => {
    if (change.type === 'remove') return change.id === snapshot.id ? null : current;
    return change.value.id === snapshot.id ? change.value : current;
  }, snapshot);
}
