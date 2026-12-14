import styles from './TicketFilters.module.css';
import { Search } from 'lucide-react';
import { ticketStatuses, isTicketStatus } from '../../../shared/contracts/ticketStatus';
import type { PriorityFilter, TicketFilter } from '../types';

type Props = {
  query: string;
  filter: TicketFilter;
  priority: PriorityFilter;
  onPriorityChange: (priority: PriorityFilter) => void;
  onQueryChange: (query: string) => void;
  onFilterChange: (filter: TicketFilter) => void;
};

export function TicketFilters({ query, filter, priority, onPriorityChange, onQueryChange, onFilterChange }: Props) {
  return (
    <div className={styles.toolbar}>
      <label className={styles.search}>
        <Search size={17} aria-hidden />
        <input
          type="search"
          placeholder="Search requests"
          aria-label="Search requests"
          value={query}
          onChange={(e) => onQueryChange(e.target.value)}
        />
      </label>
      <select
        className={styles.filter}
        aria-label="Filter by status"
        value={filter}
        onChange={(event) => {
          const id = Number(event.currentTarget.value);
          onFilterChange(isTicketStatus(id) ? id : 'All');
        }}
      >
        <option value="All">All statuses</option>
        {ticketStatuses.map((status) => <option key={status.id} value={status.id}>{status.name}</option>)}
      </select>
      <select className={styles.filter} aria-label="Filter by priority" value={priority}
        onChange={event => onPriorityChange(event.currentTarget.value as PriorityFilter)}>
        <option value="All">All priorities</option>
        <option>High</option>
        <option>Medium</option>
        <option>Low</option>
      </select>
    </div>
  );
}
