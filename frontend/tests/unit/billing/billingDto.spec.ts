import { expect, test } from '@playwright/test';
import { BillingStatusDtoSchema, CheckoutDtoSchema, CheckoutStatusDtoSchema } from '../../../src/features/billing/api/contracts/billingDto.js';

test('billing requires a numeric balance, a checkout destination and a boolean confirmation', () => {
  expect(BillingStatusDtoSchema.safeParse({ enabled: true, credits: '1' }).success).toBe(false);
  expect(CheckoutDtoSchema.safeParse({ url: '' }).success).toBe(false);
  expect(CheckoutStatusDtoSchema.safeParse({ completed: 'false' }).success).toBe(false);
  expect(CheckoutStatusDtoSchema.parse({ completed: false })).toEqual({ completed: false });
});
