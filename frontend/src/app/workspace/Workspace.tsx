import ui from '../../shared/ui/ui.module.css';
import { X } from 'lucide-react';
import { Outlet } from 'react-router';
import { NewTicketModal } from '../../features/tickets/components/NewTicketModal';
import { AppShell } from '../AppShell';
import { CheckoutReturnNotice } from '../../features/billing/CheckoutReturnNotice';
import type { WorkspaceProps } from './types';
import type { WorkspacePageContext } from './WorkspaceContent';
import { useWorkspaceNavigation } from './useWorkspaceNavigation';
import { useWorkspaceFlows } from './useWorkspaceFlows';
import { useWorkspaceLifecycle } from './useWorkspaceLifecycle';

export function Workspace({ user, scope, modules, onSignOut }: WorkspaceProps) {
  const navigation = useWorkspaceNavigation(modules);
  const flows = useWorkspaceFlows(scope, modules, navigation);
  const { canChat } = useWorkspaceLifecycle(user, scope, modules, navigation);
  const { creating, createError } = modules.tickets;
  const context: WorkspacePageContext = { user, modules, navigation, flows, canChat };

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
      {navigation.pageError && <div role="alert" className={`${ui['alert']} ${ui['page-alert']}`}>
        {navigation.pageError}
        <button onClick={navigation.clearErrors} aria-label="Dismiss"><X size={15} /></button>
      </div>}
      <Outlet context={context} />
    </AppShell>
  );
}
