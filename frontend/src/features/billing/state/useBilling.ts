import { isCancelledError, queryOptions, useQuery, useQueryClient } from '@tanstack/react-query';
import { useCallback, useRef, useState } from 'react';
import { billingQueries } from '../api/billingQueries';
import { startCheckout } from '../api/startCheckout';
import { useCheckoutReturn } from './useCheckoutReturn';

const billingStatusKey = (sessionEpoch: number) => ['billing', 'status', sessionEpoch] as const;

function billingStatusQuery(token: string, sessionEpoch: number) {
  return queryOptions({
    queryKey: billingStatusKey(sessionEpoch),
    queryFn: ({ signal }) => billingQueries.status(token, signal),
    networkMode: 'always',
    retry: false,
    refetchOnWindowFocus: false,
    refetchOnReconnect: false,
  });
}

export function useBillingStatus(token: string, sessionEpoch: number, enabled: boolean) {
  const { data } = useQuery({ ...billingStatusQuery(token, sessionEpoch), enabled });
  return data ?? null;
}

export function useBilling(sessionEpoch: number, location: string, replaceCheckoutUrl: (url: string) => void) {
  const queryClient = useQueryClient();
  const [checkoutBusy, setCheckoutBusy] = useState(false);
  const generation = useRef(0);

  const refresh = useCallback(async (token: string) => {
    const version = generation.current;
    const query = billingStatusQuery(token, sessionEpoch);
    await queryClient.cancelQueries({ queryKey: query.queryKey, exact: true });
    while (generation.current === version) {
      try {
        await queryClient.fetchQuery({ ...query, staleTime: 0 });
        return;
      } catch (error) {
        // If an overlapping refresh cancelled this read, wait for a current balance.
        if (!isCancelledError(error)) throw error;
      }
    }
  }, [queryClient, sessionEpoch]);

  const { state: checkoutReturn, resume: resumeReturn, stop: stopReturn, reset: resetReturn } = useCheckoutReturn(refresh, location, replaceCheckoutUrl);
  const reset = useCallback(() => {
    generation.current++;
    queryClient.removeQueries({ queryKey: billingStatusKey(sessionEpoch), exact: true });
    resetReturn();
    setCheckoutBusy(false);
  }, [queryClient, sessionEpoch, resetReturn]);

  const checkout = useCallback(async (token: string) => {
    const version = generation.current;
    setCheckoutBusy(true);
    try {
      const result = await startCheckout(token);
      if (generation.current === version) window.location.assign(result.url);
    } catch (error) {
      if (generation.current !== version) return;
      setCheckoutBusy(false);
      throw error;
    }
    // Remain busy while the browser navigates to checkout.
  }, []);

  const confirmationPending = checkoutReturn.kind === 'pending' || checkoutReturn.kind === 'waiting' || checkoutReturn.kind === 'error';
  return { checkoutBusy, confirmationPending, checkoutReturn, resumeReturn, stopReturn, dismissReturn: resetReturn, refresh, checkout, reset };
}
