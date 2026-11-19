export type Notification = {
  id: number;
  ticketId: number;
  message: string;
  createdAt: string;
  readAt: string | null;
};
