import type { Message } from '../types.js';

// Server ordering comes first; concurrent live/send results fill its gaps.
export function mergeMessages(fetched: Message[], current: Message[], ticketId: number) {
  const ids = new Set<number>();
  return [...fetched, ...current].filter((item) => {
    if (item.ticketId !== ticketId || ids.has(item.id)) return false;
    ids.add(item.id);
    return true;
  });
}
