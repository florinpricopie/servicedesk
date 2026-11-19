import { useCallback, useEffect, useLayoutEffect, useRef, useState } from 'react';
import { matchPath, useLocation, useNavigate, useParams } from 'react-router';
import { requestId, requestPath, routes } from '../routes';
import type { WorkspaceModules } from './types';

export function useWorkspaceNavigation(modules: WorkspaceModules) {
  const { pathname } = useLocation();
  const navigate = useNavigate();
  const ticketId = requestId(useParams().ticketId);
  const { selectTicket, clearError: clearTicketError, clearCreateError } = modules.tickets;
  const { clearError: clearConversationError } = modules.conversation;
  const [newOpen, setNewOpen] = useState(false);
  const [error, reportError] = useState('');
  const epoch = useRef(0);

  const clearErrors = useCallback(() => {
    reportError('');
    clearTicketError();
    clearConversationError();
  }, [clearTicketError, clearConversationError]);

  useLayoutEffect(() => {
    selectTicket(ticketId);
    setNewOpen(false);
  }, [pathname, ticketId, selectTicket]);

  const beginNavigation = useCallback(() => {
    epoch.current++;
    clearErrors();
  }, [clearErrors]);

  useEffect(() => {
    window.addEventListener('popstate', beginNavigation);
    return () => window.removeEventListener('popstate', beginNavigation);
  }, [beginNavigation]);

  function goTo(path: string, replace = false) {
    epoch.current++;
    // Navigation can finish after an async operation or after checkout updates the URL.
    const { pathname, search, hash } = window.location;
    if (pathname !== path) void navigate({ pathname: path, search, hash }, { replace });
  }

  const captureNavigation = () => {
    const version = ++epoch.current;
    const path = window.location.pathname;
    return () => epoch.current === version && window.location.pathname === path;
  };

  return {
    ticketId, newOpen, reportError, clearErrors, captureNavigation, beginNavigation,
    pageError: error || modules.tickets.error || modules.conversation.error,
    showRequests: () => { clearErrors(); goTo(routes.requests); },
    openTicket: (id: number) => { clearErrors(); goTo(requestPath(id)); },
    showTicket: (id: number) => goTo(requestPath(id)),
    showCreatedTicket: (id: number) => { setNewOpen(false); goTo(requestPath(id)); },
    closeRemovedTicket: (id: number) => {
      const route = matchPath(routes.request, window.location.pathname);
      if (requestId(route?.params.ticketId) === id) goTo(routes.requests, true);
    },
    openCreate: () => { clearCreateError(); setNewOpen(true); },
    closeCreate: () => setNewOpen(false),
  };
}
export type WorkspaceNavigation = ReturnType<typeof useWorkspaceNavigation>;
