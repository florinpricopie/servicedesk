import { useWorkspacePage } from '../useWorkspacePage';
import { ConversationPanel } from '../../../features/chat';
import { TicketDetailPage } from '../../../features/tickets';

export function RequestRoute() {
  const { user, modules, navigation, flows, chatAccess } = useWorkspacePage();
  const { ticket, selectedId, detailLoading, pendingAction } = modules.tickets;
  const { messages, draft, changeDraft, sending } = modules.conversation;
  const { ticketId } = navigation;
  const detail = ticket?.id === ticketId ? ticket : null;
  const detailPending = ticketId !== null && (selectedId !== ticketId || detailLoading);

  return (
    <TicketDetailPage
      ticket={detail}
      loading={detailPending}
      user={user}
      pendingAction={pendingAction}
      sendingMessage={sending}
      onBack={navigation.showRequests}
      onUpdate={(action) => void flows.update(action)}
      conversation={detail && <ConversationPanel
        ticket={detail} user={user} access={chatAccess} messages={messages}
        message={draft} sendDisabled={sending || pendingAction !== null} onMessageChange={changeDraft} onSend={flows.send}
      />}
    />
  );
}
