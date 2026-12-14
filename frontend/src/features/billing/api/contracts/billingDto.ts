import { z } from 'zod';

export const BillingStatusDtoSchema = z.object({ enabled: z.boolean(), credits: z.int() });
export const CheckoutDtoSchema = z.object({ url: z.string().min(1) });
export const CheckoutStatusDtoSchema = z.object({ completed: z.boolean() });

export type BillingStatusDto = z.infer<typeof BillingStatusDtoSchema>;
