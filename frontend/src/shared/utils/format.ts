export const dateTime = (date: string) => new Date(date).toLocaleString('en', { month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' });
export const ticketNumber = (id: number) => `SD-${String(id).padStart(4, '0')}`;
export const initials = (name: string) => name.split(' ').map((part) => part[0]).slice(0, 2).join('').toUpperCase();
