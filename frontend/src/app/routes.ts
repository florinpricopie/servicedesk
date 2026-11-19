import { generatePath, matchPath } from 'react-router';

export const routes = {
  login: '/login',
  requests: '/requests',
  request: '/requests/:ticketId',
  notifications: '/notifications',
} as const;

export function requestPath(id: number) {
  return generatePath(routes.request, { ticketId: String(id) });
}

export function requestId(param: string | undefined) {
  if (!param || !/^[1-9]\d*$/.test(param)) return null;
  const id = Number(param);
  return Number.isSafeInteger(id) ? id : null;
}

export function loginDestination(state: unknown) {
  const path = state && typeof state === 'object' && 'returnPath' in state ? state.returnPath : undefined;
  const known = [routes.requests, routes.request, routes.notifications];
  return typeof path === 'string' && known.some((route) => matchPath(route, path)) ? path : routes.requests;
}
