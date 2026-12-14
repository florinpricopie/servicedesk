import ui from '../../shared/ui/ui.module.css';
import { X } from 'lucide-react';
import { Outlet } from 'react-router';
import { NewTicketModal } from '../../features/tickets';
import { AppShell } from '../AppShell';
import { CheckoutReturnNotice } from '../../features/billing';
import type { WorkspaceProps } from './types';
import type { WorkspacePageContext } from './useWorkspacePage';
import { useWorkspaceNavigation } from './useWorkspaceNavigation';
import { workspaceFlows } from './workspaceFlows';
import { useWorkspaceLifecycle } from './useWorkspaceLifecycle';

export function Workspace({ user, scope, modules, onSignOut }: WorkspaceProps) {
  const navigation = useWorkspaceNavigation(modules);
  const flows = workspaceFlows(scope, modules, navigation);
  const { chatAccess, stale } = useWorkspaceLifecycle(user, scope, modules, navigation);
  const { creating, createError } = modules.tickets;
  const context: WorkspacePageContext = { user, modules, navigation, flows, chatAccess };

  return (
    <AppShell
      userName={user.name}
      unreadCount={modules.notifications.unread}
      onNavigate={navigation.beginNavigation}
      onSignOut={onSignOut}
      overlay={navigation.newOpen && <NewTicketModal
        onClose={navigation.closeCreate}
        onSubmit={(payload) => void flows.create(payload)}
        creating={creating}
        error={createError}
      />}
    >
      {user.role === 'Client' && <CheckoutReturnNotice
        state={modules.billing.checkoutReturn}
        onRetry={() => modules.billing.resumeReturn(scope.token)}
        onDismiss={modules.billing.dismissReturn}
      />}
      {stale.map(({ label, notice, refresh }) => (
        <div key={label} role="alert" className={`${ui['alert']} ${ui['page-alert']}`}>
          {label} may be out of date.
          <button type="button" onClick={() => void refresh()} disabled={notice === 'retrying'}
            aria-label={`Retry syncing ${label.toLowerCase()}`}>
            {notice === 'retrying' ? 'Retrying…' : 'Try again'}
          </button>
        </div>
      ))}
      {navigation.pageError && <div role="alert" className={`${ui['alert']} ${ui['page-alert']}`}>
        {navigation.pageError}
        <button onClick={navigation.clearErrors} aria-label="Dismiss"><X size={15} /></button>
      </div>}
      <Outlet context={context} />
    </AppShell>
  );
}
