import { act, cleanup, fireEvent, render, renderHook, screen, waitFor } from '@testing-library/react';
import { afterEach, expect, test, vi } from 'vitest';
import { TicketDetailPage, useTickets } from '../../../src/features/tickets';
import { gate } from '../../support/async';
import { ticketPayload, claimed, open, resolved } from '../../support/tickets';

afterEach(cleanup);

const agent = { ...claimed.assignedTo, role: 'Agent', email: 'agent@example.com', credits: 0 } as const;

function Detail() {
  const tickets = useTickets();
  return (
    <>
      <button onClick={() => {
        tickets.selectTicket(claimed.id);
        tickets.receiveTicket(claimed);
      }}>Open ticket</button>
      {tickets.error && <div role="alert">{tickets.error}</div>}
      <TicketDetailPage ticket={tickets.ticket} loading={tickets.detailLoading}
        user={agent} pendingAction={tickets.pendingAction} sendingMessage={false}
        onBack={() => tickets.selectTicket(null)} conversation={null}
        onUpdate={action => void tickets.changeTicket('session', action)} />
    </>
  );
}

test('resolution disables duplicate submission and replaces the action on success', async () => {
  const response = gate();
  const http = vi.fn(async () => {
    await response.promise;
    return Response.json(ticketPayload(resolved));
  });
  vi.stubGlobal('fetch', http);
  render(<Detail />);
  fireEvent.click(screen.getByText('Open ticket'));
  const button = screen.getByRole('button', { name: 'Mark resolved' });
  fireEvent.click(button);
  expect(button.hasAttribute('disabled')).toBe(true);
  expect(button.getAttribute('aria-busy')).toBe('true');
  fireEvent.click(button);
  expect(http).toHaveBeenCalledTimes(1);
  expect(http).toHaveBeenCalledWith(`/api/tickets/${claimed.id}/status`, expect.objectContaining({
    method: 'PATCH', body: JSON.stringify({ statusId: resolved.status.id }),
  }));
  response.release();
  await waitFor(() => expect(screen.queryByRole('button', { name: 'Mark resolved' })).toBeNull());
  expect(screen.getAllByText('Resolved').length).toBeGreaterThan(0);
});

test('a failed resolution keeps the ticket actionable and retry clears the error', async () => {
  vi.stubGlobal('fetch', vi.fn()
    .mockResolvedValueOnce(Response.json({ message: 'Conflict' }, { status: 409 }))
    .mockResolvedValueOnce(Response.json(ticketPayload(resolved))));
  render(<Detail />);
  fireEvent.click(screen.getByText('Open ticket'));
  const button = screen.getByRole('button', { name: 'Mark resolved' });
  fireEvent.click(button);
  expect((await screen.findByRole('alert')).textContent).toBe('Conflict');
  expect(button.hasAttribute('disabled')).toBe(false);
  fireEvent.click(button);
  await waitFor(() => expect(screen.queryByText('Mark resolved')).toBeNull());
  expect(screen.queryByRole('alert')).toBeNull();
});

test('a stale HTTP list preserves a live claim in both the queue and detail', async () => {
  const response = gate();
  vi.stubGlobal('fetch', async () => {
    await response.promise;
    return Response.json([ticketPayload(open)]);
  });
  const { result } = renderHook(useTickets);
  let refresh: Promise<unknown>;
  act(() => {
    result.current.selectTicket(open.id);
    result.current.receiveTicket(open);
    refresh = result.current.refresh('session');
  });
  expect(result.current.loading).toBe(true);
  act(() => { result.current.receiveTicket(claimed); });
  await act(async () => {
    response.release();
    await refresh;
  });
  expect(result.current.loading).toBe(false);
  expect(result.current.tickets).toEqual([claimed]);
  expect(result.current.ticket).toEqual(claimed);
});
