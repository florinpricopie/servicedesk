import { useCallback, useEffect, useRef } from 'react';
import type { User } from '../../features/auth/types';
import { displayError } from '../../shared/utils/errors';
import { useWorkspaceRealtime } from '../realtime/useWorkspaceRealtime';
import type { SessionScope, WorkspaceModules } from './types';
import type { WorkspaceNavigation } from './useWorkspaceNavigation';

export function useWorkspaceLifecycle(user: User, scope: SessionScope, modules: WorkspaceModules, navigation: WorkspaceNavigation) {
  const { token, epoch, isCurrent } = scope;
  const { selectedId, ticket, refresh: refreshTickets, loadDetails, receiveTicket, removeTicket } = modules.tickets;
  const { resumeReturn, stopReturn } = modules.billing;
  const { refresh: refreshNotifications, receiveNotification } = modules.notifications;
  const { selectConversation, refresh: refreshConversation, receiveMessage } = modules.conversation;
  const { ticketId, clearErrors, reportError, closeRemovedTicket } = navigation;
  const refresh = useCallback(async (authToken: string, background = true) => {
    await Promise.all([refreshTickets(authToken, background), refreshNotifications(authToken)]);
  }, [refreshTickets, refreshNotifications]);

  const initialLoad = useRef<{ token: string; user: User; request: Promise<void> } | null>(null);
  useEffect(() => {
    if (user.role !== 'Client') return;
    resumeReturn(token);
    return stopReturn;
  }, [token, user.role, resumeReturn, stopReturn]);
  // StrictMode replays mount effects. Share the bootstrap request while still
  // attaching an error observer for each effect lifetime; /me updates reload it.
  useEffect(() => {
    let alive = true;
    if (!initialLoad.current || initialLoad.current.token !== token || initialLoad.current.user !== user) {
      initialLoad.current = { token, user, request: refresh(token, false) };
    }
    void initialLoad.current.request.catch((error) => {
      if (alive && isCurrent()) reportError(displayError(error));
    });
    return () => { alive = false; };
  }, [token, user, refresh, isCurrent, reportError]);
  useEffect(() => {
    if (selectedId === null || selectedId !== ticketId) return;
    clearErrors();
    void loadDetails(token);
  }, [selectedId, ticketId, token, loadDetails, clearErrors]);

  const canChat = !!ticket && ticket.id === ticketId && ticket.assignedToId !== null && (ticket.createdById === user.id || ticket.assignedToId === user.id);
  const activeTicketId = canChat ? ticketId : null;
  useEffect(() => {
    selectConversation(activeTicketId);
    if (activeTicketId !== null) void refreshConversation(token, activeTicketId);
  }, [token, activeTicketId, selectConversation, refreshConversation]);
  useWorkspaceRealtime({ token, userId: user.id, epoch, isCurrent }, activeTicketId, {
    receiveMessage, receiveTicket, receiveNotification,
    removeTicket: async (authToken, id) => {
      if (await removeTicket(authToken, id) && isCurrent()) closeRemovedTicket(id);
    },
    refreshConversation, refreshWorkspace: refresh,
  });
  return { canChat };
}
