import { applyTicketChanges, reconcileTicketDetail, type TicketChange } from '../model/reconciliation.js';
import type { Ticket } from '../types.js';

type ListHandlers = {
  onData: (items: Ticket[]) => void;
  onError: (error: unknown) => void;
  onFinish: () => void;
};

// Each request replays only the changes that arrived after it started.
export function createTicketRequestCoordinator() {
  const pending = new Set<TicketChange[]>();
  let session = 0;
  let selectedId: number | null = null;
  let checkVisibility = false;
  let detailVersion = 0;
  let listVersion = 0;
  let foregroundVersion = 0;
  let latestList: Promise<Ticket[] | null> | null = null;

  async function track<T>(run: (changes: TicketChange[]) => Promise<T>) {
    const changes: TicketChange[] = [];
    pending.add(changes);
    try {
      return await run(changes);
    } finally {
      pending.delete(changes);
    }
  }

  function select(id: number | null) {
    if (selectedId === id) return false;
    selectedId = id;
    checkVisibility = false;
    detailVersion++;
    return true;
  }

  function refresh(load: (isLatest: () => boolean) => Promise<Ticket[]>, background: boolean, handlers: ListHandlers) {
    const currentSession = session;
    const version = ++listVersion;
    const isLatest = () => currentSession === session && version === listVersion;
    if (!background) foregroundVersion = version;

    latestList = track(async changes => {
      try {
        const snapshot = await load(isLatest);
        if (session !== currentSession) return null;
        // A removal decision must follow the latest visibility check, even on failure.
        if (version !== listVersion) return latestList;
        const items = applyTicketChanges(snapshot, changes);
        handlers.onData(items);
        return items;
      } catch (error) {
        if (session !== currentSession) return null;
        if (version !== listVersion) return latestList;
        if (!background) handlers.onError(error);
        throw error;
      } finally {
        // Only a newer foreground request takes over the loading indicator.
        if (session === currentSession && version === foregroundVersion) handlers.onFinish();
      }
    });
    return latestList;
  }

  function loadDetail(
    load: (id: number) => Promise<Ticket>,
    onData: (item: Ticket | null) => void,
    onError: (error: unknown) => void,
  ) {
    const id = selectedId;
    if (id === null) return Promise.resolve();
    const version = ++detailVersion;
    return track(async changes => {
      try {
        const item = await load(id);
        if (version === detailVersion) onData(reconcileTicketDetail(item, changes));
      } catch (error) {
        if (version === detailVersion) onError(error);
      }
    });
  }

  // A write can update its list row after navigation, but never after logout.
  function save(write: () => Promise<Ticket>, onData: (item: Ticket) => void) {
    const currentSession = session;
    return track(async changes => {
      const snapshot = await write();
      if (session !== currentSession) return null;
      const item = reconcileTicketDetail(snapshot, changes);
      if (item) onData(item);
      return item;
    });
  }

  function record(change: TicketChange) {
    if (change.type === 'remove' && selectedId === change.id) checkVisibility = true;
    pending.forEach(changes => changes.push(change));
  }

  // The winning agent also receives Remove then Update. Check visibility
  // before closing the selection, replaying any updates during the refresh.
  async function confirmRemoval(reload: () => Promise<Ticket[] | null>, onRemoved: (id: number) => void) {
    const currentSession = session;
    const items = await reload();
    if (session !== currentSession || !checkVisibility || selectedId === null || !items) return false;
    checkVisibility = false;
    if (items.some(item => item.id === selectedId)) return false;
    onRemoved(selectedId);
    return true;
  }

  return {
    select, refresh, loadDetail, save, record, confirmRemoval,
    get selectedId() { return selectedId; },
    reset() {
      session++;
      select(null);
      pending.clear();
      latestList = null;
    },
  };
}
