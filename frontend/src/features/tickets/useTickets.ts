import { TicketStatus, isTicketStatus } from '../../shared/contracts/ticketStatus';
import { useCallback, useRef, useState } from 'react';
import { displayError } from '../../shared/utils/errors';
import { ticketsApi } from './api';
import { applyTicketChanges, reconcileTicketDetail, type TicketChange } from './reconciliation';
import type { NewTicket, Ticket } from './types';

type Operation = { pending: boolean; error: string };
const idle: Operation = { pending: false, error: '' };

// One owner updates list and detail together for local mutations and live events.
export function useTickets() {
  const [data, setData] = useState<{ tickets: Ticket[]; detail: Ticket | null }>({ tickets: [], detail: null });
  const [selectedId, setSelectedId] = useState<number | null>(null);
  const selected = useRef<number | null>(null);
  const generation = useRef(0);
  const detailVersion = useRef(0);
  const listVersion = useRef(0);
  const listLoadingVersion = useRef(0);
  const latestListRequest = useRef<Promise<Ticket[] | null> | null>(null);
  const updateVersion = useRef(0);
  const requests = useRef(new Set<TicketChange[]>());
  const [list, setList] = useState(idle);
  const [detail, setDetail] = useState(idle);
  const [creation, setCreation] = useState(idle);
  const [update, setUpdate] = useState(idle);

  const clearError = useCallback(() => {
    setList((current) => ({ ...current, error: '' }));
    setDetail((current) => ({ ...current, error: '' }));
    setUpdate((current) => ({ ...current, error: '' }));
  }, []);
  const clearCreateError = useCallback(() => setCreation((current) => ({ ...current, error: '' })), []);

  const selectTicket = useCallback((id: number | null) => {
    if (selected.current === id) return;
    selected.current = id;
    detailVersion.current++;
    setSelectedId(id);
    setData((current) => ({ ...current, detail: null }));
    setDetail(idle);
    setUpdate(idle);
  }, []);

  const reset = useCallback(() => {
    generation.current++;
    detailVersion.current++;
    updateVersion.current++;
    selected.current = null;
    requests.current.clear();
    latestListRequest.current = null;
    setSelectedId(null);
    setData({ tickets: [], detail: null });
    setList(idle);
    setDetail(idle);
    setCreation(idle);
    setUpdate(idle);
  }, []);

  const record = useCallback((change: TicketChange, applyNow = true) => {
    requests.current.forEach((pending) => pending.push(change));
    if (!applyNow) return;
    // Capture the selection before React runs the queued updater.
    const id = selected.current;
    setData((current) => ({
      tickets: applyTicketChanges(current.tickets, [change]),
      detail: change.type === 'update' && change.value.id === id ? change.value : current.detail,
    }));
  }, []);
  const receiveTicket = useCallback((value: Ticket) => { if (isTicketStatus(value.statusId)) record({ type: 'update', value }); }, [record]);

  const refresh = useCallback((token: string, background = false) => {
    const version = generation.current;
    const pending: TicketChange[] = [];
    requests.current.add(pending);
    const requestVersion = ++listVersion.current;
    if (!background) {
      listLoadingVersion.current = requestVersion;
      setList({ pending: true, error: '' });
    }
    const request = (async (): Promise<Ticket[] | null> => {
      try {
        const items = applyTicketChanges(await ticketsApi.list(token), pending);
        if (generation.current !== version) return null;
        // Removal callers must also use the latest authoritative visibility.
        if (listVersion.current !== requestVersion) return latestListRequest.current;
        const id = selected.current;
        setData((current) => ({
          tickets: items,
          detail: current.detail?.id === id ? items.find((item) => item.id === id) ?? current.detail : current.detail,
        }));
        return items;
      } catch (error) {
        if (generation.current !== version) return null;
        if (listVersion.current !== requestVersion) return latestListRequest.current;
        if (!background) setList({ pending: false, error: displayError(error) });
        throw error;
      } finally {
        requests.current.delete(pending);
        // Background requests must not strand a foreground loading indicator.
        if (!background && generation.current === version && listLoadingVersion.current === requestVersion) setList((current) => ({ ...current, pending: false }));
      }
    })();
    latestListRequest.current = request;
    return request;
  }, []);

  const loadDetails = useCallback(async (token: string) => {
    const id = selected.current;
    if (id === null) return;
    const version = generation.current;
    const requestVersion = ++detailVersion.current;
    const pending: TicketChange[] = [];
    requests.current.add(pending);
    const isCurrent = () => generation.current === version && detailVersion.current === requestVersion && selected.current === id;
    setDetail({ pending: true, error: '' });
    try {
      const item = reconcileTicketDetail(await ticketsApi.get(token, id), pending);
      if (!isCurrent()) return;
      // Journal the reconciled detail too, so a pending list cannot erase it.
      if (item) receiveTicket(item);
      else setData((current) => ({ ...current, detail: null }));
    } catch (error) {
      if (isCurrent()) setDetail({ pending: false, error: displayError(error) });
    } finally {
      requests.current.delete(pending);
      if (isCurrent()) setDetail((current) => ({ ...current, pending: false }));
    }
  }, [receiveTicket]);

  const removeTicket = useCallback(async (token: string, id: number) => {
    const version = generation.current;
    // The winning agent also receives Remove then Update. Wait for the list
    // before closing its detail, and replay intervening updates over the fetch.
    record({ type: 'remove', id }, false);
    const items = await refresh(token, true);
    if (generation.current !== version || !items || selected.current !== id || items.some((item) => item.id === id)) return false;
    selectTicket(null);
    setList({ pending: false, error: 'This request has been picked up by another agent.' });
    return true;
  }, [record, refresh, selectTicket]);

  const createTicket = useCallback(async (token: string, payload: NewTicket) => {
    const version = generation.current;
    setCreation({ pending: true, error: '' });
    const pending: TicketChange[] = [];
    requests.current.add(pending);
    try {
      const created = reconcileTicketDetail(await ticketsApi.create(token, payload), pending);
      if (generation.current !== version || !created) return null;
      receiveTicket(created);
      return created;
    } catch (error) {
      if (generation.current === version) setCreation({ pending: false, error: displayError(error) });
      return null;
    } finally {
      requests.current.delete(pending);
      if (generation.current === version) setCreation((current) => ({ ...current, pending: false }));
    }
  }, [receiveTicket]);

  const changeTicket = useCallback(async (token: string, action: 'assign' | 'resolve') => {
    const id = selected.current;
    if (id === null) return;
    const version = generation.current;
    const selectionVersion = detailVersion.current;
    const requestVersion = ++updateVersion.current;
    setUpdate({ pending: true, error: '' });
    const pending: TicketChange[] = [];
    requests.current.add(pending);
    try {
      const changed = action === 'assign'
        ? await ticketsApi.assign(token, id)
        : await ticketsApi.setStatus(token, id, TicketStatus.Resolved);
      const reconciled = reconcileTicketDetail(changed, pending);
      if (generation.current === version && reconciled) receiveTicket(reconciled);
    } catch (error) {
      if (generation.current === version && selected.current === id && detailVersion.current === selectionVersion && updateVersion.current === requestVersion) {
        setUpdate({ pending: false, error: displayError(error) });
      }
    } finally {
      requests.current.delete(pending);
      if (generation.current === version && updateVersion.current === requestVersion) setUpdate((current) => ({ ...current, pending: false }));
    }
  }, [receiveTicket]);

  return {
    tickets: data.tickets, ticket: data.detail, selectedId, selectTicket,
    loading: list.pending, detailLoading: detail.pending,
    creating: creation.pending, updating: update.pending,
    error: update.error || detail.error || list.error, createError: creation.error,
    clearError, clearCreateError, refresh, loadDetails, receiveTicket, removeTicket,
    createTicket, changeTicket, reset,
  };
}
