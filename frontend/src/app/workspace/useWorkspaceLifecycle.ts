import { useCallback, useEffect, useRef } from 'react';
import type { User } from '../../features/auth';
import { conversationAccess } from '../../features/chat';
import { displayError } from '../../shared/utils/errors';
import { useWorkspaceRealtime } from '../realtime/useWorkspaceRealtime';
import type { SessionScope, WorkspaceModules } from './types';
import type { WorkspaceNavigation } from './useWorkspaceNavigation';

export function useWorkspaceLifecycle(user: User, scope: SessionScope, modules: WorkspaceModules, navigation: WorkspaceNavigation) {
  const { token, epoch, isCurrent } = scope;
  const { selectedId, ticket, refresh: refreshTickets, loadDetails, receiveTicket, recordRemoval, syncTickets } = modules.tickets;
  const { resumeReturn, stopReturn } = modules.billing;
  const { refresh: refreshNotifications, receiveNotification } = modules.notifications;
  const { selectConversation, refresh: refreshConversation, receiveMessage } = modules.conversation;
  const { ticketId, clearErrors, reportError, closeRemovedTicket } = navigation;
  const refresh = useCallback(async (authToken: string) => {
    await Promise.all([refreshTickets(authToken), refreshNotifications(authToken)]);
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
      initialLoad.current = { token, user, request: refresh(token) };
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

  const chatAccess = conversationAccess(user.id, ticket?.id === ticketId ? ticket : null);
  const activeTicketId = chatAccess === 'locked' ? null : ticketId;
  useEffect(() => {
    selectConversation(activeTicketId);
    if (activeTicketId !== null) void refreshConversation(token, activeTicketId);
  }, [token, activeTicketId, selectConversation, refreshConversation]);
  const stale = useWorkspaceRealtime({ token, userId: user.id, epoch, isCurrent }, activeTicketId, {
    receiveMessage, receiveTicket, receiveNotification, recordRemoval,
    syncTickets: signal => syncTickets(token, signal, id => {
      if (isCurrent()) closeRemovedTicket(id);
    }),
    refreshConversation, refreshNotifications,
  });
  return { chatAccess, stale };
}
