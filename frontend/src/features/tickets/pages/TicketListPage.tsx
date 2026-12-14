import type { ReactNode } from 'react';
import { Plus } from 'lucide-react';
import type { Role } from '../../auth/types';
import { Button } from '../../../shared/ui/Button';
import { Spinner } from '../../../shared/ui/Spinner';
import { dateTime, ticketNumber } from '../../../shared/utils/format';
import { PriorityLabel } from '../components/PriorityLabel';
import { Status } from '../components/Status';
import { TicketFilters } from '../components/TicketFilters';
import { filterTickets } from '../model/filterTickets';
import type { PriorityFilter, Ticket, TicketFilter } from '../types';
import styles from './TicketListPage.module.css';

type Props = {
  role: Role;
  tickets: Ticket[];
  loading: boolean;
  query: string;
  filter: TicketFilter;
  priority: PriorityFilter;
  onPriorityChange: (priority: PriorityFilter) => void;
  billingBanner: ReactNode;
  onQueryChange: (query: string) => void;
  onFilterChange: (filter: TicketFilter) => void;
  onNewRequest: () => void;
  // Pointer selection clears the page error; keyboard selection keeps it.
  onOpenRequest: (id: number) => void;
  onOpenRequestWithKeyboard: (id: number) => void;
};

export function TicketListPage({
  role, tickets, loading, query, filter, priority, onPriorityChange, billingBanner, onQueryChange, onFilterChange,
  onNewRequest, onOpenRequest, onOpenRequestWithKeyboard,
}: Props) {
  const visibleTickets = filterTickets(tickets, query, filter, priority);

  return (
    <>
      <div className={styles.heading}>
        <h1>{role === 'Client' ? 'My requests' : 'All requests'}</h1>
        {role === 'Client' && (
          <Button className={styles.newRequest} onClick={onNewRequest}>
            <Plus size={18} aria-hidden /> New request
          </Button>
        )}
      </div>
      {billingBanner}
      <div className={styles.list}>
        <div className={styles.filters}>
          <TicketFilters priority={priority} onPriorityChange={onPriorityChange}
            query={query} filter={filter} onQueryChange={onQueryChange} onFilterChange={onFilterChange} />
        </div>
        {loading ? (
          <div className={styles.empty}>
            <Spinner />
            <p>Loading requests...</p>
          </div>
        ) : visibleTickets.length === 0 ? (
          <div className={styles.empty}>
            <h2>{tickets.length ? 'No matching requests' : 'No requests yet'}</h2>
            {tickets.length > 0 && <p>Try a different search or filter.</p>}
          </div>
        ) : (
          <table className={styles.table} aria-label="Requests">
            <thead>
              <tr>
                <th scope="col" className={styles.requestColumn}>Request</th>
                <th scope="col">Status</th>
                <th scope="col" className={styles.detailColumn}>Priority</th>
                <th scope="col" className={styles.detailColumn}>Assigned to</th>
                <th scope="col" className={styles.detailColumn}>Created</th>
              </tr>
            </thead>
            <tbody>
              {visibleTickets.map((item) => (
                <tr key={item.id} onClick={() => onOpenRequest(item.id)}>
                  <td>
                    <button
                      type="button"
                      className={styles.requestTitle}
                      onClick={(event) => {
                        event.stopPropagation();
                        const openRequest = event.detail === 0 ? onOpenRequestWithKeyboard : onOpenRequest;
                        openRequest(item.id);
                      }}
                    >
                      {item.title}
                    </button>
                    <span className={styles.requestMeta}>{ticketNumber(item.id)} · {item.category}</span>
                  </td>
                  <td><Status status={item.status} /></td>
                  <td className={styles.detailColumn}><PriorityLabel priority={item.priority} /></td>
                  <td className={styles.detailColumn}>{item.assignedTo?.name || 'Unassigned'}</td>
                  <td className={styles.detailColumn}>{dateTime(item.createdAt)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>
    </>
  );
}
