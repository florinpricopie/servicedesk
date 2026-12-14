import { useCallback, useEffect, useRef, useState } from 'react';
import { billingQueries } from '../api/billingQueries';
import { readCheckoutReturn, withoutCheckoutReturn } from '../model/checkoutReturn';
import type { CheckoutReturnState } from '../types';

export function useCheckoutReturn(
  refreshBalance: (token: string) => Promise<unknown>,
  location: string,
  replaceUrl: (url: string) => void,
) {
  const incoming = useRef(readCheckoutReturn(window.location.href));
  const [state, setState] = useState<CheckoutReturnState>({ kind: 'idle' });
  const version = useRef(0);
  const controller = useRef<AbortController | null>(null);
  const deadline = useRef<number | undefined>(undefined);
  const settled = useRef(false);

  const stop = useCallback(() => {
    version.current++;
    window.clearTimeout(deadline.current);
    controller.current?.abort();
    controller.current = null;
  }, []);
  const clearUrl = useCallback(() => {
    const { href, pathname, search, hash } = window.location;
    const clean = withoutCheckoutReturn(href);
    if (clean !== pathname + search + hash) replaceUrl(clean);
  }, [replaceUrl]);

  useEffect(() => {
    // Back may revisit an entry created while the payment was still pending.
    if (settled.current) clearUrl();
  }, [location, clearUrl]);
  const reset = useCallback(() => {
    stop();
    incoming.current = null;
    settled.current = true;
    clearUrl();
    setState({ kind: 'idle' });
  }, [stop, clearUrl]);

  const resume = useCallback((token: string) => {
    const checkout = incoming.current;
    if (!checkout || settled.current) return;
    stop();
    if (checkout.outcome === 'cancelled') {
      settled.current = true;
      clearUrl();
      setState({ kind: 'cancelled' });
      return;
    }
    if (!checkout.sessionId) {
      setState({ kind: 'error', message: 'We could not identify this checkout. Check your credits or dismiss this notice.', retryable: false });
      return;
    }
    const sessionId = checkout.sessionId;
    const attempt = version.current;
    const abort = new AbortController();
    controller.current = abort;
    const active = () => version.current === attempt && !abort.signal.aborted;
    setState({ kind: 'pending' });
    const timer = window.setTimeout(() => {
      if (!active()) return;
      abort.abort();
      setState({ kind: 'waiting' });
    }, 30_000);
    deadline.current = timer;
    void (async () => {
      try {
        // Bounded automatic checking; a user can retry after slow delivery or a network error.
        for (let check = 0; check < 15 && active(); check++) {
          const receipt = await billingQueries.checkoutStatus(token, sessionId, abort.signal);
          if (!active()) return;
          if (receipt.completed) {
            await refreshBalance(token);
            if (!active()) return;
            settled.current = true;
            clearUrl();
            setState({ kind: 'confirmed' });
            return;
          }
          if (check < 14) await pauseConfirmation(abort.signal);
        }
        if (active()) setState({ kind: 'waiting' });
      } catch {
        if (active()) setState({ kind: 'error', message: 'We could not check your payment. Please try again.', retryable: true });
      } finally {
        window.clearTimeout(timer);
      }
    })();
  }, [stop, clearUrl, refreshBalance]);

  return { state, resume, stop, reset };
}

function pauseConfirmation(signal: AbortSignal): Promise<void> {
  return new Promise((resolve) => {
    const finish = () => {
      window.clearTimeout(timer);
      signal.removeEventListener('abort', finish);
      resolve();
    };
    const timer = window.setTimeout(finish, 2000);
    signal.addEventListener('abort', finish, { once: true });
    if (signal.aborted) finish();
  });
}
