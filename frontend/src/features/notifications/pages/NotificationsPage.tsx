import styles from './NotificationsPage.module.css';
import ui from '../../../shared/ui/ui.module.css';
import { ArrowRight, Bell } from 'lucide-react';
import type { Notification } from '../types';
import { dateTime, ticketNumber } from '../../../shared/utils/format';

type Props = { notifications: Notification[]; unread: number; onOpen: (notification: Notification) => void };

export function NotificationsPage({ notifications, unread, onOpen }: Props) {
  return (
    <>
      <div className={ui['page-heading']}><div>
        <span className={ui['eyebrow']}>STAY IN THE LOOP</span><h1>Notifications<span>.</span></h1>
        <p>Updates from your support workspace, all in one place.</p>
      </div></div>
      <div className={ui['panel']}>
        <div className={ui['panel-header']}><div><h2>Recent updates</h2><p>{unread} unread {unread === 1 ? 'notification' : 'notifications'}</p></div><Bell size={18} /></div>
        {notifications.length === 0 ? (
          <div className={ui['empty-state']}><div><Bell size={23} /></div><h3>You're all caught up</h3><p>Updates to your requests will appear here.</p></div>
        ) : notifications.map((item) => (
          <button className={styles['notification-row']} key={item.id} onClick={() => onOpen(item)}>
            <span className={styles['notification-icon']}><Bell size={17} /></span>
            <span><strong>{item.message}</strong><small>{ticketNumber(item.ticketId)} · {dateTime(item.createdAt)}</small></span>
            {!item.readAt && <i />}<ArrowRight size={16} />
          </button>
        ))}
      </div>
    </>
  );
}
