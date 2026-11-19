import { useOutletContext } from 'react-router';
import type { User } from '../../features/auth/types';
import { BillingBanner } from '../../features/billing/BillingBanner';
import { ConversationPanel } from '../../features/chat/ConversationPanel';
import { NotificationsPage } from '../../features/notifications/NotificationsPage';
import { TicketDetailPage } from '../../features/tickets/pages/TicketDetailPage';
import { TicketListPage } from '../../features/tickets/pages/TicketListPage';
import { Button } from '../../shared/ui/Button';
import ui from '../../shared/ui/ui.module.css';
import type { WorkspaceModules } from './types';
import type { WorkspaceNavigation } from './useWorkspaceNavigation';
import type { WorkspaceFlows } from './useWorkspaceFlows';

export type WorkspacePageContext = {
  user: User;
  modules: WorkspaceModules;
  navigation: WorkspaceNavigation;
  flows: WorkspaceFlows;
  canChat: boolean;
};

export function RequestsRoute() {
  const { user, modules, navigation, flows } = useOutletContext<WorkspacePageContext>();
  const { tickets, loading, creating } = modules.tickets;
  const { status, checkoutBusy, confirmationPending } = modules.billing;
  const { query, filter, setQuery, setFilter } = modules.filters;
  // Checkout leaves the app, so let an in-flight request creation finish first.
  const checkoutDisabled = creating || checkoutBusy || confirmationPending;
  return (
    <TicketListPage
      role={user.role}
      tickets={tickets}
      loading={loading}
      query={query}
      filter={filter}
      onQueryChange={setQuery}
      onFilterChange={setFilter}
      onNewRequest={navigation.openCreate}
      onOpenRequest={navigation.openTicket}
      onOpenRequestWithKeyboard={navigation.showTicket}
      billingBanner={user.role === 'Client' && status && <BillingBanner
        status={status} checkoutDisabled={checkoutDisabled} onCheckout={() => void flows.startCheckout()}
      />}
    />
  );
}

export function RequestRoute() {
  const { user, modules, navigation, flows, canChat } = useOutletContext<WorkspacePageContext>();
  const { ticket, selectedId, detailLoading, updating } = modules.tickets;
  const { messages, draft, changeDraft, sending } = modules.conversation;
  const { ticketId } = navigation;
  const detail = ticket?.id === ticketId ? ticket : null;
  const detailPending = ticketId !== null && (selectedId !== ticketId || detailLoading);

  return (
    <TicketDetailPage
      ticket={detail}
      loading={detailPending}
      user={user}
      updating={updating}
      sendingMessage={sending}
      onBack={navigation.showRequests}
      onUpdate={(action) => void flows.update(action)}
      conversation={detail && <ConversationPanel
        ticket={detail} user={user} canChat={canChat} messages={messages}
        message={draft} sendDisabled={sending || updating} onMessageChange={changeDraft} onSend={flows.send}
      />}
    />
  );
}

export function NotificationsRoute() {
  const { modules, flows } = useOutletContext<WorkspacePageContext>();
  return (
    <NotificationsPage
      notifications={modules.notifications.notifications}
      unread={modules.notifications.unread}
      onOpen={(item) => void flows.openNotification(item)}
    />
  );
}

export function WorkspaceNotFound() {
  const { navigation } = useOutletContext<WorkspacePageContext>();
  return (
    <div className={ui['empty-state']}>
      <h1>Page not found</h1>
      <Button variant="secondary" onClick={navigation.showRequests}>Back to requests</Button>
    </div>
  );
}
