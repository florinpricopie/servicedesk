import { useState } from 'react';
import type { PriorityFilter, TicketFilter } from '../types';

// One instance in composition preserves filters when the list page unmounts.
export function useTicketFilters() {
  const [query, setQuery] = useState('');
  const [filter, setFilter] = useState<TicketFilter>('All');
  const [priority, setPriority] = useState<PriorityFilter>('All');
  return { query, filter, priority, setQuery, setFilter, setPriority };
}
