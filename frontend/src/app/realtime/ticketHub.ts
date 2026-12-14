import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { ticketSubscription } from './ticketSubscription';

type Events = {
  MessageCreated: (value: unknown) => void;
  TicketUpdated: (value: unknown) => void;
  TicketRemoved: (value: unknown) => void;
  NotificationCreated: (value: unknown) => void;
};

export function connectTicketHub(
  token: string,
  events: Events,
  onJoined: (id: number) => void,
  onReconnected: () => void,
) {
  const hub = new HubConnectionBuilder().withUrl('/hubs/tickets', {
    accessTokenFactory: () => token,
  }).withAutomaticReconnect().configureLogging(LogLevel.Warning).build();

  let disposed = false;
  const subscription = ticketSubscription({
    join: id => hub.invoke<void>('JoinTicket', id),
    leave: id => hub.invoke<void>('LeaveTicket', id),
    onJoined,
  });

  for (const [name, handler] of Object.entries(events)) hub.on(name, handler);
  hub.onreconnecting(subscription.disconnected);
  hub.onreconnected(() => {
    if (disposed) return;
    void subscription.connected();
    onReconnected();
  });
  void hub.start().then(() => {
    if (!disposed) void subscription.connected();
  }).catch(() => {});

  return {
    select: subscription.select,
    stop() {
      disposed = true;
      subscription.disconnected();
      for (const [name, handler] of Object.entries(events)) hub.off(name, handler);
      void hub.stop();
    },
  };
}
