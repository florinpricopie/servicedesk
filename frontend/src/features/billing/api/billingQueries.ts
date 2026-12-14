import { request } from '../../../shared/api/http';
import { BillingStatusDtoSchema, CheckoutStatusDtoSchema } from './contracts/billingDto';

export const billingQueries = {
  status: (token: string, signal: AbortSignal) =>
    request('/api/billing/status', BillingStatusDtoSchema, { token, signal }),
  checkoutStatus: (token: string, sessionId: string, signal: AbortSignal) =>
    request(`/api/billing/checkouts/${encodeURIComponent(sessionId)}`, CheckoutStatusDtoSchema, { token, signal }),
};
