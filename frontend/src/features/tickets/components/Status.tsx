import styles from './Status.module.css';
import type { Ticket } from '../types';

export function Status({ status }: { status: Ticket['status'] }) {
  return (
    <span className={`${styles['status']} ${styles[`status-${status.code}`]}`}>
      <i />
      {status.name}
    </span>
  );
}
