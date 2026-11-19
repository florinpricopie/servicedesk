import styles from './Status.module.css';
import { ticketStatusDescriptors, isTicketStatus, type TicketStatus } from '../types';

export function Status({ status }: { status: TicketStatus }) {
  if (!isTicketStatus(status)) return null;
  const descriptor = ticketStatusDescriptors[status];
  return (
    <span className={`${styles['status']} ${styles[`status-${descriptor.code}`]}`}>
      <i />
      {descriptor.name}
    </span>
  );
}
