import type { FormEvent } from 'react';
import type { NewTicket } from '../../features/tickets/types';
import type { Notification } from '../../features/notifications/types';
import { displayError } from '../../shared/utils/errors';
import type { SessionScope, WorkspaceModules } from './types';
import type { WorkspaceNavigation } from './useWorkspaceNavigation';

// Cross-feature outcomes belong here; each module still owns its API and state.
export function useWorkspaceFlows(scope: SessionScope, modules: WorkspaceModules, navigation: WorkspaceNavigation) {
  const { token, isCurrent } = scope;
  const create = async (payload: NewTicket) => {
    const navigationIsCurrent = navigation.captureNavigation();
    const created = await modules.tickets.createTicket(token, payload);
    if (!created || !isCurrent()) return;
    if (navigationIsCurrent()) navigation.showCreatedTicket(created.id);
    void modules.billing.refresh(token).catch(() => {});
  };
  const startCheckout = async () => {
    navigation.reportError('');
    try { await modules.billing.checkout(token); }
    catch (error) { if (isCurrent()) navigation.reportError(displayError(error)); }
  };
  const update = async (action: 'assign' | 'resolve') => {
    navigation.clearErrors();
    await modules.tickets.changeTicket(token, action);
  };
  const send = async (event: FormEvent) => {
    event.preventDefault();
    navigation.reportError('');
    await modules.conversation.send(token);
  };
  const openNotification = async (notification: Notification) => {
    const navigationIsCurrent = navigation.captureNavigation();
    try {
      if (!await modules.notifications.markAsRead(token, notification)) return;
      if (isCurrent() && navigationIsCurrent()) navigation.showTicket(notification.ticketId);
    } catch (error) {
      if (isCurrent() && navigationIsCurrent()) navigation.reportError(displayError(error));
    }
  };
  return { create, startCheckout, update, send, openNotification };
}
export type WorkspaceFlows = ReturnType<typeof useWorkspaceFlows>;
