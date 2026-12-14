import type { FormEvent } from 'react';
import type { NewTicket, TicketAction } from '../../features/tickets';
import type { Notification } from '../../features/notifications';
import { displayError } from '../../shared/utils/errors';
import { createRequest } from '../workflows/createRequest';
import { openNotification } from '../workflows/openNotification';
import type { SessionScope, WorkspaceModules } from './types';
import type { WorkspaceNavigation } from './useWorkspaceNavigation';

export function workspaceFlows(scope: SessionScope, modules: WorkspaceModules, navigation: WorkspaceNavigation) {
  const { token, isCurrent } = scope;
  return {
    create: (payload: NewTicket) => createRequest({
      create: () => modules.tickets.createTicket(token, payload),
      isCurrent,
      navigationIsCurrent: navigation.captureNavigation(),
      showCreatedTicket: navigation.showCreatedTicket,
      refreshCredits: () => modules.billing.refresh(token),
    }),
    openNotification: (item: Notification) => {
      const navigationIsCurrent = navigation.captureNavigation();
      return openNotification({
        markAsRead: () => modules.notifications.markAsRead(token, item),
        canNavigate: () => isCurrent() && navigationIsCurrent(),
        showTicket: () => navigation.showTicket(item.ticketId),
        reportError: navigation.reportError,
      });
    },
    startCheckout: async () => {
      navigation.reportError('');
      try { await modules.billing.checkout(token); }
      catch (error) { if (isCurrent()) navigation.reportError(displayError(error)); }
    },
    update: (action: TicketAction) => {
      navigation.clearErrors();
      return modules.tickets.changeTicket(token, action);
    },
    send: (event: FormEvent) => {
      event.preventDefault();
      navigation.reportError('');
      return modules.conversation.send(token);
    },
  };
}

export type WorkspaceFlows = ReturnType<typeof workspaceFlows>;
