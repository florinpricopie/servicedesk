import type { CheckoutReturn } from '../types.js';

export function readCheckoutReturn(href: string): CheckoutReturn | null {
  const query = new URL(href).searchParams;
  if (query.get('checkout') === 'cancelled') return { outcome: 'cancelled' };
  if (query.get('checkout') !== 'success' && !query.has('session_id')) return null;
  const sessionId = query.get('session_id');
  return { outcome: 'success', sessionId: sessionId?.trim() ? sessionId : null };
}

export function withoutCheckoutReturn(href: string): string {
  const url = new URL(href);
  if (url.searchParams.has('checkout') || url.searchParams.has('session_id')) {
    url.searchParams.delete('checkout');
    url.searchParams.delete('session_id');
  }
  return url.pathname + url.search + url.hash;
}
