import { useState } from 'react';
import type { TicketFilter } from './types';

// One instance in composition preserves filters when the list page unmounts.
export function useTicketFilters() {
  const [query, setQuery] = useState('');
  const [filter, setFilter] = useState<TicketFilter>('All');
  return { query, filter, setQuery, setFilter };
}
