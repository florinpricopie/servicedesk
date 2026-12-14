import { expect, type Page } from '@playwright/test';

type MessageEvent = { id: number; ticketId: number; content: string };
type NotificationEvent = { id: number; ticketId: number; message: string };
type Frame = { type?: number; target?: string; invocationId?: string; arguments?: unknown[]; error?: string };
type SocketRecord = { closed: boolean; joined: number[]; left: number[]; messages: MessageEvent[]; notifications: NotificationEvent[] };

export function observeHub(page: Page) {
  const events: { target: string; value: unknown }[] = [];
  const records: SocketRecord[] = [];
  page.on('websocket', (socket) => {
    if (!socket.url().includes('/hubs/tickets')) return;
    const record: SocketRecord = { closed: false, joined: [], left: [], messages: [], notifications: [] };
    records.push(record);
    const invocations = new Map<string, { method: string; id: number }>();
    const frames = (payload: string | Buffer) => payload.toString().split('\u001e').filter(Boolean).map((part) => {
      try { return JSON.parse(part) as Frame; } catch { return {}; }
    });
    socket.on('framesent', ({ payload }) => {
      for (const frame of frames(payload)) {
        if ((frame.target === 'JoinTicket' || frame.target === 'LeaveTicket') && typeof frame.invocationId === 'string' && Array.isArray(frame.arguments) && typeof frame.arguments[0] === 'number') {
          invocations.set(frame.invocationId, { method: frame.target, id: frame.arguments[0] });
        }
      }
    });
    socket.on('framereceived', ({ payload }) => {
      for (const frame of frames(payload)) {
        if (frame.type === 3 && typeof frame.invocationId === 'string' && !frame.error) {
          const invocation = invocations.get(frame.invocationId);
          if (invocation?.method === 'JoinTicket') record.joined.push(invocation.id);
          if (invocation?.method === 'LeaveTicket') record.left.push(invocation.id);
        }
        if ((frame.target === 'TicketUpdated' || frame.target === 'TicketRemoved') && frame.arguments) {
          events.push({ target: frame.target, value: frame.arguments[0] });
        }
        if (frame.target === 'MessageCreated' && frame.arguments?.[0]) record.messages.push(frame.arguments[0] as MessageEvent);
        if (frame.target === 'NotificationCreated' && frame.arguments?.[0]) record.notifications.push(frame.arguments[0] as NotificationEvent);
      }
    });
    socket.on('close', () => { record.closed = true; });
  });
  const count = (id: number) => records.flatMap(record => record.joined).filter(ticket => ticket === id).length;
  return {
    records, events, count,
    wait: async (id: number, expected = 1) => {
      await expect.poll(() => count(id), { message: 'Waiting for SignalR to join ticket ' + id }).toBeGreaterThanOrEqual(expected);
    },
  };
}

type HubWindow = Window & { __testHubSocket?: WebSocket };

export async function captureHubSocket(page: Page) {
  await page.addInitScript(() => {
    const NativeWebSocket = window.WebSocket;
    class ObservedWebSocket extends NativeWebSocket {
      constructor(url: string | URL, protocols?: string | string[]) {
        super(url, protocols);
        if (new URL(url.toString(), location.href).pathname !== '/hubs/tickets') return;
        // The ticket list may render before the SignalR handshake completes.
        this.addEventListener('message', ({ data }) => {
          if (typeof data === 'string' && data.split('\u001e').includes('{}')) {
            (window as HubWindow).__testHubSocket = this;
          }
        }, { once: true });
      }
    }
    window.WebSocket = ObservedWebSocket;
  });
}

export async function reconnect(page: Page, whileOffline?: () => Promise<void>) {
  const socket = await page.waitForFunction(() => {
    const hub = (window as HubWindow).__testHubSocket;
    return hub?.readyState === WebSocket.OPEN ? hub : null;
  }, undefined, { timeout: 15_000 });

  await page.context().setOffline(true);
  try {
    await socket.evaluate(hub => hub!.close(4000, 'test reconnect'));
    await expect.poll(() => socket.evaluate(hub => hub!.readyState === WebSocket.CLOSED),
      { message: 'The real SignalR connection did not close' }).toBe(true);
    await whileOffline?.();
  } finally {
    await page.context().setOffline(false);
    await socket.dispose();
  }
}
