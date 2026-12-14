import { useCallback, useState } from 'react';
import { displayError } from '../../../shared/utils/errors';
import { ticketQueries } from '../api/ticketQueries';
import { applyTicketChanges, type TicketChange } from '../model/reconciliation';
import { createTicketRequestCoordinator } from './ticketRequestCoordinator';
import { useTicketActions } from './useTicketActions';
import type { Ticket } from '../types';

type Operation = { pending: boolean; error: string };
const idle: Operation = { pending: false, error: '' };

// One owner updates list and detail together for local mutations and live events.
export function useTickets() {
  const [requests] = useState(createTicketRequestCoordinator);
  const [data, setData] = useState<{ tickets: Ticket[]; detail: Ticket | null }>({ tickets: [], detail: null });
  const [selectedId, setSelectedId] = useState<number | null>(null);
  const [list, setList] = useState(idle);
  const [detail, setDetail] = useState(idle);

  const receiveTicket = useCallback((value: Ticket) => {
    const change: TicketChange = { type: 'update', value };
    requests.record(change);
    // Capture the selection before React runs the queued updater.
    const id = requests.selectedId;
    setData((current) => ({
      tickets: applyTicketChanges(current.tickets, [change]),
      detail: value.id === id ? value : current.detail,
    }));
  }, [requests]);

  const save = (write: () => Promise<Ticket>) => requests.save(write, receiveTicket);
  const { creation, update, createTicket, changeTicket } = useTicketActions(selectedId, save);
  const { reset: resetCreation, clearError: clearCreateError } = creation;
  const { reset: resetUpdate, clearError: clearUpdateError } = update;

  const clearError = useCallback(() => {
    setList((current) => ({ ...current, error: '' }));
    setDetail((current) => ({ ...current, error: '' }));
    clearUpdateError();
  }, [clearUpdateError]);

  const selectTicket = useCallback((id: number | null) => {
    if (!requests.select(id)) return;
    setSelectedId(id);
    setData((current) => ({ ...current, detail: null }));
    setDetail(idle);
    resetUpdate();
  }, [requests, resetUpdate]);

  const reset = useCallback(() => {
    requests.reset();
    setSelectedId(null);
    setData({ tickets: [], detail: null });
    setList(idle);
    setDetail(idle);
    resetCreation();
    resetUpdate();
  }, [requests, resetCreation, resetUpdate]);

  const refresh = useCallback((token: string, background = false, recovery?: AbortSignal) => {
    if (!background) setList({ pending: true, error: '' });
    return requests.refresh(isLatest => ticketQueries.list(token, recovery, isLatest), background, {
      onData(items) {
        const id = requests.selectedId;
        setData((current) => ({
          tickets: items,
          detail: current.detail?.id === id ? items.find((item) => item.id === id) ?? current.detail : current.detail,
        }));
      },
      onError: error => setList({ pending: false, error: displayError(error) }),
      onFinish: () => setList(current => ({ ...current, pending: false })),
    });
  }, [requests]);

  const loadDetails = useCallback(async (token: string) => {
    if (requests.selectedId === null) return;
    setDetail({ pending: true, error: '' });
    await requests.loadDetail(id => ticketQueries.get(token, id), item => {
      // A pending list must also replay the reconciled detail.
      if (item) receiveTicket(item);
      else setData(current => ({ ...current, detail: null }));
      setDetail(idle);
    }, error => setDetail({ pending: false, error: displayError(error) }));
  }, [requests, receiveTicket]);

  const recordRemoval = useCallback((id: number) => requests.record({ type: 'remove', id }), [requests]);

  const syncTickets = useCallback((token: string, signal: AbortSignal, close: (id: number) => void) => {
    return requests.confirmRemoval(() => refresh(token, true, signal), id => {
      selectTicket(null);
      setList({ pending: false, error: 'This request has been picked up by another agent.' });
      close(id);
    });
  }, [requests, refresh, selectTicket]);

  return {
    tickets: data.tickets, ticket: data.detail, selectedId, selectTicket,
    loading: list.pending, detailLoading: detail.pending,
    creating: creation.pending !== null, pendingAction: update.pending,
    error: update.error || detail.error || list.error, createError: creation.error,
    clearError, clearCreateError, refresh, loadDetails, receiveTicket, recordRemoval, syncTickets,
    createTicket, changeTicket, reset,
  };
}
