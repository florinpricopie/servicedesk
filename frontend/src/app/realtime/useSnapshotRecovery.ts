import { useEffect, useRef, useState } from 'react';

export type RealtimeSession = { token: string; userId: number | null; epoch: number; isCurrent: () => boolean };

// A newer read replaces only this resource's recovery. Changing the selected
// conversation also cancels its history request and any scheduled retry.
export function useSnapshotRecovery(
  session: RealtimeSession,
  read: (signal: AbortSignal) => Promise<unknown>,
  ticketId?: number | null,
) {
  const active = useRef<AbortController | null>(null);
  const [notice, setNotice] = useState<'failed' | 'retrying' | null>(null);

  useEffect(() => {
    setNotice(null);
    return () => active.current?.abort();
  }, [session.token, session.epoch, session.userId, ticketId]);

  async function refresh() {
    if (!session.isCurrent() || ticketId === null) return;
    active.current?.abort();
    const controller = new AbortController();
    active.current = controller;
    const current = () => !controller.signal.aborted && session.isCurrent();
    setNotice(previous => previous && 'retrying');
    try {
      await read(controller.signal);
      if (current()) setNotice(null);
    } catch {
      if (current()) setNotice('failed');
    }
  }

  return { notice, refresh };
}
