import { TicketStatus } from '../../../shared/contracts/ticketStatus';
import styles from './TicketDetailPage.module.css';
import ui from '../../../shared/ui/ui.module.css';
import type { ReactNode } from 'react';
import { ArrowLeft, Check, CheckCircle2, CircleHelp, ClipboardList } from 'lucide-react';
import type { Ticket } from '../types';
import type { User } from '../../auth/types';
import { dateTime, ticketNumber } from '../../../shared/utils/format';
import { Button } from '../../../shared/ui/Button';
import { Spinner } from '../../../shared/ui/Spinner';
import { PriorityLabel } from '../components/PriorityLabel';
import { Status } from '../components/Status';

type Props = {
  ticket: Ticket | null;
  loading: boolean;
  user: User;
  updating: boolean;
  sendingMessage: boolean;
  onBack: () => void;
  onUpdate: (action: 'assign' | 'resolve') => void;
  conversation: ReactNode;
};

export function TicketDetailPage({ ticket, loading, user, updating, sendingMessage, onBack, onUpdate, conversation }: Props) {
  const canAssign = user.role === 'Agent' && ticket?.statusId === TicketStatus.Open;
  const canResolve = user.role === 'Agent' && ticket?.statusId === TicketStatus.InProgress && ticket.assignedToId === user.id;
  const ActionIcon = canAssign ? Check : CheckCircle2;

  return (
    <>
      <button className={styles['back-link']} onClick={onBack}>
        <ArrowLeft size={16} /> All requests
      </button>
      {loading ? (
        <div className={ui['empty-state']}>
          <Spinner />
          <p>Loading request...</p>
        </div>
      ) : ticket ? (
        <>
          <div className={styles['detail-heading']}>
            <div>
              <div className={styles['detail-meta']}>
                <span className={styles['ticket-id']}>{ticketNumber(ticket.id)}</span>
                <Status status={ticket.statusId} />
                <PriorityLabel priority={ticket.priority} />
              </div>
              <h1>{ticket.title}</h1>
              <p>
                Created by {ticket.createdByName} · {dateTime(ticket.createdAt)}
              </p>
            </div>
            {(canAssign || canResolve) && (
              <Button
                disabled={updating || sendingMessage}
                aria-busy={updating}
                onClick={() => onUpdate(canAssign ? 'assign' : 'resolve')}
              >
                {updating ? <Spinner /> : <ActionIcon size={16} aria-hidden />}
                {canAssign ? 'Take request' : 'Mark resolved'}
              </Button>
            )}
          </div>
          <div className={styles['detail-grid']}>
            <div>
              <section className={`${ui['panel']} ${styles['description-panel']}`}>
                <div className={styles['section-title']}>
                  <span className={styles['section-icon']}>
                    <ClipboardList size={17} />
                  </span>
                  <div>
                    <h2>Request details</h2>
                    <p>The details shared by the requester.</p>
                  </div>
                </div>
                <p className={styles['description']}>{ticket.description}</p>
              </section>
              {conversation}
            </div>
            <aside className={`${ui['panel']} ${styles['details-aside']}`}>
              <h2>Request information</h2>
              <div className={styles['info-row']}>
                <span>Status</span>
                <Status status={ticket.statusId} />
              </div>
              <div className={styles['info-row']}>
                <span>Priority</span>
                <PriorityLabel priority={ticket.priority} />
              </div>
              <div className={styles['info-row']}>
                <span>Category</span>
                <strong>{ticket.category}</strong>
              </div>
              <div className={styles['info-row']}>
                <span>Created by</span>
                <strong>{ticket.createdByName}</strong>
              </div>
              <div className={styles['info-row']}>
                <span>Assigned to</span>
                <strong>{ticket.assignedToName || 'Unassigned'}</strong>
              </div>
              <div className={styles['aside-help']}>
                <CircleHelp size={18} />
                <p>Keep the conversation in this request so everyone stays on the same page.</p>
              </div>
            </aside>
          </div>
        </>
      ) : (
        <div className={ui['empty-state']}>
          <div>
            <CircleHelp size={24} />
          </div>
          <h3>Request unavailable</h3>
          <p>It may have been removed or you may not have access.</p>
        </div>
      )}
    </>
  );
}
