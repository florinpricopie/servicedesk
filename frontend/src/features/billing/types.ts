export type BillingStatus = { enabled: boolean; credits: number };

export type CheckoutReturn = { outcome: 'success'; sessionId: string | null } | { outcome: 'cancelled' };
export type CheckoutReturnState =
  | { kind: 'idle' }
  | { kind: 'cancelled' }
  | { kind: 'pending' }
  | { kind: 'waiting' }
  | { kind: 'confirmed' }
  | { kind: 'error'; message: string; retryable: boolean };
