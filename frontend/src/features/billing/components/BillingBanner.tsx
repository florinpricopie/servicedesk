import { Button } from '../../../shared/ui/Button';
import type { BillingStatus } from '../types';
import styles from './BillingBanner.module.css';

type Props = { status: BillingStatus; checkoutDisabled: boolean; onCheckout: () => void };

export function BillingBanner({ status, checkoutDisabled, onCheckout }: Props) {
  return (
    <div className={styles.banner}>
      <div className={styles.balance}>
        <strong>{status.credits} support {status.credits === 1 ? 'credit' : 'credits'} available</strong>
        <p>{status.enabled ? 'Each new request uses one credit. Add more with Stripe test checkout.' : 'Each new request uses one credit. Test checkout is not configured.'}</p>
      </div>
      {status.enabled && (
        <Button variant="secondary" className={styles.checkout} disabled={checkoutDisabled} onClick={onCheckout}>
          Buy credits
        </Button>
      )}
    </div>
  );
}
