import type { MouseEvent, ReactNode } from 'react';
import { Bell, ClipboardList, LogOut } from 'lucide-react';
import { NavLink, useLocation } from 'react-router';
import { Brand } from '../shared/ui/Brand';
import { Button } from '../shared/ui/Button';
import { routes } from './routes';
import styles from './AppShell.module.css';

type Props = {
  userName: string;
  unreadCount: number;
  onNavigate: () => void;
  onSignOut: () => void;
  children: ReactNode;
  overlay?: ReactNode;
};

export function AppShell({
  userName, unreadCount, onNavigate, onSignOut, children, overlay,
}: Props) {
  const { search, hash } = useLocation();

  function handleNavigation(event: MouseEvent<HTMLAnchorElement>) {
    if (event.button === 0 && !event.metaKey && !event.ctrlKey && !event.shiftKey && !event.altKey) onNavigate();
  }

  return (
    <div className={styles.shell}>
      <header className={styles.header}>
        <div className={styles.headerContent}>
          <Brand />
          <nav className={styles.navigation} aria-label="Main navigation">
            <NavLink to={{ pathname: routes.requests, search, hash }} onClick={handleNavigation}>
              <ClipboardList size={18} aria-hidden /> Requests
            </NavLink>
            <NavLink
              to={{ pathname: routes.notifications, search, hash }}
              aria-label={unreadCount > 0 ? `Notifications, ${unreadCount} unread` : undefined}
              onClick={handleNavigation}
            >
              <Bell size={18} aria-hidden /> Notifications
              {unreadCount > 0 && <span className={styles.unreadCount} aria-hidden>{unreadCount}</span>}
            </NavLink>
          </nav>
          <div className={styles.account}>
            <span className={styles.userName} title={userName}>{userName}</span>
            <Button
              variant="secondary"
              className={styles.signOut}
              aria-label="Sign out"
              title="Sign out"
              onClick={onSignOut}
            >
              <LogOut size={17} aria-hidden />
              <span>Sign out</span>
            </Button>
          </div>
        </div>
      </header>
      <main className={styles.content}>{children}</main>
      {overlay}
    </div>
  );
}
