import { useCallback, useRef } from 'react';
import { useSession } from '../../features/auth/useSession';
import { useBilling, useBillingStatus } from '../../features/billing/useBilling';
import { useConversation } from '../../features/chat/useConversation';
import { useNotifications } from '../../features/notifications/useNotifications';
import { useTicketFilters } from '../../features/tickets/useTicketFilters';
import { useTickets } from '../../features/tickets/useTickets';

// One instance of each module survives navigation. Session end invalidates all
// pending work synchronously, before React unmounts the authenticated workspace.
export function useApplicationSession(location: string, replaceCheckoutUrl: (url: string) => void) {
  const generation = useRef(0);
  const epoch = generation.current;
  const tickets = useTickets();
  const filters = useTicketFilters();
  const billing = useBilling(epoch, location, replaceCheckoutUrl);
  const notifications = useNotifications();
  const conversation = useConversation();
  const tokenRef = useRef('');
  const { reset: resetTickets } = tickets;
  const { reset: resetBilling } = billing;
  const { reset: resetNotifications } = notifications;
  const { reset: resetConversation } = conversation;

  const endSession = useCallback(() => {
    generation.current++;
    tokenRef.current = '';
    resetNotifications();
    resetBilling();
    resetTickets();
    resetConversation();
  }, [resetNotifications, resetBilling, resetTickets, resetConversation]);
  const auth = useSession(endSession);
  tokenRef.current = auth.token;
  const token = auth.token;
  const status = useBillingStatus(token, epoch, !!token && !auth.authLoading && auth.user?.role === 'Client');
  const isCurrent = useCallback(() => tokenRef.current === token && generation.current === epoch, [token, epoch]);

  return {
    auth,
    scope: { token, epoch, isCurrent },
    modules: { tickets, filters, billing: { ...billing, status }, notifications, conversation },
  };
}
