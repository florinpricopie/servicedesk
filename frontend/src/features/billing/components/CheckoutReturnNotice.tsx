import styles from './CheckoutReturnNotice.module.css';
import { Button } from '../../../shared/ui/Button';
import type { CheckoutReturnState } from '../types';

type Props = { state: CheckoutReturnState; onRetry: () => void; onDismiss: () => void };

export function CheckoutReturnNotice({ state, onRetry, onDismiss }: Props) {
  if (state.kind === 'idle') return null;
  const message = state.kind === 'pending' ? 'Confirming your payment. Your credits will update once it is processed.'
    : state.kind === 'waiting' ? 'Your payment is still awaiting confirmation. You can check again.'
    : state.kind === 'confirmed' ? 'Payment confirmed. Your credits have been updated.'
    : state.kind === 'cancelled' ? 'Checkout cancelled. You can buy credits whenever you are ready.'
    : state.message;
  return <div className={styles.notice}>
    <p role={state.kind === 'error' ? 'alert' : 'status'}>{message}</p>
    <div className={styles.actions}>
      {(state.kind === 'waiting' || (state.kind === 'error' && state.retryable)) && <Button variant="secondary" onClick={onRetry}>Check payment again</Button>}
      {state.kind !== 'pending' && <Button variant="secondary" onClick={onDismiss}>Dismiss payment notice</Button>}
    </div>
  </div>;
}
