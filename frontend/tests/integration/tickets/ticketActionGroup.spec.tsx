import { act, cleanup, fireEvent, render, renderHook, screen, within } from '@testing-library/react';
import { afterEach, expect, test, vi } from 'vitest';
import { TicketActions } from '../../../src/features/tickets/components/TicketActions';
import { useTickets } from '../../../src/features/tickets';
import { gate } from '../../support/async';
import { ticketPayload, claimed, open } from '../../support/tickets';

afterEach(cleanup);

// The two production rules are mutually exclusive. Supply both actions here
// to check the group without granting any new permissions in the application.
const props = {
  actions: ['resolve', 'assign'] as const,
  pendingAction: null,
  sendingMessage: false,
};

test('the group preserves the supplied order and dispatches the selected action', () => {
  const onUpdate = vi.fn();
  const view = render(<TicketActions {...props} onUpdate={onUpdate} />);
  const group = screen.getByRole('group', { name: 'Request actions' });
  const buttons = within(group).getAllByRole('button');
  expect(buttons.map(button => button.textContent)).toEqual(['Mark resolved', 'Take request']);
  fireEvent.click(buttons[1]);
  fireEvent.click(buttons[0]);
  expect(onUpdate.mock.calls).toEqual([['assign'], ['resolve']]);

  view.rerender(<TicketActions {...props} actions={[]} onUpdate={onUpdate} />);
  expect(screen.queryByRole('group')).toBeNull();
});

test('one pending action locks the group and only that action is busy', () => {
  const onUpdate = vi.fn();
  const view = render(<TicketActions {...props} pendingAction="assign" onUpdate={onUpdate} />);
  const buttons = screen.getAllByRole('button');
  expect(buttons.map(button => button.getAttribute('aria-busy'))).toEqual(['false', 'true']);
  for (const button of buttons) {
    expect(button.hasAttribute('disabled')).toBe(true);
    fireEvent.click(button);
  }
  expect(onUpdate).not.toHaveBeenCalled();

  view.rerender(<TicketActions {...props} sendingMessage onUpdate={onUpdate} />);
  for (const button of buttons) {
    expect(button.getAttribute('aria-busy')).toBe('false');
    expect(button.hasAttribute('disabled')).toBe(true);
  }
});

test('a second action dispatched before the next render cannot start a competing write', async () => {
  const hold = gate();
  const http = vi.fn(async () => { await hold.promise; return Response.json(ticketPayload(claimed)); });
  vi.stubGlobal('fetch', http);
  const { result } = renderHook(useTickets);
  act(() => {
    result.current.selectTicket(open.id);
    result.current.receiveTicket(open);
  });
  let writes!: Promise<unknown>;
  act(() => {
    writes = Promise.all([
      result.current.changeTicket('session', 'assign'),
      result.current.changeTicket('session', 'resolve'),
    ]);
  });
  expect(http).toHaveBeenCalledTimes(1);
  expect(http).toHaveBeenCalledWith(`/api/tickets/${open.id}/assign`, expect.objectContaining({ method: 'POST' }));
  expect(result.current.pendingAction).toBe('assign');
  await act(async () => { hold.release(); await writes; });
  expect(result.current.pendingAction).toBeNull();
  expect(result.current.ticket).toEqual(claimed);
});
