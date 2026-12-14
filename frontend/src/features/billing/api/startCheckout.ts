import { request } from '../../../shared/api/http';
import { CheckoutDtoSchema } from './contracts/billingDto';

export function startCheckout(token: string) {
  return request('/api/billing/checkout', CheckoutDtoSchema, { method: 'POST', token });
}
