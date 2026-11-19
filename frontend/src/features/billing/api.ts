import type { BillingStatus } from './types';
import { request } from '../../shared/api/http';

export const billingApi = {
  status: (token: string, signal: AbortSignal) => request<BillingStatus>('/api/billing/status', { token, signal }),
  checkout: (token: string) => request<{ url: string }>('/api/billing/checkout', { method: 'POST', token }),
  checkoutStatus: async (token: string, sessionId: string, signal: AbortSignal) => {
    const result = await request<{ completed: boolean }>(`/api/billing/checkouts/${encodeURIComponent(sessionId)}`, { token, signal });
    if (typeof result.completed !== 'boolean') throw new Error('Invalid checkout status.');
    return result;
  },
};
