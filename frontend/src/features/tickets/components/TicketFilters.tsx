import styles from './TicketFilters.module.css';
import { Search } from 'lucide-react';
import { ticketStatuses, isTicketStatus, type TicketFilter } from '../types';

type Props = {
  query: string;
  filter: TicketFilter;
  onQueryChange: (query: string) => void;
  onFilterChange: (filter: TicketFilter) => void;
};

export function TicketFilters({ query, filter, onQueryChange, onFilterChange }: Props) {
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
    </div>
  );
}
