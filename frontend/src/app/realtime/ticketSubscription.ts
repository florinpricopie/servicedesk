type Connection = {
  join: (id: number) => Promise<void>;
  leave: (id: number) => Promise<void>;
  onJoined: (id: number) => void;
};

// A reconnect starts with no memberships. An old operation may still finish,
// but it must never refresh the conversation on a replacement connection.
function membership(connection: Connection) {
  let target: number | null = null;
  let joined: number | null = null;
  let disposed = false;
  let running: Promise<void> | null = null;

  async function synchronize() {
    try {
      while (!disposed && joined !== target) {
        const requested = target;
        try {
          if (joined !== null) {
            await connection.leave(joined);
            joined = null;
          } else if (requested !== null) {
            await connection.join(requested);
            joined = requested;
            if (!disposed && target === requested) connection.onJoined(requested);
          }
        } catch {
          // A rejected join stops here unless navigation requested another ticket.
          if (target === requested) return;
        }
      }
    } finally {
      running = null;
    }
  }

  return {
    select(id: number | null) {
      target = id;
      if (!disposed && joined !== target && !running) running = Promise.resolve().then(synchronize);
      return running ?? Promise.resolve();
    },
    dispose() { disposed = true; },
  };
}

export function ticketSubscription(connection: Connection) {
  let selected: number | null = null;
  let active: ReturnType<typeof membership> | undefined;
  return {
    select(id: number | null) {
      selected = id;
      return active?.select(id);
    },
    connected() {
      active?.dispose();
      active = membership(connection);
      return active.select(selected);
    },
    disconnected() {
      active?.dispose();
      active = undefined;
    },
  };
}
