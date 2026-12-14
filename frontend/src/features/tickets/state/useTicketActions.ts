import { useCallback, useRef, useState } from 'react';
import { displayError } from '../../../shared/utils/errors';
import { assignTicket } from '../api/assignTicket';
import { createTicket } from '../api/createTicket';
import { resolveTicket } from '../api/resolveTicket';
import { reopenTicket } from '../api/reopenTicket';
import { cancelTicket } from '../api/cancelTicket';
import type { NewTicket, Ticket, TicketAction } from '../types';

const updates = {
  assign: assignTicket,
  resolve: resolveTicket,
  reopen: reopenTicket,
  cancel: cancelTicket,
} satisfies Record<
  TicketAction, (token: string, id: number) => Promise<Ticket>
>;

type Save = (request: () => Promise<Ticket>) => Promise<Ticket | null>;

// Pending and error state belong to the form or selection that started the write.
// A successful write can still update the list after the user navigates away.
function useTicketMutation<Action extends string>(save: Save) {
  const active = useRef<symbol | null>(null);
  const [pending, setPending] = useState<Action | null>(null);
  const [error, setError] = useState('');
  const clearError = useCallback(() => setError(''), []);
  const reset = useCallback(() => {
    active.current = null;
    setPending(null);
    setError('');
  }, []);

  const run = async (action: Action, request: () => Promise<Ticket>) => {
    // Guard a second dispatch even before React disables the buttons.
    if (active.current !== null) return null;
    const current = Symbol(action);
    active.current = current;
    setPending(action);
    setError('');
    try {
      return await save(request);
    } catch (error) {
      if (current === active.current) setError(displayError(error));
      return null;
    } finally {
      if (current === active.current) {
        active.current = null;
        setPending(null);
      }
    }
  };
  return { pending, error, clearError, reset, run };
}

export function useTicketActions(selectedId: number | null, save: Save) {
  const creation = useTicketMutation<'create'>(save);
  const update = useTicketMutation<TicketAction>(save);

  return {
    creation, update,
    createTicket: (token: string, payload: NewTicket) => creation.run('create', () => createTicket(token, payload)),
    changeTicket: async (token: string, action: TicketAction) => {
      if (selectedId !== null) await update.run(action, () => updates[action](token, selectedId));
    },
  };
}
